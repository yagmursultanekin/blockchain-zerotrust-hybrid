using Xunit;
using ZeroTrust.Api.Services;

namespace ZeroTrust.Api.Tests;

public class EmailPolicyTests
{
    [Theory]
    [InlineData("admin2@nebula.com", true)]
    [InlineData("ADMIN2@NEBULA.COM", true)]
    [InlineData("admin2@nebula.com.tr", false)]
    [InlineData("admin2@evil-nebula.com", false)]
    [InlineData("admin2@sub.nebula.com", false)]
    [InlineData("admin2@nebula.com@evil.com", false)]
    [InlineData("Ad <admin2@nebula.com>", false)]
    [InlineData("nebula.com", false)]
    [InlineData("@nebula.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Check_yalnizca_tam_alan_adini_kabul_eder(string? email, bool beklenen)
    {
        Assert.Equal(beklenen, EmailPolicy.Check(email, "nebula.com"));
    }
}