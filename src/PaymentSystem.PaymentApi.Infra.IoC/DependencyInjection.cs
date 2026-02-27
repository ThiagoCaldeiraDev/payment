using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Behaviors;
using PaymentSystem.PaymentApi.Application.Services;
using PaymentSystem.PaymentApi.Infra.Data.Context;
using PaymentSystem.PaymentApi.Infra.Data.Repositories;
using PaymentSystem.PaymentApi.Infra.External;
using PaymentSystem.PaymentApi.Infra.External.Messaging;

namespace PaymentSystem.PaymentApi.Infra.IoC;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("PostgreSQL")));

        var mongoConnectionString = configuration.GetConnectionString("MongoDB")!;
        var mongoClient = new MongoClient(mongoConnectionString);
        var mongoUrl = new MongoUrl(mongoConnectionString);
        var databaseName = mongoUrl.DatabaseName ?? "payment_system";

        services.AddSingleton<IMongoClient>(mongoClient);
        services.AddSingleton<IMongoDatabase>(mongoClient.GetDatabase(databaseName));

        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();

        services.AddSingleton<IRabbitMqPublisher>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<RabbitMqPublisher>>();
            return RabbitMqPublisher.CreateAsync(configuration, logger).GetAwaiter().GetResult();
        });
        services.AddScoped<IEventPublisher, EventPublisher>();

        services.AddHostedService<OutboxProcessor>();

        return services;
    }

    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        var applicationAssembly = typeof(Application.Features.Payments.PaymentResponse).Assembly;

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(applicationAssembly));

        services.AddValidatorsFromAssembly(applicationAssembly);

        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));

        return services;
    }
}
