using System.ComponentModel.DataAnnotations;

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
    [Required(ErrorMessage = "Please enter a valid email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Password must be at least 8 characters long.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 128 characters long.")]
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    [StringLength(80, MinimumLength = 2, ErrorMessage = "Display name must be between 2 and 80 characters.")]
    [Display(Name = "Display name")]
    public string? DisplayName { get; set; }

    [StringLength(40, ErrorMessage = "First name must be at most 40 characters.")]
    [Display(Name = "First name")]
    public string? FirstName { get; set; }

    [StringLength(40, ErrorMessage = "Last name must be at most 40 characters.")]
    [Display(Name = "Last name")]
    public string? LastName { get; set; }

    [StringLength(30, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 30 characters.")]
    [RegularExpression("^[a-zA-Z0-9_-]+$", ErrorMessage = "Username may only contain letters, numbers, underscores, and hyphens.")]
    public string? Username { get; set; }

    [StringLength(500, ErrorMessage = "Bio must be at most 500 characters.")]
    public string? Bio { get; set; }

    [Display(Name = "Experience level")]
    public string? ExperienceLevel { get; set; }

    [StringLength(120, ErrorMessage = "School or organization must be at most 120 characters.")]
    [Display(Name = "School or organization")]
    public string? SchoolOrOrganization { get; set; }

    [Url(ErrorMessage = "Must be a valid URL starting with http:// or https://.")]
    [Display(Name = "GitHub URL")]
    public string? GithubUrl { get; set; }

    [Url(ErrorMessage = "Must be a valid URL starting with http:// or https://.")]
    [Display(Name = "Portfolio URL")]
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
    [Required(ErrorMessage = "Please enter a valid email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(128, ErrorMessage = "Password must be at most 128 characters long.")]
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; } = true;
}

public sealed class RequestPasswordResetRequest
{
    [Required(ErrorMessage = "Please enter a valid email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string? Email { get; set; }

    [StringLength(300, MinimumLength = 1, ErrorMessage = "Redirect URL must be between 1 and 300 characters.")]
    public string? RedirectTo { get; set; }
}

public sealed class ConfirmPasswordResetRequest
{
    [Required(ErrorMessage = "Reset token is required.")]
    public string? Token { get; set; }

    [Required(ErrorMessage = "Password must be at least 8 characters long.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 128 characters long.")]
    [DataType(DataType.Password)]
    [Display(Name = "New password")]
    public string? NewPassword { get; set; }
}
