namespace ZeroTrust.Api.Models;

public class KurumsalKayit
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Kaydin sahibi calisan. Bos ise eski tip kurumsal kayittir (yalnizca yoneticiler gorur).</summary>
    public string? UserId { get; set; }

    public string Ad { get; set; } = "";
    public string Departman { get; set; } = "";
    public decimal Tutar { get; set; }
    public int Surum { get; set; } = 1;
    public DateTime GuncellemeTarihiUtc { get; set; } = DateTime.UtcNow;

    // Zincire mühürleme bilgisi (hash'e dahil değildir)
    public string? MuhurTx { get; set; }
    public DateTime? MuhurZamaniUtc { get; set; }
}