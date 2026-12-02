namespace StrayPetsAdoption.Web.Services.Email;

/// <param name="Body">Plain text; always sent, and shown by mail apps that do not display HTML.</param>
/// <param name="HtmlBody">Optional HTML version. Every member-entered value in it must be HTML-encoded.</param>
public record EmailMessage(string To, string Subject, string Body, string? HtmlBody = null);
