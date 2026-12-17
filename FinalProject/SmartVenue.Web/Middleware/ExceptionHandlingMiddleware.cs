using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Exceptions;

namespace SmartVenue.Web.Middleware
{
    public sealed class ExceptionHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware> _logger;

        public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                // Client went away; nothing to write.
                context.Response.StatusCode = 499;
            }
            catch (Exception ex)
            {
                if (context.Response.HasStarted)
                {
                    _logger.LogError(ex, "Exception after the response started.");
                    throw;
                }
                await WriteProblemAsync(context, ex);
            }
        }

        private async Task WriteProblemAsync(HttpContext context, Exception ex)
        {
            var (status, title) = ex switch
            {
                AppValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
                BusinessRuleException => (StatusCodes.Status400BadRequest, "Business rule violated"),
                UnauthenticatedException => (StatusCodes.Status401Unauthorized, "Unauthenticated"),
                ForbiddenException => (StatusCodes.Status403Forbidden, "Forbidden"),
                NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
                ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
                DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Concurrent update"),
                _ => (StatusCodes.Status500InternalServerError, "Unexpected error")
            };

            if (status >= 500) _logger.LogError(ex, "Unhandled exception on {Path}", context.Request.Path);
            else _logger.LogInformation("Handled {Type} on {Path}: {Message}", ex.GetType().Name, context.Request.Path, ex.Message);

            var problem = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = status >= 500 ? "Something went wrong. Please try again later." : ex.Message,
                Instance = context.Request.Path
            };
            problem.Extensions["traceId"] = context.TraceIdentifier;
            if (ex is AppValidationException v) problem.Extensions["errors"] = v.Errors;
            if (ex is DbUpdateConcurrencyException)
                problem.Detail = "The data was changed by someone else. Please refresh and try again.";

            context.Response.Clear();
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
        }
    }
}
