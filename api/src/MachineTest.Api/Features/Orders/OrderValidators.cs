using FluentValidation;

namespace MachineTest.Api.Features.Orders;

public sealed class PlaceOrderRequestValidator : AbstractValidator<PlaceOrderRequest>
{
    public PlaceOrderRequestValidator()
    {
        RuleFor(request => request.Items).NotEmpty().Must(items => items is null || items.Count <= 100)
            .WithMessage("An order can contain at most 100 lines.");
        RuleFor(request => request.Items).Must(OrderLineRules.HaveDistinctProducts)
            .WithMessage("Each product may appear only once; combine the quantities instead.");
        RuleForEach(request => request.Items).SetValidator(new OrderLineRequestValidator());
        RuleFor(request => request.Notes).MaximumLength(500);
    }
}

public sealed class UpdateOrderRequestValidator : AbstractValidator<UpdateOrderRequest>
{
    public UpdateOrderRequestValidator()
    {
        RuleFor(request => request.Items).NotEmpty().Must(items => items is null || items.Count <= 100)
            .WithMessage("An order can contain at most 100 lines.");
        RuleFor(request => request.Items).Must(OrderLineRules.HaveDistinctProducts)
            .WithMessage("Each product may appear only once; combine the quantities instead.");
        RuleForEach(request => request.Items).SetValidator(new OrderLineRequestValidator());
        RuleFor(request => request.Notes).MaximumLength(500);
    }
}

public sealed class OrderLineRequestValidator : AbstractValidator<OrderLineRequest>
{
    public OrderLineRequestValidator()
    {
        RuleFor(line => line.ProductId).NotEmpty();
        RuleFor(line => line.Quantity).InclusiveBetween(1, 1000);
    }
}

public sealed class RejectOrderRequestValidator : AbstractValidator<RejectOrderRequest>
{
    public RejectOrderRequestValidator()
    {
        RuleFor(request => request.Reason).NotEmpty().MaximumLength(500);
    }
}

internal static class OrderLineRules
{
    public static bool HaveDistinctProducts(IReadOnlyList<OrderLineRequest>? items) =>
        items is null || items.Select(line => line.ProductId).Distinct().Count() == items.Count;
}
