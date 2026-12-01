using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace StrayPetsAdoption.Web.Data.Configurations;

internal static class EnumMappingExtensions
{
    private const int EnumColumnLength = 32;

    /// <summary>Stores an enum as its name, readable in database tools.</summary>
    public static PropertyBuilder<TProperty> HasEnumNameConversion<TProperty>(this PropertyBuilder<TProperty> property) =>
        property.HasConversion<string>().HasMaxLength(EnumColumnLength);

    /// <summary>Restricts a column to the names of <typeparamref name="TEnum"/> (NULL passes when the column is nullable).</summary>
    public static void HasEnumCheck<TEnum>(this TableBuilder table, string tableName, string column)
        where TEnum : struct, Enum
    {
        var allowed = string.Join(", ", Enum.GetNames<TEnum>().Select(name => $"'{name}'"));
        table.HasCheckConstraint($"CK_{tableName}_{column}", $"\"{column}\" IN ({allowed})");
    }
}
