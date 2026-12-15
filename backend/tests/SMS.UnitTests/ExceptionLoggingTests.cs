using Microsoft.Extensions.Logging;
using SMS.Application.Common.Exceptions;

namespace SMS.UnitTests;

public class ExceptionPolicyTests
{
    private static (int Status, LogLevel Level) Run(Exception e)
    {
        var (status, _, _) = ExceptionPolicy.Classify(e, includeDetail: false);
        return (status, ExceptionPolicy.LevelFor(status));
    }

    [Fact]
    public void WrongPassword_Is401_AndLoggedAsWarning()
    {
        Assert.Equal((401, LogLevel.Warning), Run(new UnauthorizedAccessException("Invalid email or password.")));
        Assert.Equal((403, LogLevel.Warning), Run(new ForbiddenAccessException("no")));
    }

    [Theory]
    [InlineData(typeof(KeyNotFoundException), 404)]
    [InlineData(typeof(InvalidOperationException), 409)]
    [InlineData(typeof(ArgumentException), 400)]
    public void ExpectedClientErrors_AreInformation_NotErrors(Type type, int expected)
    {
        Assert.Equal((expected, LogLevel.Information), Run((Exception)Activator.CreateInstance(type, "nope")!));
    }

    [Fact]
    public void ServerFaults_StayErrors()
    {
        Assert.Equal((500, LogLevel.Error), Run(new NullReferenceException("boom")));
        Assert.Equal((503, LogLevel.Error), Run(new TimeoutException()));
    }

    [Fact]
    public void ServerFaultDetail_IsHiddenOutsideDevelopment()
    {
        var (_, _, prod) = ExceptionPolicy.Classify(new NullReferenceException("secret detail"), includeDetail: false);
        var (_, _, dev) = ExceptionPolicy.Classify(new NullReferenceException("secret detail"), includeDetail: true);
        Assert.DoesNotContain("secret detail", prod);
        Assert.Contains("secret detail", dev);
    }
}
