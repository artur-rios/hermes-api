using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ArturRios.Hermes.WebApi.Emails;
using ArturRios.Messaging.Email;
using ArturRios.Output;
using ArturRios.Util.Test.Attributes;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace ArturRios.Hermes.WebApi.Tests.Functional;

[Collection(ProcessStateCollection.Name)]
public class SendEmailTests
{
    private const string Key = "first-active-key";
    private const string SecondKey = "second-active-key";
    private const string Recipient = "owner@example.com";

    private static readonly object Valid = new { to = Recipient, subject = "Subject", body = "Body" };

    private readonly TestClock _clock = new(new DateTimeOffset(2026, 11, 8, 12, 0, 20, TimeSpan.Zero));

    private static ClientSettings Settings(string perMinute = "5", string perDay = "50") =>
        new ClientSettings().Client(0, "personal-page", HermesApi.HashOf(Key))
            .Set(0, "KEYHASHES:1", HermesApi.HashOf(SecondKey))
            .Set(0, "LIMITPERMINUTE", perMinute)
            .Set(0, "LIMITPERDAY", perDay);

    private HermesApi Api(ClientSettings? settings = null) => new(settings ?? Settings(), _clock);

    private static async Task<JsonElement> BodyOf(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

    private static async Task<IEnumerable<string?>> ErrorsOf(HttpResponseMessage response) =>
        (await BodyOf(response)).GetProperty("errors").EnumerateArray().Select(error => error.GetString()).ToList();

    private static void FailDeliveryWith(HermesApi api, Exception exception) =>
        api.Email.Setup(email => email.SendEmailAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);

    [FunctionalFact]
    public async Task GivenAValidRequest_WhenSending_ThenAnswers202()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenAValidRequest_WhenSending_ThenTheResponseIsADataOutput()
    {
        // Given
        using var api = Api();

        // When
        var body = await BodyOf(await api.SendAsync(Valid, Key));

        // Then
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Empty(body.GetProperty("errors").EnumerateArray());
        Assert.Equal(SendEmailOutcomes.Accepted, Assert.Single(body.GetProperty("messages").EnumerateArray()).GetString());
    }

    [FunctionalFact]
    public async Task GivenAValidRequest_WhenSending_ThenTheAnswerHasNoRetryAfter()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Null(response.Headers.RetryAfter);
    }

    [FunctionalFact]
    public async Task GivenAGet_WhenRequestingTheRoute_ThenAnswers405AndSendsNothing()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.GetAsync(HermesApi.Route);

        // Then
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAValidRequest_WhenSending_ThenMailgunReceivesItFromTheClientsSender()
    {
        // Given
        using var api = Api();

        // When
        await api.SendAsync(new { to = Recipient, subject = "Subject", body = "Body", replyTo = "visitor@example.com" }, Key);

        // Then
        var message = Assert.Single(api.Sent);
        Assert.Equal(Recipient, message.To);
        Assert.Equal("Subject", message.Subject);
        Assert.Equal("Body", message.Body);
        Assert.Equal("Client <client@mg.example.com>", message.From);
        Assert.Equal("visitor@example.com", message.ReplyTo);
    }

    [FunctionalFact]
    public async Task GivenABodyOverTheLimit_WhenSending_ThenAnswers413AndSendsNothing()
    {
        // Given
        using var api = Api();
        var oversized = new ByteArrayContent(new byte[SendEmailEndpoint.MaximumBodyBytes + 1]);

        // When
        var response = await api.PostAsync(oversized, Key);

        // Then
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal([SendEmailOutcomes.TooLarge], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenABodyOverTheLimitAndNoKey_WhenSending_ThenTheSizeIsCheckedFirst()
    {
        // Given
        using var api = Api();
        var oversized = new ByteArrayContent(new byte[SendEmailEndpoint.MaximumBodyBytes + 1]);

        // When
        var response = await api.PostAsync(oversized, key: null);

        // Then
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAStreamedBodyOverTheLimit_WhenSending_ThenAnswers413()
    {
        // Given
        using var api = Api();
        var streamed = new UnsizedContent(new byte[SendEmailEndpoint.MaximumBodyBytes + 1]);

        // When
        var response = await api.PostAsync(streamed, Key);

        // Then
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal([SendEmailOutcomes.TooLarge], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAStreamedBodyExactlyAtTheLimit_WhenSending_ThenItIsNotRefusedForItsSize()
    {
        // Given
        using var api = Api();
        var streamed = new UnsizedContent(new byte[SendEmailEndpoint.MaximumBodyBytes]);

        // When
        var response = await api.PostAsync(streamed, Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([SendEmailOutcomes.InvalidBody], await ErrorsOf(response));
    }

    [FunctionalFact]
    public async Task GivenAStreamedValidRequest_WhenSending_ThenAnswers202()
    {
        // Given
        using var api = Api();
        var streamed = new UnsizedContent(JsonSerializer.SerializeToUtf8Bytes(Valid));

        // When
        var response = await api.PostAsync(streamed, Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Single(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenABodyExactlyAtTheLimit_WhenSending_ThenItIsNotRefusedForItsSize()
    {
        // Given
        using var api = Api();
        var atTheLimit = new ByteArrayContent(new byte[SendEmailEndpoint.MaximumBodyBytes]);

        // When
        var response = await api.PostAsync(atTheLimit, Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([SendEmailOutcomes.InvalidBody], await ErrorsOf(response));
    }

    [FunctionalFact]
    public async Task GivenNoKey_WhenSending_ThenAnswers401AndSendsNothing()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(Valid, key: null);

        // Then
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal([SendEmailOutcomes.Unauthorized], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAnUnknownKey_WhenSending_ThenAnswers401AndSendsNothing()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(Valid, "unknown-key");

        // Then
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAnUnknownKeyAndInvalidFields_WhenSending_ThenTheKeyIsCheckedFirst()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(new { to = "not-an-address" }, "unknown-key");

        // Then
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenTheSecondActiveKey_WhenSending_ThenAnswers202()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(Valid, SecondKey);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Single(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAnInvalidField_WhenSending_ThenAnswers400AndSendsNothing()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(new { to = "not-an-address", subject = "Subject", body = "Body" }, Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["to must be one valid e-mail address."], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenMalformedJson_WhenSending_ThenAnswers400AndSendsNothing()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.PostAsync(new StringContent("{ not json", Encoding.UTF8, "application/json"), Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([SendEmailOutcomes.InvalidBody], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAJsonNull_WhenSending_ThenAnswers400()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.PostAsync(new StringContent("null", Encoding.UTF8, "application/json"), Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAClientIdentifierInTheRequest_WhenSending_ThenAnswers400()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(new { to = Recipient, subject = "Subject", body = "Body", clientId = "heimdall" }, Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAnInvalidField_WhenSending_ThenNothingIsCounted()
    {
        // Given
        using var api = Api(Settings(perMinute: "1"));
        await api.SendAsync(new { to = "not-an-address", subject = "Subject", body = "Body" }, Key);

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenARecipientThePolicyDoesNotPermit_WhenSending_ThenAnswers403AndSendsNothing()
    {
        // Given
        using var api = Api();

        // When
        var response = await api.SendAsync(new { to = "stranger@example.com", subject = "Subject", body = "Body" }, Key);

        // Then
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal([SendEmailOutcomes.RecipientNotPermitted], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenARecipientThePolicyDoesNotPermit_WhenSending_ThenNothingIsCounted()
    {
        // Given
        using var api = Api(Settings(perMinute: "1"));
        await api.SendAsync(new { to = "stranger@example.com", subject = "Subject", body = "Body" }, Key);

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenTheMinuteUsedUp_WhenSending_ThenAnswers429UntilTheMinuteEndsAndSendsNothing()
    {
        // Given
        using var api = Api(Settings(perMinute: "1"));
        await api.SendAsync(Valid, Key);

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(40), response.Headers.RetryAfter?.Delta);
        Assert.Equal([SendEmailOutcomes.LimitReached], await ErrorsOf(response));
        Assert.Single(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenTheDayUsedUp_WhenSending_ThenAnswers429UntilMidnightUtcAndSendsNothing()
    {
        // Given
        _clock.Now = new DateTimeOffset(2026, 11, 8, 23, 0, 0, TimeSpan.Zero);
        using var api = Api(Settings(perDay: "1"));
        await api.SendAsync(Valid, Key);

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(TimeSpan.FromHours(1), response.Headers.RetryAfter?.Delta);
        Assert.Single(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenMailgunRefusesTheMessage_WhenSending_ThenAnswers502WithoutRetrying()
    {
        // Given
        using var api = Api();
        api.Email.Setup(email => email.SendEmailAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessOutput().WithError("Mailgun said no to owner@example.com"));

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        api.Email.Verify(email => email.SendEmailAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [FunctionalFact]
    public async Task GivenMailgunRefusesTheMessage_WhenSending_ThenItsErrorIsNotPassedOn()
    {
        // Given
        using var api = Api();
        api.Email.Setup(email => email.SendEmailAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessOutput().WithError("provider detail"));

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.DoesNotContain("provider detail", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal([SendEmailOutcomes.DeliveryFailed], await ErrorsOf(response));
    }

    [FunctionalFact]
    public async Task GivenMailgunRefusesTheMessage_WhenSendingAgain_ThenTheFailedMessageStayedCounted()
    {
        // Given
        using var api = Api(Settings(perMinute: "1"));
        api.Email.Setup(email => email.SendEmailAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessOutput().WithError("refused"));
        await api.SendAsync(Valid, Key);

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenMailgunCannotBeReached_WhenSending_ThenAnswers502WithoutRetrying()
    {
        // Given
        using var api = Api();
        FailDeliveryWith(api, new HttpRequestException("unreachable"));

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        api.Email.Verify(email => email.SendEmailAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [FunctionalFact]
    public async Task GivenMailgunDoesNotAnswerInTime_WhenSending_ThenAnswers502AndStaysCounted()
    {
        // Given
        using var api = Api(Settings(perMinute: "1"));
        FailDeliveryWith(api, new TaskCanceledException("timed out"));

        // When
        var response = await api.SendAsync(Valid, Key);
        var next = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, next.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenDeliveryFailsInAnUnexpectedWay_WhenSending_ThenAnswers502()
    {
        // Given
        using var api = Api();
        FailDeliveryWith(api, new InvalidOperationException("unexpected"));

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public void GivenTheMailgunClient_WhenResolved_ThenItGivesUpAfterTenSeconds()
    {
        // Given
        using var api = Api();

        // When
        var client = api.Services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(MailgunEmailService));

        // Then
        Assert.Equal(TimeSpan.FromSeconds(10), client.Timeout);
    }

    [FunctionalFact]
    public async Task GivenNoMailgunOutsideProduction_WhenSending_ThenAnswers202()
    {
        // Given
        using var api = new HermesApi(Settings(), _clock, replaceMailgun: false);

        // When
        var response = await api.SendAsync(Valid, Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [FunctionalFact]
    public void GivenMailgunIsConfigured_WhenResolvingTheService_ThenItIsMailgun()
    {
        // Given
        using var api = new HermesApi(Settings().WithMailgun(), _clock, replaceMailgun: false);

        // When
        using var scope = api.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEmailService>();

        // Then
        Assert.IsType<MailgunEmailService>(service);
    }

    [FunctionalFact]
    public void GivenMailgunIsNotConfigured_WhenResolvingTheService_ThenItOnlyLogs()
    {
        // Given
        using var api = new HermesApi(Settings(), _clock, replaceMailgun: false);

        // When
        using var scope = api.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IEmailService>();

        // Then
        Assert.IsType<LoggingEmailService>(service);
    }

    /// <summary>
    /// A body that does not know its length, so the request carries no Content-Length and the endpoint has to count
    /// what it reads. A <see cref="StreamContent"/> over a <see cref="MemoryStream"/> works its length out.
    /// </summary>
    private sealed class UnsizedContent(byte[] bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            stream.WriteAsync(bytes).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;

            return false;
        }
    }
    private static ClientSettings WithMoneta(string perMinute = "5") =>
        Settings(perMinute).Set(0, "SENDERS:0", "Moneta <moneta@mg.example.com>");

    private static object SendingAs(string? sender, string? senderName = null) =>
        new { to = Recipient, subject = "Subject", body = "Body", sender, senderName };

    [FunctionalFact]
    public async Task GivenAListedSender_WhenSending_ThenMailgunReceivesItFromThatSender()
    {
        // Given
        using var api = Api(WithMoneta());

        // When
        var response = await api.SendAsync(SendingAs("moneta@mg.example.com"), Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("Moneta <moneta@mg.example.com>", Assert.Single(api.Sent).From);
    }

    [FunctionalFact]
    public async Task GivenAListedSenderInAnotherCase_WhenSending_ThenTheConfiguredSpellingIsUsed()
    {
        // Given
        using var api = Api(WithMoneta());

        // When
        await api.SendAsync(SendingAs("MONETA@MG.EXAMPLE.COM"), Key);

        // Then
        Assert.Equal("Moneta <moneta@mg.example.com>", Assert.Single(api.Sent).From);
    }

    [FunctionalFact]
    public async Task GivenTheDefaultSendersAddress_WhenSending_ThenItIsAccepted()
    {
        // Given
        using var api = Api(WithMoneta());

        // When
        var response = await api.SendAsync(SendingAs("client@mg.example.com"), Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("Client <client@mg.example.com>", Assert.Single(api.Sent).From);
    }

    [FunctionalFact]
    public async Task GivenASenderName_WhenSending_ThenItReplacesTheConfiguredName()
    {
        // Given
        using var api = Api(WithMoneta());

        // When
        await api.SendAsync(SendingAs("moneta@mg.example.com", "  Moneta Billing "), Key);

        // Then
        Assert.Equal("\"Moneta Billing\" <moneta@mg.example.com>", Assert.Single(api.Sent).From);
    }

    [FunctionalFact]
    public async Task GivenOnlyASenderName_WhenSending_ThenTheDefaultAddressCarriesIt()
    {
        // Given
        using var api = Api(WithMoneta());

        // When
        await api.SendAsync(SendingAs(null, "Moneta"), Key);

        // Then
        Assert.Equal("\"Moneta\" <client@mg.example.com>", Assert.Single(api.Sent).From);
    }

    [FunctionalFact]
    public async Task GivenAnUnlistedSender_WhenSending_ThenAnswers400AndSendsNothing()
    {
        // Given
        using var api = Api(WithMoneta());

        // When
        var response = await api.SendAsync(SendingAs("other@mg.example.com"), Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["This client may not send from this address."], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenAnUnlistedSender_WhenSendingAtTheMinuteLimit_ThenNoQuotaIsUsed()
    {
        // Given
        using var api = Api(WithMoneta(perMinute: "1"));
        await api.SendAsync(SendingAs("other@mg.example.com"), Key);

        // When
        var response = await api.SendAsync(SendingAs("moneta@mg.example.com"), Key);

        // Then
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [FunctionalFact]
    public async Task GivenASenderThatIsNotAnAddress_WhenSending_ThenAnswers400AndSendsNothing()
    {
        // Given
        using var api = Api(WithMoneta());

        // When
        var response = await api.SendAsync(SendingAs("moneta"), Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["sender must be one valid e-mail address."], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }

    [FunctionalFact]
    public async Task GivenASenderNameThatWouldAddAHeader_WhenSending_ThenAnswers400AndSendsNothing()
    {
        // Given
        using var api = Api(WithMoneta());

        // When
        var response = await api.SendAsync(SendingAs("moneta@mg.example.com", "Moneta\r\nBcc: x@y.z"), Key);

        // Then
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["senderName must not hold control or invisible formatting characters or any of \" < > @ \\."], await ErrorsOf(response));
        Assert.Empty(api.Sent);
    }
}
