using System.ComponentModel.DataAnnotations;

namespace ZeroTrust.Api.Models;

public class KritikTalep
{
    public long Id { get; set; }
    public long ZincirTalepNo { get; set; }
    public string Tur { get; set; } = TalepTurleri.TopluSilme;
    public string Departman { get; set; } = "";
    public string ParametreHash { get; set; } = "";
    public int EtkilenenKayit { get; set; }
    public string Olusturan { get; set; } = "";
    public DateTime OlusturmaUtc { get; set; } = DateTime.UtcNow;
    public string? TalepTx { get; set; }
    public bool Uygulandi { get; set; }
    public DateTime? UygulamaUtc { get; set; }
    public int? SilinenKayit { get; set; }
}

public static class TalepTurleri
{
    public const string TopluSilme = "TopluSilme";
}

public class TopluSilmeRequest
{
    [Required, StringLength(100)]
    public string Departman { get; set; } = "";
}

public record TalepDto(
    long Id,
    long ZincirTalepNo,
    string Tur,
    string Departman,
    int EtkilenenKayit,
    string Olusturan,
    DateTime OlusturmaUtc,
    int OnaySayisi,
    int GerekenOnay,
    List<string> Onaylayanlar,
    string Durum,
    bool ParametreSaglam,
    bool BenOnayladim,
    int? SilinenKayit);