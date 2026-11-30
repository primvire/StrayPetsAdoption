namespace StrayPetsAdoption.Web.Services.Verification;

public static class VerificationCodePolicy
{
    public const int MaxAttemptsPerCode = 5;
    public const int MaxCodesPerHour = 5;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(1);
}
