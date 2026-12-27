namespace CallCenter.Api.Security;

public sealed class JwtSettings
{
    public string Issuer { get; set; } = "CallCenterApi";
    public string Audience { get; set; } = "CallCenterWeb";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 60;
}