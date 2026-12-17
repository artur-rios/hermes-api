using System.Net;
using ArturRios.Util.Test.Attributes;

namespace ArturRios.Hermes.WebApi.Tests.Functional;

// Functional tests for UC-07 through the real Mailgun service (FR-SN-04): the From that Hermes composes from a sender
// and a sender name must pass ArturRios.Messaging's own mailbox check and reach Mailgun as one named mailbox.
[Collection(ProcessStateCollection.Name)]
public class SenderThroughMailgunTests
{
    private const string Key = "first-active-key";

    private static ClientSettings Settings() =>
        new ClientSettings().Client(0, "heimdall", HermesApi.HashOf(Key))
            .Set(0, "SENDERS:0", "Moneta <moneta@mg.example.com>")
            .WithMailgun();

    [FunctionalFact]
    public async Task GivenASenderNameWithPunctuationAndAccents_WhenSendingThroughMailgun_ThenMailgunReceivesTheNamedSender()
    {
        // Given
        using var environment = EnvironmentVariables.WithMailgun();
        var mailgun = new StubMailgun(HttpStatusCode.OK, """{"id":"<1@mg.example.com>","message":"Queued. Thank you."}""");
        using var api = new HermesApi(Settings(), replaceMailgun: false, mailgunHandler: mailgun);
        var request = new
        {
            to = "owner@example.com",
            subject = "Subject",
            body = "Body",
            sender = "moneta@mg.example.com",
            senderName = "O'Brien, Café"
        };

        // When
        var response = await api.SendAsync(request, Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var form = Uri.UnescapeDataString(Assert.Single(mailgun.Requests).Replace('+', ' '));
        Assert.Contains("\"O'Brien, Café\" <moneta@mg.example.com>", form);
    }
}
