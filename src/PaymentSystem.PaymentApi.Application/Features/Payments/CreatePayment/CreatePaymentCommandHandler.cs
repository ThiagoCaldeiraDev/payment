using System.Text.Json;
using PaymentSystem.Common.Events;
using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Mappings;
using PaymentSystem.PaymentApi.Domain.Entities;
using MediatR;
using Microsoft.Extensions.Logging;

namespace PaymentSystem.PaymentApi.Application.Features.Payments.CreatePayment;

public sealed class CreatePaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IOutboxRepository outboxRepository,
    ILogger<CreatePaymentCommandHandler> logger)
    : IRequestHandler<CreatePaymentCommand, PaymentResponse>
{
    public async Task<PaymentResponse> Handle(CreatePaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = Payment.Create(
            request.OrderId,
            request.CustomerId,
            request.Amount,
            request.Method,
            request.CorrelationId);

        payment.MarkAsCompleted();

        await paymentRepository.AddAsync(payment, cancellationToken);

        var evt = new PaymentCompletedEvent
        {
            PaymentId = payment.Id,
            OrderId = payment.OrderId,
            CustomerId = payment.CustomerId,
            Amount = payment.Amount,
            Method = payment.Method,
            Status = payment.Status,
            OccurredAt = payment.UpdatedAt,
            CorrelationId = request.CorrelationId
        };

        var outboxMessage = OutboxMessage.Create(
            nameof(PaymentCompletedEvent),
            JsonSerializer.Serialize(evt),
            request.CorrelationId);

        await outboxRepository.AddAsync(outboxMessage, cancellationToken);

        logger.LogInformation(
            "Payment {PaymentId} created and outbox message {OutboxId} saved for Order {OrderId}, CorrelationId: {CorrelationId}",
            payment.Id, outboxMessage.Id, request.OrderId, request.CorrelationId);

        return payment.ToResponse();
    }
}
