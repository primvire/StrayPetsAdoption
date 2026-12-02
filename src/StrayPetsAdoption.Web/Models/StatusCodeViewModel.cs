namespace StrayPetsAdoption.Web.Models;

/// <summary>The friendly page shown for an error status code.</summary>
public record StatusCodeViewModel(int StatusCode, string Title, string Message)
{
    public static StatusCodeViewModel For(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => new(statusCode, "Request not accepted",
            "The form could not be processed. Go back, reload the page and try again."),
        StatusCodes.Status403Forbidden => new(statusCode, "Access denied",
            "Your account does not have access to this page."),
        StatusCodes.Status404NotFound => new(statusCode, "Page not found",
            "This page does not exist, or the item was removed or is not yours."),
        StatusCodes.Status413PayloadTooLarge => new(statusCode, "Upload too large",
            "The files you sent are too large. Choose smaller files and try again."),
        StatusCodes.Status429TooManyRequests => new(statusCode, "Too many attempts",
            "You tried this too many times in a short period. Wait a minute, then try again."),
        _ => new(statusCode, "Something went wrong", "The page could not be shown. Please try again."),
    };
}
