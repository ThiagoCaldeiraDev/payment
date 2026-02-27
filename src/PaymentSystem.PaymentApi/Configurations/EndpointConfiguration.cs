using PaymentSystem.PaymentApi.Presentation.Endpoints;

namespace PaymentSystem.PaymentApi.Configurations;

public static class EndpointConfiguration
{
    public static WebApplication MapEndpoints(this WebApplication app)
    {
        app.MapPaymentEndpoints();
        app.MapHealthEndpoints();
        app.MapHealthChecks("/health");

        return app;
    }
}
