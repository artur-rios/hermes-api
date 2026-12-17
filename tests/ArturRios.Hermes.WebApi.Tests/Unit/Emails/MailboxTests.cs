using ArturRios.Hermes.WebApi.Emails;
using ArturRios.Util.Test.Attributes;

namespace ArturRios.Hermes.WebApi.Tests.Unit.Emails;

public class MailboxTests
{
    private const string Address = "a@mg.example.com";

    [UnitTheory]
    [InlineData(Address)]
    [InlineData("Acme <a@mg.example.com>")]
    [InlineData("\"Acme, Inc\" <a@mg.example.com>")]
    [InlineData("Acme <A@MG.example.com>")]
    [InlineData("Acme   <a@mg.example.com>")]
    public void GivenOneMailbox_WhenReadingTheSender_ThenItsAddressIsReturned(string sender)
    {
        // When
        var address = Mailbox.AddressOfSender(sender);

        // Then
        Assert.Equal(Address, address, ignoreCase: true);
    }

    [UnitTheory]
    [InlineData("not-an-address")]
    [InlineData("")]
    [InlineData("<a@mg.example.com>")]
    [InlineData("x@other.example.com, y <a@mg.example.com>")]
    [InlineData("\"x\" <e@other.example.com>, \"y\" <a@mg.example.com>")]
    [InlineData("a@mg.example.com\r\nBcc: c@example.com")]
    [InlineData(null)]
    [InlineData("x@other.example.com <a@mg.example.com>")]
    [InlineData("Acme; Inc <a@mg.example.com>")]
    [InlineData("Acme <a@mg.example.com> trailing")]
    public void GivenAnythingButOneMailbox_WhenReadingTheSender_ThenThereIsNoAddress(string? sender)
    {
        // When
        var address = Mailbox.AddressOfSender(sender);

        // Then
        Assert.Null(address);
    }

    [UnitTheory]
    [InlineData(Address)]
    [InlineData("A@MG.Example.com")]
    [InlineData("first.last+tag@sub.mg.example.com")]
    public void GivenOneAddress_WhenChecked_ThenItIsAnAddress(string value)
    {
        // When
        var isAddress = Mailbox.IsAddress(value);

        // Then
        Assert.True(isAddress);
    }

    [UnitTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-address")]
    [InlineData("Acme <a@mg.example.com>")]
    [InlineData("a@mg.example.com, b@mg.example.com")]
    [InlineData(" a@mg.example.com")]
    [InlineData("a@mg.example.com ")]
    [InlineData("<a@mg.example.com>")]
    [InlineData("\"x@evil.example.com, y\"@example.com")]
    [InlineData("a@localhost")]
    [InlineData("a@example.com.")]
    [InlineData("a@[127.0.0.1]")]
    [InlineData("x@[a@b.c]")]
    public void GivenAnythingButOneBareAddress_WhenChecked_ThenItIsNotAnAddress(string? value)
    {
        // When
        var isAddress = Mailbox.IsAddress(value);

        // Then
        Assert.False(isAddress);
    }

    [UnitTheory]
    [InlineData("to@example.com")]
    [InlineData("  TO@Example.com ")]
    public void GivenAnAddress_WhenReferencingIt_ThenItIsTheFirstTwelveHexCharactersOfItsHash(string address)
    {
        // Given
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("to@example.com"u8));

        // When
        var reference = Mailbox.Reference(address);

        // Then
        Assert.Equal(hash[..12], reference);
    }

    [UnitTheory]
    [InlineData(Address)]
    [InlineData("\"a@b\"@mg.example.com")]
    public void GivenAnAddress_WhenReadingItsDomain_ThenItIsWhatFollowsTheLastAt(string address)
    {
        // When
        var domain = Mailbox.DomainOf(address);

        // Then
        Assert.Equal("mg.example.com", domain);
    }
    [UnitFact]
    public void GivenASenderWithADisplayName_WhenGivingItAnotherName_ThenOnlyTheAddressIsKept()
    {
        // When
        var sender = Mailbox.WithDisplayName("Moneta <m@x.com>", "New");

        // Then
        Assert.Equal("\"New\" <m@x.com>", sender);
    }

    [UnitFact]
    public void GivenNoName_WhenGivingASenderADisplayName_ThenTheSenderIsUnchanged()
    {
        // When
        var sender = Mailbox.WithDisplayName("Moneta <m@x.com>", null);

        // Then
        Assert.Equal("Moneta <m@x.com>", sender);
    }

    [UnitTheory]
    [InlineData("Moneta <moneta@mg.example.com>", "Moneta")]
    [InlineData("\"Ann \\\"The\\\" Bee\" <a@mg.example.com>", "Ann \"The\" Bee")]
    [InlineData("\"Smith, Ann\" <a@mg.example.com>", "Smith, Ann")]
    [InlineData("Name <\"a<b\"@mg.example.com>", "Name")]
    public void GivenASenderWithADisplayName_WhenItsNameIsRead_ThenItIsTheNameUnquoted(string sender, string name)
    {
        // When
        var read = Mailbox.DisplayNameOfSender(sender);

        // Then
        Assert.Equal(name, read);
    }

    [UnitTheory]
    [InlineData("moneta@mg.example.com")]
    [InlineData("a@x.com, b@x.com")]
    [InlineData(null)]
    public void GivenASenderWithoutADisplayName_WhenItsNameIsRead_ThenThereIsNone(string? sender)
    {
        // When
        var read = Mailbox.DisplayNameOfSender(sender);

        // Then
        Assert.Null(read);
    }
}
