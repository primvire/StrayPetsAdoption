using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Primitives;

namespace StrayPetsAdoption.Web.Hosting;

/// <summary>PostgreSQL text cannot contain the null character, and no valid form does.</summary>
public class RejectNullCharactersFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (request.Query.Any(HasNull)
            || context.RouteData.Values.Values.Any(value => value is string text && text.Contains('\0'))
            || (request.HasFormContentType && await FormHasNullAsync(request)))
        {
            context.Result = new BadRequestResult();
            return;
        }

        await next();
    }

    private static async Task<bool> FormHasNullAsync(HttpRequest request)
    {
        try
        {
            return (await request.ReadFormAsync()).Any(HasNull);
        }
        catch (InvalidDataException)
        {
            // URL-encoded forms with a null character are rejected while being read.
            return true;
        }
    }

    private static bool HasNull(KeyValuePair<string, StringValues> field) =>
        field.Value.Any(value => value?.Contains('\0') == true);
}
