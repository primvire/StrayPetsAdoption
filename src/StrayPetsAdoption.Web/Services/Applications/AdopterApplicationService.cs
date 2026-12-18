using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Applications;

public class AdopterApplicationService(
    ApplicationDbContext db,
    IPhilippineAddressDirectory addresses,
    IAdoptionNotifier notifier,
    TimeProvider? timeProvider = null) : IAdopterApplicationService
{
    private TimeProvider Clock => timeProvider ?? TimeProvider.System;
    public async Task<ApplyResult> CheckAsync(int petId, string adopterId) => await EvaluateAsync(
        await db.Pets.AsNoTracking().SingleOrDefaultAsync(p => p.Id == petId), adopterId);

    public async Task<ApplyResult> ApplyAsync(int petId, string adopterId, ApplicationDetails details)
    {
        // The ZIP code is checked here too, not only by the form: nothing reaches the database unnormalized.
        if (PhilippineZipCode.NormalizeOrNull(details.Address.PostalCode) is not { } postalCode)
        {
            return ApplyResult.InvalidPostalCode;
        }

        // The address is checked against the PSGC list and stored with its official spelling.
        var place = addresses.Resolve(
            details.Address.Region, details.Address.Province, details.Address.CityOrMunicipality, details.Address.Barangay);
        if (place is not var (region, province, city, barangay))
        {
            return ApplyResult.InvalidAddress;
        }

        int applicationId;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var pet = await db.LockPetAsync(petId);
            var result = await EvaluateAsync(pet, adopterId);
            if (result != ApplyResult.Success)
            {
                return result;
            }

            var application = new AdoptionApplication
            {
                PetId = petId,
                AdopterId = adopterId,
                Reason = details.Reason,
                LivingSituation = details.LivingSituation,
                OtherPets = details.OtherPets,
                ContactNumber = details.ContactNumber,
                Region = region,
                Province = province,
                CityOrMunicipality = city,
                Barangay = barangay,
                StreetAddress = details.Address.StreetAddress,
                PostalCode = postalCode,
            };
            db.AdoptionApplications.Add(application);
            pet!.SyncStatusWithApplications(hasPendingApplications: true);
            if (details.SaveToProfile)
            {
                await SaveToProfileAsync(adopterId, application);
            }

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // The database's one-pending-application rule decided; the lock makes this a last line of defense.
                return ApplyResult.AlreadyPending;
            }

            // Open a private chat right away so the adopter and rescuer can discuss while the application is pending.
            db.AdoptionConversations.Add(AdoptionConversation.StartPendingFor(application, pet!.RescuerId, Clock.GetUtcNow()));
            await db.SaveChangesAsync();

            await transaction.CommitAsync();
            applicationId = application.Id;
        }

        // After the commit: the application stands even if the email cannot be sent.
        await notifier.NewApplicationAsync(applicationId);
        return ApplyResult.Success;
    }

    public async Task<ApplicationPrefill> GetPrefillAsync(string adopterId)
    {
        var profile = await db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == adopterId);
        var latest = await db.AdoptionApplications
            .AsNoTracking()
            .Where(a => a.AdopterId == adopterId)
            .OrderByDescending(a => a.Id)
            .FirstOrDefaultAsync();

        // The profile wins for each part it has; the address is taken whole from one place, never mixed.
        var address = profile is { HasAddress: true }
            ? new PhilippineAddress(
                profile.Region!, profile.Province ?? string.Empty, profile.CityOrMunicipality ?? string.Empty,
                profile.Barangay ?? string.Empty, profile.StreetAddress ?? string.Empty, profile.PostalCode ?? string.Empty)
            : latest?.Region is null ? null
            : new PhilippineAddress(
                latest.Region, latest.Province ?? string.Empty, latest.CityOrMunicipality ?? string.Empty,
                latest.Barangay ?? string.Empty, latest.StreetAddress ?? string.Empty, latest.PostalCode ?? string.Empty);

        return new ApplicationPrefill(profile?.ContactNumber ?? latest?.ContactNumber, address, profile?.HasAddress == true);
    }

    /// <summary>Copies the application's checked address to the profile, and its contact number if the profile has none.</summary>
    private async Task SaveToProfileAsync(string adopterId, AdoptionApplication application)
    {
        var profile = await db.UserProfiles.SingleOrDefaultAsync(p => p.UserId == adopterId)
            ?? db.UserProfiles.Add(new UserProfile { UserId = adopterId }).Entity;
        profile.Region = application.Region;
        profile.Province = application.Province;
        profile.CityOrMunicipality = application.CityOrMunicipality;
        profile.Barangay = application.Barangay;
        profile.StreetAddress = application.StreetAddress;
        profile.PostalCode = application.PostalCode;
        profile.ContactNumber ??= application.ContactNumber;
    }

    public Task<AdoptionApplication?> FindForEditAsync(int applicationId, string adopterId) => db.AdoptionApplications
        .IncludingRemovedPets()
        .AsNoTracking()
        .Include(a => a.Pet)
        .SingleOrDefaultAsync(a => a.Id == applicationId && a.AdopterId == adopterId);

    public async Task<ApplicationChangeResult> UpdateAsync(int applicationId, string adopterId, ApplicationDetails details)
    {
        // Checked and normalized here as in ApplyAsync, so an edit stores a ZIP code exactly as an application does.
        if (PhilippineZipCode.NormalizeOrNull(details.Address.PostalCode) is not { } postalCode)
        {
            return ApplicationChangeResult.InvalidPostalCode;
        }

        var place = addresses.Resolve(
            details.Address.Region, details.Address.Province, details.Address.CityOrMunicipality, details.Address.Barangay);
        if (place is not var (region, province, city, barangay))
        {
            return ApplicationChangeResult.InvalidAddress;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        var target = await db.LockPetOfApplicationAsync(applicationId, a => a.AdopterId == adopterId);
        if (target is not var (_, application))
        {
            return ApplicationChangeResult.NotFound;
        }

        if (!application.TryUpdateDetails(
            details.Reason,
            details.LivingSituation,
            details.OtherPets,
            details.ContactNumber,
            region,
            province,
            city,
            barangay,
            details.Address.StreetAddress,
            postalCode))
        {
            return ApplicationChangeResult.NotPending;
        }

        if (details.SaveToProfile)
        {
            await SaveToProfileAsync(adopterId, application);
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ApplicationChangeResult.Success;
    }

    public async Task<ApplicationChangeResult> WithdrawAsync(int applicationId, string adopterId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var target = await db.LockPetOfApplicationAsync(applicationId, a => a.AdopterId == adopterId);
        if (target is not var (pet, application))
        {
            return ApplicationChangeResult.NotFound;
        }

        if (!application.TryWithdraw())
        {
            return ApplicationChangeResult.NotPending;
        }

        await db.SaveChangesAsync();
        pet.SyncStatusWithApplications(await db.HasPendingApplicationsAsync(pet.Id));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ApplicationChangeResult.Success;
    }

    /// <summary>Includes applications for listings removed since, so the adopter keeps their history.</summary>
    public async Task<IReadOnlyList<AdoptionApplication>> ListAsync(string adopterId) => await db.AdoptionApplications
        .IncludingRemovedPets()
        .AsNoTracking()
        .Include(a => a.Pet!.Rescuer)
        .Include(a => a.Conversation)
        .Include(a => a.HappyTail)
        .Where(a => a.AdopterId == adopterId)
        .OrderByDescending(a => a.CreatedAt)
        .ToListAsync();

    private async Task<ApplyResult> EvaluateAsync(Pet? pet, string adopterId)
    {
        if (pet is null || !await db.Pets.PubliclyVisible().AnyAsync(p => p.Id == pet.Id))
        {
            return ApplyResult.PetNotFound;
        }

        var adopter = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == adopterId);
        if (adopter is not { IsVerified: true, IsSuspended: false })
        {
            return ApplyResult.AdopterNotVerified;
        }

        if (pet.RescuerId == adopterId)
        {
            return ApplyResult.OwnPet;
        }

        if (pet.Status == PetStatus.Adopted)
        {
            return ApplyResult.PetAdopted;
        }

        if (pet.Status == PetStatus.Reunited)
        {
            return ApplyResult.PetReunited;
        }

        // Rejected and Withdrawn applications do not block a new one.
        return await db.AdoptionApplications.AnyAsync(a =>
            a.PetId == pet.Id && a.AdopterId == adopterId && a.Status == ApplicationStatus.Pending)
            ? ApplyResult.AlreadyPending
            : ApplyResult.Success;
    }
}
