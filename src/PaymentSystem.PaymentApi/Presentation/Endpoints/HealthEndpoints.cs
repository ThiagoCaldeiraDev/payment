using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace PaymentSystem.PaymentApi.Presentation.Endpoints;

public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapGet("/api/health", async (HealthCheckService healthCheckService, CancellationToken cancellationToken) =>
        {
            var report = await healthCheckService.CheckHealthAsync(cancellationToken);

            var response = new HealthResponse
            {
                Status = report.Status.ToString(),
                Duration = report.TotalDuration.TotalMilliseconds + "ms",
                Checks = report.Entries.Select(e => new HealthCheckEntry
                {
                    Name = e.Key,
                    Status = e.Value.Status.ToString(),
                    Duration = e.Value.Duration.TotalMilliseconds + "ms",
                    Exception = e.Value.Exception?.Message,
                    Description = e.Value.Description
                }).ToList()
            };

            return report.Status == HealthStatus.Healthy
                ? Results.Ok(response)
                : Results.Json(response, statusCode: StatusCodes.Status503ServiceUnavailable);
        })
        .WithTags("Health")
        .WithName("HealthCheck")
        .Produces<HealthResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status503ServiceUnavailable);
    }
}

public class HealthResponse
{
    public string Status { get; set; } = string.Empty;
    public string Duration { get; set; } = string.Empty;
    public List<HealthCheckEntry> Checks { get; set; } = [];
}

public class HealthCheckEntry
{
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Duration { get; set; } = string.Empty;
    public string? Exception { get; set; }
    public string? Description { get; set; }
}
