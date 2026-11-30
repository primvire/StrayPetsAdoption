using System.Security.Cryptography;

namespace StrayPetsAdoption.Web.Services.Verification;

public class SixDigitCodeGenerator : IVerificationCodeGenerator
{
    public string Generate() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
}
