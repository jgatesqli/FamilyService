using FamilyOrganizer.Domain.Common;

namespace FamilyOrganizer.Domain.Chores;

public enum ChoreStatus
{
    Assigned,
    Completed,
    Verified,
}

public enum ChoreAction
{
    Created,
    Edited,
    Reassigned,
    Completed,
    Verified,
    Returned,
}

/// <summary>A single chore that is completed and verified on its own (one-off or a recurring instance).</summary>
public class Chore : Entity
{
    public Guid? SeriesId { get; set; }
    public ChoreSeries? Series { get; set; }

    public string Title { get; set; } = "";
    public string? Description { get; set; }

    public Guid AssigneeUserId { get; set; }

    /// <summary>The parent who created/assigned the chore.</summary>
    public Guid AssignedByUserId { get; set; }

    public DateOnly? DueDate { get; set; }
    public TimeOnly? DueTime { get; set; }

    /// <summary>Coins the assignee earns when the chore is verified (0 = no reward).</summary>
    public int Coins { get; set; }

    public ChoreStatus Status { get; set; } = ChoreStatus.Assigned;
    public DateTime? CompletedAtUtc { get; set; }
    public Guid? CompletedByUserId { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public string? ReturnNote { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<ChoreActivity> Activity { get; set; } = [];
}

/// <summary>A recurring chore definition that generates <see cref="Chore"/> instances ahead of time.</summary>
public class ChoreSeries : Entity
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public Guid AssigneeUserId { get; set; }
    public Guid AssignedByUserId { get; set; }

    /// <summary>RRULE value, e.g. "FREQ=WEEKLY;BYDAY=MO,TH" or "FREQ=DAILY;INTERVAL=3".</summary>
    public string RecurrenceRule { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public TimeOnly? DueTime { get; set; }

    /// <summary>Coin reward copied to each generated instance.</summary>
    public int Coins { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Instances have been generated up to and including this date.</summary>
    public DateOnly? GeneratedThrough { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ChoreActivity : Entity
{
    public Guid ChoreId { get; set; }
    public ChoreAction Action { get; set; }
    public Guid? ActorUserId { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }
}

public class ChoreTemplate : Entity
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int Coins { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
