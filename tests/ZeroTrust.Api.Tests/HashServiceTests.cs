using System.Security.Cryptography;
using ZeroTrust.Api.Models;
using ZeroTrust.Api.Services;

namespace ZeroTrust.Api.Tests;

public class HashServiceTests
{
    private static byte[] NewKey() => RandomNumberGenerator.GetBytes(64);

    private static KurumsalKayit Ornek() => new()
    {
        Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        Ad = "Ahmet Yilmaz",
        Departman = "Muhasebe",
        Tutar = 12500.50m,
        Surum = 1
    };

    [Fact]
    public void SameDataSameKey_ProducesSameHash()
    {
        var service = new HashService(NewKey());

        Assert.Equal(service.Compute(Ornek()), service.Compute(Ornek()));
    }

    [Fact]
    public void ChangedAmount_ChangesHash()
    {
        var service = new HashService(NewKey());
        var changed = Ornek();
        changed.Tutar = 99999m;

        Assert.NotEqual(service.Compute(Ornek()), service.Compute(changed));
    }

    [Fact]
    public void ChangedVersion_ChangesHash()
    {
        var service = new HashService(NewKey());
        var changed = Ornek();
        changed.Surum = 2;

        Assert.NotEqual(service.Compute(Ornek()), service.Compute(changed));
    }

    [Fact]
    public void DifferentKey_ProducesDifferentHash()
    {
        // Anahtari bilmeyen saldirgan ayni veriden ayni hash'i uretemez (sozluk saldirisi engellenir)
        var legit = new HashService(NewKey());
        var attacker = new HashService(NewKey());

        Assert.NotEqual(legit.Compute(Ornek()), attacker.Compute(Ornek()));
    }

    [Fact]
    public void ShiftedFieldBoundary_ProducesDifferentHash()
    {
        var service = new HashService(NewKey());
        var a = Ornek();
        a.Ad = "ab";
        a.Departman = "c";
        var b = Ornek();
        b.Ad = "a";
        b.Departman = "bc";

        Assert.NotEqual(service.Compute(a), service.Compute(b));
    }

    [Fact]
    public void DifferentUnicodeForms_ProduceSameHash()
    {
        var service = new HashService(NewKey());
        var composed = Ornek();
        composed.Ad = "Jos\u00E9";
        var decomposed = Ornek();
        decomposed.Ad = "Jose\u0301";

        Assert.Equal(service.Compute(composed), service.Compute(decomposed));
    }

    [Fact]
    public void Verify_DetectsTamperedData()
    {
        var service = new HashService(NewKey());
        var original = Ornek();
        var sealedHash = service.Compute(original);

        Assert.True(service.Verify(original, sealedHash));

        var tampered = Ornek();
        tampered.Tutar = 1m;
        Assert.False(service.Verify(tampered, sealedHash));
    }

    [Fact]
    public void ShortKey_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new HashService(new byte[16]));
    }
}