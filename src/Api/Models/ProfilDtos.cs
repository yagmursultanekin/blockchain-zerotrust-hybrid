using System.ComponentModel.DataAnnotations;

namespace ZeroTrust.Api.Models;

/// <summary>
/// Profil güncelleme isteği. Maaş, departman, Id ve rol alanları BİLEREK yok:
/// istemci JSON'a "maas" veya "userId" koysa bile bağlanmaz (mass-assignment koruması).
/// </summary>
public class ProfilGuncelleRequest
{
    [Required, StringLength(100)]
    public string Ad { get; set; } = "";

    [Required, StringLength(100)]
    public string Soyad { get; set; } = "";

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    /// <summary>Yalnızca e-posta değişiyorsa gerekir.</summary>
    public string? MevcutParola { get; set; }
}

/// <summary>Parola değiştirme: eski parola kontrol için, yeni parola iki kez girilir.</summary>
public class ParolaDegistirRequest
{
    [Required, StringLength(128)]
    public string MevcutParola { get; set; } = "";

    [Required, StringLength(128)]
    public string YeniParola { get; set; } = "";

    [Required, StringLength(128)]
    public string YeniParolaTekrar { get; set; } = "";
}

public record ProfilDto(
    string Email,
    string Ad,
    string Soyad,
    string[] Roller,
    bool EpostaDegistirilebilir,
    bool GuvenlikUyarisiGerekli,
    bool YenidenGirisGerekli = false);