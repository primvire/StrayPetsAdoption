namespace StrayPetsAdoption.Web.Services.Verification;

public record SubmissionResult(string? Error = null)
{
    public bool Succeeded => Error is null;
}
