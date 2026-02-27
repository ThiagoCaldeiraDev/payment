namespace PaymentSystem.Common.Constants;

public static class RabbitMqQueues
{
    public const string PaymentCompleted = "payment.completed";
    public const string PaymentDeadLetter = "payment.dead-letter";
    public const string Exchange = "payment.exchange";
    public const string RoutingKey = "payment.completed";
    public const string DeadLetterExchange = "payment.dlx";
    public const string DeadLetterRoutingKey = "payment.dead-letter";
}
