namespace StrayPetsAdoption.Web.Services.Photos;

/// <summary>
/// Photo folders. Every category gets the same validation and sanitizing. All are public under <c>/uploads</c>
/// except <see cref="Chat"/>, which is kept outside it and served only to a conversation's participants.
/// </summary>
public enum PhotoCategory
{
    Pets,
    Avatars,
    Chat,

    /// <summary>Happy Tail "after" photos. Public, like pet photos; a story itself is shown only once approved.</summary>
    Stories,
}
