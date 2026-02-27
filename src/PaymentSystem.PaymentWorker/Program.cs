using PaymentSystem.Common.Logging;
using PaymentSystem.PaymentWorker.Services;
using MongoDB.Driver;
using Serilog;

var mongoConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MongoDB")
    ?? "mongodb://localhost:27018/payment_system";

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.MongoDB(mongoConnectionString)
    .Enrich.FromLogContext()
    .CreateLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);

    builder.Services.AddSerilog();

    builder.Services.AddSingleton<IMongoClient>(sp =>
    {
        var connectionString = builder.Configuration.GetConnectionString("MongoDB")!;
        return new MongoClient(connectionString);
    });

    builder.Services.AddSingleton<IMongoDatabase>(sp =>
    {
        var client = sp.GetRequiredService<IMongoClient>();
        var databaseName = builder.Configuration["MongoDB:DatabaseName"] ?? "payment_system";
        return client.GetDatabase(databaseName);
    });

    builder.Services.AddHostedService<PaymentConsumer>();

    var host = builder.Build();
    await host.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Payment Consumer terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}
