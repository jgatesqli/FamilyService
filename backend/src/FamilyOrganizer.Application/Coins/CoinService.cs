using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Domain.Chores;
using FamilyOrganizer.Domain.Coins;
using FamilyOrganizer.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FamilyOrganizer.Application.Coins;

public record CoinBalanceDto(Guid UserId, int Balance);

public record CoinTransactionDto(
    Guid Id,
    int Amount,
    CoinTransactionKind Kind,
    string Reason,
    Guid? ChoreId,
    Guid? ActorUserId,
    string? ActorName,
    DateTime CreatedAtUtc);

public record CoinHistoryDto(Guid UserId, int Balance, IReadOnlyList<CoinTransactionDto> Transactions);

/// <summary>Add (positive) or remove (negative) coins.</summary>
public record AdjustCoinsRequest(int Amount, string? Reason);

/// <summary>Coin balances and the ledger behind them. Coins are earned from verified chores and adjusted by admins.</summary>
[Service]
public class CoinService(IAppDbContext db, ICurrentUser currentUser, IAuditLog audit, IChangeNotifier notifier)
{
    public const int MaxChoreReward = 1000;
    public const int MaxAdjustment = 100_000;

    /// <summary>Balances of all active members (shown next to names around the app).</summary>
    public async Task<IReadOnlyList<CoinBalanceDto>> ListBalancesAsync(CancellationToken ct)
    {
        var activeIds = db.Set<User>().Where(u => u.IsActive).Select(u => u.Id);
        var sums = await db.Set<CoinTransaction>().AsNoTracking()
            .Where(t => activeIds.Contains(t.UserId))
            .GroupBy(t => t.UserId)
            .Select(g => new { UserId = g.Key, Balance = g.Sum(t => t.Amount) })
            .ToDictionaryAsync(x => x.UserId, x => x.Balance, ct);
        var ids = await activeIds.ToListAsync(ct);
        return ids.Select(id => new CoinBalanceDto(id, sums.GetValueOrDefault(id))).ToList();
    }

    /// <summary>Recent transactions for one member: their own, or anyone's for parents.</summary>
    public async Task<CoinHistoryDto> GetHistoryAsync(Guid userId, CancellationToken ct)
    {
        var me = await currentUser.RequireUserAsync(ct);
        if (me.Id != userId && !me.IsParent) throw new ForbiddenException("You can only see your own coins.");

        var transactions = await db.Set<CoinTransaction>().AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(100)
            .ToListAsync(ct);
        var names = await db.Set<User>().AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        return new CoinHistoryDto(userId, await BalanceAsync(userId, ct), transactions
            .Select(t => new CoinTransactionDto(t.Id, t.Amount, t.Kind, t.Reason, t.ChoreId, t.ActorUserId,
                t.ActorUserId is { } actor && names.TryGetValue(actor, out var n) ? n : null, t.CreatedAtUtc))
            .ToList());
    }

    /// <summary>Admins add or remove any amount. A balance can't go below zero.</summary>
    public async Task<CoinBalanceDto> AdjustAsync(Guid userId, AdjustCoinsRequest request, CancellationToken ct)
    {
        var admin = await currentUser.RequireAdminAsync(ct);
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct)
            ?? throw new NotFoundException("Family member not found.");
        if (request.Amount == 0 || Math.Abs(request.Amount) > MaxAdjustment)
            throw new ValidationException($"Enter an amount between 1 and {MaxAdjustment:N0}.");
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason?.Length > 200) throw new ValidationException("Reason is too long (max 200 characters).");

        var balance = await BalanceAsync(userId, ct);
        if (balance + request.Amount < 0)
            throw new ValidationException($"{user.Name} only has {balance:N0} coins.");

        db.Set<CoinTransaction>().Add(new CoinTransaction
        {
            UserId = userId,
            Amount = request.Amount,
            Kind = CoinTransactionKind.Adjustment,
            Reason = reason ?? (request.Amount > 0 ? "Added by an admin" : "Removed by an admin"),
            ActorUserId = admin.Id,
        });
        var verb = request.Amount > 0 ? $"gave {user.Name} {request.Amount:N0}" : $"took {-request.Amount:N0} from {user.Name}";
        await audit.RecordAsync("coins.adjusted", "User", userId, $"{admin.Name} {verb} coins{(reason is null ? "" : $": {reason}")}", ct);
        await db.SaveChangesAsync(ct);
        await notifier.NotifyAsync(ChangeTopics.Coins);
        return new CoinBalanceDto(userId, balance + request.Amount);
    }

    /// <summary>Pays a verified chore's reward to its assignee (once per chore). The caller saves.</summary>
    public async Task<bool> AwardChoreAsync(Chore chore, User verifiedBy, CancellationToken ct)
    {
        if (chore.Coins <= 0) return false;
        if (await db.Set<CoinTransaction>().AnyAsync(t => t.ChoreId == chore.Id, ct)) return false;
        db.Set<CoinTransaction>().Add(new CoinTransaction
        {
            UserId = chore.AssigneeUserId,
            Amount = chore.Coins,
            Kind = CoinTransactionKind.ChoreReward,
            Reason = chore.Title,
            ChoreId = chore.Id,
            ActorUserId = verifiedBy.Id,
        });
        return true;
    }

    /// <summary>
    /// Takes coins for a store purchase, or fails if the member can't afford it. The actor is who made the purchase
    /// when it isn't the payer (a parent buying food for a kid's pet). The caller saves.
    /// </summary>
    public async Task SpendAsync(User user, int price, string reason, CancellationToken ct, User? actor = null)
    {
        var balance = await BalanceAsync(user.Id, ct);
        if (balance < price)
        {
            var who = actor is null || actor.Id == user.Id ? "you have" : $"{user.Name} has";
            throw new ValidationException($"Not enough coins: that costs {price:N0} and {who} {balance:N0}.");
        }
        db.Set<CoinTransaction>().Add(new CoinTransaction
        {
            UserId = user.Id,
            Amount = -price,
            Kind = CoinTransactionKind.Purchase,
            Reason = reason,
            ActorUserId = (actor ?? user).Id,
        });
    }

    /// <summary>Pays a member for looking after a pet. The caller saves.</summary>
    public void EarnForPetCare(User user, int amount, string reason) =>
        db.Set<CoinTransaction>().Add(new CoinTransaction
        {
            UserId = user.Id,
            Amount = amount,
            Kind = CoinTransactionKind.PetCare,
            Reason = reason,
            ActorUserId = user.Id,
        });

    public static int ValidateReward(int coins) =>
        coins is < 0 or > MaxChoreReward ? throw new ValidationException($"The coin reward must be between 0 and {MaxChoreReward}.") : coins;

    private Task<int> BalanceAsync(Guid userId, CancellationToken ct) =>
        db.Set<CoinTransaction>().Where(t => t.UserId == userId).SumAsync(t => t.Amount, ct);
}
