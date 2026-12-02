using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Validation;

/// <summary>
/// A tick box that must be ticked, such as accepting the terms. Checked on the server only:
/// <c>[Range(typeof(bool), "true", "true")]</c> does the same there, but jQuery's client validation compares
/// "true" with "True" as text and refuses even a ticked box.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MustBeTrueAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => value is true;
}
