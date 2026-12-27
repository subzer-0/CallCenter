using CallCenter.Application.Common;
using CallCenter.Application.Sla;
using CallCenter.Application.Tickets;
using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using CallCenter.Infrastructure.Persistence;
using CallCenter.Infrastructure.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace CallCenter.UnitTests;

public sealed class TicketServiceSecurityTests
{
    [Fact]
    public async Task CustomerList_ContainsOnlyTicketsOwnedByCaller()
    {
        await using var dbContext = CreateDbContext();
        var (customer, otherCustomer, agent, ownTicket, otherTicket) = await SeedTicketsAsync(dbContext);
        var service = new TicketService(dbContext, Options.Create(new SlaOptions()));

        var result = await service.ListAsync(
            new ActorContext(customer.Id, UserRole.Customer),
            new TicketListFilter(),
            CancellationToken.None);

        Assert.Single(result.Items);
        Assert.Equal(ownTicket.Id, result.Items[0].Id);
    }

    [Fact]
    public async Task Customer_CannotReadAgentInteractionNotes()
    {
        await using var dbContext = CreateDbContext();
        var (customer, _, agent, ownTicket, _) = await SeedTicketsAsync(dbContext);
        dbContext.TicketInteractions.Add(new TicketInteraction
        {
            TicketId = ownTicket.Id,
            CreatedByUserId = agent.Id,
            Type = InteractionType.InboundCall,
            Note = "Internal verification notes",
            Outcome = "Resolved during call"
        });
        await dbContext.SaveChangesAsync();
        var service = new TicketService(dbContext, Options.Create(new SlaOptions()));

        var error = await Assert.ThrowsAsync<TicketOperationException>(() => service.GetInteractionsAsync(
            new ActorContext(customer.Id, UserRole.Customer), ownTicket.Id, CancellationToken.None));

        Assert.Equal(TicketErrorKind.Forbidden, error.Kind);
    }

    [Fact]
    public async Task AuditLog_SaveChangesRejectsUpdates()
    {
        await using var dbContext = CreateDbContext();
        var audit = new AuditLog
        {
            EntityType = "Ticket",
            EntityId = Guid.NewGuid().ToString(),
            Action = "StatusChanged",
            PerformedByRole = "Agent",
            TimestampUtc = DateTime.UtcNow
        };
        dbContext.AuditLogs.Add(audit);
        await dbContext.SaveChangesAsync();

        audit.Action = "Tampered";

        await Assert.ThrowsAsync<InvalidOperationException>(() => dbContext.SaveChangesAsync());
    }

    private static CallCenterDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<CallCenterDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new CallCenterDbContext(options);
    }

    private static async Task<(UserAccount Customer, UserAccount OtherCustomer, UserAccount Agent, Ticket OwnTicket, Ticket OtherTicket)>
        SeedTicketsAsync(CallCenterDbContext dbContext)
    {
        var customer = new UserAccount { UserName = "customer1", DisplayName = "Customer One", Role = UserRole.Customer };
        var otherCustomer = new UserAccount { UserName = "customer2", DisplayName = "Customer Two", Role = UserRole.Customer };
        var agent = new UserAccount { UserName = "agent1", DisplayName = "Agent One", Role = UserRole.Agent };
        var otherAgent = new UserAccount { UserName = "agent2", DisplayName = "Agent Two", Role = UserRole.Agent };
        var ownTicket = new Ticket
        {
            Customer = customer,
            CustomerReference = "TEST-1",
            CustomerPhone = "+15550000001",
            Subject = "Own ticket",
            Description = "Test ticket owned by caller",
            Category = IssueCategory.GeneralInquiry,
            Priority = Priority.Low
        };
        var otherTicket = new Ticket
        {
            Customer = otherCustomer,
            AssignedAgent = otherAgent,
            CustomerReference = "TEST-2",
            CustomerPhone = "+15550000002",
            Subject = "Other ticket",
            Description = "Test ticket owned by another customer",
            Category = IssueCategory.GeneralInquiry,
            Priority = Priority.Low
        };

        dbContext.Users.AddRange(customer, otherCustomer, agent, otherAgent);
        dbContext.Tickets.AddRange(ownTicket, otherTicket);
        await dbContext.SaveChangesAsync();
        return (customer, otherCustomer, agent, ownTicket, otherTicket);
    }
}