using System.ComponentModel.DataAnnotations;
using devex.Controllers;
using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace devex.Tests;

[TestFixture]
public sealed class ProfileControllerTests
{
    private FakeDeveloperProfileService _profileService = null!;
    private ProfileController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _profileService = new FakeDeveloperProfileService();
        _controller = new ProfileController(_profileService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            },
            TempData = new TempDataDictionary(new DefaultHttpContext(), new InMemoryTempDataProvider())
        };
    }

    [TearDown]
    public void TearDown()
    {
        _controller.Dispose();
    }

    private static AuthenticatedContext CreateAuthContext(string userId = "11111111-1111-1111-1111-111111111111") => new()
    {
        User = new AuthUser
        {
            Id = userId,
            Email = "alex@example.com",
            Name = "Alex Rivera",
            EmailVerified = true
        },
        Session = new AuthSession
        {
            Id = "sess_1",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(1).ToString("O")
        },
        Profile = new DeveloperProfile
        {
            UserId = userId,
            Role = UserRoles.Learner,
            DisplayName = "Alex Rivera",
            Username = "alex_dev",
            Bio = "Backend learner",
            ExperienceLevel = ExperienceLevels.Student,
            SchoolOrOrganization = "DevEx U",
            GithubUrl = "https://github.com/alex",
            PortfolioUrl = "https://alex.dev",
            Skills = ["C#", ".NET"],
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow.AddMonths(-2).ToString("O"),
            UpdatedAt = DateTimeOffset.UtcNow.ToString("O")
        }
    };

    private void Authenticate(AuthenticatedContext auth)
    {
        _controller.HttpContext.Items[RequireAuthAttribute.AuthenticatedContextItemKey] = auth;
    }

    [Test]
    public void Index_WhenUnauthenticated_RedirectsToSignIn()
    {
        // Act
        var result = _controller.Index();

        // Assert
        var redirect = result as RedirectResult;
        Assert.That(redirect, Is.Not.Null);
        Assert.That(redirect!.Url, Is.EqualTo("/auth/sign-in?returnUrl=%2Fprofile"));
    }

    [Test]
    public void Index_WhenAuthenticated_ReturnsViewWithFormAndTempDataStatus()
    {
        // Arrange
        var auth = CreateAuthContext();
        Authenticate(auth);
        _controller.TempData["ProfileStatus"] = "Profile saved.";

        // Act
        var result = _controller.Index();

        // Assert
        var view = result as ViewResult;
        Assert.That(view, Is.Not.Null);
        var model = view!.Model as ProfilePageViewModel;
        Assert.That(model, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(model!.StatusMessage, Is.EqualTo("Profile saved."));
            Assert.That(model.Form.DisplayName, Is.EqualTo("Alex Rivera"));
            Assert.That(model.Form.Username, Is.EqualTo("alex_dev"));
            Assert.That(model.Form.Skills, Is.EqualTo(new[] { "C#", ".NET" }));
        });
    }

    [Test]
    public async Task Update_WithValidForm_PersistsUpdatesAndRedirectsUsingPrg()
    {
        // Arrange
        var auth = CreateAuthContext();
        Authenticate(auth);
        var form = new ProfileEditViewModel
        {
            DisplayName = "  Alex Updated  ",
            Username = "  alex_new ",
            Bio = "  Building clean C# APIs. ",
            ExperienceLevel = ExperienceLevels.JuniorDeveloper,
            SchoolOrOrganization = "   ",
            GithubUrl = "https://github.com/alex-new",
            PortfolioUrl = ""
        };

        // Act
        var result = await _controller.Update(form);

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.That(redirect, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(redirect!.ActionName, Is.EqualTo(nameof(ProfileController.Index)));
            Assert.That(_controller.TempData["ProfileStatus"], Is.EqualTo("Profile saved."));
            Assert.That(_profileService.UpdateCalls, Is.EqualTo(1));
            Assert.That(_profileService.LastUpdatedUserId, Is.EqualTo(auth.User.Id));
            Assert.That(_profileService.LastUpdate!.DisplayName, Is.EqualTo("Alex Updated"));
            Assert.That(_profileService.LastUpdate.Username, Is.EqualTo("alex_new"));
            Assert.That(_profileService.LastUpdate.Bio, Is.EqualTo("Building clean C# APIs."));
            Assert.That(_profileService.LastUpdate.SchoolOrOrganization, Is.Null);
            Assert.That(_profileService.LastUpdate.PortfolioUrl, Is.Null);
        });
    }

    [Test]
    public async Task Update_WhenModelStateInvalid_ReturnsViewWithoutPersisting()
    {
        // Arrange
        Authenticate(CreateAuthContext());
        _controller.ModelState.AddModelError("Form.DisplayName", "Display name is required.");
        var form = new ProfileEditViewModel
        {
            DisplayName = "",
            ExperienceLevel = ExperienceLevels.Student
        };

        // Act
        var result = await _controller.Update(form);

        // Assert
        var view = result as ViewResult;
        Assert.That(view, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(view!.ViewName, Is.EqualTo(nameof(ProfileController.Index)));
            Assert.That(_profileService.UpdateCalls, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Update_WhenUsernameTaken_AddsModelErrorAndDoesNotPersist()
    {
        // Arrange
        Authenticate(CreateAuthContext());
        _profileService.UsernameAvailable = false;
        var form = new ProfileEditViewModel
        {
            DisplayName = "Alex Rivera",
            Username = "taken_handle",
            ExperienceLevel = ExperienceLevels.Student
        };

        // Act
        var result = await _controller.Update(form);

        // Assert
        var view = result as ViewResult;
        Assert.That(view, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(_controller.ModelState.ContainsKey("Form.Username"), Is.True);
            Assert.That(_profileService.UpdateCalls, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Update_WhenExperienceLevelInvalid_AddsModelErrorAndDoesNotPersist()
    {
        // Arrange
        Authenticate(CreateAuthContext());
        var form = new ProfileEditViewModel
        {
            DisplayName = "Alex Rivera",
            ExperienceLevel = "invalid_level"
        };

        // Act
        var result = await _controller.Update(form);

        // Assert
        var view = result as ViewResult;
        Assert.That(view, Is.Not.Null);
        var model = view!.Model as ProfilePageViewModel;
        Assert.Multiple(() =>
        {
            Assert.That(_controller.ModelState.ContainsKey("Form.ExperienceLevel"), Is.True);
            Assert.That(_profileService.UpdateCalls, Is.EqualTo(0));
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.Form.Skills, Is.EqualTo(new[] { "C#", ".NET" }));
        });
    }

    [Test]
    public void ProfileEditViewModel_DataAnnotations_FlagsInvalidFieldsAndAcceptsValidInput()
    {
        // Arrange
        var invalid = new ProfileEditViewModel
        {
            DisplayName = "A",
            Username = "bad user!",
            GithubUrl = "not-a-url",
            ExperienceLevel = ExperienceLevels.Student
        };
        var valid = new ProfileEditViewModel
        {
            DisplayName = "Alex Rivera",
            Username = "alex_dev-1",
            GithubUrl = "https://github.com/alex",
            ExperienceLevel = ExperienceLevels.Student
        };

        var invalidResults = new List<ValidationResult>();
        var validResults = new List<ValidationResult>();

        // Act
        var isInvalidModelOk = Validator.TryValidateObject(invalid, new ValidationContext(invalid), invalidResults, validateAllProperties: true);
        var isValidModelOk = Validator.TryValidateObject(valid, new ValidationContext(valid), validResults, validateAllProperties: true);

        // Assert
        var memberNames = invalidResults.SelectMany(r => r.MemberNames).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(isInvalidModelOk, Is.False);
            Assert.That(memberNames, Contains.Item(nameof(ProfileEditViewModel.DisplayName)));
            Assert.That(memberNames, Contains.Item(nameof(ProfileEditViewModel.Username)));
            Assert.That(memberNames, Contains.Item(nameof(ProfileEditViewModel.GithubUrl)));
            Assert.That(isValidModelOk, Is.True);
            Assert.That(validResults, Is.Empty);
        });
    }

    [Test]
    public void RegisterRequest_DataAnnotations_RejectsMalformedEmailAndShortPassword()
    {
        // Arrange
        var request = new RegisterRequest
        {
            Email = "not-an-email",
            Password = "short"
        };
        var results = new List<ValidationResult>();

        // Act
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        // Assert
        var members = results.SelectMany(r => r.MemberNames).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(isValid, Is.False);
            Assert.That(members, Contains.Item(nameof(RegisterRequest.Email)));
            Assert.That(members, Contains.Item(nameof(RegisterRequest.Password)));
        });
    }

    private sealed class FakeDeveloperProfileService : IDeveloperProfileService
    {
        public bool UsernameAvailable { get; set; } = true;
        public int UpdateCalls { get; private set; }
        public string? LastUpdatedUserId { get; private set; }
        public UpdateDeveloperProfileInput? LastUpdate { get; private set; }

        public Task<bool> IsUsernameAvailableAsync(string username, string? excludeUserId = null, CancellationToken ct = default) =>
            Task.FromResult(UsernameAvailable);

        public Task<DeveloperProfile> CreateDeveloperProfileAsync(CreateDeveloperProfileInput input, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<DeveloperProfile?> GetDeveloperProfileAsync(string userId, CancellationToken ct = default) =>
            Task.FromResult<DeveloperProfile?>(null);

        public Task<DeveloperProfile?> UpdateDeveloperProfileAsync(string userId, UpdateDeveloperProfileInput updates, CancellationToken ct = default)
        {
            UpdateCalls++;
            LastUpdatedUserId = userId;
            LastUpdate = updates;
            return Task.FromResult<DeveloperProfile?>(null);
        }

        public Task<bool> DeleteDeveloperProfileAsync(string userId, CancellationToken ct = default) =>
            Task.FromResult(true);
    }

    private sealed class InMemoryTempDataProvider : ITempDataProvider
    {
        private IDictionary<string, object> _store = new Dictionary<string, object>();

        public IDictionary<string, object> LoadTempData(HttpContext context) =>
            new Dictionary<string, object>(_store);

        public void SaveTempData(HttpContext context, IDictionary<string, object> values) =>
            _store = new Dictionary<string, object>(values);
    }
}
