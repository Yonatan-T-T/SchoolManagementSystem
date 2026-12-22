using System.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace SMS.Application.Common.Exceptions;

/// <summary>How an exception is shown to the client and how loudly it is logged. Kept free of HTTP types so it can be tested.</summary>
public static class ExceptionPolicy
{
    public static (int Status, string Title, string Detail) Classify(Exception exception, bool includeDetail) => exception switch
        {
            ValidationException => (
                400,
                "Validation Error",
                "One or more validation failures occurred."),

            ForbiddenAccessException fae => (
                403,
                "Forbidden",
                fae.Message),

            FeatureUnavailableException fue => (
                404,
                "Not Available",
                fue.Message),

            ExamTimeExpiredException etee => (
                409,
                "Exam Time Expired",
                etee.Message),

            UnauthorizedAccessException uae => (
                401,
                "Unauthorized",
                uae.Message),

            SecurityException se => (
                401,
                "Security Violation",
                se.Message),

            ArgumentException ae => (
                400,
                "Bad Request",
                ae.Message),

            KeyNotFoundException knfe => (
                404,
                "Resource Not Found",
                knfe.Message),

            DbUpdateConcurrencyException => (
                409,
                "Concurrency Conflict",
                "The requested resource was modified by another transaction. Please reload and try again."),

            InvalidOperationException ioe => (
                409,
                "Business Rule Conflict",
                ioe.Message),

            DbUpdateException => (
                409,
                "Data Conflict",
                "The change could not be saved because it conflicts with existing data."),

            Exception ex when ex.GetType().Name.Contains("Npgsql") || ex is TimeoutException or System.Net.Sockets.SocketException or Microsoft.EntityFrameworkCore.Storage.RetryLimitExceededException => (
                503,
                "Service Unavailable",
                "The database is temporarily unreachable. Please try again shortly."),

            _ => (
                500,
                "Internal Server Error",
                includeDetail ? exception.ToString() : "An unexpected server error occurred. Please contact system support.")
        };

    /// <summary>
    /// Expected client errors (bad password, validation, not found, business-rule conflicts) are normal traffic: one line,
    /// no stack trace. Only server faults are errors, so they stand out. Rejected sign-ins and forbidden requests stay at
    /// Warning because they matter for security monitoring.
    /// </summary>
    public static LogLevel LevelFor(int status) => status switch
    {
        >= 500 => LogLevel.Error,
        401 or 403 => LogLevel.Warning,
        _ => LogLevel.Information,
    };
}
