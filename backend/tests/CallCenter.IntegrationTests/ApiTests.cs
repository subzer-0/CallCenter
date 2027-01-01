using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CallCenter.Domain.Tickets;
using CallCenter.Infrastructure.Persistence;
using CallCenter.Infrastructure.Sla;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CallCenter.IntegrationTests;

public sealed class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/api/tickets")]
    [InlineData("/api/audit-logs")]
    [InlineData("/api/agents")]
    public async Task WithoutAToken_Returns401(string path) =>
        await AssertStatusAsync(HttpStatusCode.Unauthorized, factory.CreateClient().GetAsync(path));

    [Theory]
    [InlineData("customer1", "/api/audit-logs")]
    [InlineData("agent1", "/api/audit-logs")]
    [InlineData("agent1", "/api/agents")]
    [InlineData("agent1", "/api/sla/summary")]
    public async Task AdminPages_Return403ToOtherRoles(string account, string path) =>
        await AssertStatusAsync(HttpStatusCode.Forbidden, (await factory.SignInAsync(account)).GetAsync(path));

    [Fact]
    public async Task Login_WithAWrongPassword_Returns401WithAMessage()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/login", new { username = "admin@callcenter.local", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("wrong", (await ReadAsync(response)).GetProperty("detail").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    public async Task Login_WithoutABody_Returns400(string body)
    {
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        var response = await factory.CreateClient().PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_CreatesACustomerOnce()
    {
        var client = factory.CreateClient();
        var account = new { username = $"new-{Guid.NewGuid():N}"[..20], fullName = "New Person", password = "Long-enough-1" };

        var first = await client.PostAsJsonAsync("/api/auth/register", account);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal("Customer", (await ReadAsync(first)).GetProperty("user").GetProperty("role").GetString());
        await AssertStatusAsync(HttpStatusCode.Conflict, client.PostAsJsonAsync("/api/auth/register", account));
    }

    [Fact]
    public async Task CreateTicket_WithBadValues_ReturnsAnErrorForEachField()
    {
        var customer = await factory.SignInAsync("customer1");

        var response = await customer.PostAsJsonAsync("/api/tickets", new { subject = "Hi", customerPhone = "abc" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var fields = (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(error => error.Name).Order();
        Assert.Equal(["Category", "CustomerPhone", "Description", "Priority", "Subject"], fields);
    }

    [Theory]
    [InlineData("?status=Nonsense")]
    [InlineData("?page=abc")]
    public async Task ListTickets_WithABadFilter_Returns400(string query) =>
        await AssertStatusAsync(
            HttpStatusCode.BadRequest, (await factory.SignInAsync("admin")).GetAsync($"/api/tickets{query}"));

    [Fact]
    public async Task ListTickets_FiltersAndPages()
    {
        var admin = await factory.SignInAsync("admin");

        var page = await ReadAsync(await admin.GetAsync("/api/tickets?priority=Low&pageSize=1&page=2"));
        var overdue = await ReadAsync(await admin.GetAsync("/api/tickets?sla=Overdue&pageSize=100"));

        Assert.Equal(1, page.GetProperty("items").GetArrayLength());
        Assert.True(page.GetProperty("totalCount").GetInt32() >= 3);
        Assert.Equal("Low", page.GetProperty("items")[0].GetProperty("priority").GetString());
        Assert.NotEmpty(overdue.GetProperty("items").EnumerateArray());
        Assert.All(overdue.GetProperty("items").EnumerateArray(),
            ticket => Assert.Equal("Overdue", ticket.GetProperty("slaState").GetString()));
    }

    [Fact]
    public async Task Customers_CannotSeeEachOthersTickets()
    {
        var id = await CreateTicketAsync(await factory.SignInAsync("customer1"));
        var other = await factory.SignInAsync("customer2");

        await AssertStatusAsync(HttpStatusCode.NotFound, other.GetAsync($"/api/tickets/{id}"));
        await AssertStatusAsync(HttpStatusCode.NotFound, other.GetAsync($"/api/tickets/{id}/history"));
        var list = await ReadAsync(await other.GetAsync("/api/tickets?pageSize=100"));
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), ticket => ticket.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    public async Task Ticket_GoesThroughItsWholeLife_AndEveryStepIsAudited()
    {
        var customer = await factory.SignInAsync("customer1");
        var agent = await factory.SignInAsync("agent1");
        var otherAgent = await factory.SignInAsync("agent2");
        var admin = await factory.SignInAsync("admin");
        var id = await CreateTicketAsync(customer);
        var url = $"/api/tickets/{id}";

        await AssertStatusAsync(HttpStatusCode.Forbidden, customer.PutAsJsonAsync($"{url}/status", new { status = "InProgress" }));
        await AssertStatusAsync(HttpStatusCode.OK, agent.PostAsync($"{url}/claim", null));
        await AssertStatusAsync(HttpStatusCode.Conflict, otherAgent.PostAsync($"{url}/claim", null));
        await AssertStatusAsync(HttpStatusCode.Forbidden, otherAgent.PutAsJsonAsync($"{url}/status", new { status = "InProgress" }));
        await AssertStatusAsync(HttpStatusCode.Conflict, agent.PutAsJsonAsync($"{url}/status", new { status = "Closed" }));
        await AssertStatusAsync(HttpStatusCode.OK, agent.PutAsJsonAsync($"{url}/status", new { status = "InProgress" }));
        await AssertStatusAsync(HttpStatusCode.OK, agent.PutAsJsonAsync($"{url}/priority", new { priority = "High" }));
        await AssertStatusAsync(HttpStatusCode.Created, agent.PostAsJsonAsync(
            $"{url}/interactions", new { type = "OutboundCallback", notes = "Called back", durationMinutes = 5 }));
        await AssertStatusAsync(HttpStatusCode.Forbidden, customer.GetAsync($"{url}/interactions"));
        Assert.Equal("Agent One", (await ReadAsync(await admin.GetAsync($"{url}/interactions")))[0].GetProperty("agentName").GetString());

        await AssertStatusAsync(HttpStatusCode.OK, agent.PutAsJsonAsync($"{url}/status", new { status = "Resolved" }));
        await AssertStatusAsync(HttpStatusCode.OK, agent.PutAsJsonAsync($"{url}/status", new { status = "Closed" }));
        await AssertStatusAsync(HttpStatusCode.Forbidden, agent.PostAsync($"{url}/reopen", null));
        await AssertStatusAsync(HttpStatusCode.OK, admin.PostAsync($"{url}/reopen", null));
        var agentTwoId = (await ReadAsync(await admin.GetAsync("/api/agents"))).EnumerateArray()
            .Single(item => item.GetProperty("fullName").GetString() == "Agent Two").GetProperty("id").GetGuid();
        await AssertStatusAsync(HttpStatusCode.OK, admin.PutAsJsonAsync($"{url}/assignee", new { agentId = agentTwoId }));

        var history = await ReadAsync(await customer.GetAsync($"{url}/history"));
        Assert.Equal(["Open", "InProgress", "Resolved", "Closed", "Open"],
            history.EnumerateArray().Select(item => item.GetProperty("status").GetString()));

        var audit = (await ReadAsync(await admin.GetAsync($"/api/audit-logs?entityId={id}"))).GetProperty("items");
        Assert.Equal(
            ["Created", "Assigned", "StatusChanged", "PriorityEscalated", "InteractionAdded", "StatusChanged", "StatusChanged", "Reopened", "Reassigned"],
            audit.EnumerateArray().Reverse().Select(item => item.GetProperty("action").GetString()));
        var reassigned = audit[0];
        Assert.Equal("Local Admin", reassigned.GetProperty("performedByName").GetString());
        Assert.Equal("agent1@callcenter.local", reassigned.GetProperty("oldValue").GetString());
        Assert.EndsWith("Z", reassigned.GetProperty("timestampUtc").GetString());
    }

    [Fact]
    public async Task Agents_CanBeAddedOnlyByAnAdmin_WithValidUniqueDetails()
    {
        var admin = await factory.SignInAsync("admin");
        var account = new { username = NewUserName(), fullName = "New Agent", password = ApiFactory.Password };

        await AssertStatusAsync(HttpStatusCode.Forbidden,
            (await factory.SignInAsync("agent1")).PostAsJsonAsync("/api/agents", account));
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            admin.PostAsJsonAsync("/api/agents", new { account.username, account.fullName, password = "short" }));
        var created = await admin.PostAsJsonAsync("/api/agents", account);
        await AssertStatusAsync(HttpStatusCode.Conflict, admin.PostAsJsonAsync("/api/agents", account));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ReadAsync(created)).GetProperty("id").GetString();
        var agent = await factory.SignInAsync(account.username, account.password);
        await AssertStatusAsync(HttpStatusCode.OK, agent.GetAsync("/api/tickets?unassigned=true"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, agent.GetAsync("/api/agents"));
        var audit = await admin.GetStringAsync($"/api/audit-logs?entityId={id}");
        Assert.Contains("AgentCreated", audit);
        Assert.DoesNotContain(account.password, audit);
    }

    [Fact]
    public async Task Workload_CountsOnlyUnfinishedTickets()
    {
        var admin = await factory.SignInAsync("admin");
        var customer = await factory.SignInAsync("customer1");
        var (agentId, agent, _) = await AddAgentAsync(admin);
        var late = await CreateTicketAsync(customer);
        var onTime = await CreateTicketAsync(customer);
        var finished = await CreateTicketAsync(customer);
        foreach (var id in new[] { late, onTime, finished })
        {
            await AssertStatusAsync(HttpStatusCode.OK, agent.PostAsync($"/api/tickets/{id}/claim", null));
        }

        foreach (var status in new[] { "InProgress", "Resolved" })
        {
            await AssertStatusAsync(HttpStatusCode.OK, agent.PutAsJsonAsync($"/api/tickets/{finished}/status", new { status }));
        }

        await factory.WithDatabaseAsync(async db =>
        {
            (await db.Tickets.SingleAsync(ticket => ticket.Id == late)).SlaDueAtUtc = DateTime.UtcNow.AddMinutes(-1);
            return await db.SaveChangesAsync();
        });

        var result = await GetAgentAsync(admin, agentId);

        Assert.Equal(2, result.GetProperty("activeTickets").GetInt32());
        Assert.Equal(1, result.GetProperty("overdue").GetInt32());
        Assert.Equal(0, result.GetProperty("approaching").GetInt32());
    }

    [Fact]
    public async Task DeactivatingAnAgent_EndsTheirSession_AndReturnsTheirTicketsToTheQueue()
    {
        var admin = await factory.SignInAsync("admin");
        var (agentId, agent, userName) = await AddAgentAsync(admin);
        var ticketId = await CreateTicketAsync(await factory.SignInAsync("customer1"));
        await AssertStatusAsync(HttpStatusCode.OK, agent.PostAsync($"/api/tickets/{ticketId}/claim", null));
        var login = new { username = userName, password = ApiFactory.Password };

        await AssertStatusAsync(HttpStatusCode.Forbidden, agent.PostAsync($"/api/agents/{agentId}/deactivate", null));
        await AssertStatusAsync(HttpStatusCode.OK, admin.PostAsync($"/api/agents/{agentId}/deactivate", null));

        await AssertStatusAsync(HttpStatusCode.Unauthorized, agent.GetAsync("/api/tickets"));
        await AssertStatusAsync(HttpStatusCode.Unauthorized, factory.CreateClient().PostAsJsonAsync("/api/auth/login", login));
        await AssertStatusAsync(HttpStatusCode.Conflict, admin.PostAsync($"/api/agents/{agentId}/deactivate", null));
        await AssertStatusAsync(HttpStatusCode.BadRequest,
            admin.PutAsJsonAsync($"/api/tickets/{ticketId}/assignee", new { agentId }));
        var ticket = await ReadAsync(await admin.GetAsync($"/api/tickets/{ticketId}"));
        Assert.Equal(JsonValueKind.Null, ticket.GetProperty("assignedAgentId").ValueKind);
        var audit = (await ReadAsync(await admin.GetAsync($"/api/audit-logs?entityId={ticketId}"))).GetProperty("items")[0];
        Assert.Equal("Unassigned", audit.GetProperty("action").GetString());
        Assert.Equal(userName, audit.GetProperty("oldValue").GetString());

        await AssertStatusAsync(HttpStatusCode.OK, admin.PostAsync($"/api/agents/{agentId}/reactivate", null));
        await AssertStatusAsync(HttpStatusCode.OK, factory.CreateClient().PostAsJsonAsync("/api/auth/login", login));
        Assert.True((await GetAgentAsync(admin, agentId)).GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task OnlyAgents_CanBeDeactivated()
    {
        var admin = await factory.SignInAsync("admin");
        var adminId = await factory.WithDatabaseAsync(db => db.Users
            .Where(user => user.UserName == "admin@callcenter.local").Select(user => user.Id).SingleAsync());

        await AssertStatusAsync(HttpStatusCode.NotFound, admin.PostAsync($"/api/agents/{adminId}/deactivate", null));
    }

    [Fact]
    public async Task AuditLog_WithAHugePageNumber_ReturnsAnEmptyPage()
    {
        var admin = await factory.SignInAsync("admin");

        var page = await ReadAsync(await admin.GetAsync($"/api/audit-logs?page={int.MaxValue}&pageSize=50"));

        Assert.Empty(page.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task AuditLog_HasNoWayToChangeIt()
    {
        var admin = await factory.SignInAsync("admin");

        await AssertStatusAsync(HttpStatusCode.MethodNotAllowed, admin.DeleteAsync("/api/audit-logs"));
        await AssertStatusAsync(HttpStatusCode.MethodNotAllowed, admin.PutAsJsonAsync("/api/audit-logs", new { }));
    }

    [Fact]
    public async Task SlaScan_FlagsALateTicketOnce_AsTheSystem()
    {
        var id = await CreateTicketAsync(await factory.SignInAsync("customer2"));
        await factory.WithDatabaseAsync(async db =>
        {
            (await db.Tickets.SingleAsync(ticket => ticket.Id == id)).SlaDueAtUtc = DateTime.UtcNow.AddMinutes(-1);
            return await db.SaveChangesAsync();
        });
        var monitor = factory.Services.GetRequiredService<SlaMonitorService>();

        await monitor.UpdateSlaFlagsAsync(default);
        await monitor.UpdateSlaFlagsAsync(default);

        Assert.True(await factory.WithDatabaseAsync(db =>
            db.Tickets.Where(ticket => ticket.Id == id).Select(ticket => ticket.IsOverdue).SingleAsync()));
        var entry = await factory.WithDatabaseAsync(db =>
            db.AuditLogs.SingleAsync(log => log.EntityId == id.ToString() && log.Action == "SlaBreached"));
        Assert.Equal("System", entry.PerformedByRole);
        Assert.Null(entry.PerformedByUserId);
    }

    [Fact]
    public async Task Swagger_DescribesTheApi()
    {
        // Swagger is served only in Development, so this checks that the document can be generated.
        await using var scope = factory.Services.CreateAsyncScope();
        var document = scope.ServiceProvider.GetRequiredService<Swashbuckle.AspNetCore.Swagger.ISwaggerProvider>().GetSwagger("v1");

        Assert.Contains("/api/tickets/{ticketId}/status", document.Paths.Keys);
    }

    [SqlServerFact]
    public async Task Health_ChecksSqlServer() =>
        await AssertStatusAsync(HttpStatusCode.OK, factory.CreateClient().GetAsync("/health"));

    [SqlServerFact]
    public async Task TwoAgentsClaimingAtOnce_OnlyOneWins()
    {
        var id = await CreateTicketAsync(await factory.SignInAsync("customer1"));
        var agents = new[] { await factory.SignInAsync("agent1"), await factory.SignInAsync("agent2") };

        var results = await Task.WhenAll(agents.Select(agent => agent.PostAsync($"/api/tickets/{id}/claim", null)));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], results.Select(result => result.StatusCode).Order());
    }

    [SqlServerFact]
    public async Task StaleSave_IsRejected()
    {
        var id = await CreateTicketAsync(await factory.SignInAsync("customer1"));
        await using var first = factory.Services.CreateAsyncScope();
        await using var second = factory.Services.CreateAsyncScope();
        var firstDb = first.ServiceProvider.GetRequiredService<CallCenterDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<CallCenterDbContext>();
        (await firstDb.Tickets.SingleAsync(ticket => ticket.Id == id)).Priority = Priority.High;
        (await secondDb.Tickets.SingleAsync(ticket => ticket.Id == id)).Priority = Priority.Low;

        await firstDb.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());
    }

    [SqlServerFact]
    public async Task AuditLog_RejectsDirectSqlChanges()
    {
        var entityId = (await CreateTicketAsync(await factory.SignInAsync("customer1"))).ToString();

        // Raw SQL goes around the DbContext check, so only the database trigger can stop it.
        var update = await Assert.ThrowsAsync<SqlException>(() => factory.WithDatabaseAsync(db =>
            db.Database.ExecuteSqlAsync($"UPDATE AuditLogs SET NewValue = 'Changed' WHERE EntityId = {entityId}")));
        var delete = await Assert.ThrowsAsync<SqlException>(() => factory.WithDatabaseAsync(db =>
            db.Database.ExecuteSqlAsync($"DELETE FROM AuditLogs WHERE EntityId = {entityId}")));

        Assert.Equal(51000, update.Number);
        Assert.Equal(51000, delete.Number);
        var entry = await factory.WithDatabaseAsync(db => db.AuditLogs.SingleAsync(log => log.EntityId == entityId));
        Assert.Equal("Open", entry.NewValue);
    }

    private static string NewUserName() => $"agent-{Guid.NewGuid():N}"[..20];

    private async Task<(Guid Id, HttpClient Client, string UserName)> AddAgentAsync(HttpClient admin)
    {
        var username = NewUserName();
        var response = await admin.PostAsJsonAsync(
            "/api/agents", new { username, fullName = "Temporary Agent", password = ApiFactory.Password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return ((await ReadAsync(response)).GetProperty("id").GetGuid(),
            await factory.SignInAsync(username, ApiFactory.Password), username);
    }

    private static async Task<JsonElement> GetAgentAsync(HttpClient admin, Guid id) =>
        (await ReadAsync(await admin.GetAsync("/api/agents"))).EnumerateArray()
            .Single(agent => agent.GetProperty("id").GetGuid() == id);

    private static async Task<Guid> CreateTicketAsync(HttpClient customer)
    {
        var response = await customer.PostAsJsonAsync("/api/tickets", new
        {
            subject = "Test ticket",
            description = "Created by an integration test",
            customerPhone = "+254 700 000 001",
            category = "Billing",
            priority = "Medium"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task AssertStatusAsync(HttpStatusCode expected, Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(expected == response.StatusCode,
            $"Expected {expected} but got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
}

/// <summary>Uses its own database, because it removes every table.</summary>
public sealed class MigrationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [SqlServerFact]
    public async Task Migrations_CanBeRolledBackAndAppliedAgain()
    {
        var pending = await factory.WithDatabaseAsync(async db =>
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("0");
            Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
            await migrator.MigrateAsync();
            return await db.Database.GetPendingMigrationsAsync();
        });

        Assert.Empty(pending);
    }
}
