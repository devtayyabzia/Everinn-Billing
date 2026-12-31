using Billing.Application.Config;

namespace Billing.UnitTests.Config;

public class EverinnConfigTests
{
    [Theory]
    [InlineData("https://everinn.example.com", "secret", true)]
    [InlineData("http://localhost:5064", "secret", true)]
    [InlineData("", "secret", false)]
    [InlineData("everinn.example.com", "secret", false)]
    [InlineData("https://everinn.example.com", "", false)]
    public void NeedsAnAbsoluteAddressAndASecret(string baseUrl, string secret, bool expected)
        => Assert.Equal(expected, new EverinnConfig { BaseUrl = baseUrl, SigningSecret = secret }.IsValid);
}
