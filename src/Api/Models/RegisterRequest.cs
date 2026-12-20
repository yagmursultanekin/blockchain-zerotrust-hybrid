using System.ComponentModel.DataAnnotations;

namespace ZeroTrust.Api.Models;

/// <summary>Yalnizca yonetici hesabi acmak icin. Calisanlar 3 onayli talep ile acilir.</summary>
public class RegisterRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";

    [Required]
    public string Role { get; set; } = Roles.SistemYoneticisi;

    [Required, StringLength(100)]
    public string Ad { get; set; } = "";

    [Required, StringLength(100)]
    public string Soyad { get; set; } = "";
}