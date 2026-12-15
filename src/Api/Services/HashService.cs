using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Services;

/// <summary>
/// Kayitlarin anahtarli ozetini (HMAC-SHA256) uretir. Anahtar olmadan hash hesaplanamaz,
/// boylece az cesitli verilerde sozluk/kaba kuvvet ile tahmin saldirisi yapilamaz.
/// </summary>
public class HashService
{
    private const int MinKeyBytes = 32;
    private readonly byte[] _key;

    public HashService(byte[] key)
    {
        if (key is null || key.Length < MinKeyBytes)
        {
            throw new ArgumentException($"Anahtar en az {MinKeyBytes} bayt olmalidir.", nameof(key));
        }

        _key = (byte[])key.Clone();
    }

    /// <summary>Kaydin 32 baytlik HMAC-SHA256 ozetini dondurur (zincire yazilacak deger).</summary>
    public byte[] Compute(KurumsalKayit kayit)
    {
        // Kayit numarasi ve surum de ozete katilir; metin alanlari uzunluk onekli yazilir,
        // boylece alan sinirlarini kaydirarak ayni metni uretmek mumkun olmaz.
        var canonical = string.Join("|",
            "v1",
            kayit.Id.ToString("N"),
            kayit.Surum.ToString(CultureInfo.InvariantCulture),
            Field(kayit.Ad),
            Field(kayit.Departman),
            kayit.Tutar.ToString("0.0000", CultureInfo.InvariantCulture));

        return HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(canonical));
    }

    /// <summary>Kritik islem talebinin (tur + parametre) ozeti; zincirdeki talebe muhurlenir.</summary>
    public byte[] ComputeAction(string tur, string parametre)
    {
        // "v1-action" oneki, kayit ozetleriyle karismasini onler
        var canonical = string.Join("|", "v1-action", Field(tur), Field(parametre));
        return HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(canonical));
    }

    /// <summary>Hesaplanan ozeti zincirdeki ozetle sabit sureli karsilastirir.</summary>
    public bool Verify(KurumsalKayit kayit, byte[] expectedHash)
    {
        return CryptographicOperations.FixedTimeEquals(Compute(kayit), expectedHash);
    }

    private static string Field(string? value)
    {
        var normalized = (value ?? "").Normalize(NormalizationForm.FormC);
        return $"{normalized.Length}:{normalized}";
    }
}