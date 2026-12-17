using System.Text.Json.Serialization;

namespace ArturRios.Hermes.WebApi.Emails;

/// <summary>
/// One message to send. It exists only while the request is handled. An unknown field is refused, so a request can
/// never appear to set a client: that comes from the key. <see cref="Sender"/> only chooses among the key's own
/// senders (FR-SN-02), and <see cref="SenderName"/> only names the one chosen (FR-SN-04).
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SendEmailRequest(
    string? To,
    string? Subject,
    string? Body,
    string? ReplyTo,
    string? Sender = null,
    string? SenderName = null);
