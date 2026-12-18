using Auction.API.Dtos;
using Auction.API.Exceptions;
using Auction.Contracts.EduSubmit.V1;
using Grpc.Core;
using Microsoft.AspNetCore.Mvc;

namespace Auction.API.Controllers;

[ApiController]
[Route("api/submissions")]
[Produces("application/json")]
public sealed class EduSubmitController(
    EduSubmit.EduSubmitClient eduSubmitClient,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet("{id}")]
    [ProducesResponseType<EduSubmitSubmissionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EduSubmitSubmissionResponse>> GetById(
        string id,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "Submission ID is required.");
        }

        try
        {
            var timeoutSeconds = configuration.GetValue(
                "Services:EduSubmit:TimeoutSeconds",
                5);
            var reply = await eduSubmitClient.GetSubmissionAsync(
                new GetSubmissionRequest { SubmissionId = id },
                deadline: DateTime.UtcNow.AddSeconds(timeoutSeconds),
                cancellationToken: cancellationToken);

            return Ok(new EduSubmitSubmissionResponse(
                reply.Id,
                reply.Title,
                reply.Status,
                reply.Score == 0 && string.IsNullOrWhiteSpace(reply.Feedback)
                    ? null
                    : (decimal)reply.Score,
                string.IsNullOrWhiteSpace(reply.Feedback) ? null : reply.Feedback,
                reply.SubmittedAt.ToDateTimeOffset(),
                new EduSubmitStudentResponse(
                    reply.Student.Id,
                    reply.Student.Name,
                    reply.Student.Email),
                new EduSubmitAssignmentResponse(
                    reply.Assignment.Id,
                    reply.Assignment.Title,
                    reply.Assignment.DueAt.ToDateTimeOffset(),
                    new EduSubmitCourseResponse(
                        reply.Assignment.Course.Id,
                        reply.Assignment.Course.Name,
                        reply.Assignment.Course.Code)),
                reply.Attachments.Select(attachment => new EduSubmitAttachmentResponse(
                    attachment.Id,
                    attachment.FileName,
                    attachment.FileUrl,
                    attachment.MimeType,
                    attachment.SizeBytes)).ToArray()));
        }
        catch (RpcException exception) when (exception.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                exception.Status.Detail);
        }
        catch (RpcException exception)
        {
            throw new DependencyUnavailableException(
                exception.StatusCode == Grpc.Core.StatusCode.DeadlineExceeded
                    ? "EduSubmit gRPC Service timed out."
                    : "EduSubmit gRPC Service is unavailable.",
                exception);
        }
    }
}
