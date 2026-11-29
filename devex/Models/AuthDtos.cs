namespace devex.Models;

public sealed class AuthUser
{
    public required string Id { get; init; }
    public required string Email { get; init; }
    public required string Name { get; init; }
    public bool EmailVerified { get; init; }
    public string? Image { get; init; }
}

public sealed class AuthSession
{
    public required string Id { get; init; }
    public required string ExpiresAt { get; init; }
}

public sealed class AuthenticatedContext
{
    public required AuthUser User { get; init; }
    public required AuthSession Session { get; init; }
    public required DeveloperProfile Profile { get; init; }
}

public sealed class RegisterRequest
{
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? DisplayName { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Username { get; set; }
    public string? Bio { get; set; }
    public string? ExperienceLevel { get; set; }
    public string? SchoolOrOrganization { get; set; }
    public string? GithubUrl { get; set; }
    public string? PortfolioUrl { get; set; }
    public List<string>? Skills { get; set; }
}

public sealed class ValidatedRegisterInput
{
    public required string Email { get; init; }
    public required string Password { get; init; }
    public required string DisplayName { get; init; }
    public string? Username { get; init; }
    public string? Bio { get; init; }
    public required string ExperienceLevel { get; init; }
    public string? SchoolOrOrganization { get; init; }
    public string? GithubUrl { get; init; }
    public string? PortfolioUrl { get; init; }
    public List<string>? Skills { get; init; }
}

public sealed class LoginRequest
{
    public string? Email { get; set; }
    public string? Password { get; set; }
    public bool RememberMe { get; set; } = true;
}

public sealed class RequestPasswordResetRequest
{
    public string? Email { get; set; }
    public string? RedirectTo { get; set; }
}

public sealed class ConfirmPasswordResetRequest
{
    public string? Token { get; set; }
    public string? NewPassword { get; set; }
}
