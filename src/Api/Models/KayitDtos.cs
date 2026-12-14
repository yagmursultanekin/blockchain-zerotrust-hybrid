using System.ComponentModel.DataAnnotations;

namespace ZeroTrust.Api.Models;

/// <summary>Istemciden gelen yeni kayit verisi (girdi dogrulamasi burada yapilir).</summary>
public class KayitRequest
{
    [Required, StringLength(200)]
    public string Ad { get; set; } = "";

    [Required, StringLength(100)]
    public string Departman { get; set; } = "";

    [Range(0.0, 1_000_000_000_000.0)]
    public decimal Tutar { get; set; }
}

/// <summary>Guncelleme istegi: istemcinin gordugu surum, cakisma kontrolu icin gonderilir.</summary>
public class KayitGuncelleRequest : KayitRequest
{
    [Range(1, int.MaxValue)]
    public int Surum { get; set; }
}

/// <summary>
/// Istemciye donen kayit bilgisi. Butunluk dogrulamasi basarisizsa (Durum = Bozulmus)
/// veri alanlari bos birakilir: bozulmus veri istemciye gonderilmez (FR04).
/// </summary>
public record KayitDto(
    Guid Id,
    string? Ad,
    string? Departman,
    decimal? Tutar,
    int Surum,
    DateTime GuncellemeTarihiUtc,
    string? MuhurTx,
    DateTime? MuhurZamaniUtc,
    string Durum);

public record DenetimDto(
    long Id,
    DateTime ZamanUtc,
    string Olay,
    Guid? KayitId,
    string? Kullanici,
    string? Detay);