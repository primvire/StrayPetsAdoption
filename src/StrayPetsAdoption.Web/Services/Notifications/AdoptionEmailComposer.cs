using System.Net;
using System.Text;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.ViewModels.Pets;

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
        var reviewUrl = $"{_baseUrl}/reviews?petId={pet.Id}";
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

        return new EmailMessage(rescuer.Email!, OneLine($"New adoption application for {pet.Name}"), text.ToString(), EmailBranding.WrapHtml(html.ToString()));
    }

    /// <summary>To the adopter: their application was approved.</summary>
    /// <param name="followUpUrl">Where the adopter continues with the rescuer.</param>
    public EmailMessage Approved(Pet pet, ApplicationUser rescuer, ApplicationUser adopter, string followUpUrl)
    {
        var url = $"{_baseUrl}{followUpUrl}";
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

        var html = new StringBuilder()
            .Append($"<p>Congratulations, {Encode(adopter.FullName)}!</p>")
            .Append($"<p><strong>{Encode(rescuer.DisplayName)}</strong> approved your application to adopt <strong>{Encode(pet.Name)}</strong>.</p>")
            .Append("<p>Next steps:</p><ul>");
        foreach (var step in steps)
        {
            html.Append($"<li>{Encode(step)}</li>");
        }

        html.Append("</ul>").Append($"<p><a href=\"{Encode(url)}\">Open the chat</a></p>");

        return new EmailMessage(adopter.Email!, OneLine($"Your application to adopt {pet.Name} was approved"), text.ToString(), EmailBranding.WrapHtml(html.ToString()));
    }

    /// <summary>To an applicant who was not chosen: a polite notice with a way to keep looking.</summary>
    /// <param name="adoptedByAnother">The pet went to another applicant, rather than the rescuer declining this one.</param>
    public EmailMessage Rejected(Pet pet, ApplicationUser rescuer, ApplicationUser adopter, bool adoptedByAnother)
    {
        var browseUrl = $"{_baseUrl}/pets";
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

        return new EmailMessage(adopter.Email!, OneLine($"Update on your application for {pet.Name}"), text.ToString(), EmailBranding.WrapHtml(html.ToString()));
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

        return new EmailMessage(recipient.Email!, OneLine($"New message about {pet.Name}"), text.ToString(), EmailBranding.WrapHtml(html.ToString()));
    }

    /// <summary>To a member: outcome of a valid ID or shelter certificate review. Never includes ID document files or details.</summary>
    public EmailMessage VerificationReviewed(ApplicationUser user, VerificationDocumentType type, bool approved, string? rejectionReason)
    {
        var docLabel = type == VerificationDocumentType.ValidId ? "valid ID" : "shelter certificate";
        var profileUrl = $"{_baseUrl}/profile";

        if (approved)
        {
            var isShelterUpgrade = type == VerificationDocumentType.ShelterCertificate;
            var canList = user.Role is UserRole.Rescuer or UserRole.Shelter;
            var nextUrl = isShelterUpgrade
                ? $"{_baseUrl}/my-pets"
                : canList ? $"{_baseUrl}/my-pets/new" : $"{_baseUrl}/pets";
            var nextLabel = isShelterUpgrade ? "Manage your pets" : canList ? "List a pet" : "Browse pets";
            var summary = isShelterUpgrade
                ? "Your shelter verification was approved. Your account now carries the Verified Shelter badge."
                : canList
                    ? "Your valid ID was approved. Your account is verified and you can now list pets for adoption."
                    : "Your valid ID was approved. Your account is verified and you can now apply to adopt pets.";
            var subject = isShelterUpgrade ? "Your shelter verification was approved" : "Your identity verification was approved";

            return BuildNotice(
                user,
                subject,
                summary,
                detailLabel: null,
                detailValue: null,
                [(nextLabel, nextUrl), ("Account and verification", profileUrl)]);
        }

        var declined = $"Your {docLabel} was not approved. Please review the reason below and upload a clearer document.";
        return BuildNotice(
            user,
            $"Your {docLabel} was not approved",
            declined,
            "Reason",
            rejectionReason ?? "No reason was provided.",
            [("Upload a new document", profileUrl)]);
    }

    /// <summary>To a member: their account was suspended or reinstated by an administrator.</summary>
    public EmailMessage UserModerated(ApplicationUser user, bool suspended, string reason)
    {
        if (suspended)
        {
            return BuildNotice(
                user,
                "Your account has been suspended",
                "An administrator suspended your account. You cannot sign in or manage applications, and any listings you posted are hidden from public view while suspended.",
                "Reason",
                reason,
                links: []);
        }

        return BuildNotice(
            user,
            "Your account has been reinstated",
            "An administrator reinstated your account. You can sign in again and your eligible listings are visible.",
            "Reason",
            reason,
            [("Log in", $"{_baseUrl}/login")]);
    }

    /// <summary>To a listing owner: an administrator approved, rejected, edited, removed, or restored their pet listing.</summary>
    public EmailMessage ListingModerated(Pet pet, ApplicationUser owner, ModerationAction action, string reason, string? moderationNote)
    {
        var summary = action switch
        {
            ModerationAction.ListingRemoved => $"Your listing for {pet.Name} (listing #{pet.Id}) was removed from public view by an administrator.",
            ModerationAction.ListingRestored => $"Your listing for {pet.Name} (listing #{pet.Id}) was restored to public view by an administrator.",
            ModerationAction.ListingApproved => $"Your listing for {pet.Name} (listing #{pet.Id}) was approved and is now posted publicly.",
            ModerationAction.ListingRejected => $"Your listing for {pet.Name} (listing #{pet.Id}) was not approved. It stays private; you can edit it and send it for review again.",
            _ => $"Your listing for {pet.Name} (listing #{pet.Id}) was updated by an administrator.",
        };
        var subject = action switch
        {
            ModerationAction.ListingRemoved => $"Your listing for {pet.Name} was removed",
            ModerationAction.ListingRestored => $"Your listing for {pet.Name} was restored",
            ModerationAction.ListingApproved => $"Your listing for {pet.Name} is now posted",
            ModerationAction.ListingRejected => $"Your listing for {pet.Name} was not approved",
            _ => $"Your listing for {pet.Name} was updated by an administrator",
        };
        var links = new List<(string Label, string Url)> { ("My pets", $"{_baseUrl}/my-pets") };
        if (action == ModerationAction.ListingRejected)
        {
            links.Add(("Edit and resubmit", $"{_baseUrl}/my-pets/{pet.Id}/edit"));
        }
        else if (action != ModerationAction.ListingRemoved)
        {
            links.Add(("View listing", $"{_baseUrl}/pets/{pet.Id}"));
        }

        var noteSuffix = action == ModerationAction.ListingEdited && !string.IsNullOrWhiteSpace(moderationNote)
            ? $"{reason}\nNote shown on listing: {moderationNote}"
            : reason;
        var detailLabel = action == ModerationAction.ListingRejected ? "Feedback" : "Reason";

        return BuildNotice(owner, subject, summary, detailLabel, noteSuffix, links);
    }

    /// <summary>To a member with a matching saved-search alert: a newly listed pet fits their filters.</summary>
    public EmailMessage SavedSearchMatch(Pet pet, ApplicationUser subscriber, string alertName)
    {
        var summary = $"A newly listed pet matches your saved search alert \"{alertName}\": {pet.Name} in {pet.Location}.";
        var details = $"{pet.Species} · {pet.Breed ?? "Mixed / unspecified"} · {Services.Pets.PetAge.AgeText(pet)} · {pet.Sex} · {pet.Size}";
        var links = new (string Label, string Url)[]
        {
            ("View pet", $"{_baseUrl}/pets/{pet.Id}"),
            ("Manage saved alerts", $"{_baseUrl}/saved-alerts"),
        };

        return BuildNotice(subscriber, $"New pet matching \"{alertName}\": {pet.Name}", summary, "Pet details", details, links);
    }

    /// <summary>To a pet owner: a member asked a pre-application question on their listing.</summary>
    public EmailMessage ListingQuestionAsked(Pet pet, ApplicationUser rescuer, ApplicationUser asker, string questionText)
    {
        var summary = $"{asker.DisplayName} asked a question on {pet.Name}'s listing.";
        var links = new (string Label, string Url)[]
        {
            ("Answer on listing", $"{_baseUrl}/pets/{pet.Id}#questions"),
        };

        return BuildNotice(rescuer, $"New question about {pet.Name}", summary, "Question", questionText, links);
    }

    /// <summary>To the member who asked: the pet owner answered their question on the listing.</summary>
    public EmailMessage ListingQuestionAnswered(Pet pet, ApplicationUser rescuer, ApplicationUser asker, string questionText, string answerText)
    {
        var summary = $"{rescuer.DisplayName} answered your question about {pet.Name}.";
        var links = new (string Label, string Url)[]
        {
            ("View answer on listing", $"{_baseUrl}/pets/{pet.Id}#questions"),
        };

        return BuildNotice(
            asker,
            $"{rescuer.DisplayName} answered your question about {pet.Name}",
            summary,
            "Answer",
            $"Q: {questionText}\nA: {answerText}",
            links);
    }

    /// <summary>To the adoption counterpart: a post-adoption milestone or photo update was shared.</summary>
    public EmailMessage AdoptionUpdatePosted(Pet pet, ApplicationUser author, ApplicationUser recipient, AdoptionMilestone milestone, string? note, string conversationPath)
    {
        var label = PetDisplay.Name(milestone);
        var summary = $"{author.DisplayName} shared a \"{label}\" update for {pet.Name}.";
        var links = new (string Label, string Url)[]
        {
            ("View update", $"{_baseUrl}{conversationPath}#updates"),
        };

        return BuildNotice(
            recipient,
            $"New {label.ToLowerInvariant()} update for {pet.Name}",
            summary,
            note is null ? null : "Update note",
            note,
            links);
    }

    /// <summary>To an administrator: a member reported another account for inappropriate behavior.</summary>
    public EmailMessage AccountReported(AccountReport report, ApplicationUser reporter, ApplicationUser reportedUser, ApplicationUser admin)
    {
        var reasonLabel = Moderation.AccountReportDisplay.ReasonLabel(report.Reason);
        var summary = $"{reporter.DisplayName} ({reporter.Email}) reported {reportedUser.DisplayName} ({reportedUser.Email}) for \"{reasonLabel}\".";
        var links = new (string Label, string Url)[]
        {
            ("Review account reports", $"{_baseUrl}/admin/reports"),
            ("Inspect reported account", $"{_baseUrl}/admin/users/details/{reportedUser.Id}"),
        };

        return BuildNotice(
            admin,
            $"New account report: {reportedUser.DisplayName}",
            summary,
            $"Report #{report.Id} details",
            report.Details,
            links);
    }

    /// <summary>To a member: an administrator issued a formal warning after reviewing a report.</summary>
    public EmailMessage UserWarned(ApplicationUser user, string reason) => BuildNotice(
        user,
        "Account warning from FurEver administrators",
        "An administrator reviewed a report about your account and issued a formal warning. Please follow our community guidelines to keep your account in good standing.",
        "Warning details",
        reason,
        [("Terms of Service", $"{_baseUrl}/terms")]);

    /// <summary>To an adopter: an administrator approved or hid their Happy Tail story.</summary>
    public EmailMessage HappyTailReviewed(HappyTailStory story, ApplicationUser adopter)
    {
        var petName = story.Pet?.Name ?? "your pet";
        if (story.IsApprovedForPublic)
        {
            return BuildNotice(
                adopter,
                $"Your Happy Tail about {petName} is published",
                $"An administrator approved your Happy Tail story \"{story.Title}\". It is now visible in our public Happy Tails gallery.",
                string.IsNullOrWhiteSpace(story.ModerationNote) ? null : "Note",
                story.ModerationNote,
                [("View your Happy Tail", $"{_baseUrl}{AdoptionNotifier.HappyTailPath(story.Id)}")]);
        }

        return BuildNotice(
            adopter,
            $"Your Happy Tail about {petName} needs changes",
            $"An administrator reviewed your Happy Tail story \"{story.Title}\" and did not publish it publicly yet. You can edit and resubmit it anytime.",
            string.IsNullOrWhiteSpace(story.ModerationNote) ? null : "Note",
            story.ModerationNote,
            [("Edit your Happy Tail", $"{_baseUrl}/happy-tails/share/{story.AdoptionApplicationId}")]);
    }

    /// <summary>To all verified rescuers and shelters: an urgent stray rescue alert was submitted.</summary>
    public EmailMessage RescueAlertSubmitted(RescueAlert alert, ApplicationUser responder)
    {
        var location = string.IsNullOrWhiteSpace(alert.Barangay)
            ? $"{alert.City} — {alert.Landmark}"
            : $"{alert.City}, {alert.Barangay} — {alert.Landmark}";
        var details = new StringBuilder()
            .AppendLine($"Location: {location}")
            .AppendLine($"Details: {alert.Description}");
        if (!string.IsNullOrWhiteSpace(alert.ReporterName))
        {
            details.AppendLine($"Reporter: {alert.ReporterName}");
        }
        if (!string.IsNullOrWhiteSpace(alert.GuardianContact))
        {
            details.AppendLine($"Adult/Guardian contact: {alert.GuardianContact}");
        }

        return BuildNotice(
            responder,
            $"[URGENT] Stray {alert.Species} needs help in {alert.City} — {alert.ConditionSummary}",
            $"A stray {alert.Species.ToLowerInvariant()} in {alert.City} ({alert.Urgency} urgency) needs immediate help: {alert.ConditionSummary}.",
            "Rescue Alert Details",
            details.ToString().TrimEnd(),
            [("View & Claim Rescue Alert", $"{_baseUrl}/rescue-alerts")]);
    }

    private static EmailMessage BuildNotice(
        ApplicationUser recipient,
        string subject,
        string summary,
        string? detailLabel,
        string? detailValue,
        IReadOnlyList<(string Label, string Url)> links)
    {
        var text = new StringBuilder()
            .AppendLine($"Hello {recipient.DisplayName},")
            .AppendLine()
            .AppendLine(summary);
        if (detailLabel is not null && !string.IsNullOrWhiteSpace(detailValue))
        {
            text.AppendLine().AppendLine($"{detailLabel}: {detailValue}");
        }
        foreach (var (label, url) in links)
        {
            text.AppendLine().AppendLine($"{label}: {url}");
        }

        var html = new StringBuilder()
            .Append($"<p>Hello {Encode(recipient.DisplayName)},</p>")
            .Append($"<p>{Encode(summary)}</p>");
        if (detailLabel is not null && !string.IsNullOrWhiteSpace(detailValue))
        {
            html.Append($"<p><strong>{Encode(detailLabel)}:</strong> <span style=\"white-space: pre-line\">{Encode(detailValue)}</span></p>");
        }
        foreach (var (label, url) in links)
        {
            html.Append($"<p><a href=\"{Encode(url)}\">{Encode(label)}</a></p>");
        }

        return new EmailMessage(recipient.Email!, OneLine(subject), text.ToString(), EmailBranding.WrapHtml(html.ToString()));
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
