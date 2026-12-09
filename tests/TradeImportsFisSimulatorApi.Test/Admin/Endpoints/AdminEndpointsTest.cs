using System.Net;
using System.Net.Http.Json;
using NSubstitute;
using TradeImportsFisSimulatorApi.IuuNotifications.Models;

namespace TradeImportsFisSimulatorApi.Test.Admin.Endpoints;

public class AdminEndpointsTest
{
    [Fact]
    public async Task Reset_ShouldResetMongoAndReturnNoContent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new TestApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/admin/reset", null, cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await factory.ResetService.Received(1).ResetAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NextId_ShouldIncrementLastCountedReference()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new TestApplicationFactory();
        factory.ReferenceCounter.GetLastReferenceAsync(26, Arg.Any<CancellationToken>()).Returns("GBN-FIS-26-00001A");
        using var client = factory.CreateClient();

        var response = await client.GetFromJsonAsync<NextIdResponse>("/admin/nextId", cancellationToken);

        Assert.Equal("GBN-FIS-26-00001B", response?.NextId);
    }

    [Fact]
    public async Task NextId_WhenNothingCountedThisYear_ShouldReturnFirstOfYear()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new TestApplicationFactory();
        factory.ReferenceCounter.GetLastReferenceAsync(26, Arg.Any<CancellationToken>()).Returns((string?)null);
        using var client = factory.CreateClient();

        var response = await client.GetFromJsonAsync<NextIdResponse>("/admin/nextId", cancellationToken);

        Assert.Equal("GBN-FIS-26-000001", response?.NextId);
    }
}
