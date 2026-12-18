using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;

namespace StrayPetsAdoption.Web.Validation;

/// <summary>
/// A quick check of an uploaded verification document before it reaches storage: not empty, within the size
/// limit, and named and labelled as one of the allowed formats. Storage still re-reads the content, so a renamed
/// file is refused there too. Leaves a missing file to <see cref="RequiredAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class VerificationUploadAttribute(VerificationDocumentType type) : ValidationAttribute
{
    public VerificationDocumentType Type { get; } = type;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not IFormFile file)
        {
            return ValidationResult.Success;
        }

        var rules = VerificationDocumentRules.For(Type);
        var members = validationContext.MemberName is { } name ? new[] { name } : null;
        if (file.Length is 0 or > VerificationDocumentRules.MaxBytes)
        {
            return new ValidationResult(rules.TooLargeMessage, members);
        }

        return IsAllowedFormat(file, rules) ? ValidationResult.Success : new ValidationResult(rules.WrongTypeMessage, members);
    }

    private static bool IsAllowedFormat(IFormFile file, VerificationDocumentRules rules)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var contentType = file.ContentType.ToLowerInvariant();
        if (rules.AllowsPdf && extension == ".pdf" && contentType == "application/pdf")
        {
            return true;
        }

        return VerificationDocumentRules.ImageExtensions.Contains(extension)
            && VerificationDocumentRules.ImageContentTypes.Contains(contentType);
    }
}
