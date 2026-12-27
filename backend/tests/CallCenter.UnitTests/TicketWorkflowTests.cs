using CallCenter.Application.Sla;
using CallCenter.Application.Tickets;
using CallCenter.Domain.Tickets;
using Xunit;

namespace CallCenter.UnitTests;

public sealed class TicketWorkflowTests
{
    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Escalated)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved)]
    [InlineData(TicketStatus.Escalated, TicketStatus.InProgress)]
    [InlineData(TicketStatus.Escalated, TicketStatus.Resolved)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed)]
    public void CanTransition_AllowsConfiguredTransitions(TicketStatus current, TicketStatus next)
    {
        Assert.True(TicketWorkflow.CanTransition(current, next));
    }

    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved)]
    [InlineData(TicketStatus.Closed, TicketStatus.InProgress)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open)]
    [InlineData(TicketStatus.Resolved, TicketStatus.InProgress)]
    public void CanTransition_RejectsInvalidTransitions(TicketStatus current, TicketStatus next)
    {
        Assert.False(TicketWorkflow.CanTransition(current, next));
    }

    [Fact]
    public void CanTransition_AllowsClosedTicketReopenOnlyWithExplicitAdminRule()
    {
        Assert.True(TicketWorkflow.CanTransition(TicketStatus.Closed, TicketStatus.Open, isAdminReopen: true));
    }

    [Theory]
    [InlineData(Priority.Critical, 1)]
    [InlineData(Priority.High, 4)]
    [InlineData(Priority.Medium, 24)]
    [InlineData(Priority.Low, 72)]
    public void GetDueAtUtc_UsesConfiguredPriorityHours(Priority priority, int expectedHours)
    {
        var createdAtUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var dueAtUtc = new SlaOptions().GetDueAtUtc(priority, createdAtUtc);

        Assert.Equal(createdAtUtc.AddHours(expectedHours), dueAtUtc);
    }
}