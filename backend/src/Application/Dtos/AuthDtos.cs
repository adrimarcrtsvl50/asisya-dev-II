namespace Asisya.Application.Dtos;

public sealed record AuthToken(string AccessToken, DateTime ExpiresAt);

public sealed record LoginRequest
{
    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}

public sealed record LoginResponse(
    string AccessToken,
    DateTime ExpiresAt,
    string TokenType,
    string Username,
    string Role)
{
    public string Token => AccessToken;

    public DateTime ExpiresAtUtc => ExpiresAt;
}
