using RabbitMQ.Client;

namespace PaymentSystem.PaymentApi.Configurations;

public static class HealthCheckConfiguration
{
    public static IServiceCollection AddHealthCheckConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHealthChecks()
            .AddNpgSql(
                configuration.GetConnectionString("PostgreSQL")!,
                name: "postgresql")
            .AddRabbitMQ(sp =>
            {
                var factory = new ConnectionFactory
                {
                    HostName = configuration["RabbitMQ:HostName"] ?? "localhost",
                    Port = int.Parse(configuration["RabbitMQ:Port"] ?? "5672"),
                    UserName = configuration["RabbitMQ:UserName"] ?? "guest",
                    Password = configuration["RabbitMQ:Password"] ?? "guest"
                };
                return factory.CreateConnectionAsync();
            }, name: "rabbitmq")
            .AddMongoDb(
                sp => new MongoDB.Driver.MongoClient(configuration.GetConnectionString("MongoDB")),
                name: "mongodb");

        return services;
    }
}
