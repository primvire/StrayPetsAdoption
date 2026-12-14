using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace StrayPetsAdoption.E2E.Tests.Infrastructure;

public sealed record LoggedEmail(string To, string Subject, string Body);

public sealed record ReusableMemberAccount(
    string Id,
    string Email,
    string GivenName,
    string Surname,
    string? Suffix,
    string Role,
    string? ShelterName)
{
    public string FullName => string.IsNullOrWhiteSpace(Suffix)
        ? $"{GivenName} {Surname}"
        : $"{GivenName} {Surname} {Suffix}";
}

/// <summary>
/// Resolves 6-digit email verification codes and logged emails/audit lines from the running app's log output
/// (when E2E_APP_LOG is set), with an optional SQL Server fallback to confirm test accounts when running without log capture.
/// </summary>
public sealed partial class OtpAndDbHelper(E2ESettings settings)
{
    [GeneratedRegex(@"To:\s*(?<to>[^\r\n]+)\r?\n\s*Subject:[^\r\n]*\r?\n\s*Your verification code is (?<code>\d{6})\.", RegexOptions.Multiline)]
    private static partial Regex LogOtpRegex();

    [GeneratedRegex(@"To:\s*(?<to>[^\r\n]+)\r?\n\s*Subject:\s*Reset your password[^\r\n]*\r?\n\s*Your password reset code is (?<code>\d{6})\.", RegexOptions.Multiline)]
    private static partial Regex LogPasswordResetCodeRegex();

    [GeneratedRegex(@"===== EMAIL NOT SENT \(dev fallback\) =====\r?\n\s*To:\s*(?<to>[^\r\n]+)\r?\n\s*Subject:\s*(?<subject>[^\r\n]+)\r?\n(?<body>[\s\S]*?)\r?\n\s*=========================================", RegexOptions.Multiline)]
    private static partial Regex LoggedEmailRegex();

    public bool CanReadOtpFromLog => !string.IsNullOrWhiteSpace(settings.AppLogPath);

    public async Task<IReadOnlyList<LoggedEmail>> ReadLoggedEmailsAsync(
        string recipientEmail,
        string? subjectContains = null,
        TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(settings.AppLogPath))
        {
            return [];
        }

        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (true)
        {
            if (File.Exists(settings.AppLogPath))
            {
                using var stream = new FileStream(settings.AppLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                var matched = LoggedEmailRegex().Matches(content)
                    .Select(m => new LoggedEmail(
                        m.Groups["to"].Value.Trim(),
                        m.Groups["subject"].Value.Trim(),
                        m.Groups["body"].Value))
                    .Where(e => string.Equals(e.To, recipientEmail, StringComparison.OrdinalIgnoreCase)
                        && (subjectContains is null || e.Subject.Contains(subjectContains, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                if (matched.Count > 0 || DateTime.UtcNow >= deadline)
                {
                    return matched;
                }
            }
            else if (DateTime.UtcNow >= deadline)
            {
                return [];
            }

            await Task.Delay(250);
        }
    }

    public async Task<bool> HasDocumentOpenAuditLogAsync(string userId, string documentType, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(settings.AppLogPath))
        {
            return false;
        }

        var expectedFragment = $"opened the {documentType} of user {userId}";
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(settings.AppLogPath))
            {
                using var stream = new FileStream(settings.AppLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                if (content.Contains(expectedFragment, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            await Task.Delay(250);
        }

        return false;
    }

    public async Task<bool> HasDevFallbackEmailsInLogAsync()
    {
        if (string.IsNullOrWhiteSpace(settings.AppLogPath) || !File.Exists(settings.AppLogPath))
        {
            return false;
        }

        using var stream = new FileStream(settings.AppLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        var content = await reader.ReadToEndAsync();
        return content.Contains("===== EMAIL NOT SENT (dev fallback) =====", StringComparison.Ordinal);
    }

    /// <summary>
    /// Reads the newest 6-digit OTP sent to <paramref name="email"/> from <see cref="E2ESettings.AppLogPath"/>.
    /// Fails fast with a clear diagnostic if E2E_APP_LOG points to a stale startup-failure log.
    /// </summary>
    public async Task<string?> TryReadOtpFromLogAsync(string email, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(settings.AppLogPath))
        {
            return null;
        }

        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(3));
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(settings.AppLogPath))
            {
                using var stream = new FileStream(settings.AppLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                var matches = LogOtpRegex().Matches(content);
                for (var i = matches.Count - 1; i >= 0; i--)
                {
                    var match = matches[i];
                    if (string.Equals(match.Groups["to"].Value.Trim(), email, StringComparison.OrdinalIgnoreCase))
                    {
                        return match.Groups["code"].Value;
                    }
                }

                if (content.Contains("Failed to bind to address", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"E2E_APP_LOG '{settings.AppLogPath}' contains a startup bind failure ('address already in use') instead of live server logs. "
                        + "Stop the existing StrayPetsAdoption.Web process on port 5172 and start it with 'dotnet run --project src/StrayPetsAdoption.Web --launch-profile http 2>&1 | tee /tmp/spap-e2e.log', "
                        + "or run dotnet test without setting E2E_APP_LOG.");
                }
            }

            await Task.Delay(250);
        }

        return null;
    }

    /// <summary>
    /// Fallback when E2E_APP_LOG is not configured: marks EmailConfirmed = 1 directly in SQL Server
    /// so Selenium flows that start after email confirmation can still run unattended.
    /// </summary>
    public async Task ConfirmEmailInDatabaseAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "Cannot confirm email automatically: set E2E_APP_LOG (recommended, captures OTP from app output) or ConnectionStrings:DefaultConnection.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE AspNetUsers SET EmailConfirmed = 1 WHERE NormalizedEmail = @normalizedEmail";
        cmd.Parameters.AddWithValue("@normalizedEmail", email.Trim().ToUpperInvariant());
        var updated = await cmd.ExecuteNonQueryAsync();
        if (updated != 1)
        {
            throw new InvalidOperationException($"Expected to confirm 1 user for '{email}', but updated {updated} rows.");
        }
    }

    public IReadOnlyList<string> ListEncryptedVerificationDocPaths()
    {
        if (string.IsNullOrWhiteSpace(settings.StorageRoot))
        {
            return [];
        }

        var docsDir = Path.Combine(settings.StorageRoot, "VerificationDocs");
        if (!Directory.Exists(docsDir))
        {
            return [];
        }

        // Exclude the app's startup key-verification sentinel file ("keycheck.enc" or legacy "keycheck").
        return Directory.GetFiles(docsDir)
            .Where(path =>
            {
                var name = Path.GetFileName(path);
                return !string.Equals(name, "keycheck.enc", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(name, "keycheck", StringComparison.OrdinalIgnoreCase);
            })
            .ToList();
    }

    public IReadOnlyList<string> ListAllVerificationDocPaths()
    {
        if (string.IsNullOrWhiteSpace(settings.StorageRoot))
        {
            return [];
        }

        var docsDir = Path.Combine(settings.StorageRoot, "VerificationDocs");
        return Directory.Exists(docsDir)
            ? Directory.GetFiles(docsDir).OrderBy(Path.GetFileName).ToList()
            : [];
    }

    public bool HasConnectionString => !string.IsNullOrWhiteSpace(settings.ConnectionString);

    /// <summary>
    /// Inserts legacy listings with Region = NULL and free-text Location for BRW-19 verification.
    /// </summary>
    public async Task<IReadOnlyList<int>> InsertLegacyTypedLocationPetsAsync(
        string rescuerEmail,
        IReadOnlyList<(string Name, string Location)> entries)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            return [];
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();

        string? rescuerId;
        await using (var findUser = conn.CreateCommand())
        {
            findUser.CommandText = "SELECT TOP 1 Id FROM AspNetUsers WHERE NormalizedEmail = @email";
            findUser.Parameters.AddWithValue("@email", rescuerEmail.Trim().ToUpperInvariant());
            rescuerId = await findUser.ExecuteScalarAsync() as string;
        }

        if (string.IsNullOrEmpty(rescuerId))
        {
            throw new InvalidOperationException($"Rescuer '{rescuerEmail}' not found in database.");
        }

        var ids = new List<int>(entries.Count);
        foreach (var (name, location) in entries)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO Pets (
                    Name, Species, Breed, AgeMonths, Sex, Size, HealthStatus, Story, Location,
                    Region, Province, CityOrMunicipality, PersonalityTraits, IsSpayedNeutered,
                    VaccinationStatus, FivFelvStatus, MedicalNotes, PhotoUrl, Status, IsFosterNeeded,
                    RescuerId, IsRemovedByAdmin, ModerationNote, IsArchived, CreatedAt, UpdatedAt
                )
                OUTPUT INSERTED.Id
                VALUES (
                    @name, N'Dog', N'Aspin', 14, N'Male', N'Medium', N'Healthy', N'Legacy location listing', @location,
                    NULL, NULL, NULL, 0, 0,
                    N'Unknown', N'NotTested', NULL, NULL, N'Available', 0,
                    @rescuerId, 0, NULL, 0, SYSUTCDATETIME(), SYSUTCDATETIME()
                );
                """;
            cmd.Parameters.AddWithValue("@name", name);
            cmd.Parameters.AddWithValue("@location", location);
            cmd.Parameters.AddWithValue("@rescuerId", rescuerId);
            ids.Add((int)(await cmd.ExecuteScalarAsync())!);
        }

        return ids;
    }

    public async Task DeletePetsByIdsAsync(IEnumerable<int> petIds)
    {
        var list = petIds.ToList();
        if (list.Count == 0 || string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            return;
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        foreach (var id in list)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM Pets WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    public sealed record PasswordResetCodeStats(
        int TotalCount,
        int UnusedCount,
        DateTimeOffset? LatestCreatedAt,
        DateTimeOffset? LatestExpiresAt,
        int LatestAttemptCount);

    public async Task<string?> TryReadPasswordResetCodeFromLogAsync(string email, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(settings.AppLogPath))
        {
            return null;
        }

        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(3));
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(settings.AppLogPath))
            {
                using var stream = new FileStream(settings.AppLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                var matches = LogPasswordResetCodeRegex().Matches(content);
                for (var i = matches.Count - 1; i >= 0; i--)
                {
                    var match = matches[i];
                    if (string.Equals(match.Groups["to"].Value.Trim(), email, StringComparison.OrdinalIgnoreCase))
                    {
                        return match.Groups["code"].Value;
                    }
                }
            }

            await Task.Delay(250);
        }

        return null;
    }

    public async Task<bool> UserExistsAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM AspNetUsers WHERE NormalizedEmail = @email;";
        cmd.Parameters.AddWithValue("@email", email.Trim().ToUpperInvariant());
        return (int)(await cmd.ExecuteScalarAsync())! > 0;
    }

    public async Task<(string? GivenName, string? Surname, string? Suffix, string FullName)> GetUserNamePartsAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT GivenName, Surname, Suffix, FullName FROM AspNetUsers WHERE NormalizedEmail = @email;";
        cmd.Parameters.AddWithValue("@email", email.Trim().ToUpperInvariant());
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException($"User '{email}' not found.");
        }

        return (
            reader.IsDBNull(0) ? null : reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.GetString(3));
    }

    public async Task<DateTimeOffset?> GetUserLockoutEndAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT LockoutEnd FROM AspNetUsers WHERE NormalizedEmail = @email;";
        cmd.Parameters.AddWithValue("@email", email.Trim().ToUpperInvariant());
        var result = await cmd.ExecuteScalarAsync();
        return result is DBNull or null ? null : (DateTimeOffset)result;
    }

    public async Task ShiftUserLockoutEndAsync(string email, int shiftSeconds)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE AspNetUsers
            SET LockoutEnd = DATEADD(SECOND, @shift, LockoutEnd)
            WHERE NormalizedEmail = @email AND LockoutEnd IS NOT NULL;
            """;
        cmd.Parameters.AddWithValue("@shift", shiftSeconds);
        cmd.Parameters.AddWithValue("@email", email.Trim().ToUpperInvariant());
        await cmd.ExecuteNonQueryAsync();
    }

    public Task<PasswordResetCodeStats> GetVerificationCodeStatsAsync(string email, string purpose) =>
        GetCodeStatsCoreAsync(email, purpose);

    public Task<PasswordResetCodeStats> GetPasswordResetCodeStatsAsync(string email) =>
        GetCodeStatsCoreAsync(email, "PasswordReset");

    private async Task<PasswordResetCodeStats> GetCodeStatsCoreAsync(string email, string purpose)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required to inspect verification codes in EmailVerificationCodes.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                COUNT(*),
                ISNULL(SUM(CASE WHEN c.IsUsed = 0 THEN 1 ELSE 0 END), 0),
                MAX(c.CreatedAt),
                (SELECT TOP 1 c2.ExpiresAt FROM EmailVerificationCodes c2
                 INNER JOIN AspNetUsers u2 ON u2.Id = c2.UserId
                 WHERE u2.NormalizedEmail = @email AND c2.Purpose = @purpose
                 ORDER BY c2.Id DESC),
                ISNULL((SELECT TOP 1 c3.AttemptCount FROM EmailVerificationCodes c3
                 INNER JOIN AspNetUsers u3 ON u3.Id = c3.UserId
                 WHERE u3.NormalizedEmail = @email AND c3.Purpose = @purpose
                 ORDER BY c3.Id DESC), 0)
            FROM EmailVerificationCodes c
            INNER JOIN AspNetUsers u ON u.Id = c.UserId
            WHERE u.NormalizedEmail = @email AND c.Purpose = @purpose;
            """;
        cmd.Parameters.AddWithValue("@email", email.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@purpose", purpose);

        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();
        return new PasswordResetCodeStats(
            reader.GetInt32(0),
            reader.GetInt32(1),
            reader.IsDBNull(2) ? null : reader.GetDateTimeOffset(2),
            reader.IsDBNull(3) ? null : reader.GetDateTimeOffset(3),
            reader.GetInt32(4));
    }

    /// <summary>
    /// Reads the newest password-reset code from E2E_APP_LOG when dev-fallback email logging is active,
    /// or hashes <paramref name="fallbackCode"/> onto the latest unused PasswordReset row when SMTP is active.
    /// </summary>
    public async Task<string> ResolveOrSeedPasswordResetCodeAsync(string email, string fallbackCode = "246810")
    {
        if (await HasDevFallbackEmailsInLogAsync())
        {
            var loggedCode = await TryReadPasswordResetCodeFromLogAsync(email, TimeSpan.FromSeconds(5));
            if (!string.IsNullOrEmpty(loggedCode))
            {
                return loggedCode;
            }
        }

        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "Cannot obtain password reset code: neither dev-fallback email logging in E2E_APP_LOG nor ConnectionStrings:DefaultConnection is available.");
        }

        var codeHash = HashIdentityV3(fallbackCode);

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE c
            SET c.CodeHash = @codeHash
            FROM EmailVerificationCodes c
            INNER JOIN AspNetUsers u ON u.Id = c.UserId
            WHERE u.NormalizedEmail = @email
              AND c.Purpose = N'PasswordReset'
              AND c.IsUsed = 0;
            """;
        cmd.Parameters.AddWithValue("@codeHash", codeHash);
        cmd.Parameters.AddWithValue("@email", email.Trim().ToUpperInvariant());

        var updated = await cmd.ExecuteNonQueryAsync();
        if (updated != 1)
        {
            throw new InvalidOperationException(
                $"Expected 1 active unused PasswordReset code for '{email}', but updated {updated} rows.");
        }

        return fallbackCode;
    }

    public Task ShiftVerificationCodeTimestampsAsync(
        string email,
        string purpose,
        int createdShiftSeconds,
        int? expiresShiftSeconds = null) =>
        ShiftCodeTimestampsCoreAsync(email, purpose, createdShiftSeconds, expiresShiftSeconds);

    public Task ShiftPasswordResetCodeTimestampsAsync(
        string email,
        int createdShiftSeconds,
        int? expiresShiftSeconds = null) =>
        ShiftCodeTimestampsCoreAsync(email, "PasswordReset", createdShiftSeconds, expiresShiftSeconds);

    private async Task ShiftCodeTimestampsCoreAsync(
        string email,
        string purpose,
        int createdShiftSeconds,
        int? expiresShiftSeconds = null)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required to shift EmailVerificationCodes timestamps.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();

        var setExpires = expiresShiftSeconds.HasValue
            ? ", ExpiresAt = DATEADD(SECOND, @expiresShift, ExpiresAt)"
            : string.Empty;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            UPDATE EmailVerificationCodes
            SET CreatedAt = DATEADD(SECOND, @createdShift, CreatedAt){setExpires}
            WHERE Id = (
                SELECT TOP (1) c.Id
                FROM EmailVerificationCodes c
                INNER JOIN AspNetUsers u ON u.Id = c.UserId
                WHERE u.NormalizedEmail = @email
                  AND c.Purpose = @purpose
                ORDER BY c.Id DESC
            );
            """;
        cmd.Parameters.AddWithValue("@createdShift", createdShiftSeconds);
        if (expiresShiftSeconds.HasValue)
        {
            cmd.Parameters.AddWithValue("@expiresShift", expiresShiftSeconds.Value);
        }

        cmd.Parameters.AddWithValue("@email", email.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("@purpose", purpose);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> GetChatUnreadCountAsync(int conversationId, string recipientEmail)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required to inspect ChatMessages read state.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*)
            FROM ChatMessages m
            WHERE m.ConversationId = @convId
              AND m.IsRead = 0
              AND m.SenderId IS NOT NULL
              AND m.SenderId <> (SELECT TOP 1 Id FROM AspNetUsers WHERE NormalizedEmail = @recipientEmail);
            """;
        cmd.Parameters.AddWithValue("@convId", conversationId);
        cmd.Parameters.AddWithValue("@recipientEmail", recipientEmail.Trim().ToUpperInvariant());
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    /// <summary>
    /// Simulates an adoption approved prior to the AddAdoptionChat migration (removing any existing chat rows
    /// for <paramref name="petId"/>) and executes the exact backfill SQL from AddAdoptionChat.Up.
    /// </summary>
    public async Task<int> SimulatePreChatApprovedAdoptionAndRunBackfillAsync(int petId)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required to run pre-chat backfill verification for CHT-15.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();

        await using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.CommandText = """
                DELETE FROM ChatMessages
                WHERE ConversationId IN (SELECT Id FROM AdoptionConversations WHERE PetId = @petId);
                DELETE FROM AdoptionConversations WHERE PetId = @petId;
                """;
            deleteCmd.Parameters.AddWithValue("@petId", petId);
            await deleteCmd.ExecuteNonQueryAsync();
        }

        await using (var backfillConvCmd = conn.CreateCommand())
        {
            backfillConvCmd.CommandText = """
                INSERT INTO AdoptionConversations (AdoptionApplicationId, PetId, AdopterId, RescuerId, CreatedAt, LastMessageAt)
                SELECT a.Id, a.PetId, a.AdopterId, p.RescuerId, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET()
                FROM AdoptionApplications a
                JOIN Pets p ON p.Id = a.PetId
                WHERE a.Status = 'Approved'
                  AND NOT EXISTS (SELECT 1 FROM AdoptionConversations c WHERE c.AdoptionApplicationId = a.Id);

                INSERT INTO ChatMessages (ConversationId, SenderId, Body, ImageUrl, ClientMessageId, SentAt, IsRead)
                SELECT c.Id, NULL, N'Congratulations on the adoption! Use this chat to arrange the handover: agree on a day, time and a safe, public meeting place, and ask about food, vaccinations and medicines. Never send money before you meet.', NULL, NULL, c.CreatedAt, 1
                FROM AdoptionConversations c
                WHERE NOT EXISTS (SELECT 1 FROM ChatMessages m WHERE m.ConversationId = c.Id);

                SELECT TOP 1 Id FROM AdoptionConversations WHERE PetId = @petId;
                """;
            backfillConvCmd.Parameters.AddWithValue("@petId", petId);
            return (int)(await backfillConvCmd.ExecuteScalarAsync())!;
        }
    }

    /// <summary>
    /// Looks up an already-registered, email-confirmed, ID-approved (and shelter-approved for Shelters),
    /// non-suspended, non-locked E2E account created during prior test runs so tests can reuse existing
    /// accounts instead of registering new ones. Excludes PasswordReset test accounts whose passwords were changed.
    /// </summary>
    public async Task<ReusableMemberAccount?> FindReusableVerifiedMemberAsync(
        string role,
        IEnumerable<string>? excludeEmails = null)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            return null;
        }

        var excluded = new HashSet<string>(
            excludeEmails ?? [],
            StringComparer.OrdinalIgnoreCase);

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        var shelterFilter = string.Equals(role, "Shelter", StringComparison.OrdinalIgnoreCase)
            ? "AND ShelterVerificationStatus = N'Approved'"
            : string.Empty;

        cmd.CommandText = $"""
            SELECT TOP (25)
                Id, Email, GivenName, Surname, Suffix, Role, ShelterName
            FROM AspNetUsers
            WHERE Role = @role
              AND EmailConfirmed = 1
              AND IdVerificationStatus = N'Approved'
              {shelterFilter}
              AND IsSuspended = 0
              AND (LockoutEnd IS NULL OR LockoutEnd <= SYSUTCDATETIME())
              AND Email LIKE N'e2e.%@test.local'
              AND Email NOT LIKE N'%.pwd.%'
              AND Email NOT LIKE N'%.ver.%'
              AND Email NOT LIKE N'%.saf.%'
              AND Email NOT LIKE N'%.prf.%'
            ORDER BY
              CASE
                WHEN Email LIKE N'e2e.reusable.%' THEN 0
                WHEN Email LIKE N'%.gde.%' THEN 1
                WHEN Email LIKE N'%.nav.%' THEN 2
                WHEN Email LIKE N'%.cht.%' THEN 3
                ELSE 4
              END,
              CreatedAt DESC;
            """;
        cmd.Parameters.AddWithValue("@role", role);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var email = reader.GetString(1);
            if (excluded.Contains(email))
            {
                continue;
            }

            return new ReusableMemberAccount(
                reader.GetString(0),
                email,
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6));
        }

        return null;
    }

    public async Task ClearSavedPetsForUserAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            return;
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            DELETE s
            FROM SavedPets s
            INNER JOIN AspNetUsers u ON u.Id = s.UserId
            WHERE u.NormalizedEmail = @email;
            """;
        cmd.Parameters.AddWithValue("@email", email.Trim().ToUpperInvariant());
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Creates enough temporary open listings and SavedPets rows so <paramref name="adopterEmail"/> sits at exactly 50 saved pets,
    /// plus 1 extra unsaved listing returned as <c>Target51stPetId</c> for testing the 50-save limit (SAV-25).
    /// </summary>
    public async Task<(IReadOnlyList<int> TempPetIds, int Target51stPetId)> SeedTempPetsAndFillSavedTo50Async(
        string adopterEmail,
        string rescuerEmail)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required to seed 50 saved pets for SAV-25.");
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();

        string adopterId;
        string rescuerId;
        await using (var findUsers = conn.CreateCommand())
        {
            findUsers.CommandText = """
                SELECT
                    (SELECT TOP 1 Id FROM AspNetUsers WHERE NormalizedEmail = @adopterEmail),
                    (SELECT TOP 1 Id FROM AspNetUsers WHERE NormalizedEmail = @rescuerEmail);
                """;
            findUsers.Parameters.AddWithValue("@adopterEmail", adopterEmail.Trim().ToUpperInvariant());
            findUsers.Parameters.AddWithValue("@rescuerEmail", rescuerEmail.Trim().ToUpperInvariant());
            await using var r = await findUsers.ExecuteReaderAsync();
            await r.ReadAsync();
            adopterId = r.GetString(0);
            rescuerId = r.GetString(1);
        }

        int currentVisibleCount;
        await using (var countCmd = conn.CreateCommand())
        {
            countCmd.CommandText = """
                SELECT COUNT(*)
                FROM SavedPets s
                INNER JOIN Pets p ON p.Id = s.PetId
                INNER JOIN AspNetUsers owner ON owner.Id = p.RescuerId
                WHERE s.UserId = @adopterId
                  AND p.IsRemovedByAdmin = 0
                  AND p.IsArchived = 0
                  AND owner.IsSuspended = 0;
                """;
            countCmd.Parameters.AddWithValue("@adopterId", adopterId);
            currentVisibleCount = (int)(await countCmd.ExecuteScalarAsync())!;
        }

        var neededToReach50 = Math.Max(0, 50 - currentVisibleCount);
        var tempPetIds = new List<int>(neededToReach50 + 1);
        var baseTime = DateTimeOffset.UtcNow.AddMinutes(-10);

        for (var i = 1; i <= neededToReach50 + 1; i++)
        {
            int newPetId;
            await using (var insertPet = conn.CreateCommand())
            {
                insertPet.CommandText = """
                    INSERT INTO Pets (
                        Name, Species, Breed, AgeMonths, Sex, Size, HealthStatus, Story, Location,
                        Region, Province, CityOrMunicipality, PersonalityTraits, IsSpayedNeutered,
                        VaccinationStatus, FivFelvStatus, MedicalNotes, PhotoUrl, Status, IsFosterNeeded,
                        RescuerId, IsRemovedByAdmin, ModerationNote, IsArchived, CreatedAt, UpdatedAt
                    )
                    OUTPUT INSERTED.Id
                    VALUES (
                        @name, N'Cat', N'Puspin', 12, N'Female', N'Small', N'Healthy', N'Limit check pet',
                        N'City of Dasmariñas, Cavite', N'Region IV-A (CALABARZON)', N'Cavite', N'City of Dasmariñas',
                        0, 1, N'UpToDate', N'NotTested', NULL, NULL, N'Available', 0,
                        @rescuerId, 0, NULL, 0, SYSUTCDATETIME(), SYSUTCDATETIME()
                    );
                    """;
                insertPet.Parameters.AddWithValue("@name", $"LimitTemp-{i}-{Guid.NewGuid():N}"[..24]);
                insertPet.Parameters.AddWithValue("@rescuerId", rescuerId);
                newPetId = (int)(await insertPet.ExecuteScalarAsync())!;
                tempPetIds.Add(newPetId);
            }

            if (i <= neededToReach50)
            {
                await using var insertSave = conn.CreateCommand();
                insertSave.CommandText = """
                    INSERT INTO SavedPets (UserId, PetId, Tag, Note, SavedAt)
                    VALUES (@adopterId, @petId, N'None', NULL, @savedAt);
                    """;
                insertSave.Parameters.AddWithValue("@adopterId", adopterId);
                insertSave.Parameters.AddWithValue("@petId", newPetId);
                insertSave.Parameters.AddWithValue("@savedAt", baseTime.AddSeconds(-i));
                await insertSave.ExecuteNonQueryAsync();
            }
        }

        return (tempPetIds, tempPetIds[^1]);
    }

    public async Task CleanupTempSavedTestPetsAsync(IEnumerable<int> tempPetIds)
    {
        var list = tempPetIds.ToList();
        if (list.Count == 0 || string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            return;
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        foreach (var id in list)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM SavedPets WHERE PetId = @id;
                DELETE FROM Pets WHERE Id = @id;
                """;
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    public async Task<bool> HasModerationActionAsync(string actionName)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            return false;
        }

        await using var conn = new SqlConnection(settings.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT CASE WHEN EXISTS (SELECT 1 FROM ModerationLogs WHERE Action = @action) THEN 1 ELSE 0 END;";
        cmd.Parameters.AddWithValue("@action", actionName);
        return (int)(await cmd.ExecuteScalarAsync())! == 1;
    }

    public string BuildThrowawayConnectionString(string databaseName)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required for throwaway database demo-seeding tests (DEV-01..DEV-03).");
        }

        var builder = new SqlConnectionStringBuilder(settings.ConnectionString)
        {
            InitialCatalog = databaseName,
        };
        return builder.ConnectionString;
    }

    public async Task<int> CountUsersInDatabaseAsync(string connectionString)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM AspNetUsers;";
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    public async Task DropDatabaseIfExistsAsync(string databaseName)
    {
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            return;
        }

        var masterBuilder = new SqlConnectionStringBuilder(settings.ConnectionString)
        {
            InitialCatalog = "master",
        };
        var escaped = databaseName.Replace("]", "]]");
        await using var conn = new SqlConnection(masterBuilder.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            IF DB_ID(@name) IS NOT NULL
            BEGIN
                ALTER DATABASE [{escaped}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{escaped}];
            END
            """;
        cmd.Parameters.AddWithValue("@name", databaseName);
        await cmd.ExecuteNonQueryAsync();
    }

    private static string HashIdentityV3(string value)
    {
        const uint prfHmacSha256 = 1;
        const int iterCount = 100_000;
        const int saltSize = 16;
        const int subkeySize = 32;

        var salt = RandomNumberGenerator.GetBytes(saltSize);
        var subkey = Rfc2898DeriveBytes.Pbkdf2(value, salt, iterCount, HashAlgorithmName.SHA256, subkeySize);

        var output = new byte[13 + saltSize + subkeySize];
        output[0] = 0x01;
        BinaryPrimitives.WriteUInt32BigEndian(output.AsSpan(1, 4), prfHmacSha256);
        BinaryPrimitives.WriteUInt32BigEndian(output.AsSpan(5, 4), iterCount);
        BinaryPrimitives.WriteUInt32BigEndian(output.AsSpan(9, 4), saltSize);
        Buffer.BlockCopy(salt, 0, output, 13, saltSize);
        Buffer.BlockCopy(subkey, 0, output, 13 + saltSize, subkeySize);
        return Convert.ToBase64String(output);
    }
}
