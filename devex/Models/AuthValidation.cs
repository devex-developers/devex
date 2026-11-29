using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace devex.Models;

public sealed class ValidationResult<T>
{
    public bool IsValid { get; init; }
    public T? Data { get; init; }
    public Dictionary<string, List<string>> FieldErrors { get; init; } = new();

    public static ValidationResult<T> Success(T data) => new() { IsValid = true, Data = data };

    public static ValidationResult<T> Failure(Dictionary<string, List<string>> errors) =>
        new() { IsValid = false, FieldErrors = errors };
}

public static partial class AuthValidation
{
    [GeneratedRegex("[a-z]")]
    private static partial Regex LowercaseRegex();

    [GeneratedRegex("[A-Z]")]
    private static partial Regex UppercaseRegex();

    [GeneratedRegex("[0-9]")]
    private static partial Regex DigitRegex();

    [GeneratedRegex("^[a-zA-Z0-9_-]+$")]
    private static partial Regex UsernameRegex();

    private static void AddError(Dictionary<string, List<string>> errors, string field, string message)
    {
        if (!errors.TryGetValue(field, out var list))
        {
            list = [];
            errors[field] = list;
        }
        list.Add(message);
    }

    private static string? ValidateEmail(string? raw, Dictionary<string, List<string>> errors)
    {
        var email = raw?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email))
        {
            AddError(errors, "email", "Please enter a valid email address.");
            return null;
        }

        try
        {
            var addr = new MailAddress(email);
            if (!string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase) || !email.Contains('.'))
            {
                AddError(errors, "email", "Please enter a valid email address.");
                return null;
            }
            return email;
        }
        catch
        {
            AddError(errors, "email", "Please enter a valid email address.");
            return null;
        }
    }

    private static void ValidateStrongPassword(string? password, string fieldName, Dictionary<string, List<string>> errors)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8)
        {
            AddError(errors, fieldName, "Password must be at least 8 characters long.");
        }
        if (password is not null && password.Length > 128)
        {
            AddError(errors, fieldName, "Password must be at most 128 characters long.");
        }
        if (password is null || !LowercaseRegex().IsMatch(password))
        {
            AddError(errors, fieldName, "Password must contain at least one lowercase letter.");
        }
        if (password is null || !UppercaseRegex().IsMatch(password))
        {
            AddError(errors, fieldName, "Password must contain at least one uppercase letter.");
        }
        if (password is null || !DigitRegex().IsMatch(password))
        {
            AddError(errors, fieldName, "Password must contain at least one number.");
        }
    }

    private static string? ValidateUsername(string? raw, Dictionary<string, List<string>> errors)
    {
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (value.Length < 3)
        {
            AddError(errors, "username", "Username must be at least 3 characters.");
        }
        if (value.Length > 30)
        {
            AddError(errors, "username", "Username must be at most 30 characters.");
        }
        if (!UsernameRegex().IsMatch(value))
        {
            AddError(errors, "username", "Username may only contain letters, numbers, underscores, and hyphens.");
        }
        return value;
    }

    private static string? ValidateOptionalUrl(string? raw, string fieldName, Dictionary<string, List<string>> errors)
    {
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            AddError(errors, fieldName, "Must be a valid URL starting with http:// or https://.");
            return null;
        }

        return value;
    }

    private static List<string>? ValidateSkills(List<string>? raw, Dictionary<string, List<string>> errors)
    {
        if (raw is null)
        {
            return null;
        }

        if (raw.Count > 20)
        {
            AddError(errors, "skills", "You may list up to 20 skills.");
            return null;
        }

        var cleaned = new List<string>(raw.Count);
        foreach (var item in raw)
        {
            var trimmed = item?.Trim() ?? string.Empty;
            if (trimmed.Length < 1 || trimmed.Length > 40)
            {
                AddError(errors, "skills", "Each skill must be between 1 and 40 characters.");
                return null;
            }
            cleaned.Add(trimmed);
        }

        return cleaned;
    }

    public static ValidationResult<ValidatedRegisterInput> ValidateRegister(RegisterRequest req)
    {
        var errors = new Dictionary<string, List<string>>();

        var email = ValidateEmail(req.Email, errors);
        ValidateStrongPassword(req.Password, "password", errors);

        var displayName = req.DisplayName?.Trim();
        var firstName = req.FirstName?.Trim();
        var lastName = req.LastName?.Trim();

        if (!string.IsNullOrEmpty(displayName))
        {
            if (displayName.Length < 2)
                AddError(errors, "displayName", "Display name must be at least 2 characters.");
            if (displayName.Length > 80)
                AddError(errors, "displayName", "Display name must be at most 80 characters.");
        }
        else if (!string.IsNullOrEmpty(firstName) && !string.IsNullOrEmpty(lastName))
        {
            if (firstName.Length > 40)
                AddError(errors, "firstName", "First name must be at most 40 characters.");
            if (lastName.Length > 40)
                AddError(errors, "lastName", "Last name must be at most 40 characters.");
            displayName = $"{firstName} {lastName}".Trim();
        }
        else
        {
            AddError(errors, "displayName", "Provide either displayName or both firstName and lastName.");
        }

        var username = req.Username is not null ? ValidateUsername(req.Username, errors) : null;

        var bio = req.Bio?.Trim();
        if (bio is not null && bio.Length > 500)
            AddError(errors, "bio", "Bio must be at most 500 characters.");

        var experienceLevel = string.IsNullOrWhiteSpace(req.ExperienceLevel)
            ? ExperienceLevels.Student
            : req.ExperienceLevel.Trim();
        if (!ExperienceLevels.IsValid(experienceLevel))
            AddError(errors, "experienceLevel", $"Experience level must be one of: {string.Join(", ", ExperienceLevels.All)}.");

        var schoolOrOrg = req.SchoolOrOrganization?.Trim();
        if (schoolOrOrg is not null && schoolOrOrg.Length > 120)
            AddError(errors, "schoolOrOrganization", "School or organization must be at most 120 characters.");

        var githubUrl = ValidateOptionalUrl(req.GithubUrl, "githubUrl", errors);
        var portfolioUrl = ValidateOptionalUrl(req.PortfolioUrl, "portfolioUrl", errors);
        var skills = ValidateSkills(req.Skills, errors);

        if (errors.Count > 0)
            return ValidationResult<ValidatedRegisterInput>.Failure(errors);

        return ValidationResult<ValidatedRegisterInput>.Success(new ValidatedRegisterInput
        {
            Email = email!,
            Password = req.Password!,
            DisplayName = displayName!,
            Username = username,
            Bio = string.IsNullOrEmpty(bio) ? null : bio,
            ExperienceLevel = experienceLevel,
            SchoolOrOrganization = string.IsNullOrEmpty(schoolOrOrg) ? null : schoolOrOrg,
            GithubUrl = githubUrl,
            PortfolioUrl = portfolioUrl,
            Skills = skills
        });
    }

    public static ValidationResult<(string Email, string Password, bool RememberMe)> ValidateLogin(LoginRequest req)
    {
        var errors = new Dictionary<string, List<string>>();
        var email = ValidateEmail(req.Email, errors);

        if (string.IsNullOrEmpty(req.Password))
            AddError(errors, "password", "Password is required.");
        else if (req.Password.Length > 128)
            AddError(errors, "password", "Password must be at most 128 characters long.");

        if (errors.Count > 0)
            return ValidationResult<(string, string, bool)>.Failure(errors);

        return ValidationResult<(string, string, bool)>.Success((email!, req.Password!, req.RememberMe));
    }

    public static ValidationResult<(string Email, string? RedirectTo)> ValidateRequestPasswordReset(RequestPasswordResetRequest req)
    {
        var errors = new Dictionary<string, List<string>>();
        var email = ValidateEmail(req.Email, errors);

        string? redirectTo = null;
        if (req.RedirectTo is not null)
        {
            redirectTo = req.RedirectTo.Trim();
            if (redirectTo.Length == 0 || redirectTo.Length > 300)
                AddError(errors, "redirectTo", "Redirect URL must be between 1 and 300 characters.");
        }

        if (errors.Count > 0)
            return ValidationResult<(string, string?)>.Failure(errors);

        return ValidationResult<(string, string?)>.Success((email!, redirectTo));
    }

    public static ValidationResult<(string Token, string NewPassword)> ValidateConfirmPasswordReset(ConfirmPasswordResetRequest req)
    {
        var errors = new Dictionary<string, List<string>>();
        var token = req.Token?.Trim();
        if (string.IsNullOrEmpty(token))
            AddError(errors, "token", "Reset token is required.");

        ValidateStrongPassword(req.NewPassword, "newPassword", errors);

        if (errors.Count > 0)
            return ValidationResult<(string, string)>.Failure(errors);

        return ValidationResult<(string, string)>.Success((token!, req.NewPassword!));
    }

    public static ValidationResult<UpdateDeveloperProfileInput> ValidateProfilePatch(JsonElement root)
    {
        var errors = new Dictionary<string, List<string>>();

        if (root.ValueKind != JsonValueKind.Object)
        {
            AddError(errors, "body", "Request body must be a JSON object.");
            return ValidationResult<UpdateDeveloperProfileInput>.Failure(errors);
        }

        bool hasDisplayName = false;
        string? displayName = null;
        if (root.TryGetProperty("displayName", out var dnProp))
        {
            hasDisplayName = true;
            if (dnProp.ValueKind != JsonValueKind.String)
            {
                AddError(errors, "displayName", "Display name must be a string.");
            }
            else
            {
                displayName = dnProp.GetString()?.Trim();
                if (string.IsNullOrEmpty(displayName) || displayName.Length < 2 || displayName.Length > 80)
                    AddError(errors, "displayName", "Display name must be between 2 and 80 characters.");
            }
        }

        bool hasUsername = false;
        string? username = null;
        if (root.TryGetProperty("username", out var unProp))
        {
            hasUsername = true;
            if (unProp.ValueKind == JsonValueKind.Null)
            {
                username = null;
            }
            else if (unProp.ValueKind == JsonValueKind.String)
            {
                var raw = unProp.GetString();
                username = string.IsNullOrWhiteSpace(raw) ? null : ValidateUsername(raw, errors);
            }
            else
            {
                AddError(errors, "username", "Username must be a string or null.");
            }
        }

        bool hasBio = false;
        string? bio = null;
        if (root.TryGetProperty("bio", out var bioProp))
        {
            hasBio = true;
            if (bioProp.ValueKind == JsonValueKind.Null)
            {
                bio = null;
            }
            else if (bioProp.ValueKind == JsonValueKind.String)
            {
                bio = bioProp.GetString()?.Trim();
                if (bio is not null && bio.Length > 500)
                    AddError(errors, "bio", "Bio must be at most 500 characters.");
            }
            else
            {
                AddError(errors, "bio", "Bio must be a string or null.");
            }
        }

        bool hasExperienceLevel = false;
        string? experienceLevel = null;
        if (root.TryGetProperty("experienceLevel", out var expProp))
        {
            hasExperienceLevel = true;
            if (expProp.ValueKind != JsonValueKind.String || !ExperienceLevels.IsValid(expProp.GetString()))
            {
                AddError(errors, "experienceLevel", $"Experience level must be one of: {string.Join(", ", ExperienceLevels.All)}.");
            }
            else
            {
                experienceLevel = expProp.GetString();
            }
        }

        bool hasSchoolOrOrg = false;
        string? schoolOrOrg = null;
        if (root.TryGetProperty("schoolOrOrganization", out var orgProp))
        {
            hasSchoolOrOrg = true;
            if (orgProp.ValueKind == JsonValueKind.Null)
            {
                schoolOrOrg = null;
            }
            else if (orgProp.ValueKind == JsonValueKind.String)
            {
                schoolOrOrg = orgProp.GetString()?.Trim();
                if (schoolOrOrg is not null && schoolOrOrg.Length > 120)
                    AddError(errors, "schoolOrOrganization", "School or organization must be at most 120 characters.");
            }
            else
            {
                AddError(errors, "schoolOrOrganization", "School or organization must be a string or null.");
            }
        }

        bool hasGithubUrl = false;
        string? githubUrl = null;
        if (root.TryGetProperty("githubUrl", out var ghProp))
        {
            hasGithubUrl = true;
            if (ghProp.ValueKind == JsonValueKind.Null)
                githubUrl = null;
            else if (ghProp.ValueKind == JsonValueKind.String)
                githubUrl = ValidateOptionalUrl(ghProp.GetString(), "githubUrl", errors);
            else
                AddError(errors, "githubUrl", "GitHub URL must be a string or null.");
        }

        bool hasPortfolioUrl = false;
        string? portfolioUrl = null;
        if (root.TryGetProperty("portfolioUrl", out var pfProp))
        {
            hasPortfolioUrl = true;
            if (pfProp.ValueKind == JsonValueKind.Null)
                portfolioUrl = null;
            else if (pfProp.ValueKind == JsonValueKind.String)
                portfolioUrl = ValidateOptionalUrl(pfProp.GetString(), "portfolioUrl", errors);
            else
                AddError(errors, "portfolioUrl", "Portfolio URL must be a string or null.");
        }

        bool hasSkills = false;
        List<string>? skills = null;
        if (root.TryGetProperty("skills", out var skProp))
        {
            hasSkills = true;
            if (skProp.ValueKind != JsonValueKind.Array)
            {
                AddError(errors, "skills", "Skills must be an array of strings.");
            }
            else
            {
                var rawList = new List<string>();
                foreach (var el in skProp.EnumerateArray())
                {
                    if (el.ValueKind != JsonValueKind.String)
                    {
                        AddError(errors, "skills", "Each skill must be a string.");
                        break;
                    }
                    rawList.Add(el.GetString() ?? string.Empty);
                }
                if (!errors.ContainsKey("skills"))
                    skills = ValidateSkills(rawList, errors);
            }
        }

        var input = new UpdateDeveloperProfileInput
        {
            HasDisplayName = hasDisplayName,
            DisplayName = displayName,
            HasUsername = hasUsername,
            Username = username,
            HasBio = hasBio,
            Bio = bio,
            HasExperienceLevel = hasExperienceLevel,
            ExperienceLevel = experienceLevel,
            HasSchoolOrOrganization = hasSchoolOrOrg,
            SchoolOrOrganization = schoolOrOrg,
            HasGithubUrl = hasGithubUrl,
            GithubUrl = githubUrl,
            HasPortfolioUrl = hasPortfolioUrl,
            PortfolioUrl = portfolioUrl,
            HasSkills = hasSkills,
            Skills = skills
        };

        if (!input.HasAnyField)
        {
            AddError(errors, "body", "At least one profile field must be provided to update.");
        }

        if (errors.Count > 0)
            return ValidationResult<UpdateDeveloperProfileInput>.Failure(errors);

        return ValidationResult<UpdateDeveloperProfileInput>.Success(input);
    }
}
