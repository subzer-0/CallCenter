using CallCenter.Application.Sla;
using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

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

        var slaOptions = services.GetRequiredService<IOptions<SlaOptions>>().Value;
        var customerOne = seededUsers["customer1@callcenter.local"];
        var customerTwo = seededUsers["customer2@callcenter.local"];
        var agentOne = seededUsers["agent1@callcenter.local"];
        var agentTwo = seededUsers["agent2@callcenter.local"];
        var now = DateTime.UtcNow;

        Add(customerOne, null, IssueCategory.Technical, Priority.Critical, "Intermittent service connection", 10);
        Add(customerTwo, null, IssueCategory.Billing, Priority.High, "Charged twice this month", 230);
        Add(customerOne, null, IssueCategory.GeneralInquiry, Priority.Low, "Question about opening hours", 300);
        Add(customerTwo, null, IssueCategory.Technical, Priority.Critical, "Phone line has no dial tone", 120);
        Add(customerTwo, agentOne, IssueCategory.Billing, Priority.High, "Question about recent invoice", 60,
            TicketStatus.InProgress);
        Add(customerOne, agentTwo, IssueCategory.Technical, Priority.Medium, "Router restarts every evening", 200,
            TicketStatus.InProgress);
        Add(customerTwo, agentOne, IssueCategory.Technical, Priority.High, "No service after an update", 400,
            TicketStatus.InProgress, TicketStatus.Escalated);
        Add(customerOne, agentTwo, IssueCategory.GeneralInquiry, Priority.Medium, "Change of billing address", 500,
            TicketStatus.InProgress, TicketStatus.Resolved);
        Add(customerOne, agentOne, IssueCategory.Billing, Priority.Low, "Stop sending paper bills", 2000,
            TicketStatus.InProgress, TicketStatus.Resolved, TicketStatus.Closed);
        Add(customerTwo, agentTwo, IssueCategory.GeneralInquiry, Priority.Low, "Upgrade options for my plan", 90);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Tickets that are already late are left unflagged, so the SLA monitor's first scan finds them.
        void Add(
            UserAccount customer, UserAccount? agent, IssueCategory category, Priority priority,
            string subject, int minutesOld, params TicketStatus[] path)
        {
            var createdAt = now.AddMinutes(-minutesOld);
            var ticket = new Ticket
            {
                CustomerId = customer.Id,
                AssignedAgentId = agent?.Id,
                CustomerReference = "DEMO",
                CustomerPhone = "+15550001000",
                Category = category,
                Priority = priority,
                Subject = subject,
                Description = "Demo ticket for local development. No real customer information.",
                Status = path.LastOrDefault(TicketStatus.Open),
                CreatedAtUtc = createdAt,
                UpdatedAtUtc = createdAt.AddMinutes(5 * (path.Length + (agent is null ? 0 : 1))),
                SlaStartedAtUtc = createdAt,
                SlaDueAtUtc = slaOptions.GetDueAtUtc(priority, createdAt)
            };
            dbContext.Tickets.Add(ticket);
            Record(customer, AuditActions.Created, null, nameof(TicketStatus.Open), createdAt);
            RecordStatus(customer, null, TicketStatus.Open, createdAt);
            if (agent is null)
            {
                return;
            }

            var at = createdAt.AddMinutes(5);
            Record(agent, AuditActions.Assigned, null, agent.UserName, at);
            var previous = TicketStatus.Open;
            foreach (var next in path)
            {
                at = at.AddMinutes(5);
                Record(agent, AuditActions.StatusChanged, previous.ToString(), next.ToString(), at);
                RecordStatus(agent, previous, next, at);
                previous = next;
            }

            void Record(UserAccount actor, string action, string? oldValue, string newValue, DateTime at) =>
                dbContext.AuditLogs.Add(new AuditLog
                {
                    EntityType = nameof(Ticket),
                    EntityId = ticket.Id.ToString(),
                    Action = action,
                    PerformedByUserId = actor.Id,
                    PerformedByRole = actor.Role.ToString(),
                    OldValue = oldValue,
                    NewValue = newValue,
                    TimestampUtc = at
                });

            void RecordStatus(UserAccount actor, TicketStatus? oldStatus, TicketStatus newStatus, DateTime at) =>
                dbContext.TicketStatusHistory.Add(new TicketStatusHistory
                {
                    TicketId = ticket.Id,
                    OldStatus = oldStatus,
                    NewStatus = newStatus,
                    ChangedByUserId = actor.Id,
                    ChangedByRole = actor.Role.ToString(),
                    ChangedAtUtc = at
                });
        }
    }
}
