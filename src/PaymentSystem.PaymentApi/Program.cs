using PaymentSystem.PaymentApi.Configurations;
using PaymentSystem.PaymentApi.Infra.Data;
using PaymentSystem.PaymentApi.Infra.IoC;
using Serilog;

var mongoConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MongoDB")
    ?? "mongodb://localhost:27018/payment_system";

Log.Logger = SerilogConfiguration
    .CreateSerilogConfiguration(mongoConnectionString)
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog();

    builder.Services.AddSwaggerConfiguration();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddApplicationServices();
    builder.Services.AddHealthCheckConfiguration(builder.Configuration);

    var app = builder.Build();

    await DatabaseMigrator.ApplyMigrationsAsync(app.Services);

    app.UseCustomMiddlewares();
    app.UseSwaggerConfiguration();
    app.MapEndpoints();

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Payment API terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}

namespace PaymentSystem.PaymentApi
{
    public partial class Program { }
}
