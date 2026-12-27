using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace CallCenter.Infrastructure.Persistence.Seed;

public static class DataSeeder
{
    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var dbContext = services.GetRequiredService<CallCenterDbContext>();
        var passwordHasher = services.GetRequiredService<IPasswordHasher<UserAccount>>();
        var accounts = new[]
        {
            ("admin@callcenter.local", "Local Admin", UserRole.Admin, "Seed:AdminPassword"),
            ("agent1@callcenter.local", "Agent One", UserRole.Agent, "Seed:AgentOnePassword"),
            ("agent2@callcenter.local", "Agent Two", UserRole.Agent, "Seed:AgentTwoPassword"),
            ("customer1@callcenter.local", "Customer One", UserRole.Customer, "Seed:CustomerOnePassword"),
            ("customer2@callcenter.local", "Customer Two", UserRole.Customer, "Seed:CustomerTwoPassword")
        };
        var seededUsers = new Dictionary<string, UserAccount>(StringComparer.OrdinalIgnoreCase);

        foreach (var (userName, displayName, role, passwordKey) in accounts)
        {
            var existing = await dbContext.Users.SingleOrDefaultAsync(
                user => user.UserName == userName,
                cancellationToken);
            if (existing is not null)
            {
                if (existing.Role != role)
                {
                    throw new InvalidOperationException($"Seed account {userName} already exists with a different role.");
                }

                seededUsers[userName] = existing;
                continue;
            }

            var password = configuration[passwordKey];
            if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
            {
                throw new InvalidOperationException($"Configure {passwordKey} with a local-only password of at least 12 characters.");
            }

            var user = new UserAccount
            {
                UserName = userName,
                DisplayName = displayName,
                Role = role
            };
            user.PasswordHash = passwordHasher.HashPassword(user, password);
            dbContext.Users.Add(user);
            seededUsers[userName] = user;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (await dbContext.Tickets.AnyAsync(cancellationToken))
        {
            return;
        }

        var customerOne = seededUsers["customer1@callcenter.local"];
        var customerTwo = seededUsers["customer2@callcenter.local"];
        var agentOne = seededUsers["agent1@callcenter.local"];
        var now = DateTime.UtcNow;
        var firstTicket = new Ticket
        {
            CustomerId = customerOne.Id,
            CustomerReference = "DEMO-1001",
            CustomerPhone = "+15550001001",
            Category = IssueCategory.Technical,
            Priority = Priority.Critical,
            Subject = "Intermittent service connection",
            Description = "Demo ticket for local development. No real customer information.",
            Status = TicketStatus.Open,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            SlaDueAtUtc = now.AddHours(1)
        };
        var secondTicket = new Ticket
        {
            CustomerId = customerTwo.Id,
            AssignedAgentId = agentOne.Id,
            CustomerReference = "DEMO-1002",
            CustomerPhone = "+15550001002",
            Category = IssueCategory.Billing,
            Priority = Priority.High,
            Subject = "Question about recent invoice",
            Description = "Demo ticket for local development. No real customer information.",
            Status = TicketStatus.InProgress,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            SlaDueAtUtc = now.AddHours(4)
        };

        dbContext.Tickets.AddRange(firstTicket, secondTicket);
        dbContext.TicketStatusHistory.AddRange(
            new TicketStatusHistory
            {
                TicketId = firstTicket.Id,
                NewStatus = TicketStatus.Open,
                ChangedByUserId = customerOne.Id,
                ChangedByRole = UserRole.Customer.ToString(),
                ChangedAtUtc = now
            },
            new TicketStatusHistory
            {
                TicketId = secondTicket.Id,
                NewStatus = TicketStatus.Open,
                ChangedByUserId = customerTwo.Id,
                ChangedByRole = UserRole.Customer.ToString(),
                ChangedAtUtc = now
            },
            new TicketStatusHistory
            {
                TicketId = secondTicket.Id,
                OldStatus = TicketStatus.Open,
                NewStatus = TicketStatus.InProgress,
                ChangedByUserId = agentOne.Id,
                ChangedByRole = UserRole.Agent.ToString(),
                ChangedAtUtc = now
            });
        dbContext.AuditLogs.AddRange(
            new AuditLog
            {
                EntityType = "Ticket",
                EntityId = firstTicket.Id.ToString(),
                Action = "TicketCreated",
                PerformedByUserId = customerOne.Id,
                PerformedByRole = UserRole.Customer.ToString(),
                NewValue = TicketStatus.Open.ToString(),
                TimestampUtc = now
            },
            new AuditLog
            {
                EntityType = "Ticket",
                EntityId = secondTicket.Id.ToString(),
                Action = "TicketCreated",
                PerformedByUserId = customerTwo.Id,
                PerformedByRole = UserRole.Customer.ToString(),
                NewValue = TicketStatus.Open.ToString(),
                TimestampUtc = now
            },
            new AuditLog
            {
                EntityType = "Ticket",
                EntityId = secondTicket.Id.ToString(),
                Action = "StatusChanged",
                PerformedByUserId = agentOne.Id,
                PerformedByRole = UserRole.Agent.ToString(),
                OldValue = TicketStatus.Open.ToString(),
                NewValue = TicketStatus.InProgress.ToString(),
                TimestampUtc = now
            });
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}