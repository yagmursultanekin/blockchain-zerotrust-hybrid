namespace ZeroTrust.Api.Models;

public static class HesapDurumlari
{
    public const string Aktif = "Aktif";
    public const string Beklemede = "Beklemede";   // calisan ekleme talebi 3 onayi bekliyor, giris yapilamaz
    public const string Cikarildi = "Cikarildi";   // isten cikarildi: giris yapabilir ama gorecegi veri yoktur
}

/// <summary>
/// AspNetUsers ile 1-1 iliskili bilgiler. Maas ve departman BURADA DEGIL:
/// zincire muhurlu KurumsalKayit'ta tutulur (butunluk dogrulamasi icin).
/// </summary>
public class KullaniciProfili
{
    public string UserId { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Soyad { get; set; } = "";
    public string Durum { get; set; } = HesapDurumlari.Aktif;

    /// <summary>Gecici e-posta ve parola ile giren calisan bunlari degistirince uyari kapanir.</summary>
    public bool EpostaGuncellendi { get; set; }
    public bool ParolaGuncellendi { get; set; }

    public DateTime GuncellemeUtc { get; set; } = DateTime.UtcNow;
}