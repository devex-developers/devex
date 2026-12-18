namespace devex.Data.Entities;

public enum UserRole
{
    Learner,
    ContentCreator,
    Admin
}

public enum ExperienceLevel
{
    Student,
    FreshGraduate,
    CareerShifter,
    JuniorDeveloper
}

public enum DifficultyLevel
{
    Beginner,
    Intermediate,
    Advanced
}

public enum ScenarioSource
{
    BuiltIn,
    Community
}

public enum EnrollmentStatus
{
    Active,
    Paused,
    Completed,
    Dropped
}

public static class PostgresEnumMappings
{
    public static UserRole ParseUserRole(string? value) => value switch
    {
        "content_creator" => UserRole.ContentCreator,
        "admin" => UserRole.Admin,
        _ => UserRole.Learner
    };

    public static string ToDbString(this UserRole role) => role switch
    {
        UserRole.ContentCreator => "content_creator",
        UserRole.Admin => "admin",
        _ => "learner"
    };

    public static ExperienceLevel ParseExperienceLevel(string? value) => value switch
    {
        "fresh_graduate" => ExperienceLevel.FreshGraduate,
        "career_shifter" => ExperienceLevel.CareerShifter,
        "junior_developer" => ExperienceLevel.JuniorDeveloper,
        _ => ExperienceLevel.Student
    };

    public static string ToDbString(this ExperienceLevel level) => level switch
    {
        ExperienceLevel.FreshGraduate => "fresh_graduate",
        ExperienceLevel.CareerShifter => "career_shifter",
        ExperienceLevel.JuniorDeveloper => "junior_developer",
        _ => "student"
    };

    public static DifficultyLevel ParseDifficultyLevel(string? value) => value switch
    {
        "intermediate" => DifficultyLevel.Intermediate,
        "advanced" => DifficultyLevel.Advanced,
        _ => DifficultyLevel.Beginner
    };

    public static string ToDbString(this DifficultyLevel level) => level switch
    {
        DifficultyLevel.Intermediate => "intermediate",
        DifficultyLevel.Advanced => "advanced",
        _ => "beginner"
    };

    public static ScenarioSource ParseScenarioSource(string? value) => value switch
    {
        "community" => ScenarioSource.Community,
        _ => ScenarioSource.BuiltIn
    };

    public static string ToDbString(this ScenarioSource source) => source switch
    {
        ScenarioSource.Community => "community",
        _ => "built_in"
    };

    public static EnrollmentStatus ParseEnrollmentStatus(string? value) => value switch
    {
        "paused" => EnrollmentStatus.Paused,
        "completed" => EnrollmentStatus.Completed,
        "dropped" => EnrollmentStatus.Dropped,
        _ => EnrollmentStatus.Active
    };

    public static string ToDbString(this EnrollmentStatus status) => status switch
    {
        EnrollmentStatus.Paused => "paused",
        EnrollmentStatus.Completed => "completed",
        EnrollmentStatus.Dropped => "dropped",
        _ => "active"
    };
}
