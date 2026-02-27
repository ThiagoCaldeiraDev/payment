using System.Net;
using System.Text.Json;
using PaymentSystem.PaymentApi.Infra.External.Models;
using MongoDB.Driver;

namespace PaymentSystem.PaymentApi.Middleware;

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    private const string CorrelationIdHeader = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context, IMongoDatabase mongoDatabase)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex, mongoDatabase);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception ex, IMongoDatabase mongoDatabase)
    {
        var correlationId = context.Request.Headers[CorrelationIdHeader].FirstOrDefault()
            ?? Guid.NewGuid().ToString();

        var (statusCode, message) = ex switch
        {
            Application.Exceptions.ValidationException validationEx => (HttpStatusCode.BadRequest, JsonSerializer.Serialize(validationEx.Errors)),
            Application.Exceptions.NotFoundException => (HttpStatusCode.NotFound, ex.Message),
            InvalidOperationException => (HttpStatusCode.UnprocessableEntity, ex.Message),
            ArgumentException => (HttpStatusCode.BadRequest, ex.Message),
            KeyNotFoundException => (HttpStatusCode.NotFound, ex.Message),
            UnauthorizedAccessException => (HttpStatusCode.Unauthorized, "Access denied"),
            _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred")
        };

        var exceptionLog = new ExceptionLog
        {
            CorrelationId = correlationId,
            ExceptionType = ex.GetType().FullName ?? ex.GetType().Name,
            Message = ex.Message,
            StackTrace = ex.StackTrace,
            InnerException = ex.InnerException?.Message,
            RequestMethod = context.Request.Method,
            RequestPath = context.Request.Path,
            QueryString = context.Request.QueryString.HasValue ? context.Request.QueryString.Value : null,
            StatusCode = (int)statusCode,
            OccurredAt = DateTime.UtcNow
        };

        try
        {
            var collection = mongoDatabase.GetCollection<ExceptionLog>("exception_logs");
            await collection.InsertOneAsync(exceptionLog);
        }
        catch (Exception mongoEx)
        {
            logger.LogError(mongoEx, "Failed to persist exception log to MongoDB. CorrelationId: {CorrelationId}", correlationId);
        }

        logger.LogError(ex,
            "Unhandled exception. Type: {ExceptionType}, StatusCode: {StatusCode}, Path: {Path}, CorrelationId: {CorrelationId}",
            exceptionLog.ExceptionType, (int)statusCode, exceptionLog.RequestPath, correlationId);

        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/json";

        var response = new
        {
            error = message,
            correlationId,
            statusCode = (int)statusCode,
            timestamp = exceptionLog.OccurredAt
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }));
    }
}
