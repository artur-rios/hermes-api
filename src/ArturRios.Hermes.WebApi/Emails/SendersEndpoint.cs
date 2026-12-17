using ArturRios.Hermes.WebApi.Clients;
using ArturRios.Output;
using ArturRios.Util.WebApi.AspNetCore;

namespace ArturRios.Hermes.WebApi.Emails;

/// <summary>One sender a client may use: its address and the display name configured with it, if any.</summary>
public sealed record SenderView(string Address, string? Name);

/// <summary>
/// <c>GET /api/senders</c> (FR-SN-07, FR-SN-08): the calling client's senders, its default one first, so it can check an
/// address before naming it in a send. It answers no other client's, and uses no quota.
/// </summary>
public static class SendersEndpoint
{
    public const string Route = "/api/senders";
    public const string Listed = "The client's senders.";

    public static void Map(IEndpointRouteBuilder routes) => routes.MapGet(Route, Handle);

    private static IResult Handle(HttpContext context, ClientAuthenticator authenticator)
    {
        var client = authenticator.Authenticate(context.Request.Headers.Authorization);

        if (client is null)
        {
            var refusal = DataOutput<IReadOnlyList<SenderView>?>.New.WithError(SendEmailOutcomes.Unauthorized);

            return Results.Json(refusal, statusCode: refusal.ResolveStatusCode(statusMap: SendEmailOutcomes.StatusMap));
        }

        IReadOnlyList<SenderView> senders = client.Senders.Select(ViewOf).ToList();

        return Results.Json(DataOutput<IReadOnlyList<SenderView>?>.New.WithData(senders).WithMessage(Listed));
    }

    private static SenderView ViewOf(string sender)
    {
        var address = Mailbox.AddressOfSender(sender)!;
        var bracket = sender.LastIndexOf('<');
        var name = bracket < 0 ? null : sender[..bracket].Trim().Trim('"').Trim();

        return new SenderView(address, string.IsNullOrEmpty(name) ? null : name);
    }
}
