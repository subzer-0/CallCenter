using CallCenter.Application.Common;
using CallCenter.Application.Sla;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using CallCenter.Infrastructure.Persistence;
using CallCenter.Infrastructure.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace CallCenter.UnitTests;

public sealed class TicketServiceRulesTests : IAsyncDisposable
{
    private readonly CallCenterDbContext db = new(new DbContextOptionsBuilder<CallCenterDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);

    private readonly UserAccount customer = new() { UserName = "customer", DisplayName = "Customer", Role = UserRole.Customer };
    private readonly UserAccount agentUser = new() { UserName = "agent", DisplayName = "Agent", Role = UserRole.Agent };
    private readonly UserAccount adminUser = new() { UserName = "admin", DisplayName = "Admin", Role = UserRole.Admin };

    private ActorContext Agent => new(agentUser.Id, UserRole.Agent);
    private ActorContext Admin => new(adminUser.Id, UserRole.Admin);
    private TicketService Service => new(db, Options.Create(new SlaOptions()));

    [Fact]
    public async Task ChangeStatus_SavesStatusHistoryAndAudit()
    {
        var ticket = await AddTicketAsync(TicketStatus.Open);

        await Service.ChangeStatusAsync(Agent, ticket.Id, TicketStatus.InProgress, default);

        Assert.Equal(TicketStatus.InProgress, (await db.Tickets.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(TicketStatus.InProgress, (await db.TicketStatusHistory.AsNoTracking().SingleAsync()).NewStatus);
        var audit = await db.AuditLogs.AsNoTracking().SingleAsync();
        Assert.Equal(("StatusChanged", "Open", "InProgress"), (audit.Action, audit.OldValue, audit.NewValue));
    }

    [Fact]
    public async Task Reopen_RestartsTheSlaClock()
    {
        var ticket = await AddTicketAsync(TicketStatus.Closed, Priority.High, hoursOld: 100, isOverdue: true);

        await Service.ReopenAsync(Admin, ticket.Id, default);

        var saved = await db.Tickets.AsNoTracking().SingleAsync();
        Assert.Equal(TicketStatus.Open, saved.Status);
        Assert.False(saved.IsOverdue);
        Assert.True(saved.SlaDueAtUtc > DateTime.UtcNow);
    }

    [Fact]
    public async Task ChangePriority_AfterReopen_CountsFromTheReopenTime()
    {
        var ticket = await AddTicketAsync(TicketStatus.Closed, Priority.Medium, hoursOld: 100);
        await Service.ReopenAsync(Admin, ticket.Id, default);

        await Service.ChangePriorityAsync(Admin, ticket.Id, Priority.High, default);

        Assert.True((await db.Tickets.AsNoTracking().SingleAsync()).SlaDueAtUtc > DateTime.UtcNow);
    }

    [Fact]
    public async Task ChangePriority_WhenTheNewDeadlineIsAhead_ClearsOverdue()
    {
        var ticket = await AddTicketAsync(TicketStatus.InProgress, Priority.Critical, hoursOld: 2, isOverdue: true);

        await Service.ChangePriorityAsync(Admin, ticket.Id, Priority.Medium, default);

        Assert.False((await db.Tickets.AsNoTracking().SingleAsync()).IsOverdue);
    }

    [Fact]
    public async Task ChangePriority_AgentCannotLowerIt()
    {
        var ticket = await AddTicketAsync(TicketStatus.InProgress, Priority.High);

        await AssertFailsAsync(TicketErrorKind.Forbidden,
            () => Service.ChangePriorityAsync(Agent, ticket.Id, Priority.Low, default));
    }

    [Theory]
    [InlineData(TicketStatus.Resolved)]
    [InlineData(TicketStatus.Closed)]
    public async Task FinishedTickets_CannotBeAssignedOrReprioritised(TicketStatus status)
    {
        var ticket = await AddTicketAsync(status);
        var other = new UserAccount { UserName = "other", DisplayName = "Other", Role = UserRole.Agent };
        db.Users.Add(other);
        await db.SaveChangesAsync();

        await AssertFailsAsync(TicketErrorKind.Conflict, () => Service.AssignAsync(Admin, ticket.Id, other.Id, default));
        await AssertFailsAsync(TicketErrorKind.Conflict,
            () => Service.ChangePriorityAsync(Admin, ticket.Id, Priority.Critical, default));
    }

    private static async Task AssertFailsAsync(TicketErrorKind kind, Func<Task> action) =>
        Assert.Equal(kind, (await Assert.ThrowsAsync<TicketOperationException>(action)).Kind);

    private async Task<Ticket> AddTicketAsync(
        TicketStatus status, Priority priority = Priority.Medium, int hoursOld = 0, bool isOverdue = false)
    {
        var createdAt = DateTime.UtcNow.AddHours(-hoursOld);
        var ticket = new Ticket
        {
            Customer = customer,
            AssignedAgent = agentUser,
            CustomerReference = "TEST",
            CustomerPhone = "+15550000001",
            Subject = "Test ticket",
            Description = "A ticket for a test",
            Status = status,
            Priority = priority,
            CreatedAtUtc = createdAt,
            SlaStartedAtUtc = createdAt,
            SlaDueAtUtc = new SlaOptions().GetDueAtUtc(priority, createdAt),
            IsOverdue = isOverdue
        };
        db.Users.Add(adminUser);
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return ticket;
    }

    public ValueTask DisposeAsync() => db.DisposeAsync();
}
