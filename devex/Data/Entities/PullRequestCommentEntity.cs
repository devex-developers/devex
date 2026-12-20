namespace devex.Data.Entities;

public sealed class PullRequestCommentEntity
{
    public Guid Id { get; set; }
    public Guid PullRequestId { get; set; }
    public Guid? SubmissionId { get; set; }
    public Guid? ParentCommentId { get; set; }
    public string AuthorRole { get; set; } = PullRequestConstants.AuthorRoles.TechLead;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorTitle { get; set; } = string.Empty;
    public string CommentKind { get; set; } = PullRequestConstants.CommentKinds.Inline;
    public string? Verdict { get; set; }
    public string? Severity { get; set; }
    public string? FilePath { get; set; }
    public int? LineNumber { get; set; }
    public string? CodeSnippet { get; set; }
    public string Body { get; set; } = string.Empty;
    public bool IsResolved { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public SimulatedPullRequestEntity? PullRequest { get; set; }
    public TaskSubmissionEntity? Submission { get; set; }
    public PullRequestCommentEntity? ParentComment { get; set; }
}
