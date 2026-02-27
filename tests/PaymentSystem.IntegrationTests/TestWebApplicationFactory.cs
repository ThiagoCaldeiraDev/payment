using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using Moq;
using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Infra.Data.Context;
using PaymentSystem.PaymentApi.Infra.External.Messaging;
using PaymentSystem.PaymentApi.Infra.External.Models;
using PaymentSystem.PaymentApi.Domain.Entities;

namespace PaymentSystem.IntegrationTests;

public class TestWebApplicationFactory : WebApplicationFactory<PaymentApi.Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:PostgreSQL"] = "not-used-in-tests",
                ["ConnectionStrings:MongoDB"] = "mongodb://localhost:27018/test",
                ["RabbitMQ:HostName"] = "localhost",
                ["RabbitMQ:Port"] = "5673"
            });
        });

        builder.ConfigureServices(services =>
        {
            var dbDescriptors = services
                .Where(d => d.ServiceType.FullName?.Contains("EntityFrameworkCore") == true
                    || d.ServiceType == typeof(AppDbContext)
                    || d.ServiceType == typeof(DbContextOptions<AppDbContext>)
                    || d.ServiceType == typeof(DbContextOptions))
                .ToList();
            foreach (var d in dbDescriptors)
                services.Remove(d);

            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase("TestDb"));

            var rabbitMock = new Mock<IRabbitMqPublisher>();
            rabbitMock
                .Setup(r => r.PublishAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            services.RemoveAll(typeof(IRabbitMqPublisher));
            services.AddSingleton(rabbitMock.Object);

            services.RemoveAll(typeof(IHostedService));

            services.RemoveAll(typeof(IMongoClient));
            services.RemoveAll(typeof(IMongoDatabase));

            var mongoDatabaseMock = new Mock<IMongoDatabase>();
            var exceptionLogCollectionMock = new Mock<IMongoCollection<ExceptionLog>>();
            mongoDatabaseMock
                .Setup(db => db.GetCollection<ExceptionLog>(It.IsAny<string>(), null))
                .Returns(exceptionLogCollectionMock.Object);

            services.AddSingleton(mongoDatabaseMock.Object);

            var healthDescriptors = services
                .Where(d => d.ServiceType.FullName?.Contains("HealthCheck") == true)
                .ToList();
            foreach (var hd in healthDescriptors)
                services.Remove(hd);

            services.AddHealthChecks();
        });

        builder.UseEnvironment("Testing");
    }
}
