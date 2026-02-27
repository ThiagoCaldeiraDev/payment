using Serilog;
using Serilog.Configuration;
using Serilog.Events;

namespace PaymentSystem.Common.Logging;

public static class MongoDbSinkExtensions
{
    public static LoggerConfiguration MongoDB(
        this LoggerSinkConfiguration sinkConfiguration,
        string connectionString,
        string collectionName = "application_logs",
        LogEventLevel restrictedToMinimumLevel = LogEventLevel.Information)
    {
        return sinkConfiguration.Sink(
            new MongoDbSink(connectionString, collectionName),
            restrictedToMinimumLevel);
    }
}
