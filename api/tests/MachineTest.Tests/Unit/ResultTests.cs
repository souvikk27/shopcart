using FluentAssertions;
using MachineTest.Api.Domain;

namespace MachineTest.Tests.Unit;

public sealed class ResultTests
{
    [Fact]
    public void Result_exposes_business_error_without_throwing()
    {
        Result<int> result = Result.Failure<int>(new ResultError("order.invalid", "Order is invalid."));

        result.IsSuccess.Should().BeFalse();
        result.Errors.Single().Code.Should().Be("order.invalid");
    }
}
