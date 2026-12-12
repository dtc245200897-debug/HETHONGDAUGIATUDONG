using System.Collections.Concurrent;
using HotChocolate.Types;

namespace Auction.API.GraphQL;

public sealed class EduSubmitQuery
{
    private static readonly ConcurrentDictionary<string, Submission> Submissions =
        new(StringComparer.OrdinalIgnoreCase);

    static EduSubmitQuery()
    {
        Submissions["sub-001"] = new Submission
        {
            Id = "sub-001",
            Title = "Đồ án REST và GraphQL",
            Status = "Returned",
            Score = 9.2m,
            Feedback = "Bài nộp rõ ràng, cần bổ sung kiểm thử lỗi.",
            SubmittedAt = new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.FromHours(7)),
            Student = new Student
            {
                Id = "stu-001",
                Name = "Nguyễn Văn An",
                Email = "an.nguyen@edu.local"
            },
            Assignment = new Assignment
            {
                Id = "asg-001",
                Title = "Xây dựng API mini system",
                DueAt = new DateTimeOffset(2026, 12, 10, 23, 59, 0, TimeSpan.FromHours(7)),
                Course = new Course
                {
                    Id = "course-001",
                    Name = "Lập trình Web nâng cao",
                    Code = "WEB301"
                }
            },
            Attachments =
            [
                new Attachment
                {
                    Id = "att-001",
                    FileName = "rest-api-report.pdf",
                    FileUrl = "https://files.edu.local/sub-001/report.pdf",
                    MimeType = "application/pdf",
                    SizeBytes = 1_245_000
                },
                new Attachment
                {
                    Id = "att-002",
                    FileName = "source-code.zip",
                    FileUrl = "https://files.edu.local/sub-001/source.zip",
                    MimeType = "application/zip",
                    SizeBytes = 4_800_000
                }
            ]
        };
    }

    public Submission? Submission(
        [GraphQLType(typeof(NonNullType<IdType>))] string id)
    {
        return Submissions.TryGetValue(id, out var submission)
            ? submission
            : null;
    }
}

public sealed class Submission
{
    public string Id { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public decimal? Score { get; init; }
    public string? Feedback { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }
    public Student Student { get; init; } = new();
    public Assignment Assignment { get; init; } = new();
    public IReadOnlyList<Attachment> Attachments { get; init; } = [];
}

public sealed class Student
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
}

public sealed class Assignment
{
    public string Id { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public DateTimeOffset DueAt { get; init; }
    public Course Course { get; init; } = new();
}

public sealed class Course
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
}

public sealed class Attachment
{
    public string Id { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string FileUrl { get; init; } = string.Empty;
    public string MimeType { get; init; } = string.Empty;
    public int SizeBytes { get; init; }
}
