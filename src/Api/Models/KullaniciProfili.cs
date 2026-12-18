namespace ZeroTrust.Api.Models;

/// <summary>AspNetUsers ile 1-1 ilişkili kişisel bilgiler. Maaşı kullanıcı değiştiremez.</summary>
public class KullaniciProfili
{
    public string UserId { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Soyad { get; set; } = "";
    public decimal? Maas { get; set; }
    public DateTime GuncellemeUtc { get; set; } = DateTime.UtcNow;
}