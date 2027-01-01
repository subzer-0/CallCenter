using CallCenter.Application.Auth;
using CallCenter.Domain.Users;
using CallCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CallCenter.Infrastructure.Identity;

public sealed class AuthService(
    CallCenterDbContext dbContext,
    IPasswordHasher<UserAccount> passwordHasher,
    IUserTokenIssuer tokenIssuer) : IAuthService
{
    public async Task<AuthResult> RegisterCustomerAsync(
        string userName,
        string displayName,
        string password,
        CancellationToken cancellationToken)
    {
        var normalizedUserName = userName.Trim().ToLowerInvariant();
        var exists = await dbContext.Users.AnyAsync(
            user => user.UserName == normalizedUserName,
            cancellationToken);

        if (exists)
        {
            throw new DuplicateUserNameException();
        }

        var user = new UserAccount
        {
            UserName = normalizedUserName,
            DisplayName = displayName.Trim(),
            Role = UserRole.Customer
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        dbContext.Users.Add(user);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (dbContext.Users.AsNoTracking().Any(other => other.UserName == normalizedUserName))
        {
            // Two people registered the same name at once and the unique index stopped the second.
            throw new DuplicateUserNameException();
        }

        return CreateResult(user);
    }

    public async Task<AuthResult?> LoginAsync(
        string userName,
        string password,
        CancellationToken cancellationToken)
    {
        var normalizedUserName = userName.Trim().ToLowerInvariant();
        var user = await dbContext.Users.SingleOrDefaultAsync(
            candidate => candidate.UserName == normalizedUserName,
            cancellationToken);

        if (user is null || user.DeactivatedAtUtc is not null || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password)
            == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return CreateResult(user);
    }

    private AuthResult CreateResult(UserAccount user)
    {
        var (accessToken, expiresAtUtc) = tokenIssuer.Issue(user);
        return new AuthResult(
            accessToken,
            expiresAtUtc,
            new AuthenticatedUser(user.Id, user.UserName, user.DisplayName, user.Role.ToString()));
    }
}