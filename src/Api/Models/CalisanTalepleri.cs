using System.ComponentModel.DataAnnotations;

namespace ZeroTrust.Api.Models;

/// <summary>Arayuze giden talep tur kodlari.</summary>
public static class CalisanTalepTurleri
{
    public const string TopluSilme = "TOPLU_SILME";
    public const string CalisanEkle = "CALISAN_EKLE";
    public const string CalisanCikar = "CALISAN_CIKAR";
    public const string MaasDegistir = "MAAS_DEGISTIR";
}

public class CalisanEkleRequest
{
    [Required, StringLength(100)]
    public string Ad { get; set; } = "";

    [Required, StringLength(100)]
    public string Soyad { get; set; } = "";

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [Required, StringLength(128)]
    public string GeciciParola { get; set; } = "";

    [Required, StringLength(100)]
    public string Departman { get; set; } = "";

    [Range(0, 10_000_000)]
    public decimal Maas { get; set; }
}

public class CalisanCikarRequest
{
    public Guid KayitId { get; set; }
}

public class MaasDegistirRequest
{
    public Guid KayitId { get; set; }

    [Range(0, 10_000_000)]
    public decimal YeniMaas { get; set; }
}

public record TalepDetayDto(
    long Id,
    long ZincirTalepNo,
    string Tur,
    string Departman,
    long EtkilenenKayit,
    string Olusturan,
    DateTime OlusturmaUtc,
    int OnaySayisi,
    int GerekenOnay,
    List<string> Onaylayanlar,
    string Durum,
    bool ParametreSaglam,
    bool BenOnayladim,
    long? SilinenKayit,
    string? Ad,
    string? Soyad,
    string? Email,
    decimal? EskiMaas,
    decimal? YeniMaas);