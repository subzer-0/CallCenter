using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CallCenter.IntegrationTests;

public sealed class SignInProtectionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Admin = "admin@callcenter.local";

    [Fact]
    public async Task TooManyAttempts_BlockOneAccount_ButNotItsNeighbours()
    {
        using var client = WithLimits(perAccount: 3, perAddress: 100).CreateClient();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, Admin, "wrong")).StatusCode);
        }

        // Even the right password is refused now, and changing the letter case does not help.
        var blocked = await LoginAsync(client, Admin.ToUpperInvariant(), ApiFactory.Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.InRange(blocked.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        Assert.Contains("Try again in", await blocked.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK,
            (await LoginAsync(client, "agent1@callcenter.local", ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task TryingManyAccounts_BlocksTheAddress()
    {
        using var client = WithLimits(perAccount: 100, perAddress: 3).CreateClient();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await LoginAsync(client, $"someone{attempt}", "wrong");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(client, "another", "wrong")).StatusCode);
    }

    [Fact]
    public async Task Log_ExplainsWhatHappened_WithoutSecrets()
    {
        var log = new LogCollector();
        using var client = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(log))).CreateClient();

        await LoginAsync(client, "typed-my-Secret-here", "wrong");
        var failed = await LoginAsync(client, Admin, "Wrong-Password-9");
        var userName = $"log-{Guid.NewGuid():N}"[..20];
        var registered = await client.PostAsJsonAsync("/api/auth/register",
            new { username = userName, fullName = "Log Test", password = ApiFactory.Password });
        var token = (await registered.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        await client.PostAsJsonAsync("/api/tickets", new
        {
            subject = "Private subject", description = "Private description", customerPhone = "+254 711 222 333",
            category = "Billing", priority = "Low"
        });

        var text = string.Join('\n', log.Lines);
        Assert.Contains("Sign-in failed: no such account", text);
        Assert.Contains("Sign-in failed: wrong password for user", text);
        Assert.Contains("Created on Ticket", text);
        Assert.Contains("POST /api/auth/login answered 401", text);
        Assert.Contains($"(request {failed.Headers.GetValues("X-Request-Id").Single()})", text);
        foreach (var secret in new[] { "typed-my-Secret", "Wrong-Password-9", ApiFactory.Password, token, "711 222", "Private" })
        {
            Assert.DoesNotContain(secret, text);
        }
    }

    private WebApplicationFactory<Program> WithLimits(int perAccount, int perAddress) =>
        factory.WithWebHostBuilder(builder => builder
            .UseSetting("LoginLimit:AttemptsPerAccount", perAccount.ToString())
            .UseSetting("LoginLimit:AttemptsPerAddress", perAddress.ToString()));

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { username, password });

    private sealed class LogCollector : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<string> lines = new();

        public IEnumerable<string> Lines => lines;

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => lines.Enqueue($"{formatter(state, exception)} {exception}");
        public void Dispose() { }
    }
}
