using ApecShield.Application.Common.Results;

namespace ApecShield.UnitTests.Common;

public sealed class ResultTests
{
    [Fact]
    public void Success_HasValueAndNoError()
    {
        Result<int> result = 42;

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
        result.Error.ShouldBeNull();
    }

    [Fact]
    public void Failure_ExposesErrorAndThrowsOnValue()
    {
        Result<int> result = Error.NotFound();

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull().Code.ShouldBe("NOT_FOUND");
        Should.Throw<InvalidOperationException>(() => _ = result.Value);
    }
}
