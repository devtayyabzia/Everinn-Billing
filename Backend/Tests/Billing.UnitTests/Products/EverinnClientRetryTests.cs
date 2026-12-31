using System.Net;
using Billing.Application.Abstractions;
using Billing.Infrastructure.Products;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Billing.UnitTests.Products;

// Uses the same registration as the API, so the real retry settings are tested.
public class EverinnClientRetryTests
{
    private const string Usage = """{"success":true,"data":{"features":[{"featureCode":"users","used":12}]}}""";

    [Fact]
    public async Task AShortProblem_IsRetried_UntilEverinnAnswers()
    {
        var everinn = new FakeEverinn(HttpStatusCode.ServiceUnavailable, HttpStatusCode.BadGateway, HttpStatusCode.OK);

        var usage = await Client(everinn).GetUsageAsync("organization");

        Assert.Equal(12, usage["users"]);
        Assert.Equal(3, everinn.Calls);
    }

    [Fact]
    public async Task WhenEverinnStaysDown_ItGivesUpAfterTheRetries()
    {
        var everinn = new FakeEverinn(HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(everinn).GetUsageAsync("organization"));

        Assert.Equal(1 + EverinnClientRegistration.MaxRetries, everinn.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task ARefusal_IsNotRetried_BecauseTheAnswerWouldBeTheSame(HttpStatusCode refusal)
    {
        var everinn = new FakeEverinn(refusal);

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(everinn).GetUsageAsync("organization"));

        Assert.Equal(1, everinn.Calls);
    }

    // A sync is a round trip: Everinn calls billing back before it answers, which can take several seconds.
    [Fact]
    public async Task ASlowSync_IsWaitedFor_AndSentOnlyOnce()
    {
        var everinn = new FakeEverinn(HttpStatusCode.OK) { Delay = TimeSpan.FromSeconds(5) };

        await Client(everinn).SyncAsync("organization");

        Assert.Equal(1, everinn.Calls);
    }

    [Fact]
    public async Task ASyncThatCantReachEverinn_IsRetried()
    {
        var everinn = new FakeEverinn(HttpStatusCode.OK) { Unreachable = 1 };

        await Client(everinn).SyncAsync("organization");

        Assert.Equal(2, everinn.Calls);
    }

    [Fact]
    public async Task ASyncThatEverinnAnsweredWithAnError_IsNotRetried()
    {
        var everinn = new FakeEverinn(HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<HttpRequestException>(() => Client(everinn).SyncAsync("organization"));

        Assert.Equal(1, everinn.Calls);
    }

    private static IEverinnClient Client(FakeEverinn everinn)
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Products:Suites:BaseUrl"] = "https://everinn.test",
            ["Products:Suites:SigningSecret"] = "secret"
        }).Build();
        var services = new ServiceCollection();
        services.AddEverinnClient(settings).ConfigurePrimaryHttpMessageHandler(() => everinn);
        return services.BuildServiceProvider().GetRequiredService<IEverinnClient>();
    }

    // Gives the answers in order and repeats the last one. The first Unreachable calls fail as if Everinn were down.
    private sealed class FakeEverinn(params HttpStatusCode[] answers) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public TimeSpan Delay { get; init; }
        public int Unreachable { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Calls <= Unreachable)
                throw new HttpRequestException("No connection could be made.");
            await Task.Delay(Delay, cancellationToken);
            var status = answers[Math.Min(Calls - Unreachable - 1, answers.Length - 1)];
            return new HttpResponseMessage(status) { Content = new StringContent(Usage, null, "application/json") };
        }
    }
}
