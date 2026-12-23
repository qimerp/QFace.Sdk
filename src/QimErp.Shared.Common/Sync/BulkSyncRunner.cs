using QimErp.Shared.Common.Services.Workflow;
using Temporalio.Exceptions;

namespace QimErp.Shared.Common.Sync;

public static class BulkSyncRunner
{
    private const string IntegrityConstraintClass = "23";
    private const string ConnectionExceptionClass = "08";
    private const char IndexNameSeparator = '_';
    private const string CodeIndexColumn = "Code";
    private const string EmailIndexColumnPart = "Email";

    private static readonly HashSet<string> TransientSqlStates = new(StringComparer.Ordinal)
    {
        PostgresErrorCodes.SerializationFailure,
        PostgresErrorCodes.DeadlockDetected,
        PostgresErrorCodes.TooManyConnections,
        PostgresErrorCodes.AdminShutdown,
        PostgresErrorCodes.CrashShutdown,
        PostgresErrorCodes.CannotConnectNow,
    };

    /// <summary>Each handler owns its SaveChangesAsync; a failed row clears <paramref name="db"/>'s change tracker, so handlers must not rely on entities tracked by earlier rows.</summary>
    public static async Task<BulkSyncResult> RunAsync<T>(
        IReadOnlyList<T> items,
        Func<T, Guid> idOf,
        Func<T, CancellationToken, Task<BulkSyncItemOutcome>> handler,
        DbContext? db,
        ILogger logger,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(idOf);
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(logger);

        var result = new BulkSyncResult();

        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            var id = idOf(item);

            try
            {
                var outcome = await handler(item, ct);
                if (outcome is BulkSyncItemOutcome.SkippedOutcome skipped)
                    result.Skipped.Add(new BulkSyncItemFailure(id, skipped.Reason, false));
                else
                    result.Processed++;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                db?.ChangeTracker.Clear();
                var (reason, retryable) = Classify(ex);
                result.Failed.Add(new BulkSyncItemFailure(id, reason, retryable));
                logger.LogWarning(
                    "Bulk sync row {RowId} failed as {Reason} (retryable {Retryable}): {ExceptionType}: {ExceptionMessage}",
                    id, reason, retryable, ex.GetType().Name, ex.Message);
            }
        }

        return result;
    }

    public static (string Reason, bool Retryable) Classify(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        switch (ex)
        {
            case BulkSyncItemException item:
                return (item.Reason, item.Retryable);

            case ApplicationFailureException failure:
                return (ReasonFromErrorType(failure.ErrorType), !failure.NonRetryable);

            case DbUpdateException { InnerException: PostgresException postgres }
                when postgres.SqlState.StartsWith(IntegrityConstraintClass, StringComparison.Ordinal):
                return ClassifyIntegrityViolation(postgres);
        }

        if (HasTransientCause(ex))
            return (BulkSyncReasons.Transient, true);

        switch (ex)
        {
            case ArgumentException:
            case ValidationException:
            case System.ComponentModel.DataAnnotations.ValidationException:
            case InvalidOperationException:
            case WorkflowTriggerConditionException:
                return (BulkSyncReasons.Validation, false);

            case DbUpdateConcurrencyException:
            case HttpRequestException:
                return (BulkSyncReasons.Transient, true);

            default:
                return (BulkSyncReasons.Unexpected, true);
        }
    }

    private static (string Reason, bool Retryable) ClassifyIntegrityViolation(PostgresException postgres)
    {
        if (postgres.SqlState != PostgresErrorCodes.UniqueViolation)
            return (BulkSyncReasons.Validation, false);

        return IsIdentityIndex(postgres.ConstraintName)
            ? (BulkSyncReasons.IdentityConflict, false)
            : (BulkSyncReasons.Transient, true);
    }

    // Relies on EF index naming ({Prefix}_{Table}_{Column}...): renaming an Email/Code index changes its classification.
    private static bool IsIdentityIndex(string? constraintName) =>
        !string.IsNullOrEmpty(constraintName)
        && constraintName.Split(IndexNameSeparator).Skip(2).Any(column =>
            column.Equals(CodeIndexColumn, StringComparison.OrdinalIgnoreCase)
            || column.Contains(EmailIndexColumnPart, StringComparison.OrdinalIgnoreCase));

    private static bool HasTransientCause(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case TimeoutException:
                case NpgsqlException { IsTransient: true }:
                case PostgresException postgres when IsTransientSqlState(postgres.SqlState):
                    return true;
            }
        }

        return false;
    }

    private static bool IsTransientSqlState(string sqlState) =>
        TransientSqlStates.Contains(sqlState)
        || sqlState.StartsWith(ConnectionExceptionClass, StringComparison.Ordinal);

    private static string ReasonFromErrorType(string? errorType) =>
        errorType switch
        {
            InstallErrorTypes.TenantMismatch or InstallErrorTypes.TenantScopeMismatch => BulkSyncReasons.TenantMismatch,
            InstallErrorTypes.UnknownAction => BulkSyncReasons.UnknownAction,
            InstallErrorTypes.UnsupportedCountry => BulkSyncReasons.UnsupportedCountry,
            _ when BulkSyncReasons.IsKnown(errorType) => errorType!,
            _ => BulkSyncReasons.Unexpected,
        };
}
