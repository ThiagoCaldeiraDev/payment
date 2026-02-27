using PaymentSystem.PaymentApi.Application.Features.Payments;
using PaymentSystem.PaymentApi.Domain.Entities;

namespace PaymentSystem.PaymentApi.Application.Mappings;

public static class PaymentMappingExtensions
{
    public static PaymentResponse ToResponse(this Payment payment) => new()
    {
        Id = payment.Id,
        OrderId = payment.OrderId,
        CustomerId = payment.CustomerId,
        Amount = payment.Amount,
        Method = payment.Method,
        Status = payment.Status,
        CreatedAt = payment.CreatedAt,
        UpdatedAt = payment.UpdatedAt
    };
}
