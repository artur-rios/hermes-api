using System.Globalization;
using ArturRios.Hermes.WebApi.Clients;
using ArturRios.Util.Test.Attributes;

namespace ArturRios.Hermes.WebApi.Tests.Unit.Clients;

public class ClientConfigurationTests
{
    private static ClientDirectory Load(ClientSettings settings, bool isProduction = false) =>
        ClientConfiguration.Load(settings.Build(), isProduction);

    private static string Refusal(ClientSettings settings, bool isProduction = false) =>
        Assert.Throws<InvalidConfigurationException>(() => Load(settings, isProduction)).Message;

    [UnitFact]
    public void GivenAValidClient_WhenLoading_ThenTheDirectoryHoldsIt()
    {
        // Given
        var hash = ClientSettings.KeyHash();
        var settings = new ClientSettings().Client(0, "personal-page", hash);

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.Equal("personal-page", client.Id);
        Assert.Equal([hash], client.KeyHashes);
        Assert.Equal("Client <client@mg.example.com>", client.Sender);
        Assert.Equal(5, client.LimitPerMinute);
        Assert.Equal(50, client.LimitPerDay);
        Assert.True(client.Policy.Permits("owner@example.com"));
    }

    [UnitFact]
    public void GivenNoClients_WhenLoading_ThenTheDirectoryIsEmpty()
    {
        // When
        var directory = Load(new ClientSettings());

        // Then
        Assert.Empty(directory.Clients);
    }

    [UnitTheory]
    [InlineData("SENDER")]
    [InlineData("RECIPIENTPOLICY")]
    [InlineData("LIMITPERMINUTE")]
    [InlineData("LIMITPERDAY")]
    public void GivenAMissingSetting_WhenLoading_ThenItRefusesAndNamesTheClientAndTheSetting(string setting)
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Remove(0, setting);

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("personal-page", message);
        Assert.Contains(setting, message);
    }

    [UnitFact]
    public void GivenAClientWithoutAnId_WhenLoading_ThenItRefusesAndNamesItsPosition()
    {
        // Given
        var settings = new ClientSettings().Client(0, "first").Client(1, "second").Remove(1, "ID");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("#1", message);
        Assert.Contains("ID", message);
    }

    [UnitTheory]
    [InlineData("SENDER", "not-an-address")]
    [InlineData("SENDER", "a@mg.example.com, b@mg.example.com")]
    [InlineData("RECIPIENTPOLICY", "everyone")]
    [InlineData("RECIPIENTPOLICY", "FIXED")]
    [InlineData("LIMITPERMINUTE", "0")]
    [InlineData("LIMITPERMINUTE", "-1")]
    [InlineData("LIMITPERMINUTE", "many")]
    [InlineData("LIMITPERMINUTE", "+5")]
    [InlineData("LIMITPERMINUTE", "2147483648")]
    [InlineData("LIMITPERDAY", "0")]
    [InlineData("LIMITPERDAY", "1.5")]
    [InlineData("LIMITPERDAY", "1,000")]
    [InlineData("LIMITPERDAY", "1e3")]
    public void GivenAnInvalidSetting_WhenLoading_ThenItRefusesAndNamesTheClientAndTheSetting(string setting, string value)
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, setting, value);

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("personal-page", message);
        Assert.Contains(setting, message);
    }

    [UnitFact]
    public void GivenAClientWithNoKey_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Remove(0, "KEYHASHES:0");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("KEYHASHES", message);
    }

    [UnitFact]
    public void GivenAClientWithThreeKeys_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page")
            .Set(0, "KEYHASHES:1", ClientSettings.KeyHash())
            .Set(0, "KEYHASHES:2", ClientSettings.KeyHash());

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("KEYHASHES", message);
    }

    [UnitFact]
    public void GivenAClientReplacingItsKey_WhenLoading_ThenBothKeysAreActive()
    {
        // Given
        var second = ClientSettings.KeyHash();
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "KEYHASHES:1", second);

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.Equal(2, client.KeyHashes.Count);
        Assert.Contains(second, client.KeyHashes);
    }

    [UnitTheory]
    [InlineData("abc123")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public void GivenAKeyHashThatIsNotASha256_WhenLoading_ThenItRefuses(string hash)
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page", hash);

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("KEYHASHES", message);
    }

    [UnitFact]
    public void GivenAnUppercaseKeyHash_WhenLoading_ThenItIsHeldInLowercase()
    {
        // Given
        var hash = ClientSettings.KeyHash();
        var settings = new ClientSettings().Client(0, "personal-page", hash.ToUpperInvariant());

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.Equal([hash], client.KeyHashes);
    }

    [UnitFact]
    public void GivenARefusedKeyHash_WhenLoading_ThenTheMessageDoesNotRepeatIt()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page", "abc123");

        // When
        var message = Refusal(settings);

        // Then
        Assert.DoesNotContain("abc123", message);
    }

    [UnitFact]
    public void GivenAFixedPolicyWithNoRecipients_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Remove(0, "ALLOWEDRECIPIENTS:0");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("ALLOWEDRECIPIENTS", message);
    }

    [UnitFact]
    public void GivenAFixedPolicyWithAnInvalidRecipient_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "ALLOWEDRECIPIENTS:0", "not-an-address");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("ALLOWEDRECIPIENTS", message);
    }

    [UnitFact]
    public void GivenAnAnyPolicyWithNoRecipients_WhenLoading_ThenItPermitsAnyone()
    {
        // Given
        var settings = new ClientSettings().Client(0, "heimdall")
            .Set(0, "RECIPIENTPOLICY", "any")
            .Remove(0, "ALLOWEDRECIPIENTS:0");

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.True(client.Policy.Permits("anyone@example.org"));
    }

    [UnitFact]
    public void GivenTwoClientsWithTheSameId_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Client(1, "personal-page");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("personal-page", message);
    }

    [UnitFact]
    public void GivenTwoClientsSharingAKeyHash_WhenLoading_ThenItRefusesWithoutRepeatingTheHash()
    {
        // Given
        var hash = ClientSettings.KeyHash();
        var settings = new ClientSettings().Client(0, "first", hash).Client(1, "second", hash);

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("KEYHASHES", message);
        Assert.DoesNotContain(hash, message);
    }

    [UnitFact]
    public void GivenMailgunAndASenderOffItsDomain_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page", sender: "client@other.example.com").WithMailgun();

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("personal-page", message);
        Assert.Contains("SENDER", message);
    }

    [UnitFact]
    public void GivenMailgunAndASenderOnItsDomain_WhenLoading_ThenItIsAccepted()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page", sender: "Client <client@MG.example.com>").WithMailgun();

        // When
        var directory = Load(settings);

        // Then
        Assert.Single(directory.Clients);
    }

    [UnitFact]
    public void GivenNoMailgun_WhenASenderIsOnAnyDomain_ThenItIsAccepted()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page", sender: "client@other.example.com");

        // When
        var directory = Load(settings);

        // Then
        Assert.Single(directory.Clients);
    }

    [UnitTheory]
    [InlineData("MAILGUN_API_KEY")]
    [InlineData("MAILGUN_DOMAIN")]
    public void GivenProductionWithoutMailgun_WhenLoading_ThenItRefuses(string missing)
    {
        // Given
        var settings = new ClientSettings().ReadyForProduction().Global(missing, null);

        // When
        var message = Refusal(settings, isProduction: true);

        // Then
        Assert.Contains(missing, message);
    }

    [UnitFact]
    public void GivenProductionWithoutAnAlertAddress_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().ReadyForProduction().Global("HERMES_ALERT_TO", " ");

        // When
        var message = Refusal(settings, isProduction: true);

        // Then
        Assert.Contains("HERMES_ALERT_TO", message);
    }

    [UnitFact]
    public void GivenAnInvalidAlertAddress_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Global("HERMES_ALERT_TO", "not-an-address");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("HERMES_ALERT_TO", message);
    }

    [UnitFact]
    public void GivenProductionFullyConfigured_WhenLoading_ThenItIsAccepted()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").ReadyForProduction();

        // When
        var directory = Load(settings, isProduction: true);

        // Then
        Assert.Single(directory.Clients);
    }

    [UnitFact]
    public void GivenAnInvalidSecondKeyHash_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "KEYHASHES:1", "abc123");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("KEYHASHES", message);
    }

    [UnitFact]
    public void GivenASecondKeySharedWithAnotherClient_WhenLoading_ThenItRefuses()
    {
        // Given
        var shared = ClientSettings.KeyHash();
        var settings = new ClientSettings().Client(0, "first", shared).Client(1, "second").Set(1, "KEYHASHES:1", shared);

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("second", message);
        Assert.Contains("KEYHASHES", message);
    }

    [UnitFact]
    public void GivenAnInvalidSecondRecipient_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "ALLOWEDRECIPIENTS:1", "not-an-address");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("ALLOWEDRECIPIENTS", message);
    }

    [UnitFact]
    public void GivenAGapInTheIndexes_WhenAClientHasNoId_ThenItIsNamedByItsOwnIndex()
    {
        // Given
        var settings = new ClientSettings().Client(0, "first").Client(2, "third").Remove(2, "ID");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("#2", message);
    }

    [UnitFact]
    public void GivenIdsDifferingOnlyInSurroundingSpaces_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Client(1, "personal-page ");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("ID", message);
    }

    [UnitTheory]
    [InlineData("not an address")]
    [InlineData("alerts@other.example.com")]
    public void GivenMailgunAndAnUnusableDefaultSender_WhenLoading_ThenItRefuses(string sender)
    {
        // Given
        var settings = new ClientSettings().WithMailgun().Global("MAILGUN_FROM", sender);

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("MAILGUN_FROM", message);
    }

    [UnitFact]
    public void GivenMailgunAndADefaultSenderOnItsDomain_WhenLoading_ThenItIsAccepted()
    {
        // Given
        var settings = new ClientSettings().WithMailgun().Global("MAILGUN_FROM", "Hermes <hermes@mg.example.com>");

        // When
        var directory = Load(settings);

        // Then
        Assert.Empty(directory.Clients);
    }

    [UnitFact]
    public void GivenNoMailgun_WhenADefaultSenderIsSet_ThenItIsNotChecked()
    {
        // Given
        var settings = new ClientSettings().Global("MAILGUN_FROM", "not an address");

        // When
        var directory = Load(settings);

        // Then
        Assert.Empty(directory.Clients);
    }

    [UnitFact]
    public void GivenSeveralProblems_WhenLoading_ThenTheRefusalListsThemAll()
    {
        // Given
        var settings = new ClientSettings().Client(0, "first").Remove(0, "SENDER").Client(1, "second").Remove(1, "LIMITPERDAY");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("SENDER", message);
        Assert.Contains("LIMITPERDAY", message);
    }

    [UnitFact]
    public void GivenSeveralProblems_WhenLoading_ThenEachIsAProblemOfItsOwnOnALineOfItsOwn()
    {
        // Given
        var settings = new ClientSettings().Client(0, "first").Remove(0, "SENDER").Client(1, "second").Remove(1, "LIMITPERDAY");

        // When
        var refusal = Assert.Throws<InvalidConfigurationException>(() => Load(settings));

        // Then
        Assert.Equal(["Client 'first': SENDER is required.", "Client 'second': LIMITPERDAY is required."], refusal.Problems);
        Assert.Equal(string.Join(Environment.NewLine, refusal.Problems), refusal.Message);
    }

    [UnitFact]
    public void GivenAClientWithSeveralProblems_WhenLoading_ThenItIsLeftOutAndEveryProblemIsListed()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page")
            .Set(0, "RECIPIENTPOLICY", "everyone")
            .Set(0, "LIMITPERMINUTE", "0");

        // When
        var refusal = Assert.Throws<InvalidConfigurationException>(() => Load(settings));

        // Then
        Assert.Equal(2, refusal.Problems.Count);
    }

    [UnitTheory]
    [InlineData("")]
    [InlineData("   ")]
    public void GivenABlankId_WhenLoading_ThenItRefusesAndNamesItsPosition(string id)
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "ID", id);

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("Client '#0': ID is required.", message);
    }

    [UnitFact]
    public void GivenAnIdWithSurroundingSpaces_WhenLoading_ThenItIsHeldTrimmed()
    {
        // Given
        var settings = new ClientSettings().Client(0, " personal-page ");

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.Equal("personal-page", client.Id);
    }

    [UnitFact]
    public void GivenIdsDifferingOnlyInCase_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Client(1, "Personal-Page");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("ID is used by more than one client", message);
    }

    [UnitFact]
    public void GivenAKeyHashWithSurroundingSpaces_WhenLoading_ThenItIsHeldTrimmed()
    {
        // Given
        var hash = ClientSettings.KeyHash();
        var settings = new ClientSettings().Client(0, "personal-page", $"  {hash} ");

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.Equal([hash], client.KeyHashes);
    }

    [UnitFact]
    public void GivenOnlyBlankKeyHashes_WhenLoading_ThenItRefusesAsHoldingNoKey()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page", " ").Set(0, "KEYHASHES:1", "");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("KEYHASHES must hold one or two keys, and holds 0.", message);
    }

    [UnitFact]
    public void GivenTheSameKeyHashTwiceForOneClient_WhenLoading_ThenItRefuses()
    {
        // Given
        var hash = ClientSettings.KeyHash();
        var settings = new ClientSettings().Client(0, "personal-page", hash).Set(0, "KEYHASHES:1", hash);

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("KEYHASHES holds a key already used by client 'personal-page'", message);
        Assert.DoesNotContain(hash, message);
    }

    [UnitFact]
    public void GivenTwoClientsSharingAKeyHashInDifferentCases_WhenLoading_ThenItRefuses()
    {
        // Given
        var hash = ClientSettings.KeyHash();
        var settings = new ClientSettings().Client(0, "first", hash).Client(1, "second", hash.ToUpperInvariant());

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("Client 'second': KEYHASHES holds a key already used by client 'first'.", message);
    }

    [UnitFact]
    public void GivenAFixedPolicyWithRecipientsAmongBlanksAndSpaces_WhenLoading_ThenOnlyTheTrimmedRecipientsArePermitted()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page")
            .Set(0, "ALLOWEDRECIPIENTS:0", " owner@example.com ")
            .Set(0, "ALLOWEDRECIPIENTS:1", " ");

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.True(client.Policy.Permits("owner@example.com"));
        Assert.False(client.Policy.Permits("stranger@example.com"));
    }

    [UnitFact]
    public void GivenAnAnyPolicyWithRecipientsListed_WhenLoading_ThenTheListIsIgnored()
    {
        // Given
        var settings = new ClientSettings().Client(0, "heimdall")
            .Set(0, "RECIPIENTPOLICY", "any")
            .Set(0, "ALLOWEDRECIPIENTS:0", "not-an-address");

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.True(client.Policy.Permits("anyone@example.org"));
    }

    [UnitFact]
    public void GivenProductionWithAnInvalidAlertAddress_WhenLoading_ThenItRefusesAsInvalidNotMissing()
    {
        // Given
        var settings = new ClientSettings().ReadyForProduction().Global("HERMES_ALERT_TO", "not-an-address");

        // When
        var message = Refusal(settings, isProduction: true);

        // Then
        Assert.Contains("HERMES_ALERT_TO is not one valid e-mail address.", message);
        Assert.DoesNotContain("is required in production", message);
    }

    [UnitFact]
    public void GivenProductionWithNothingConfigured_WhenLoading_ThenItNamesEveryMissingSetting()
    {
        // When
        var refusal = Assert.Throws<InvalidConfigurationException>(() => Load(new ClientSettings(), isProduction: true));

        // Then
        Assert.Equal(
            ["MAILGUN_API_KEY is required in production.", "MAILGUN_DOMAIN is required in production.", "HERMES_ALERT_TO is required in production."],
            refusal.Problems);
    }

    [UnitFact]
    public void GivenOutsideProductionWithNothingConfigured_WhenLoading_ThenNothingIsRequired()
    {
        // When
        var directory = Load(new ClientSettings());

        // Then
        Assert.Empty(directory.Clients);
    }

    [UnitFact]
    public void GivenMailgunAndASenderOffItsDomain_WhenLoading_ThenTheRefusalNamesTheDomain()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page", sender: "client@other.example.com").WithMailgun();

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("Client 'personal-page': SENDER is not on the Mailgun domain mg.example.com.", message);
    }

    [UnitFact]
    public void GivenMailgunAndADefaultSenderOnASubdomain_WhenLoading_ThenItRefuses()
    {
        // Given
        var settings = new ClientSettings().WithMailgun().Global("MAILGUN_FROM", "hermes@sub.mg.example.com");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("MAILGUN_FROM is not on the Mailgun domain mg.example.com.", message);
    }

    [UnitTheory]
    [InlineData("pt-BR", "1.000")]
    [InlineData("pt-BR", "1,5")]
    [InlineData("de-DE", "1.000")]
    [InlineData("ar-SA", "\u0665")]
    public void GivenACultureThatReadsNumbersOtherwise_WhenALimitIsWrittenItsWay_ThenItIsStillRefused(string culture, string value)
    {
        // Given
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "LIMITPERDAY", value);

        try
        {
            // When
            var message = Refusal(settings);

            // Then
            Assert.Contains("LIMITPERDAY must be a whole number greater than zero.", message);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [UnitFact]
    public void GivenAPortugueseCulture_WhenALimitIsAPlainNumber_ThenItIsRead()
    {
        // Given
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "LIMITPERDAY", "1000");

        try
        {
            // When
            var client = Assert.Single(Load(settings).Clients);

            // Then
            Assert.Equal(1000, client.LimitPerDay);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
    [UnitFact]
    public void GivenSendersListed_WhenLoading_ThenSendersHoldsTheDefaultFirstThenTheList()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page")
            .Set(0, "SENDERS:0", "Moneta <moneta@mg.example.com>")
            .Set(0, "SENDERS:1", "fortuna@mg.example.com");

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.Equal(["Client <client@mg.example.com>", "Moneta <moneta@mg.example.com>", "fortuna@mg.example.com"],
            client.Senders);
    }

    [UnitFact]
    public void GivenNoSenders_WhenLoading_ThenSendersHoldsOnlyTheDefault()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page");

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.Equal(["Client <client@mg.example.com>"], client.Senders);
    }

    [UnitFact]
    public void GivenASendersEntryThatIsNotOneMailbox_WhenLoading_ThenItRefusesNamingTheClientAndSenders()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "SENDERS:0", "a@x.com, b@x.com");

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("Client 'personal-page'", message);
        Assert.Contains("SENDERS holds a value that is not one e-mail address, optionally with a display name.", message);
    }

    [UnitFact]
    public void GivenMailgunAndASendersEntryOffItsDomain_WhenLoading_ThenTheRefusalNamesTheDomain()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page")
            .Set(0, "SENDERS:0", "Moneta <moneta@other.example.com>").WithMailgun();

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("Client 'personal-page'", message);
        Assert.Contains("SENDERS holds an address not on the Mailgun domain mg.example.com.", message);
    }

    [UnitFact]
    public void GivenMailgunAndSendersOnItsDomain_WhenLoading_ThenTheyAreAccepted()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page")
            .Set(0, "SENDERS:0", "Moneta <moneta@MG.example.com>").WithMailgun();

        // When
        var client = Assert.Single(Load(settings).Clients);

        // Then
        Assert.Equal(2, client.Senders.Count);
    }

    [UnitFact]
    public void GivenAListedAddressInAnotherCase_WhenFindingItsSender_ThenTheConfiguredSenderIsReturned()
    {
        // Given
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "SENDERS:0", "Moneta <moneta@mg.example.com>");
        var client = Assert.Single(Load(settings).Clients);

        // When
        var listed = client.SenderFor("MONETA@mg.example.com");
        var unlisted = client.SenderFor("other@mg.example.com");

        // Then
        Assert.Equal("Moneta <moneta@mg.example.com>", listed);
        Assert.Null(unlisted);
    }

    [UnitFact]
    public void GivenTheDefaultSendersAddress_WhenFindingItsSender_ThenTheDefaultSenderIsReturned()
    {
        // Given
        var client = Assert.Single(Load(new ClientSettings().Client(0, "personal-page")).Clients);

        // When
        var sender = client.SenderFor("client@mg.example.com");

        // Then
        Assert.Equal("Client <client@mg.example.com>", sender);
    }

    [UnitTheory]
    [InlineData("Moneta <moneta@mg.example.com>", "Other <MONETA@mg.example.com>")]
    [InlineData("Client again <client@mg.example.com>", null)]
    public void GivenOneAddressConfiguredTwice_WhenLoading_ThenItRefusesNamingTheClientAndSenders(string first,
        string? second)
    {
        // Given: the default sender is client@mg.example.com.
        var settings = new ClientSettings().Client(0, "personal-page").Set(0, "SENDERS:0", first);
        if (second is not null)
        {
            settings.Set(0, "SENDERS:1", second);
        }

        // When
        var message = Refusal(settings);

        // Then
        Assert.Contains("Client 'personal-page'", message);
        Assert.Contains("SENDERS lists an address more than once, or repeats SENDER's.", message);
    }
}
