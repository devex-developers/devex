using System.Text.Json;
using devex.Models;

namespace devex.Tests;

[TestFixture]
public sealed class AuthValidationTests
{
    private static RegisterRequest CreateValidRegisterRequest() => new()
    {
        Email = "  Learner.One@Example.COM ",
        Password = "Password1",
        DisplayName = "  Alex Rivera  ",
        Username = "alex_dev-1",
        Bio = "  Aspiring backend engineer. ",
        ExperienceLevel = ExperienceLevels.FreshGraduate,
        SchoolOrOrganization = "  DevEx University ",
        GithubUrl = "https://github.com/alex-dev",
        PortfolioUrl = "http://alex.example.com",
        Skills = [" C# ", "ASP.NET Core"]
    };

    [Test]
    public void ValidateRegister_WithValidFullPayload_NormalizesAndSucceeds()
    {
        var result = AuthValidation.ValidateRegister(CreateValidRegisterRequest());

        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Data, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result.Data!.Email, Is.EqualTo("learner.one@example.com"));
            Assert.That(result.Data.DisplayName, Is.EqualTo("Alex Rivera"));
            Assert.That(result.Data.Username, Is.EqualTo("alex_dev-1"));
            Assert.That(result.Data.Bio, Is.EqualTo("Aspiring backend engineer."));
            Assert.That(result.Data.ExperienceLevel, Is.EqualTo(ExperienceLevels.FreshGraduate));
            Assert.That(result.Data.SchoolOrOrganization, Is.EqualTo("DevEx University"));
            Assert.That(result.Data.GithubUrl, Is.EqualTo("https://github.com/alex-dev"));
            Assert.That(result.Data.PortfolioUrl, Is.EqualTo("http://alex.example.com"));
            Assert.That(result.Data.Skills, Is.EqualTo(new[] { "C#", "ASP.NET Core" }));
        });
    }

    [Test]
    public void ValidateRegister_WithFirstAndLastNameAndDefaults_BuildsDisplayNameAndDefaultsExperienceLevel()
    {
        var req = new RegisterRequest
        {
            Email = "user@example.com",
            Password = "Password1",
            FirstName = "  Jane ",
            LastName = " Doe  ",
            Bio = "   ",
            SchoolOrOrganization = "  "
        };

        var result = AuthValidation.ValidateRegister(req);

        Assert.That(result.IsValid, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(result.Data!.DisplayName, Is.EqualTo("Jane Doe"));
            Assert.That(result.Data.ExperienceLevel, Is.EqualTo(ExperienceLevels.Student));
            Assert.That(result.Data.Bio, Is.Null);
            Assert.That(result.Data.SchoolOrOrganization, Is.Null);
        });
    }

    [Test]
    public void ValidateRegister_WithoutDisplayNameOrBothNameParts_FailsOnDisplayName()
    {
        var req = new RegisterRequest
        {
            Email = "user@example.com",
            Password = "Password1",
            FirstName = "OnlyFirst"
        };

        var result = AuthValidation.ValidateRegister(req);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FieldErrors, Contains.Key("displayName"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("not-an-email")]
    [TestCase("user@localhost")]
    [TestCase("Alex <user@example.com>")]
    public void ValidateRegister_WithInvalidEmail_FailsOnEmail(string? email)
    {
        var req = CreateValidRegisterRequest();
        req.Email = email;

        var result = AuthValidation.ValidateRegister(req);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FieldErrors, Contains.Key("email"));
    }

    [TestCase("Short1A", "at least 8 characters")]
    [TestCase("alllowercase1", "uppercase")]
    [TestCase("ALLUPPERCASE1", "lowercase")]
    [TestCase("NoDigitsHere", "number")]
    public void ValidateRegister_WithWeakPassword_ReportsExpectedRule(string password, string expectedFragment)
    {
        var req = CreateValidRegisterRequest();
        req.Password = password;

        var result = AuthValidation.ValidateRegister(req);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FieldErrors, Contains.Key("password"));
        Assert.That(result.FieldErrors["password"], Has.Some.Contains(expectedFragment));
    }

    [Test]
    public void ValidateRegister_WithPasswordOver128Characters_FailsOnPassword()
    {
        var req = CreateValidRegisterRequest();
        req.Password = "Aa1" + new string('x', 126);

        var result = AuthValidation.ValidateRegister(req);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FieldErrors["password"], Has.Some.Contains("at most 128"));
    }

    [TestCase("ab")]
    [TestCase("this_username_is_definitely_over_thirty_chars")]
    [TestCase("bad.name!")]
    public void ValidateRegister_WithInvalidUsername_FailsOnUsername(string username)
    {
        var req = CreateValidRegisterRequest();
        req.Username = username;

        var result = AuthValidation.ValidateRegister(req);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FieldErrors, Contains.Key("username"));
    }

    [TestCase("ftp://github.com/user")]
    [TestCase("javascript:alert(1)")]
    [TestCase("github.com/user")]
    public void ValidateRegister_WithInvalidOptionalUrl_FailsOnUrlField(string invalidUrl)
    {
        var req = CreateValidRegisterRequest();
        req.GithubUrl = invalidUrl;

        var result = AuthValidation.ValidateRegister(req);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FieldErrors, Contains.Key("githubUrl"));
    }

    [Test]
    public void ValidateRegister_WithTooManyOrInvalidSkills_FailsOnSkills()
    {
        var tooMany = CreateValidRegisterRequest();
        tooMany.Skills = Enumerable.Range(1, 21).Select(i => $"Skill{i}").ToList();

        var emptyItem = CreateValidRegisterRequest();
        emptyItem.Skills = ["C#", "   "];

        var r1 = AuthValidation.ValidateRegister(tooMany);
        var r2 = AuthValidation.ValidateRegister(emptyItem);

        Assert.Multiple(() =>
        {
            Assert.That(r1.IsValid, Is.False);
            Assert.That(r1.FieldErrors, Contains.Key("skills"));
            Assert.That(r2.IsValid, Is.False);
            Assert.That(r2.FieldErrors, Contains.Key("skills"));
        });
    }

    [Test]
    public void ValidateRegister_WithUnknownExperienceLevel_FailsOnExperienceLevel()
    {
        var req = CreateValidRegisterRequest();
        req.ExperienceLevel = "principal_architect";

        var result = AuthValidation.ValidateRegister(req);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FieldErrors, Contains.Key("experienceLevel"));
    }

    [Test]
    public void ValidateLogin_WithValidCredentials_NormalizesEmailAndPreservesRememberMe()
    {
        var result = AuthValidation.ValidateLogin(new LoginRequest
        {
            Email = "  USER@Example.com ",
            Password = "any-non-empty-password",
            RememberMe = false
        });

        Assert.That(result.IsValid, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(result.Data.Email, Is.EqualTo("user@example.com"));
            Assert.That(result.Data.Password, Is.EqualTo("any-non-empty-password"));
            Assert.That(result.Data.RememberMe, Is.False);
        });
    }

    [Test]
    public void ValidateLogin_WithMissingPassword_FailsOnPassword()
    {
        var result = AuthValidation.ValidateLogin(new LoginRequest
        {
            Email = "user@example.com",
            Password = ""
        });

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.FieldErrors, Contains.Key("password"));
    }

    [Test]
    public void ValidateRequestPasswordReset_ValidatesEmailAndRedirectBounds()
    {
        var ok = AuthValidation.ValidateRequestPasswordReset(new RequestPasswordResetRequest
        {
            Email = "USER@example.com",
            RedirectTo = "  https://app.example.com/reset  "
        });

        var emptyRedirect = AuthValidation.ValidateRequestPasswordReset(new RequestPasswordResetRequest
        {
            Email = "user@example.com",
            RedirectTo = "   "
        });

        Assert.Multiple(() =>
        {
            Assert.That(ok.IsValid, Is.True);
            Assert.That(ok.Data.Email, Is.EqualTo("user@example.com"));
            Assert.That(ok.Data.RedirectTo, Is.EqualTo("https://app.example.com/reset"));
            Assert.That(emptyRedirect.IsValid, Is.False);
            Assert.That(emptyRedirect.FieldErrors, Contains.Key("redirectTo"));
        });
    }

    [Test]
    public void ValidateConfirmPasswordReset_RequiresTokenAndStrongPassword()
    {
        var invalid = AuthValidation.ValidateConfirmPasswordReset(new ConfirmPasswordResetRequest
        {
            Token = "   ",
            NewPassword = "weak"
        });

        var valid = AuthValidation.ValidateConfirmPasswordReset(new ConfirmPasswordResetRequest
        {
            Token = "  tok_12345  ",
            NewPassword = "NewPassword1"
        });

        Assert.Multiple(() =>
        {
            Assert.That(invalid.IsValid, Is.False);
            Assert.That(invalid.FieldErrors, Contains.Key("token"));
            Assert.That(invalid.FieldErrors, Contains.Key("newPassword"));
            Assert.That(valid.IsValid, Is.True);
            Assert.That(valid.Data.Token, Is.EqualTo("tok_12345"));
        });
    }

    [Test]
    public void ValidateProfilePatch_WithNonObjectOrEmptyObject_FailsOnBody()
    {
        using var arrayDoc = JsonDocument.Parse("[]");
        using var emptyObjDoc = JsonDocument.Parse("{}");

        var arrayResult = AuthValidation.ValidateProfilePatch(arrayDoc.RootElement);
        var emptyResult = AuthValidation.ValidateProfilePatch(emptyObjDoc.RootElement);

        Assert.Multiple(() =>
        {
            Assert.That(arrayResult.IsValid, Is.False);
            Assert.That(arrayResult.FieldErrors, Contains.Key("body"));
            Assert.That(emptyResult.IsValid, Is.False);
            Assert.That(emptyResult.FieldErrors, Contains.Key("body"));
        });
    }

    [Test]
    public void ValidateProfilePatch_WithPartialFieldsAndExplicitNulls_TracksProvidedFieldsOnly()
    {
        using var doc = JsonDocument.Parse("""
            {
              "displayName": "  Updated Name ",
              "username": null,
              "bio": null,
              "skills": ["C#", "NUnit"]
            }
            """);

        var result = AuthValidation.ValidateProfilePatch(doc.RootElement);

        Assert.That(result.IsValid, Is.True);
        var data = result.Data!;
        Assert.Multiple(() =>
        {
            Assert.That(data.HasDisplayName, Is.True);
            Assert.That(data.DisplayName, Is.EqualTo("Updated Name"));
            Assert.That(data.HasUsername, Is.True);
            Assert.That(data.Username, Is.Null);
            Assert.That(data.HasBio, Is.True);
            Assert.That(data.Bio, Is.Null);
            Assert.That(data.HasSkills, Is.True);
            Assert.That(data.Skills, Is.EqualTo(new[] { "C#", "NUnit" }));
            Assert.That(data.HasExperienceLevel, Is.False);
            Assert.That(data.HasGithubUrl, Is.False);
            Assert.That(data.HasPortfolioUrl, Is.False);
            Assert.That(data.HasSchoolOrOrganization, Is.False);
        });
    }

    [Test]
    public void ValidateProfilePatch_WithInvalidFieldTypes_ReportsAllFieldErrors()
    {
        using var doc = JsonDocument.Parse("""
            {
              "displayName": 123,
              "experienceLevel": "unknown",
              "githubUrl": "ftp://invalid",
              "skills": ["C#", 42]
            }
            """);

        var result = AuthValidation.ValidateProfilePatch(doc.RootElement);

        Assert.That(result.IsValid, Is.False);
        Assert.Multiple(() =>
        {
            Assert.That(result.FieldErrors, Contains.Key("displayName"));
            Assert.That(result.FieldErrors, Contains.Key("experienceLevel"));
            Assert.That(result.FieldErrors, Contains.Key("githubUrl"));
            Assert.That(result.FieldErrors, Contains.Key("skills"));
        });
    }

    [TestCase(UserRoles.Learner, true)]
    [TestCase(UserRoles.ContentCreator, true)]
    [TestCase(UserRoles.Admin, true)]
    [TestCase("ADMIN", false)]
    [TestCase("guest", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void UserRoles_IsValid_MatchesExactKnownRoles(string? role, bool expected)
    {
        Assert.That(UserRoles.IsValid(role), Is.EqualTo(expected));
    }

    [TestCase(ExperienceLevels.Student, true)]
    [TestCase(ExperienceLevels.FreshGraduate, true)]
    [TestCase(ExperienceLevels.CareerShifter, true)]
    [TestCase(ExperienceLevels.JuniorDeveloper, true)]
    [TestCase("STUDENT", false)]
    [TestCase("senior", false)]
    [TestCase(null, false)]
    public void ExperienceLevels_IsValid_MatchesExactKnownLevels(string? level, bool expected)
    {
        Assert.That(ExperienceLevels.IsValid(level), Is.EqualTo(expected));
    }
}
