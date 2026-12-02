using System.Net;
using System.Text;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Email;

namespace StrayPetsAdoption.Web.Services.Notifications;

/// <summary>
/// Builds the adoption emails. Every value a member typed is HTML-encoded in the HTML version and kept on one line
/// in the subject, so a name or answer cannot add markup, links or headers.
/// </summary>
public class AdoptionEmailComposer(string baseUrl)
{
    private readonly string _baseUrl = baseUrl.TrimEnd('/');

    /// <summary>To the rescuer or shelter: a new application for one of their pets.</summary>
    public EmailMessage NewApplication(AdoptionApplication application, Pet pet, ApplicationUser rescuer, ApplicationUser adopter)
    {
        var reviewUrl = $"{_baseUrl}/ApplicationReviews?petId={pet.Id}";
        var address = FullAddress(application);
        (string Label, string? Value)[] answers =
        [
            ("Applicant", adopter.FullName),
            ("Email", adopter.Email),
            ("Contact number", application.ContactNumber),
            ("Address", address),
            ("Living situation", application.LivingSituation),
            ("Other pets", application.OtherPets ?? "None"),
            ("Why they want to adopt", application.Reason),
        ];

        var text = new StringBuilder()
            .AppendLine($"Hello {rescuer.DisplayName},")
            .AppendLine()
            .AppendLine($"{adopter.FullName} applied to adopt {pet.Name} (listing #{pet.Id}).")
            .AppendLine();
        foreach (var (label, value) in answers)
        {
            text.AppendLine($"{label}: {value}");
        }

        text.AppendLine().AppendLine($"Review the application: {reviewUrl}");

        var html = new StringBuilder()
            .Append($"<p>Hello {Encode(rescuer.DisplayName)},</p>")
            .Append($"<p><strong>{Encode(adopter.FullName)}</strong> applied to adopt <strong>{Encode(pet.Name)}</strong> (listing #{pet.Id}).</p>")
            .Append("<table cellpadding=\"6\" style=\"border-collapse: collapse\">");
        foreach (var (label, value) in answers)
        {
            html.Append($"<tr><th align=\"left\" valign=\"top\">{Encode(label)}</th><td style=\"white-space: pre-line\">{Encode(value)}</td></tr>");
        }

        html.Append("</table>")
            .Append($"<p><a href=\"{Encode(reviewUrl)}\">Review the application</a></p>");

        return new EmailMessage(rescuer.Email!, OneLine($"New adoption application for {pet.Name}"), text.ToString(), html.ToString());
    }

    /// <summary>To the adopter: their application was approved.</summary>
    /// <param name="followUpUrl">Where the adopter continues with the rescuer.</param>
    /// <param name="happyTailPath">Where the adopter can share a Happy Tail later; null leaves the reminder out.</param>
    public EmailMessage Approved(Pet pet, ApplicationUser rescuer, ApplicationUser adopter, string followUpUrl, string? happyTailPath = null)
    {
        var url = $"{_baseUrl}{followUpUrl}";
        var reminder = $"In about 30 days, once {pet.Name} has settled in, share a Happy Tail: a short story and an \"after\" photo to encourage other adopters.";
        var shareUrl = happyTailPath is null ? null : $"{_baseUrl}{happyTailPath}";
        string[] steps =
        [
            $"{rescuer.DisplayName} will contact you to arrange the handover. Keep your phone nearby.",
            "Use the chat to agree on a day, time and safe place for the handover.",
            "Prepare food, water, a litter box or sleeping area, and a quiet room for the first days.",
            "Ask about vaccinations, deworming and any medicines your new pet needs.",
            "Bring a carrier or leash when you pick them up.",
        ];

        var text = new StringBuilder()
            .AppendLine($"Congratulations, {adopter.FullName}!")
            .AppendLine()
            .AppendLine($"{rescuer.DisplayName} approved your application to adopt {pet.Name}.")
            .AppendLine()
            .AppendLine("Next steps:");
        foreach (var step in steps)
        {
            text.AppendLine($"- {step}");
        }

        text.AppendLine().AppendLine($"Open the chat: {url}");
        if (shareUrl is not null)
        {
            text.AppendLine().AppendLine(reminder).AppendLine($"Share a Happy Tail: {shareUrl}");
        }

        var html = new StringBuilder()
            .Append($"<p>Congratulations, {Encode(adopter.FullName)}!</p>")
            .Append($"<p><strong>{Encode(rescuer.DisplayName)}</strong> approved your application to adopt <strong>{Encode(pet.Name)}</strong>.</p>")
            .Append("<p>Next steps:</p><ul>");
        foreach (var step in steps)
        {
            html.Append($"<li>{Encode(step)}</li>");
        }

        html.Append("</ul>").Append($"<p><a href=\"{Encode(url)}\">Open the chat</a></p>");
        if (shareUrl is not null)
        {
            html.Append($"<p>{Encode(reminder)} <a href=\"{Encode(shareUrl)}\">Share a Happy Tail</a></p>");
        }

        return new EmailMessage(adopter.Email!, OneLine($"Your application to adopt {pet.Name} was approved"), text.ToString(), html.ToString());
    }

    /// <summary>To an applicant who was not chosen: a polite notice with a way to keep looking.</summary>
    /// <param name="adoptedByAnother">The pet went to another applicant, rather than the rescuer declining this one.</param>
    public EmailMessage Rejected(Pet pet, ApplicationUser rescuer, ApplicationUser adopter, bool adoptedByAnother)
    {
        var browseUrl = $"{_baseUrl}/Pets";
        var reason = adoptedByAnother
            ? $"{pet.Name} has been adopted by another applicant, so your application was closed."
            : $"{rescuer.DisplayName} has decided not to go ahead with your application for {pet.Name}.";
        const string thanks = "Thank you for offering a home. Many other pets are still waiting, and you are welcome to apply for them.";

        var text = new StringBuilder()
            .AppendLine($"Hello {adopter.FullName},")
            .AppendLine()
            .AppendLine(reason)
            .AppendLine()
            .AppendLine(thanks)
            .AppendLine()
            .AppendLine($"Browse pets: {browseUrl}");

        var html = new StringBuilder()
            .Append($"<p>Hello {Encode(adopter.FullName)},</p>")
            .Append($"<p>{Encode(reason)}</p>")
            .Append($"<p>{Encode(thanks)}</p>")
            .Append($"<p><a href=\"{Encode(browseUrl)}\">Browse pets</a></p>");

        return new EmailMessage(adopter.Email!, OneLine($"Update on your application for {pet.Name}"), text.ToString(), html.ToString());
    }

    /// <summary>
    /// To a chat participant: a message is waiting. The text itself is not included, so it stays on the site,
    /// where the conversation's access rules apply.
    /// </summary>
    public EmailMessage NewChatMessage(Pet pet, ApplicationUser sender, ApplicationUser recipient, string chatPath)
    {
        var url = $"{_baseUrl}{chatPath}";
        var line = $"{sender.DisplayName} sent you a message about {pet.Name}.";
        const string note = "You will not get another email until you have read it.";

        var text = new StringBuilder()
            .AppendLine($"Hello {recipient.FullName},")
            .AppendLine()
            .AppendLine(line)
            .AppendLine()
            .AppendLine($"Read and reply: {url}")
            .AppendLine()
            .AppendLine(note);

        var html = new StringBuilder()
            .Append($"<p>Hello {Encode(recipient.FullName)},</p>")
            .Append($"<p>{Encode(line)}</p>")
            .Append($"<p><a href=\"{Encode(url)}\">Read and reply</a></p>")
            .Append($"<p>{Encode(note)}</p>");

        return new EmailMessage(recipient.Email!, OneLine($"New message about {pet.Name}"), text.ToString(), html.ToString());
    }

    /// <summary>To the adopter: their Happy Tail was published, or needs changes before it can be.</summary>
    /// <param name="link">The public story when published, otherwise the page to edit it.</param>
    public EmailMessage HappyTailReviewed(HappyTailStory story, Pet pet, ApplicationUser adopter, string link)
    {
        var url = $"{_baseUrl}{link}";
        var published = story.IsApprovedForPublic;
        var line = published
            ? $"Your Happy Tail \"{story.Title}\" about {pet.Name} is now published. Thank you for sharing it!"
            : $"Your Happy Tail \"{story.Title}\" about {pet.Name} needs a few changes before it can be published.";
        var action = published ? "See your story" : "Edit your story";

        var text = new StringBuilder().AppendLine($"Hello {adopter.FullName},").AppendLine().AppendLine(line);
        var html = new StringBuilder().Append($"<p>Hello {Encode(adopter.FullName)},</p>").Append($"<p>{Encode(line)}</p>");
        if (story.ModerationNote is not null)
        {
            text.AppendLine().AppendLine("A note from the administrator:").AppendLine(story.ModerationNote);
            html.Append("<p>A note from the administrator:</p>")
                .Append($"<blockquote style=\"white-space: pre-line\">{Encode(story.ModerationNote)}</blockquote>");
        }

        text.AppendLine().AppendLine($"{action}: {url}");
        html.Append($"<p><a href=\"{Encode(url)}\">{action}</a></p>");

        var subject = published ? $"Your Happy Tail about {pet.Name} is published" : $"Your Happy Tail about {pet.Name} needs changes";
        return new EmailMessage(adopter.Email!, OneLine(subject), text.ToString(), html.ToString());
    }

    public static string FullAddress(AdoptionApplication application) => string.Join(", ", new[]
    {
        application.StreetAddress,
        application.Barangay is null ? null : $"Barangay {application.Barangay}",
        application.CityOrMunicipality,
        application.Province,
        application.Region,
        application.PostalCode,
    }.Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string OneLine(string value) => string.Join(' ', value.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries));
}
