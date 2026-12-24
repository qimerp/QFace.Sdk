using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using QimErp.Shared.Common.Logging;
using QimErp.Shared.Common.Services.Workflow;

namespace QimErp.Shared.Common.ExceptionHandlers;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string ApprovalUnavailableRetryAfterSeconds = "5";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var endpoint = httpContext.GetEndpoint()?.DisplayName ?? httpContext.Request.Path.Value ?? "(unknown)";
        var tenantId = httpContext.User.FindFirst("tenantId")?.Value ?? httpContext.User.FindFirst("TenantId")?.Value;
        var anonymous = AnonymousRequests.IsAnonymous(httpContext);

        if (exception is ValidationException validationException)
        {
            logger.LogWarning(
                "Validation failure in {Endpoint} (TenantId={TenantId}) on {Properties}",
                endpoint, tenantId, string.Join(",", validationException.Errors.Select(e => e.PropertyName).Distinct()));

            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await httpContext.Response.WriteAsJsonAsync(new ValidationProblemDetails(
                validationException.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
            {
                Title = "Validation failed",
                Status = StatusCodes.Status400BadRequest,
                Instance = httpContext.Request.Path,
            }, cancellationToken);

            return true;
        }

        if (exception is DbUpdateConcurrencyException)
        {
            logger.LogWarning(
                anonymous ? AnonymousRequests.TypeOnly(exception) : exception,
                "Concurrent modification rejected in {Endpoint} (TenantId={TenantId})",
                endpoint, tenantId);

            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Title = "The record was changed by someone else",
                Detail = "Another user or request modified this record at the same time. Reload it and try again.",
                Status = StatusCodes.Status409Conflict,
                Instance = httpContext.Request.Path,
                Extensions = { ["code"] = "CONCURRENCY_CONFLICT" },
            }, cancellationToken);

            return true;
        }

        if (exception is WorkflowPresetCodeMismatchException presetMismatch)
        {
            logger.LogWarning(
                "Preset workflow code rejected in {Endpoint} (TenantId={TenantId}, Module={Module}, EntityType={EntityType})",
                endpoint, presetMismatch.TenantId, presetMismatch.Module, presetMismatch.EntityType);

            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Title = "Approval workflow does not match",
                Detail = presetMismatch.Message,
                Status = StatusCodes.Status409Conflict,
                Instance = httpContext.Request.Path,
            }, cancellationToken);

            return true;
        }

        if (exception is WorkflowCompanyMissingException companyMissing)
            return await WriteCompanyMissingAsync(httpContext, companyMissing, endpoint, cancellationToken);

        if (exception is WorkflowTriggerConditionException undecidable)
        {
            logger.LogWarning(
                "Approval rule could not be checked in {Endpoint} (TenantId={TenantId}, EntityType={EntityType}, DocumentIncomplete={DocumentIncomplete})",
                endpoint, undecidable.TenantId, undecidable.EntityType, undecidable.IsDocumentIncomplete);

            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Title = undecidable.IsDocumentIncomplete
                    ? "More details are needed for approval"
                    : "Approval settings need correcting",
                Detail = undecidable.Message,
                Status = StatusCodes.Status409Conflict,
                Instance = httpContext.Request.Path,
            }, cancellationToken);

            return true;
        }

        if (exception is WorkflowDocumentLockedException locked)
        {
            logger.LogWarning(
                "Change refused by approval status in {Endpoint} (TenantId={TenantId}, EntityType={EntityType}, Status={Status})",
                endpoint, locked.TenantId, locked.EntityType, locked.Status);

            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Title = "This record is locked by its approval",
                Status = StatusCodes.Status409Conflict,
                Detail = locked.Message
            }, cancellationToken);

            return true;
        }

        if (exception is WorkflowApprovalStateUnavailableException approvalUnavailable)
        {
            logger.LogWarning(
                "Approval state unavailable in {Endpoint} (TenantId={TenantId}, Module={Module}, EntityType={EntityType}, Operation={Operation})",
                endpoint, approvalUnavailable.TenantId, approvalUnavailable.Module, approvalUnavailable.EntityType, approvalUnavailable.Operation);

            httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            httpContext.Response.Headers.RetryAfter = ApprovalUnavailableRetryAfterSeconds;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Title = "Approval settings are temporarily unavailable",
                Detail = approvalUnavailable.Message,
                Status = StatusCodes.Status503ServiceUnavailable,
                Instance = httpContext.Request.Path,
            }, cancellationToken);

            return true;
        }

        logger.LogError(
            anonymous ? AnonymousRequests.TypeOnly(exception) : exception,
            "Unhandled exception in {Endpoint} (TenantId={TenantId})",
            endpoint, tenantId);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Title = "An unexpected error occurred",
            Detail = "The request could not be completed. Please try again later.",
            Status = StatusCodes.Status500InternalServerError,
            Instance = httpContext.Request.Path,
        }, cancellationToken);

        return true;
    }

    private async ValueTask<bool> WriteCompanyMissingAsync(
        HttpContext httpContext, WorkflowCompanyMissingException missing, string endpoint, CancellationToken cancellationToken)
    {
        logger.LogWarning(
            "Approval refused in {Endpoint}: the document has no company (TenantId={TenantId}, Module={Module}, EntityType={EntityType})",
            endpoint, missing.TenantId, missing.Module, missing.EntityType);

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Title = "This record has no company",
            Detail = missing.Message,
            Status = StatusCodes.Status409Conflict,
            Instance = httpContext.Request.Path,
        }, cancellationToken);

        return true;
    }
}
