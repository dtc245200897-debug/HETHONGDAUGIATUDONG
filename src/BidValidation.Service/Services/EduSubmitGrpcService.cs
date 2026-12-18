using Auction.Contracts.EduSubmit.V1;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;

namespace BidValidation.Service.Services;

public sealed class EduSubmitGrpcService : EduSubmit.EduSubmitBase
{
    private readonly ILogger<EduSubmitGrpcService> logger;

    public EduSubmitGrpcService(ILogger<EduSubmitGrpcService> logger)
    {
        this.logger = logger;
    }

    public override Task<SubmissionReply> GetSubmission(
        GetSubmissionRequest request,
        ServerCallContext context)
    {
        logger.LogInformation(
            "Received EduSubmit gRPC request for submission {SubmissionId}.",
            request.SubmissionId);

        if (!string.Equals(request.SubmissionId, "sub-001", StringComparison.OrdinalIgnoreCase))
        {
            throw new RpcException(new Status(
                StatusCode.NotFound,
                $"Submission '{request.SubmissionId}' was not found."));
        }

        var submittedAt = new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.FromHours(7));
        var dueAt = new DateTimeOffset(2026, 12, 10, 23, 59, 0, TimeSpan.FromHours(7));

        return Task.FromResult(new SubmissionReply
        {
            Id = "sub-001",
            Title = "Đồ án REST và GraphQL",
            Status = "Returned",
            Score = 9.2,
            Feedback = "Bài nộp rõ ràng, cần bổ sung kiểm thử lỗi.",
            SubmittedAt = Timestamp.FromDateTimeOffset(submittedAt),
            Student = new StudentReply
            {
                Id = "stu-001",
                Name = "Nguyễn Văn An",
                Email = "an.nguyen@edu.local"
            },
            Assignment = new AssignmentReply
            {
                Id = "asg-001",
                Title = "Xây dựng API mini system",
                DueAt = Timestamp.FromDateTimeOffset(dueAt),
                Course = new CourseReply
                {
                    Id = "course-001",
                    Name = "Lập trình Web nâng cao",
                    Code = "WEB301"
                }
            },
            Attachments =
            {
                new AttachmentReply
                {
                    Id = "att-001",
                    FileName = "rest-api-report.pdf",
                    FileUrl = "https://files.edu.local/sub-001/report.pdf",
                    MimeType = "application/pdf",
                    SizeBytes = 1_245_000
                },
                new AttachmentReply
                {
                    Id = "att-002",
                    FileName = "source-code.zip",
                    FileUrl = "https://files.edu.local/sub-001/source.zip",
                    MimeType = "application/zip",
                    SizeBytes = 4_800_000
                }
            }
        });
    }
}
