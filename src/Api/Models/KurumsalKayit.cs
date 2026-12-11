namespace ZeroTrust.Api.Models;

public class KurumsalKayit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Ad { get; set; } = "";
    public string Departman { get; set; } = "";
    public decimal Tutar { get; set; }
    public int Surum { get; set; } = 1;
    public DateTime GuncellemeTarihiUtc { get; set; } = DateTime.UtcNow;
}