using FluentAssertions;
using MachineTest.Api.Features.Orders;

namespace MachineTest.Tests.Unit;

public sealed class OrderValidatorTests
{
    [Fact]
    public async Task Place_order_rejects_empty_items()
    {
        PlaceOrderRequestValidator validator = new();

        FluentValidation.Results.ValidationResult result = await validator.ValidateAsync(new PlaceOrderRequest([]));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == "Items");
    }

    [Fact]
    public async Task Place_order_accepts_valid_line()
    {
        PlaceOrderRequestValidator validator = new();

        FluentValidation.Results.ValidationResult result = await validator.ValidateAsync(new PlaceOrderRequest([new(Guid.NewGuid(), 2)], "Leave at reception"));

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Place_order_rejects_the_same_product_twice()
    {
        PlaceOrderRequestValidator validator = new();
        Guid productId = Guid.NewGuid();

        FluentValidation.Results.ValidationResult result = await validator.ValidateAsync(new PlaceOrderRequest([new(productId, 1), new(productId, 2)]));

        result.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1001)]
    public async Task Place_order_rejects_out_of_range_quantity(int quantity)
    {
        PlaceOrderRequestValidator validator = new();

        FluentValidation.Results.ValidationResult result = await validator.ValidateAsync(new PlaceOrderRequest([new(Guid.NewGuid(), quantity)]));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Reject_requires_a_reason()
    {
        RejectOrderRequestValidator validator = new();

        (await validator.ValidateAsync(new RejectOrderRequest(" "))).IsValid.Should().BeFalse();
        (await validator.ValidateAsync(new RejectOrderRequest("Out of delivery area"))).IsValid.Should().BeTrue();
    }
}
