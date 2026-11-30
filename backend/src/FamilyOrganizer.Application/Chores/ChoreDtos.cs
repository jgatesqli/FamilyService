using FamilyOrganizer.Domain.Chores;

namespace FamilyOrganizer.Application.Chores;

public record ChoreDto(
    Guid Id,
    string Title,
    string? Description,
    Guid AssigneeUserId,
    Guid AssignedByUserId,
    DateOnly? DueDate,
    TimeOnly? DueTime,
    int Coins,
    ChoreStatus Status,
    bool IsOverdue,
    DateTime? CompletedAtUtc,
    Guid? CompletedByUserId,
    DateTime? VerifiedAtUtc,
    Guid? VerifiedByUserId,
    string? ReturnNote,
    Guid? SeriesId,
    string? RecurrenceSummary,
    ChoreRepeatDto? Repeat,
    bool CanComplete,
    bool CanVerify,
    bool CanEdit);

public record ChoreActivityDto(Guid Id, ChoreAction Action, Guid? ActorUserId, string? ActorName, DateTime TimestampUtc, string? Note);

public record ChoreDetailDto(ChoreDto Chore, IReadOnlyList<ChoreActivityDto> Activity);

public record ChoreSeriesDto(
    Guid Id,
    string Title,
    string? Description,
    Guid AssigneeUserId,
    Guid AssignedByUserId,
    DateOnly StartDate,
    DateOnly? EndDate,
    TimeOnly? DueTime,
    int Coins,
    ChoreRepeatDto Repeat,
    string RecurrenceSummary);

/// <summary>Create or edit a chore. A repeating chore (Repeat.Frequency != "none") creates/updates a series.</summary>
public record ChoreRequest(
    string Title,
    string? Description,
    Guid AssigneeUserId,
    DateOnly? DueDate,
    TimeOnly? DueTime,
    ChoreRepeatDto? Repeat,
    int Coins = 0);

public record CreateChoreResult(Guid? ChoreId, Guid? SeriesId);

public record ReturnChoreRequest(string? Note);

public record ChoreTemplateDto(Guid Id, string Title, string? Description, int Coins);

public record ChoreTemplateRequest(string Title, string? Description, int Coins = 0);

/// <summary>Filters for listing chores. View: "mine", "all" (default) or "awaiting" (completed, waiting for a parent).</summary>
public record ChoreQuery(
    DateOnly? From,
    DateOnly? To,
    Guid? AssigneeId,
    ChoreStatus? Status,
    string? View,
    bool IncludeOverdue);
