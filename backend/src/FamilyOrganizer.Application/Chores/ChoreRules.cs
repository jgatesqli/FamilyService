using FamilyOrganizer.Domain.Chores;
using FamilyOrganizer.Domain.Users;

namespace FamilyOrganizer.Application.Chores;

/// <summary>
/// Who may do what with a chore (PRD section 7). Pure functions so they are easy to test and share
/// between the service (enforcement) and the DTOs (which buttons to show).
/// </summary>
public static class ChoreRules
{
    /// <summary>Only parents create, assign, edit and delete chores.</summary>
    public static bool CanManage(User? user) => user is { IsParent: true };

    /// <summary>The assignee or any parent can mark an assigned chore as done.</summary>
    public static bool CanComplete(User? user, Chore chore) =>
        user is not null && chore.Status == ChoreStatus.Assigned && (user.Id == chore.AssigneeUserId || user.IsParent);

    /// <summary>A parent finishing their own chore has nobody to answer to, so it is verified straight away.</summary>
    public static bool SkipsVerification(User user, Chore chore) => user.IsParent && user.Id == chore.AssigneeUserId;

    /// <summary>Any parent except the person who completed it can verify (or return) a completed chore.</summary>
    public static bool CanVerify(User? user, Chore chore) =>
        user is { IsParent: true } && chore.Status == ChoreStatus.Completed && chore.CompletedByUserId != user.Id;

    /// <summary>Assigned and past its due date (or due time, when one is set, for today's chores).</summary>
    public static bool IsOverdue(Chore chore, DateTime now)
    {
        if (chore.Status != ChoreStatus.Assigned || chore.DueDate is not { } due) return false;
        var today = DateOnly.FromDateTime(now);
        if (due < today) return true;
        return due == today && chore.DueTime is { } time && time < TimeOnly.FromDateTime(now);
    }
}
