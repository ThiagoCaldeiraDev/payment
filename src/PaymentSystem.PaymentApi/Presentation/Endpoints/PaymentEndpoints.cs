using PaymentSystem.PaymentApi.Application.Features.Payments;
using PaymentSystem.PaymentApi.Application.Features.Payments.CreatePayment;
using PaymentSystem.PaymentApi.Application.Features.Payments.GetPayment;
using PaymentSystem.PaymentApi.Application.Features.Payments.GetPaymentsByCustomer;
using PaymentSystem.PaymentApi.Application.Features.Payments.GetAllPayments;
using MediatR;

namespace PaymentSystem.PaymentApi.Presentation.Endpoints;

public static class PaymentEndpoints
{
    public static RouteGroupBuilder MapPaymentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/payments")
            .WithTags("Payments");

        group.MapPost("/", CreatePayment)
            .WithName("CreatePayment")
            .Produces<PaymentResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{id:guid}", GetPayment)
            .WithName("GetPayment")
            .Produces<PaymentResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/customer/{customerId:guid}", GetPaymentsByCustomer)
            .WithName("GetPaymentsByCustomer")
            .Produces<IEnumerable<PaymentResponse>>();

        group.MapGet("/", GetAllPayments)
            .WithName("GetAllPayments")
            .Produces<IEnumerable<PaymentResponse>>();

        return group;
    }

    private static async Task<IResult> CreatePayment(
        CreatePaymentCommand command,
        ISender sender,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var correlationId = httpContext.Request.Headers["X-Correlation-Id"].FirstOrDefault()
            ?? Guid.NewGuid().ToString();

        var commandWithCorrelation = command with { CorrelationId = correlationId };
        var result = await sender.Send(commandWithCorrelation, cancellationToken);
        return TypedResults.Created($"/api/payments/{result.Id}", result);
    }

    private static async Task<IResult> GetPayment(
        Guid id,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPaymentQuery(id), cancellationToken);
        return result is null ? TypedResults.NotFound() : TypedResults.Ok(result);
    }

    private static async Task<IResult> GetPaymentsByCustomer(
        Guid customerId,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var results = await sender.Send(new GetPaymentsByCustomerQuery(customerId), cancellationToken);
        return TypedResults.Ok(results);
    }

    private static async Task<IResult> GetAllPayments(
        ISender sender,
        CancellationToken cancellationToken)
    {
        var results = await sender.Send(new GetAllPaymentsQuery(), cancellationToken);
        return TypedResults.Ok(results);
    }
}
