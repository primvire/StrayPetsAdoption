using Microsoft.EntityFrameworkCore;

namespace StrayPetsAdoption.Web.Data;

/// <summary>Case-insensitive "contains" searches. Wildcards typed by the visitor are matched literally.</summary>
public static class TextSearch
{
    public const string Escape = "\\";

    /// <summary>For <see cref="NpgsqlDbFunctionsExtensions.ILike(DbFunctions, string, string, string)"/> with <see cref="Escape"/>.</summary>
    public static string Contains(string text)
    {
        var literal = text.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        return $"%{literal}%";
    }
}
