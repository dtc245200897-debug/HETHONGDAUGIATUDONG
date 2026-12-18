namespace Auction.API.Dtos;

public sealed record EduSubmitSubmissionResponse(
    string Id,
    string Title,
    string Status,
    decimal? Score,
    string? Feedback,
    DateTimeOffset SubmittedAt,
    EduSubmitStudentResponse Student,
    EduSubmitAssignmentResponse Assignment,
    IReadOnlyList<EduSubmitAttachmentResponse> Attachments);

public sealed record EduSubmitStudentResponse(
    string Id,
    string Name,
    string Email);

public sealed record EduSubmitAssignmentResponse(
    string Id,
    string Title,
    DateTimeOffset DueAt,
    EduSubmitCourseResponse Course);

public sealed record EduSubmitCourseResponse(
    string Id,
    string Name,
    string Code);

public sealed record EduSubmitAttachmentResponse(
    string Id,
    string FileName,
    string FileUrl,
    string MimeType,
    long SizeBytes);
