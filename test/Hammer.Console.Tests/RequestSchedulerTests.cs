using Hammer;
using System.Net.Http;

namespace Hammer.Console.Tests;

[TestClass]
public sealed class RequestSchedulerTests
{
    [TestMethod]
    public void GetPlannedRequestCount_UsesTargetRateAndDuration()
    {
        var plannedRequests = RequestScheduler.GetPlannedRequestCount(4, TimeSpan.FromSeconds(3));

        Assert.AreEqual(12L, plannedRequests);
    }

    [TestMethod]
    public void GetScheduledOffset_ReturnsExpectedInterval()
    {
        var scheduledOffset = RequestScheduler.GetScheduledOffset(2, 4);

        Assert.AreEqual(TimeSpan.FromMilliseconds(500), scheduledOffset);
    }
}

[TestClass]
public sealed class StatisticsMathTests
{
    [TestMethod]
    public void CreateSummary_ComputesExpectedPercentiles()
    {
        var summary = StatisticsMath.CreateSummary(new[] { 10d, 20d, 30d, 40d, 50d });

        Assert.AreEqual(30d, summary.Average);
        Assert.AreEqual(30d, summary.P50);
        Assert.AreEqual(50d, summary.P95);
        Assert.AreEqual(50d, summary.P99);
        Assert.AreEqual(10d, summary.Min);
        Assert.AreEqual(50d, summary.Max);
    }
}

[TestClass]
public sealed class RequestFactoryTests
{
    [TestMethod]
    public void CreateRequest_DoesNotSetAuthorization_WhenBearerTokenIsMissing()
    {
        var options = CreateOptions(bearerToken: null);

        using var request = LoadTestRunner.CreateRequest(options);

        Assert.IsNull(request.Headers.Authorization);
    }

    [TestMethod]
    public void CreateRequest_SetsAuthorization_WhenBearerTokenIsProvided()
    {
        var options = CreateOptions(bearerToken: "token-value");

        using var request = LoadTestRunner.CreateRequest(options);

        Assert.IsNotNull(request.Headers.Authorization);
        Assert.AreEqual("Bearer", request.Headers.Authorization.Scheme);
        Assert.AreEqual("token-value", request.Headers.Authorization.Parameter);
    }

    private static LoadTestOptions CreateOptions(string? bearerToken)
    {
        return new LoadTestOptions
        {
            Url = new Uri("https://example.test/api/items"),
            Method = HttpMethod.Get,
            Body = string.Empty,
            Duration = TimeSpan.FromSeconds(1),
            TargetRps = 1,
            ConsumerCount = 1,
            MaxBacklog = 1,
            RequestTimeout = TimeSpan.FromSeconds(5),
            ContentType = "application/json",
            BearerToken = bearerToken,
            Headers = new Dictionary<string, string>()
        };
    }
}
