using System.Collections.Concurrent;
using MongoDB.Bson;
using MongoDB.Driver;
using Serilog.Core;
using Serilog.Events;

namespace PaymentSystem.Common.Logging;

public sealed class MongoDbSink : ILogEventSink, IDisposable
{
    private readonly IMongoCollection<BsonDocument> _collection;
    private readonly BlockingCollection<BsonDocument> _queue = new(1000);
    private readonly Thread _workerThread;
    private volatile bool _disposed;

    public MongoDbSink(string connectionString, string collectionName = "application_logs")
    {
        var settings = MongoClientSettings.FromConnectionString(connectionString);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3);
        settings.ConnectTimeout = TimeSpan.FromSeconds(3);

        var client = new MongoClient(settings);
        var mongoUrl = new MongoUrl(connectionString);
        var databaseName = mongoUrl.DatabaseName ?? "payment_system";
        var database = client.GetDatabase(databaseName);
        _collection = database.GetCollection<BsonDocument>(collectionName);

        _workerThread = new Thread(ProcessQueue)
        {
            IsBackground = true,
            Name = "SerilogMongoDbSink"
        };
        _workerThread.Start();
    }

    public void Emit(LogEvent logEvent)
    {
        if (_disposed) return;

        var document = new BsonDocument
        {
            { "Timestamp", logEvent.Timestamp.UtcDateTime },
            { "Level", logEvent.Level.ToString() },
            { "MessageTemplate", logEvent.MessageTemplate.Text },
            { "RenderedMessage", logEvent.RenderMessage() }
        };

        if (logEvent.Exception is not null)
        {
            document.Add("Exception", new BsonDocument
            {
                { "Type", logEvent.Exception.GetType().FullName ?? logEvent.Exception.GetType().Name },
                { "Message", logEvent.Exception.Message },
                { "StackTrace", logEvent.Exception.StackTrace ?? string.Empty }
            });
        }

        var properties = new BsonDocument();
        foreach (var property in logEvent.Properties)
        {
            properties.Add(property.Key, property.Value.ToString().Trim('"'));
        }
        document.Add("Properties", properties);

        _queue.TryAdd(document);
    }

    private void ProcessQueue()
    {
        foreach (var document in _queue.GetConsumingEnumerable())
        {
            try
            {
                _collection.InsertOne(document);
            }
            catch
            {
                // Swallow exceptions to avoid cascading failures in logging pipeline
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _queue.CompleteAdding();
        _workerThread.Join(TimeSpan.FromSeconds(5));
        _queue.Dispose();
    }
}
