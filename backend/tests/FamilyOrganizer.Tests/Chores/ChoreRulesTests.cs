using FamilyOrganizer.Application.Chores;
using FamilyOrganizer.Domain.Chores;
using FamilyOrganizer.Domain.Users;

namespace FamilyOrganizer.Tests.Chores;

public class ChoreRulesTests
{
    private static readonly User Mom = new() { Name = "Mom", IsParent = true };
    private static readonly User Dad = new() { Name = "Dad", IsParent = true };
    private static readonly User Kid = new() { Name = "Kid" };
    private static readonly User Sibling = new() { Name = "Sibling" };

    private static Chore ChoreFor(User assignee, ChoreStatus status = ChoreStatus.Assigned, User? completedBy = null) => new()
    {
        Title = "Dishes",
        AssigneeUserId = assignee.Id,
        AssignedByUserId = Mom.Id,
        Status = status,
        CompletedByUserId = completedBy?.Id,
    };

    [Fact]
    public void Only_parents_manage_chores()
    {
        Assert.True(ChoreRules.CanManage(Mom));
        Assert.False(ChoreRules.CanManage(Kid));
        Assert.False(ChoreRules.CanManage(null));
    }

    [Fact]
    public void Assignee_or_parent_can_complete()
    {
        var chore = ChoreFor(Kid);
        Assert.True(ChoreRules.CanComplete(Kid, chore));
        Assert.True(ChoreRules.CanComplete(Dad, chore));
        Assert.False(ChoreRules.CanComplete(Sibling, chore));
    }

    [Fact]
    public void Parent_completing_own_chore_skips_verification()
    {
        Assert.True(ChoreRules.SkipsVerification(Mom, ChoreFor(Mom)));
        Assert.False(ChoreRules.SkipsVerification(Mom, ChoreFor(Kid)));
        Assert.False(ChoreRules.SkipsVerification(Kid, ChoreFor(Kid)));
    }

    [Fact]
    public void Completed_chore_cannot_be_completed_again()
    {
        Assert.False(ChoreRules.CanComplete(Kid, ChoreFor(Kid, ChoreStatus.Completed, Kid)));
    }

    [Fact]
    public void Any_parent_can_verify_a_kids_completed_chore()
    {
        var chore = ChoreFor(Kid, ChoreStatus.Completed, Kid);
        Assert.True(ChoreRules.CanVerify(Mom, chore));
        Assert.True(ChoreRules.CanVerify(Dad, chore));
        Assert.False(ChoreRules.CanVerify(Kid, chore));
        Assert.False(ChoreRules.CanVerify(Sibling, chore));
    }

    [Fact]
    public void Parent_cannot_verify_own_completion_but_another_parent_can()
    {
        var chore = ChoreFor(Dad, ChoreStatus.Completed, Dad);
        Assert.False(ChoreRules.CanVerify(Dad, chore));
        Assert.True(ChoreRules.CanVerify(Mom, chore));
    }

    [Fact]
    public void Only_completed_chores_can_be_verified()
    {
        Assert.False(ChoreRules.CanVerify(Mom, ChoreFor(Kid)));
        Assert.False(ChoreRules.CanVerify(Mom, ChoreFor(Kid, ChoreStatus.Verified, Kid)));
    }

    [Theory]
    [InlineData("2026-11-27", null, ChoreStatus.Assigned, true)]       // yesterday
    [InlineData("2026-11-28", null, ChoreStatus.Assigned, false)]      // today, no time
    [InlineData("2026-11-28", "09:00", ChoreStatus.Assigned, true)]    // today, time passed
    [InlineData("2026-11-28", "18:00", ChoreStatus.Assigned, false)]   // today, later
    [InlineData("2026-11-27", null, ChoreStatus.Completed, false)]     // done, waiting for check
    public void Overdue(string due, string? time, ChoreStatus status, bool expected)
    {
        var chore = ChoreFor(Kid, status);
        chore.DueDate = DateOnly.Parse(due);
        chore.DueTime = time is null ? null : TimeOnly.Parse(time);
        Assert.Equal(expected, ChoreRules.IsOverdue(chore, new DateTime(2026, 11, 28, 12, 0, 0)));
    }

    [Fact]
    public void Undated_chore_is_never_overdue()
    {
        Assert.False(ChoreRules.IsOverdue(ChoreFor(Kid), new DateTime(2030, 1, 1)));
    }
}
