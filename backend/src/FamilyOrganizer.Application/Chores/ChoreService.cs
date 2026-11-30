using FamilyOrganizer.Application.Coins;
using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Users;
using FamilyOrganizer.Domain.Chores;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Chores;

[Service]
public class ChoreService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IHouseholdClock clock,
    AuthService auth,
    ChoreGenerator generator,
    CoinService coins,
    IAuditLog audit,
    IChangeNotifier notifier)
{
    // ---- Queries ------------------------------------------------------------

    public async Task<IReadOnlyList<ChoreDto>> ListAsync(ChoreQuery query, CancellationToken ct)
    {
        var chores = db.Set<Chore>().AsNoTracking().Include(c => c.Series).AsQueryable();
        var view = query.View?.ToLowerInvariant();

        if (view == "mine")
        {
            var me = await currentUser.RequireUserAsync(ct);
            chores = chores.Where(c => c.AssigneeUserId == me.Id);
        }
        if (view == "awaiting") chores = chores.Where(c => c.Status == ChoreStatus.Completed);
        if (query.AssigneeId is { } assignee) chores = chores.Where(c => c.AssigneeUserId == assignee);
        if (query.Status is { } status) chores = chores.Where(c => c.Status == status);

        if (query.From is not null || query.To is not null)
        {
            var from = query.From ?? DateOnly.MinValue;
            var to = query.To ?? DateOnly.MaxValue;
            var overdue = query.IncludeOverdue;
            // Undated chores stay visible until verified; overdue ones optionally too.
            chores = chores.Where(c =>
                (c.DueDate >= from && c.DueDate <= to) ||
                (c.DueDate == null && c.Status != ChoreStatus.Verified) ||
                (overdue && c.Status == ChoreStatus.Assigned && c.DueDate < from));
        }

        var list = await chores
            .OrderBy(c => c.DueDate == null)
            .ThenBy(c => c.DueDate)
            .ThenBy(c => c.DueTime == null)
            .ThenBy(c => c.DueTime)
            .ThenBy(c => c.Title)
            .Take(1000)
            .ToListAsync(ct);

        var user = await currentUser.GetUserAsync(ct);
        return list.Select(c => ToDto(c, user)).ToList();
    }

    public async Task<ChoreDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var chore = await db.Set<Chore>().AsNoTracking().Include(c => c.Series).Include(c => c.Activity)
            .FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Chore not found.");
        var names = await db.Set<User>().AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        var user = await currentUser.GetUserAsync(ct);
        var activity = chore.Activity
            .OrderBy(a => a.TimestampUtc)
            .Select(a => new ChoreActivityDto(a.Id, a.Action, a.ActorUserId,
                a.ActorUserId is { } actor && names.TryGetValue(actor, out var n) ? n : null, a.TimestampUtc, a.Note))
            .ToList();
        return new ChoreDetailDto(ToDto(chore, user), activity);
    }

    public async Task<IReadOnlyList<ChoreSeriesDto>> ListSeriesAsync(CancellationToken ct)
    {
        var series = await db.Set<ChoreSeries>().AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Title).ToListAsync(ct);
        return series.Select(ToSeriesDto).ToList();
    }

    // ---- Create / edit / delete (parents) -------------------------------------

    public async Task<CreateChoreResult> CreateAsync(ChoreRequest request, CancellationToken ct)
    {
        var parent = await currentUser.RequireParentAsync(ct);
        var (title, description) = ValidateText(request.Title, request.Description);
        var assignee = await GetAssigneeAsync(request.AssigneeUserId, ct);
        if (assignee.Id != parent.Id) await auth.ConfirmActingUserAsync(parent, ct);

        if (request.Repeat is { Repeats: true } repeat)
        {
            var start = request.DueDate ?? clock.Today;
            var series = new ChoreSeries
            {
                Title = title,
                Description = description,
                AssigneeUserId = assignee.Id,
                AssignedByUserId = parent.Id,
                RecurrenceRule = ChoreRepeat.ToRule(repeat, start),
                StartDate = start,
                EndDate = ValidateEndDate(repeat.EndDate, start),
                DueTime = request.DueTime,
                Coins = CoinService.ValidateReward(request.Coins),
            };
            db.Set<ChoreSeries>().Add(series);
            await generator.GenerateAsync(series, ct);
            await audit.RecordAsync("chore.series-created", "Chore", series.Id,
                $"{parent.Name} assigned repeating chore \"{title}\" to {assignee.Name} ({ChoreRepeat.Summary(series.RecurrenceRule, series.EndDate)})", ct);
            await db.SaveChangesAsync(ct);
            await notifier.NotifyAsync(ChangeTopics.Chores);
            var first = db.Set<Chore>().Local.Where(c => c.SeriesId == series.Id).MinBy(c => c.DueDate);
            return new CreateChoreResult(first?.Id, series.Id);
        }

        var chore = new Chore
        {
            Title = title,
            Description = description,
            AssigneeUserId = assignee.Id,
            AssignedByUserId = parent.Id,
            DueDate = request.DueDate,
            DueTime = request.DueTime,
            Coins = CoinService.ValidateReward(request.Coins),
        };
        chore.Activity.Add(new ChoreActivity { ChoreId = chore.Id, Action = ChoreAction.Created, ActorUserId = parent.Id, Note = $"Assigned to {assignee.Name}" });
        db.Set<Chore>().Add(chore);
        await audit.RecordAsync("chore.created", "Chore", chore.Id, $"{parent.Name} assigned \"{title}\" to {assignee.Name}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
        return new CreateChoreResult(chore.Id, null);
    }

    /// <summary>Edits a single chore (also a single instance of a repeating chore).</summary>
    public async Task<ChoreDto> UpdateAsync(Guid id, ChoreRequest request, CancellationToken ct)
    {
        var parent = await currentUser.RequireParentAsync(ct);
        var chore = await db.Set<Chore>().Include(c => c.Series).FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Chore not found.");
        var (title, description) = ValidateText(request.Title, request.Description);
        var assignee = await GetAssigneeAsync(request.AssigneeUserId, ct);
        if (assignee.Id != parent.Id) await auth.ConfirmActingUserAsync(parent, ct);

        if (assignee.Id != chore.AssigneeUserId)
        {
            AddActivity(chore, ChoreAction.Reassigned, parent, $"Reassigned to {assignee.Name}");
            chore.AssigneeUserId = assignee.Id;
            chore.AssignedByUserId = parent.Id;
        }
        else
        {
            AddActivity(chore, ChoreAction.Edited, parent, null);
        }
        chore.Title = title;
        chore.Description = description;
        chore.DueDate = request.DueDate;
        chore.DueTime = request.DueTime;
        // An already verified chore keeps the reward it paid out; the new amount only matters before then.
        chore.Coins = CoinService.ValidateReward(request.Coins);

        await audit.RecordAsync("chore.updated", "Chore", chore.Id, $"{parent.Name} edited \"{title}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
        return ToDto(chore, parent);
    }

    /// <summary>Edits a repeating chore; upcoming not-yet-done instances are regenerated.</summary>
    public async Task<ChoreSeriesDto> UpdateSeriesAsync(Guid seriesId, ChoreRequest request, CancellationToken ct)
    {
        var parent = await currentUser.RequireParentAsync(ct);
        var series = await db.Set<ChoreSeries>().FirstOrDefaultAsync(s => s.Id == seriesId && s.IsActive, ct)
            ?? throw new NotFoundException("Repeating chore not found.");
        var (title, description) = ValidateText(request.Title, request.Description);
        var assignee = await GetAssigneeAsync(request.AssigneeUserId, ct);
        if (assignee.Id != parent.Id) await auth.ConfirmActingUserAsync(parent, ct);
        if (request.Repeat is not { Repeats: true } repeat)
            throw new ValidationException("Choose how the chore repeats, or delete the repeating chore.");

        var start = request.DueDate ?? series.StartDate;
        series.Title = title;
        series.Description = description;
        series.AssigneeUserId = assignee.Id;
        series.AssignedByUserId = parent.Id;
        series.RecurrenceRule = ChoreRepeat.ToRule(repeat, start);
        series.StartDate = start;
        series.EndDate = ValidateEndDate(repeat.EndDate, start);
        series.DueTime = request.DueTime;
        series.Coins = CoinService.ValidateReward(request.Coins);

        await RemoveUpcomingAssignedAsync(series.Id, ct);
        series.GeneratedThrough = clock.Today.AddDays(-1);
        await generator.GenerateAsync(series, ct);

        await audit.RecordAsync("chore.series-updated", "Chore", series.Id, $"{parent.Name} edited repeating chore \"{title}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
        return ToSeriesDto(series);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var parent = await currentUser.RequireParentAsync(ct);
        var chore = await db.Set<Chore>().FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("Chore not found.");
        db.Set<Chore>().Remove(chore);
        await audit.RecordAsync("chore.deleted", "Chore", chore.Id, $"{parent.Name} deleted \"{chore.Title}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
    }

    /// <summary>Stops a repeating chore. Past and completed instances are kept as history.</summary>
    public async Task DeleteSeriesAsync(Guid seriesId, CancellationToken ct)
    {
        var parent = await currentUser.RequireParentAsync(ct);
        var series = await db.Set<ChoreSeries>().FirstOrDefaultAsync(s => s.Id == seriesId, ct)
            ?? throw new NotFoundException("Repeating chore not found.");
        series.IsActive = false;
        await RemoveUpcomingAssignedAsync(series.Id, ct);
        await audit.RecordAsync("chore.series-deleted", "Chore", series.Id, $"{parent.Name} stopped repeating chore \"{series.Title}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
    }

    // ---- Workflow -------------------------------------------------------------

    public async Task<ChoreDto> CompleteAsync(Guid id, CancellationToken ct)
    {
        var user = await currentUser.RequireUserAsync(ct);
        var chore = await LoadAsync(id, ct);
        if (chore.Status != ChoreStatus.Assigned) throw new ConflictException("This chore is already marked as done.");
        if (!ChoreRules.CanComplete(user, chore)) throw new ForbiddenException("Only the person it's assigned to or a parent can mark this chore done.");

        chore.Status = ChoreStatus.Completed;
        chore.CompletedAtUtc = clock.UtcNow;
        chore.CompletedByUserId = user.Id;
        chore.ReturnNote = null;
        AddActivity(chore, ChoreAction.Completed, user, null);
        if (ChoreRules.SkipsVerification(user, chore))
        {
            chore.Status = ChoreStatus.Verified;
            chore.VerifiedAtUtc = clock.UtcNow;
            chore.VerifiedByUserId = user.Id;
            AddActivity(chore, ChoreAction.Verified, user, null);
        }
        var rewarded = chore.Status == ChoreStatus.Verified && await coins.AwardChoreAsync(chore, user, ct);
        await audit.RecordAsync("chore.completed", "Chore", chore.Id, $"{user.Name} completed \"{chore.Title}\"", ct);
        await db.SaveChangesAsync(ct);
        await NotifyAsync(rewarded);
        return ToDto(chore, user);
    }

    public async Task<ChoreDto> VerifyAsync(Guid id, CancellationToken ct)
    {
        var parent = await currentUser.RequireParentAsync(ct);
        var chore = await LoadAsync(id, ct);
        EnsureCanReview(parent, chore, "verify");
        await auth.ConfirmActingUserAsync(parent, ct);

        chore.Status = ChoreStatus.Verified;
        chore.VerifiedAtUtc = clock.UtcNow;
        chore.VerifiedByUserId = parent.Id;
        AddActivity(chore, ChoreAction.Verified, parent, null);
        var rewarded = await coins.AwardChoreAsync(chore, parent, ct);
        await audit.RecordAsync("chore.verified", "Chore", chore.Id, $"{parent.Name} verified \"{chore.Title}\"", ct);
        await db.SaveChangesAsync(ct);
        await NotifyAsync(rewarded);
        return ToDto(chore, parent);
    }

    /// <summary>Sends a completed chore back to Assigned because it wasn't really done.</summary>
    public async Task<ChoreDto> ReturnAsync(Guid id, string? note, CancellationToken ct)
    {
        var parent = await currentUser.RequireParentAsync(ct);
        var chore = await LoadAsync(id, ct);
        EnsureCanReview(parent, chore, "return");
        await auth.ConfirmActingUserAsync(parent, ct);

        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note?.Length > 500) throw new ValidationException("Note is too long (max 500 characters).");

        chore.Status = ChoreStatus.Assigned;
        chore.CompletedAtUtc = null;
        chore.CompletedByUserId = null;
        chore.ReturnNote = note;
        AddActivity(chore, ChoreAction.Returned, parent, note);
        await audit.RecordAsync("chore.returned", "Chore", chore.Id, $"{parent.Name} returned \"{chore.Title}\"{(note is null ? "" : $": {note}")}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
        return ToDto(chore, parent);
    }

    // ---- Templates ------------------------------------------------------------

    public async Task<IReadOnlyList<ChoreTemplateDto>> ListTemplatesAsync(CancellationToken ct) =>
        await db.Set<ChoreTemplate>().AsNoTracking().OrderBy(t => t.Title)
            .Select(t => new ChoreTemplateDto(t.Id, t.Title, t.Description, t.Coins)).ToListAsync(ct);

    public async Task<ChoreTemplateDto> CreateTemplateAsync(ChoreTemplateRequest request, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var (title, description) = ValidateText(request.Title, request.Description);
        var template = new ChoreTemplate { Title = title, Description = description, Coins = CoinService.ValidateReward(request.Coins) };
        db.Set<ChoreTemplate>().Add(template);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
        return new ChoreTemplateDto(template.Id, template.Title, template.Description, template.Coins);
    }

    public async Task<ChoreTemplateDto> UpdateTemplateAsync(Guid id, ChoreTemplateRequest request, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var template = await db.Set<ChoreTemplate>().FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Template not found.");
        (template.Title, template.Description) = ValidateText(request.Title, request.Description);
        template.Coins = CoinService.ValidateReward(request.Coins);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
        return new ChoreTemplateDto(template.Id, template.Title, template.Description, template.Coins);
    }

    public async Task DeleteTemplateAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireParentAsync(ct);
        var template = await db.Set<ChoreTemplate>().FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Template not found.");
        db.Set<ChoreTemplate>().Remove(template);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Chores);
    }

    // ---- Helpers --------------------------------------------------------------

    private ChoreDto ToDto(Chore c, User? user)
    {
        // A family display with nobody logged in shows the buttons a parent/assignee would see;
        // tapping one asks who you are (the API client handles the login prompt).
        var anonymousDisplay = user is null && currentUser.IsDisplayDevice;
        var series = c.Series;
        return new ChoreDto(
            c.Id, c.Title, c.Description, c.AssigneeUserId, c.AssignedByUserId, c.DueDate, c.DueTime, c.Coins, c.Status,
            ChoreRules.IsOverdue(c, clock.Now),
            c.CompletedAtUtc, c.CompletedByUserId, c.VerifiedAtUtc, c.VerifiedByUserId, c.ReturnNote, c.SeriesId,
            series is { IsActive: true } ? ChoreRepeat.Summary(series.RecurrenceRule, series.EndDate) : null,
            series is { IsActive: true } ? ChoreRepeat.FromRule(series.RecurrenceRule, series.EndDate) : null,
            anonymousDisplay ? c.Status == ChoreStatus.Assigned : ChoreRules.CanComplete(user, c),
            anonymousDisplay ? c.Status == ChoreStatus.Completed : ChoreRules.CanVerify(user, c),
            anonymousDisplay || ChoreRules.CanManage(user));
    }

    private static ChoreSeriesDto ToSeriesDto(ChoreSeries s) => new(
        s.Id, s.Title, s.Description, s.AssigneeUserId, s.AssignedByUserId, s.StartDate, s.EndDate, s.DueTime, s.Coins,
        ChoreRepeat.FromRule(s.RecurrenceRule, s.EndDate), ChoreRepeat.Summary(s.RecurrenceRule, s.EndDate));

    private Task NotifyAsync(bool coinsChanged) =>
        coinsChanged ? notifier.NotifyAsync(ChangeTopics.Chores, ChangeTopics.Coins) : notifier.NotifyAsync(ChangeTopics.Chores);

    private async Task<Chore> LoadAsync(Guid id, CancellationToken ct) =>
        await db.Set<Chore>().Include(c => c.Series).FirstOrDefaultAsync(c => c.Id == id, ct)
        ?? throw new NotFoundException("Chore not found.");

    private static void EnsureCanReview(User parent, Chore chore, string verb)
    {
        if (chore.Status != ChoreStatus.Completed)
            throw new ConflictException(chore.Status == ChoreStatus.Verified ? "This chore has already been verified." : "This chore hasn't been marked done yet.");
        if (chore.CompletedByUserId == parent.Id && verb == "verify")
            throw new ForbiddenException("You can't verify a chore you completed yourself. Ask another parent.");
    }

    private async Task<User> GetAssigneeAsync(Guid id, CancellationToken ct) =>
        await db.Set<User>().FirstOrDefaultAsync(u => u.Id == id && u.IsActive, ct)
        ?? throw new ValidationException("Choose who the chore is for.");

    private async Task RemoveUpcomingAssignedAsync(Guid seriesId, CancellationToken ct)
    {
        var today = clock.Today;
        var upcoming = await db.Set<Chore>()
            .Where(c => c.SeriesId == seriesId && c.Status == ChoreStatus.Assigned && c.DueDate >= today)
            .ToListAsync(ct);
        db.Set<Chore>().RemoveRange(upcoming);
    }

    private void AddActivity(Chore chore, ChoreAction action, User actor, string? note) =>
        db.Set<ChoreActivity>().Add(new ChoreActivity { ChoreId = chore.Id, Action = action, ActorUserId = actor.Id, Note = note });

    private static (string Title, string? Description) ValidateText(string? title, string? description)
    {
        title = title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 200) throw new ValidationException("Title is required (max 200 characters).");
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (description?.Length > 2000) throw new ValidationException("Description is too long (max 2000 characters).");
        return (title, description);
    }

    private static DateOnly? ValidateEndDate(DateOnly? end, DateOnly start)
    {
        if (end is { } e && e < start) throw new ValidationException("The end date must be on or after the start date.");
        return end;
    }
}
