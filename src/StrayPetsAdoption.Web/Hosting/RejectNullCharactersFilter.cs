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
        var invalid = request.Query.Any(HasNull)
            || (request.HasFormContentType && (await request.ReadFormAsync()).Any(HasNull))
            || context.RouteData.Values.Values.Any(value => value is string text && text.Contains('\0'));

        if (invalid)
        {
            context.Result = new BadRequestResult();
            return;
        }

        await next();
    }

    private static bool HasNull(KeyValuePair<string, StringValues> field) =>
        field.Value.Any(value => value?.Contains('\0') == true);
}
