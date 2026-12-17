using System.Globalization;
using FluentValidation;

namespace ArturRios.Hermes.WebApi.Emails;

/// <summary>The field rules of a send request. Its messages name fields and never repeat a value.</summary>
public sealed class SendEmailRequestValidator : AbstractValidator<SendEmailRequest>
{
    public const int MaximumSubjectLength = 200;
    public const int MaximumBodyLength = 10_000;
    public const int MaximumSenderNameLength = 64;

    private static readonly char[] ForbiddenInSenderName = ['"', '<', '>', '@', '\\'];

    public SendEmailRequestValidator()
    {
        RuleFor(request => request.To)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("to is required.")
            .Must(Mailbox.IsAddress).WithMessage("to must be one valid e-mail address.");

        RuleFor(request => request.Subject)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("subject is required.")
            .MaximumLength(MaximumSubjectLength).WithMessage($"subject must be at most {MaximumSubjectLength} characters.")
            .Must(subject => subject!.IndexOfAny(['\r', '\n']) < 0).WithMessage("subject must be a single line.");

        RuleFor(request => request.Body)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("body is required.")
            .MaximumLength(MaximumBodyLength).WithMessage($"body must be at most {MaximumBodyLength} characters.");

        RuleFor(request => request.ReplyTo)
            .Must(Mailbox.IsAddress).WithMessage("replyTo must be one valid e-mail address.")
            .When(request => request.ReplyTo is not null);

        RuleFor(request => request.Sender)
            .Must(Mailbox.IsAddress).WithMessage("sender must be one valid e-mail address.")
            .When(request => request.Sender is not null);

        RuleFor(request => request.SenderName)
            .Cascade(CascadeMode.Stop)
            .Must(name => name!.Trim().Length is > 0 and <= MaximumSenderNameLength)
            .WithMessage($"senderName must be 1 to {MaximumSenderNameLength} characters.")
            .Must(name => !name!.Any(IsInvisible) && name!.IndexOfAny(ForbiddenInSenderName) < 0)
            .WithMessage("senderName must not hold control or invisible formatting characters or any of \" < > @ \\.")
            .When(request => request.SenderName is not null);
    }

    /// <summary>
    /// A control character, or one that changes how the name reads without showing (FR-SN-03): a bidirectional override,
    /// a zero-width character, a byte order mark, a line or paragraph separator.
    /// </summary>
    public static bool IsInvisible(char character) =>
        char.IsControl(character) || char.GetUnicodeCategory(character) is UnicodeCategory.Format
            or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
