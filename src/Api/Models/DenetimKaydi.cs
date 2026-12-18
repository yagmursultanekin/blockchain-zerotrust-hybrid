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
    public const string KritikTalepAcildi = "KRITIK_TALEP_ACILDI";
    public const string KritikOnayVerildi = "KRITIK_ONAY_VERILDI";
    public const string KritikTalepOnaylandi = "KRITIK_TALEP_ONAYLANDI";
    public const string KritikTalepUygulandi = "KRITIK_TALEP_UYGULANDI";
    public const string KritikParametreAlarmi = "KRITIK_PARAMETRE_ALARMI";
    public const string KayitSilinmis = "KAYIT_SILINMIS";
    public const string ProfilGuncellendi = "PROFIL_GUNCELLENDI";   // <- yeni
}

public static class Durumlar
{
    public const string Dogrulandi = "Dogrulandi";
    public const string Bozulmus = "Bozulmus";
    public const string Muhursuz = "Muhursuz";
}