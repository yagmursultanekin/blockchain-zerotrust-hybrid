namespace ZeroTrust.Api.Models;

public class DenetimKaydi
{
    public long Id { get; set; }
    public DateTime ZamanUtc { get; set; } = DateTime.UtcNow;
    public string Olay { get; set; } = "";
    public Guid? KayitId { get; set; }
    public string? Kullanici { get; set; }
    public string? Detay { get; set; }
}

public static class DenetimOlaylari
{
    public const string Muhurleme = "MUHURLEME";
    public const string KayitGuncellendi = "KAYIT_GUNCELLENDI";
    public const string ManipulasyonAlarmi = "MANIPULASYON_ALARMI";
    public const string ButunlukYenidenSaglandi = "BUTUNLUK_YENIDEN_SAGLANDI";
}

public static class Durumlar
{
    public const string Dogrulandi = "Dogrulandi";
    public const string Bozulmus = "Bozulmus";
    public const string Muhursuz = "Muhursuz";
}