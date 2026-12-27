using CallCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CallCenter.Api.Persistence;

public sealed class CallCenterDbContextFactory : IDesignTimeDbContextFactory<CallCenterDbContext>
{
    public CallCenterDbContext CreateDbContext(string[] args)
    {
        var currentDirectory = Directory.GetCurrentDirectory();
        var apiProjectDirectory = Path.Combine(currentDirectory, "src", "CallCenter.Api");
        if (!Directory.Exists(apiProjectDirectory))
        {
            apiProjectDirectory = currentDirectory;
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = apiProjectDirectory,
            EnvironmentName = Environments.Development
        });
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Configure ConnectionStrings__DefaultConnection in User Secrets or the environment before running EF commands.");
        }

        var options = new DbContextOptionsBuilder<CallCenterDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new CallCenterDbContext(options);
    }
}