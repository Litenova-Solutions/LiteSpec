namespace Claimwick.Spending.Infrastructure.MailRelay.Parts;

/// <summary>One notification template: its subject and its body.</summary>
internal sealed record MessageTemplate(string Subject, string Body);
