using FluentValidation;

namespace MachineTest.Api.Features.Products;

public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(request => request.Sku).NotEmpty().MaximumLength(80).Matches("^[A-Za-z0-9-_]+$")
            .WithMessage("SKU may contain only letters, digits, '-' and '_'.");
        RuleFor(request => request.Name).NotEmpty().MaximumLength(200);
        RuleFor(request => request.Description).MaximumLength(1000);
        RuleFor(request => request.Price).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1_000_000)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(request => request.StockQuantity).InclusiveBetween(0, 1_000_000);
    }
}
