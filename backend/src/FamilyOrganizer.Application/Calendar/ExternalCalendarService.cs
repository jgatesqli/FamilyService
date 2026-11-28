using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Calendar;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Calendar;

/// <summary>Administrator management of Apple iCloud (CalDAV) and ICS calendar connections.</summary>
[Service]
public class ExternalCalendarService(
    IAppDbContext db,
    ICurrentUser currentUser,
    ICalDavClient calDav,
    ISecretProtector secrets,
    CalendarSyncService sync,
    IAuditLog audit,
    IChangeNotifier notifier)
{
    public const string AppleCalDavUrl = "https://caldav.icloud.com/";

    public async Task<IReadOnlyList<ExternalAccountDto>> ListAsync(CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        return await ListInternalAsync(ct);
    }

    public async Task<ExternalAccountDto> CreateAsync(CreateExternalAccountRequest request, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100) throw new ValidationException("Name is required (max 100 characters).");
        await ValidateOwnerAsync(request.OwnerUserId, ct);

        var account = new ExternalCalendarAccount { Type = request.Type, Name = name };

        if (request.Type == ExternalAccountType.IcsUrl)
        {
            account.ServerUrl = NormalizeUrl(request.ServerUrl, "ICS address");
            account.Calendars.Add(new ExternalCalendar
            {
                RemoteUrl = account.ServerUrl,
                DisplayName = name,
                Enabled = true,
                OwnerUserId = request.OwnerUserId,
            });
        }
        else
        {
            account.ServerUrl = string.IsNullOrWhiteSpace(request.ServerUrl) ? AppleCalDavUrl : NormalizeUrl(request.ServerUrl, "server address");
            account.Username = request.Username?.Trim();
            if (string.IsNullOrEmpty(account.Username) || string.IsNullOrEmpty(request.Password))
                throw new ValidationException("Apple ID and app-specific password are required.");
            account.EncryptedSecret = secrets.Protect(request.Password.Trim());

            // Check the credentials right away so typos are caught while the admin is still here.
            try
            {
                var remote = await calDav.DiscoverCalendarsAsync(account.ServerUrl, account.Username, request.Password.Trim(), ct);
                MergeCalendars(account, remote, request.OwnerUserId);
            }
            catch (CalendarSyncException ex) when (ex.IsAuthenticationError)
            {
                throw new ValidationException(ex.Message);
            }
            catch (CalendarSyncException ex)
            {
                account.LastError = ex.Message; // e.g. offline; the admin can discover later.
            }
        }

        db.Set<ExternalCalendarAccount>().Add(account);
        await audit.RecordAsync("calendar-account.created", "ExternalCalendarAccount", account.Id, $"Connected calendar account \"{name}\"", ct);
        await db.SaveChangesAsync(ct);

        if (account.Type == ExternalAccountType.IcsUrl) await TrySyncAsync(account.Id, ct);
        return await GetAsync(account.Id, ct);
    }

    public async Task<ExternalAccountDto> UpdateAsync(Guid id, UpdateExternalAccountRequest request, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var account = await LoadAsync(id, ct);
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100) throw new ValidationException("Name is required (max 100 characters).");

        account.Name = name;
        account.Enabled = request.Enabled;
        if (account.Type == ExternalAccountType.AppleCalDav)
        {
            if (!string.IsNullOrWhiteSpace(request.Username)) account.Username = request.Username.Trim();
            if (!string.IsNullOrWhiteSpace(request.Password)) account.EncryptedSecret = secrets.Protect(request.Password.Trim());
        }
        else if (account.Calendars.FirstOrDefault() is { } calendar)
        {
            calendar.DisplayName = name;
        }

        if (!account.Enabled)
            foreach (var c in account.Calendars) await sync.RemoveEventsAsync(c.Id, ct);

        await audit.RecordAsync("calendar-account.updated", "ExternalCalendarAccount", account.Id, $"Updated calendar account \"{name}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Calendar);
        if (account.Enabled) await TrySyncAsync(account.Id, ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var account = await LoadAsync(id, ct);
        foreach (var c in account.Calendars) await sync.RemoveEventsAsync(c.Id, ct);
        db.Set<ExternalCalendarAccount>().Remove(account);
        await audit.RecordAsync("calendar-account.deleted", "ExternalCalendarAccount", account.Id, $"Removed calendar account \"{account.Name}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Calendar);
    }

    /// <summary>Refreshes the list of calendars available in a CalDAV account.</summary>
    public async Task<ExternalAccountDto> DiscoverAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        var account = await LoadAsync(id, ct);
        if (account.Type != ExternalAccountType.AppleCalDav) return await GetAsync(id, ct);

        var password = account.EncryptedSecret is null ? null : Unprotect(account.EncryptedSecret);
        if (string.IsNullOrEmpty(account.Username) || string.IsNullOrEmpty(password))
            throw new ValidationException("Re-enter the Apple ID and app-specific password first.");

        try
        {
            var remote = await calDav.DiscoverCalendarsAsync(account.ServerUrl, account.Username, password, ct);
            var removed = MergeCalendars(account, remote, null);
            foreach (var c in removed) await sync.RemoveEventsAsync(c.Id, ct);
            account.LastError = null;
        }
        catch (CalendarSyncException ex)
        {
            throw new AppException(ex.IsAuthenticationError ? 400 : 503, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ExternalAccountDto> UpdateCalendarAsync(Guid accountId, Guid calendarId, UpdateExternalCalendarRequest request, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        await ValidateOwnerAsync(request.OwnerUserId, ct);
        var account = await LoadAsync(accountId, ct);
        var calendar = account.Calendars.FirstOrDefault(c => c.Id == calendarId) ?? throw new NotFoundException("Calendar not found.");

        var ownerChanged = calendar.OwnerUserId != request.OwnerUserId;
        calendar.Enabled = request.Enabled;
        calendar.OwnerUserId = request.OwnerUserId;

        if (!calendar.Enabled)
        {
            await sync.RemoveEventsAsync(calendar.Id, ct);
        }
        else if (ownerChanged)
        {
            var events = await db.Set<CalendarEvent>().Include(e => e.Members).Where(e => e.ExternalCalendarId == calendar.Id).ToListAsync(ct);
            foreach (var e in events) CalendarSyncService.SetOwner(e, calendar.OwnerUserId);
        }

        await audit.RecordAsync("calendar-account.calendar-updated", "ExternalCalendarAccount", account.Id,
            $"{(calendar.Enabled ? "Showing" : "Hiding")} calendar \"{calendar.DisplayName}\"", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Calendar);

        if (calendar.Enabled && account.Enabled) await TrySyncAsync(account.Id, ct);
        return await GetAsync(accountId, ct);
    }

    public async Task<ExternalAccountDto> SyncNowAsync(Guid id, CancellationToken ct)
    {
        await currentUser.RequireAdminAsync(ct);
        _ = await LoadAsync(id, ct);
        await sync.SyncAccountAsync(id, ct);
        return await GetAsync(id, ct);
    }

    private async Task TrySyncAsync(Guid accountId, CancellationToken ct)
    {
        try
        {
            await sync.SyncAccountAsync(accountId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Status is recorded on the account; the background job will retry.
        }
    }

    private async Task<ExternalAccountDto> GetAsync(Guid id, CancellationToken ct) =>
        (await ListInternalAsync(ct)).FirstOrDefault(a => a.Id == id) ?? throw new NotFoundException("Calendar account not found.");

    private async Task<IReadOnlyList<ExternalAccountDto>> ListInternalAsync(CancellationToken ct)
    {
        var accounts = await db.Set<ExternalCalendarAccount>().AsNoTracking().Include(a => a.Calendars)
            .OrderBy(a => a.CreatedAtUtc).ToListAsync(ct);
        var counts = await db.Set<CalendarEvent>().AsNoTracking()
            .Where(e => e.ExternalCalendarId != null)
            .GroupBy(e => e.ExternalCalendarId!.Value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return accounts.Select(a => ToDto(a, counts)).ToList();
    }

    private async Task<ExternalCalendarAccount> LoadAsync(Guid id, CancellationToken ct) =>
        await db.Set<ExternalCalendarAccount>().Include(a => a.Calendars).FirstOrDefaultAsync(a => a.Id == id, ct)
        ?? throw new NotFoundException("Calendar account not found.");

    private async Task ValidateOwnerAsync(Guid? ownerUserId, CancellationToken ct)
    {
        if (ownerUserId is { } id && !await db.Set<User>().AnyAsync(u => u.Id == id && u.IsActive, ct))
            throw new ValidationException("Unknown family member.");
    }

    /// <summary>Adds new remote calendars (disabled until chosen), refreshes names/colors, and returns calendars that disappeared.</summary>
    private List<ExternalCalendar> MergeCalendars(ExternalCalendarAccount account, IReadOnlyList<RemoteCalendarInfo> remote, Guid? ownerUserId)
    {
        foreach (var r in remote)
        {
            var existing = account.Calendars.FirstOrDefault(c => string.Equals(c.RemoteUrl, r.Url, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                var calendar = new ExternalCalendar
                {
                    AccountId = account.Id,
                    RemoteUrl = r.Url,
                    DisplayName = r.DisplayName,
                    RemoteColor = r.Color,
                    OwnerUserId = ownerUserId,
                };
                account.Calendars.Add(calendar);
                // Tracked accounts need the new child added explicitly.
                db.Set<ExternalCalendar>().Add(calendar);
            }
            else
            {
                existing.DisplayName = r.DisplayName;
                existing.RemoteColor = r.Color;
            }
        }

        var removed = account.Calendars
            .Where(c => remote.All(r => !string.Equals(r.Url, c.RemoteUrl, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        foreach (var c in removed)
        {
            account.Calendars.Remove(c);
            db.Set<ExternalCalendar>().Remove(c);
        }
        return removed;
    }

    private string? Unprotect(string encrypted)
    {
        try
        {
            return secrets.Unprotect(encrypted);
        }
        catch
        {
            return null;
        }
    }

    private static string NormalizeUrl(string? url, string what)
    {
        url = url?.Trim();
        if (string.IsNullOrEmpty(url)) throw new ValidationException($"The {what} is required.");
        if (url.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url[9..];
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new ValidationException($"The {what} must be an http(s) or webcal address.");
        return uri.ToString();
    }

    private static ExternalAccountDto ToDto(ExternalCalendarAccount a, IReadOnlyDictionary<Guid, int> counts) => new(
        a.Id, a.Type, a.Name, a.ServerUrl, a.Username, a.EncryptedSecret is not null, a.Enabled,
        a.LastSyncAtUtc, a.LastSuccessAtUtc, a.LastError,
        a.Calendars.OrderBy(c => c.DisplayName)
            .Select(c => new ExternalCalendarDto(c.Id, c.DisplayName, c.RemoteColor, c.Enabled, c.OwnerUserId, c.LastSyncAtUtc, c.LastError, counts.GetValueOrDefault(c.Id)))
            .ToList());
}
