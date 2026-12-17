using System.Net;
using System.Text.Json;
using ArturRios.Util.Test.Attributes;

namespace ArturRios.Hermes.WebApi.Tests.Functional;

/// <summary>UC-07's second flow: <c>GET /api/senders</c> (FR-SN-07, FR-SN-08).</summary>
[Collection(ProcessStateCollection.Name)]
public class SendersTests
{
    private const string Route = "/api/senders";
    private const string Key = "first-active-key";
    private const string OtherKey = "other-active-key";

    private static ClientSettings Settings(string perMinute = "5") =>
        new ClientSettings().Client(0, "heimdall", HermesApi.HashOf(Key))
            .Set(0, "SENDERS:0", "Moneta <moneta@mg.example.com>")
            .Set(0, "SENDERS:1", "fortuna@mg.example.com")
            .Set(0, "LIMITPERMINUTE", perMinute);

    private static async Task<List<(string? Address, string? Name)>> SendersOf(HttpResponseMessage response)
    {
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        return body.RootElement.GetProperty("data").EnumerateArray()
            .Select(sender => (sender.GetProperty("address").GetString(),
                sender.GetProperty("name").ValueKind == JsonValueKind.Null ? null : sender.GetProperty("name").GetString()))
            .ToList();
    }

    [FunctionalFact]
    public async Task GivenAClientWithSenders_WhenListing_ThenTheDefaultComesFirstWithItsName()
    {
        // Given
        using var api = new HermesApi(Settings());

        // When
        var response = await api.GetAsync(Route, Key);

        // Then
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            [("client@mg.example.com", "Client"), ("moneta@mg.example.com", "Moneta"), ("fortuna@mg.example.com", null)],
            await SendersOf(response));
    }

    [FunctionalFact]
    public async Task GivenTwoClients_WhenOneLists_ThenItSeesOnlyItsOwn()
    {
        // Given
        var settings = Settings().Client(1, "personal-page", HermesApi.HashOf(OtherKey), "Page <page@mg.example.com>");
        using var api = new HermesApi(settings);

        // When
        var response = await api.GetAsync(Route, OtherKey);

        // Then
        Assert.Equal([("page@mg.example.com", "Page")], await SendersOf(response));
    }

    [FunctionalFact]
    public async Task GivenNoKey_WhenListing_ThenAnswers401()
    {
        // Given
        using var api = new HermesApi(Settings());

        // When
        var response = await api.GetAsync(Route, null);

        // Then
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenAnUnknownKey_WhenListing_ThenAnswers401()
    {
        // Given
        using var api = new HermesApi(Settings());

        // When
        var response = await api.GetAsync(Route, "not-a-key");

        // Then
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenTheMinuteLimitReached_WhenListing_ThenAnswers200()
    {
        // Given
        using var api = new HermesApi(Settings(perMinute: "1"));
        await api.SendAsync(new { to = "owner@example.com", subject = "Subject", body = "Body" }, Key);

        // When
        var response = await api.GetAsync(Route, Key);

        // Then
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenAListing_WhenSendingAtTheMinuteLimit_ThenTheListingUsedNoQuota()
    {
        // Given
        using var api = new HermesApi(Settings(perMinute: "1"));
        await api.GetAsync(Route, Key);

        // When
        var response = await api.SendAsync(new { to = "owner@example.com", subject = "Subject", body = "Body" }, Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }
}
