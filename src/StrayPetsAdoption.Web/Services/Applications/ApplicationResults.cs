namespace StrayPetsAdoption.Web.Services.Applications;

public enum ApplyResult
{
    Success,
    PetNotFound,
    AdopterNotVerified,
    OwnPet,
    PetAdopted,
    AlreadyPending,
}

public enum ApplicationChangeResult
{
    Success,
    NotFound,
    NotPending,
    PetUnavailable,
    AdopterSuspended,
}
