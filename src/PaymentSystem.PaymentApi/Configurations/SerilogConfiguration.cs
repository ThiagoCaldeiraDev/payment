using PaymentSystem.Common.Logging;
using Serilog;

namespace PaymentSystem.PaymentApi.Configurations;

public static class SerilogConfiguration
{
    public static LoggerConfiguration CreateSerilogConfiguration(string mongoConnectionString)
    {
        return new LoggerConfiguration()
            .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
            .WriteTo.MongoDB(mongoConnectionString)
            .Enrich.FromLogContext();
    }
}
