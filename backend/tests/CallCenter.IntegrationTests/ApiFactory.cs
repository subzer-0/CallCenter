using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CallCenter.Infrastructure.Persistence;
using CallCenter.Infrastructure.Persistence.Seed;
using CallCenter.Infrastructure.Sla;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace CallCenter.IntegrationTests;

/// <summary>
/// Runs the real API. With TEST_SQL_CONNECTION set it uses a new SQL Server database, which is deleted afterwards.
/// Without it, it uses EF's in-memory store, and the tests marked [SqlServerFact] are skipped.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Integration-Test-1";
    private readonly string databaseName = $"CallCenterTests_{Guid.NewGuid():N}";

    public static string? SqlServer => Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION") is { Length: > 0 } value
        ? value
        : null;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = SqlServer is null ? "Server=unused" : $"{SqlServer.TrimEnd(';')};Database={databaseName}";
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
        builder.UseSetting("Jwt:SigningKey", "integration-tests-only-signing-key-0123456789");
        // The tests all sign in from one address. The test for the limit sets its own.
        builder.UseSetting("LoginLimit:AttemptsPerAccount", "10000");
        builder.UseSetting("LoginLimit:AttemptsPerAddress", "10000");
        foreach (var name in new[] { "Admin", "AgentOne", "AgentTwo", "CustomerOne", "CustomerTwo" })
        {
            builder.UseSetting($"Seed:{name}Password", Password);
        }

        builder.ConfigureServices(services =>
        {
            // Tests run the SLA scan themselves, so a background scan cannot change data under them.
            services.Remove(services.Single(service => service.ImplementationType == typeof(SlaMonitorService)));
            services.AddSingleton<SlaMonitorService>();
            if (SqlServer is null)
            {
                services.RemoveAll<DbContextOptions<CallCenterDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<CallCenterDbContext>>();
                services.AddDbContext<CallCenterDbContext>(options => options.UseInMemoryDatabase(databaseName));
            }
        });
    }

    public async Task InitializeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CallCenterDbContext>().Database;
        if (SqlServer is null)
        {
            await database.EnsureCreatedAsync();
        }
        else
        {
            await database.MigrateAsync();
        }

        await DataSeeder.SeedAsync(scope.ServiceProvider, Services.GetRequiredService<IConfiguration>());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await WithDatabaseAsync(db => db.Database.EnsureDeletedAsync());
        await DisposeAsync();
    }

    public async Task<T> WithDatabaseAsync<T>(Func<CallCenterDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<CallCenterDbContext>());
    }

    public Task<HttpClient> SignInAsync(string account) => SignInAsync($"{account}@callcenter.local", Password);

    public async Task<HttpClient> SignInAsync(string username, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
        return client;
    }
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (ApiFactory.SqlServer is null)
        {
            Skip = "Needs SQL Server. Set TEST_SQL_CONNECTION to run it.";
        }
    }
}
