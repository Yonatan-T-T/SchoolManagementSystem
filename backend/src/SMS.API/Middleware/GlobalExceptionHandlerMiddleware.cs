using System.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;

namespace SMS.API.Middleware;

public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionHandlerMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionHandlerMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            var (status, title, detail) = ExceptionPolicy.Classify(ex, _env.IsDevelopment());
            Log(context, ex, status, title);
            await WriteProblemAsync(context, ex, status, title, detail);
        }
    }

    private void Log(HttpContext context, Exception ex, int status, string title)
    {
        var route = $"{context.Request.Method} {context.Request.Path}";
        var level = ExceptionPolicy.LevelFor(status);
        if (level == LogLevel.Error)
            _logger.LogError(ex, "Unhandled exception during {Route}: {Message}", route, ex.Message);
        else
            _logger.Log(level, "{Status} {Title} on {Route}: {Message}", status, title, route, ex.Message);
    }

    private static async Task WriteProblemAsync(HttpContext context, Exception exception, int statusCode, string title, string detail)
    {
        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        if (exception is ValidationException ve)
        {
            problemDetails.Extensions["errors"] = ve.Errors;
        }

        await context.Response.WriteAsJsonAsync(problemDetails);
    }
}
