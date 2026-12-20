namespace devex.Models;

public sealed record OpenOrUpdatePullRequestRequest(
    string? Title,
    string? Description,
    string? RevisionNote,
    IReadOnlyList<CodeFileInput>? Files);

public sealed record AddPullRequestCommentRequest(
    string? Body,
    Guid? ParentCommentId = null);

public sealed record PullRequestDiffLineDto(
    string Type,
    int? OldLine,
    int? NewLine,
    string Text);

public sealed record PullRequestFileDiffDto(
    string FilePath,
    int AddedLines,
    int RemovedLines,
    bool IsModified,
    IReadOnlyList<PullRequestDiffLineDto> Lines);

public sealed record PullRequestCommentDto(
    Guid Id,
    Guid? SubmissionId,
    Guid? ParentCommentId,
    string AuthorRole,
    string AuthorName,
    string AuthorTitle,
    string CommentKind,
    string? Verdict,
    string? Severity,
    string? FilePath,
    int? LineNumber,
    string? CodeSnippet,
    string Body,
    bool IsResolved,
    DateTimeOffset CreatedAt);

public sealed record PullRequestDetailDto(
    Guid Id,
    Guid ScenarioId,
    string ScenarioCode,
    int PrNumber,
    string SourceBranch,
    string TargetBranch,
    string Title,
    string? Description,
    string Status,
    int PushCount,
    Guid HeadSubmissionId,
    int HeadAttemptNumber,
    bool HeadCompiled,
    bool HeadTimedOut,
    bool HeadMemoryExceeded,
    int HeadPassedTests,
    int HeadTotalTests,
    int HeadScore,
    int XpReward,
    bool CanPush,
    bool CanMerge,
    int BlockingCommentCount,
    DateTimeOffset? MergedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<PullRequestFileDiffDto> FilesChanged,
    IReadOnlyList<PullRequestCommentDto> Comments);

public sealed record PullRequestWorkspaceStateResponse(
    bool HasPullRequest,
    string DefaultSourceBranch,
    string DefaultTitle,
    PullRequestDetailDto? PullRequest);

public sealed record PullRequestMutationResponse(
    PullRequestDetailDto PullRequest,
    TaskSubmissionHistoryResponse? SubmissionHistory,
    TeamUpdateNotificationDto? TeamUpdate = null);
