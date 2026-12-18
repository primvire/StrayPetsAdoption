namespace StrayPetsAdoption.Web.Services.Addresses;

/// <summary>
/// A form with an address and a ZIP code field that the PHLPost hint helps fill: Edit Profile and the adoption
/// application (apply and edit). Implementing it, with the ZIP input and the shared _PostalCodeHint partial in the view,
/// is all a new address form needs; the fill-in rule, the hint text and the page script are shared.
/// </summary>
public interface IPostalCodeHintForm
{
    string? Region { get; }

    string? Province { get; }

    string? CityOrMunicipality { get; }

    string? Barangay { get; }

    /// <summary>The ZIP code as the member typed it or a hint filled it in (normalized only when saved).</summary>
    string? PostalCode { get; set; }

    /// <summary>
    /// True while the ZIP code is one a hint filled in and the member has not edited. Posted back with the form, so a
    /// form returned with errors, and the page script, still tell a suggested code from one the member typed.
    /// </summary>
    bool PostalCodeFromHint { get; set; }

    /// <summary>
    /// True when the form saves a ZIP code only with a barangay (the profile, where the address may stop at any level):
    /// there a hint fills the field only once a barangay is chosen, so it never blocks saving an unrelated change.
    /// </summary>
    bool PostalCodeHintNeedsBarangay { get; }
}

/// <summary>The one fill-in rule for every <see cref="IPostalCodeHintForm"/>, on the server side.</summary>
public static class PostalCodeHintForms
{
    /// <summary>The hint for the place chosen on the form; null when there is none or no city is chosen yet.</summary>
    public static PostalCodeHint? HintFor(this IPostalCodeHintForm form, IPostalCodeHintService hints) =>
        hints.ForPlace(form.Region, form.Province, form.CityOrMunicipality);

    /// <summary>What the field's help says and offers, given the code in the field and the hint for the place.</summary>
    public static PostalCodeAdvice AdviceFor(this IPostalCodeHintForm form, IPostalCodeHintService hints) =>
        PostalCodeAdvice.For(form.PostalCode, form.PostalCodeFromHint, form.HintFor(hints));

    /// <summary>True when a hint may fill the empty field now (always, or once a barangay is chosen where needed).</summary>
    public static bool MayFillPostalCode(this IPostalCodeHintForm form) =>
        !form.PostalCodeHintNeedsBarangay || !string.IsNullOrWhiteSpace(form.Barangay);

    /// <summary>
    /// Fills an empty ZIP code from the hint for the place already on the form (a saved profile or application),
    /// marked as from the hint so the member sees it is a suggestion. A code already there is never replaced, and a
    /// city with several codes fills nothing: see <see cref="PostalCodeAdvice.PrefillEmpty"/>.
    /// </summary>
    public static void ApplyPostalCodeHint(this IPostalCodeHintForm form, IPostalCodeHintService hints)
    {
        if (form.MayFillPostalCode() && PostalCodeAdvice.PrefillEmpty(form.PostalCode, form.HintFor(hints)) is { } zipCode)
        {
            form.PostalCode = zipCode;
            form.PostalCodeFromHint = true;
        }
    }
}
