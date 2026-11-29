namespace devex.Models;

public static class UserRoles
{
    public const string Learner = "learner";
    public const string ContentCreator = "content_creator";
    public const string Admin = "admin";

    public static readonly string[] All = [Learner, ContentCreator, Admin];

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && All.Contains(value, StringComparer.Ordinal);
}

public static class ExperienceLevels
{
    public const string Student = "student";
    public const string FreshGraduate = "fresh_graduate";
    public const string CareerShifter = "career_shifter";
    public const string JuniorDeveloper = "junior_developer";

    public static readonly string[] All =
    [
        Student,
        FreshGraduate,
        CareerShifter,
        JuniorDeveloper
    ];

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && All.Contains(value, StringComparer.Ordinal);
}
