namespace StrayPetsAdoption.Web.Services.Applications;

public enum ApplyResult
{
    Success,
    PetNotFound,
    AdopterNotVerified,
    OwnPet,
    PetAdopted,
    AlreadyPending,

    /// <summary>Returned to its owner; no longer up for adoption.</summary>
    PetReunited,

    /// <summary>The region, province, city or municipality and barangay do not match the PSGC list.</summary>
    InvalidAddress,

    /// <summary>The ZIP code is not four digits (PHLPost), even after spaces are removed.</summary>
    InvalidPostalCode,
}

public enum ApplicationChangeResult
{
    Success,
    NotFound,
    NotPending,
    PetUnavailable,
    AdopterSuspended,
    InvalidAddress,
    InvalidPostalCode,
}
