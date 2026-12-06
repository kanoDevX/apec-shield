namespace ApecShield.Application.Features.Compliance;

/// <summary>Title and Markdown text. Placeholders such as <c>{{College.LegalName}}</c> are filled in when the text is shown.</summary>
public sealed record SaveLegalDocumentRequest(string Title, string Body);
