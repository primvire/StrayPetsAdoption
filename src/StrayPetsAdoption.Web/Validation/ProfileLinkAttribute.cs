using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Services.Profiles;

namespace StrayPetsAdoption.Web.Validation;

/// <summary>An optional https:// link, limited to the given sites when any are named.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ProfileLinkAttribute(params string[] allowedHosts) : ValidationAttribute
{
    public override bool IsValid(object? value) =>
        value is null || (value is string text && (string.IsNullOrWhiteSpace(text) || ProfileLinks.Normalize(text, allowedHosts) is not null));

    public override string FormatErrorMessage(string name) => allowedHosts.Length == 0
        ? $"{name} must be an https:// address."
        : $"{name} must be an https:// address on {allowedHosts[0]}.";
}
