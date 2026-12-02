using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace StrayPetsAdoption.Web.Data;

public static class DbUpdateExceptionExtensions
{
    // SQL Server: 2601 is a unique index violation, 2627 a unique constraint violation.
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
