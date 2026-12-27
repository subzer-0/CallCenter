namespace CallCenter.Application.Auth;

public sealed record AuthenticatedUser(Guid Id, string UserName, string DisplayName, string Role);

public sealed record AuthResult(string AccessToken, DateTime ExpiresAtUtc, AuthenticatedUser User);

public interface IAuthService
{
    Task<AuthResult> RegisterCustomerAsync(
        string userName,
        string displayName,
        string password,
        CancellationToken cancellationToken);

    Task<AuthResult?> LoginAsync(string userName, string password, CancellationToken cancellationToken);
}

public interface IUserTokenIssuer
{
    (string AccessToken, DateTime ExpiresAtUtc) Issue(CallCenter.Domain.Users.UserAccount user);
}

public sealed class DuplicateUserNameException() : Exception("That user name is already registered.") { }