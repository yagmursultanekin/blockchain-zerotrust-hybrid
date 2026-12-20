namespace ZeroTrust.Api.Models;

/// <summary>
/// Kullanıcının bildirim kutusundaki bir bildirim. Metin burada tutulmaz: yalnızca tür ve veri saklanır,
/// arayüz bunu seçili dilde yazıya çevirir (Türkçe/İngilizce).
/// </summary>
public class Bildirim
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";

    /// <summary>MAAS_ARTTI, MAAS_DUSTU, MAAS_BELIRLENDI, ISTEN_CIKARILDI, KRITIK_TALEP_ACILDI</summary>
    public string Tur { get; set; } = "";

    /// <summary>Türe göre değişen küçük JSON (ör. eski ve yeni maaş).</summary>
    public string Veri { get; set; } = "{}";

    public DateTime OlusturmaUtc { get; set; } = DateTime.UtcNow;
    public bool Okundu { get; set; }
}

public record BildirimDto(Guid Id, string Tur, string Veri, DateTime ZamanUtc, bool Okundu);