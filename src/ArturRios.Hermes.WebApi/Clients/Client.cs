using ArturRios.Hermes.WebApi.Emails;

namespace ArturRios.Hermes.WebApi.Clients;

/// <summary>A project allowed to call Hermes, as the environment configures it.</summary>
/// <param name="Id">Short name, used in logs and alerts and never accepted from a caller.</param>
/// <param name="KeyHashes">Lowercase hexadecimal SHA-256 hashes of the one or two active keys.</param>
/// <param name="Sender">The default sender of its messages, with an optional display name.</param>
/// <param name="Policy">Who the client may send to.</param>
/// <param name="LimitPerMinute">Messages per fixed minute.</param>
/// <param name="LimitPerDay">Messages per UTC day.</param>
/// <param name="Senders">
/// Every sender the client may send from, as configured: <paramref name="Sender"/> first, then its listed senders
/// (FR-SN-02).
/// </param>
public sealed record Client(
    string Id,
    IReadOnlyList<string> KeyHashes,
    string Sender,
    RecipientPolicy Policy,
    int LimitPerMinute,
    int LimitPerDay,
    IReadOnlyList<string> Senders)
{
    /// <summary>
    /// The configured sender whose address is <paramref name="address"/>, compared case-insensitively, or
    /// <see langword="null"/> when the client may not send from it.
    /// </summary>
    public string? SenderFor(string address) =>
        Senders.FirstOrDefault(sender =>
            string.Equals(Mailbox.AddressOfSender(sender), address, StringComparison.OrdinalIgnoreCase));
}
