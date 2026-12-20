namespace ZeroTrust.Api.Models;

/// <summary>
/// Calisan taleplerinin (ekle, cikar, maas degistir) ayrintilari. KritikTalep.Id ile eslesir.
/// Burada yazan her alan, onaycilara gosterildigi icin talebin zincirdeki ozetine katilir.
/// </summary>
public class TalepAyrinti
{
    public long TalepId { get; set; }
    public string? HedefUserId { get; set; }
    public Guid? HedefKayitId { get; set; }

    /// <summary>Yeni calisanin adi veya hedef calisanin ad soyadi.</summary>
    public string? Ad { get; set; }
    public string? Soyad { get; set; }
    public string? Email { get; set; }
    public string? Departman { get; set; }
    public decimal? EskiMaas { get; set; }

    /// <summary>Yeni calisanin maasi veya degisecek yeni maas.</summary>
    public decimal? YeniMaas { get; set; }
}