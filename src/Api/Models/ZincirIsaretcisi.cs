namespace ZeroTrust.Api.Models;

/// <summary>Olay dinleyicinin zincirde son işlediği blok. API kapanıp açılınca kaldığı yerden devam eder.</summary>
public class ZincirIsaretcisi
{
    public string Ad { get; set; } = "";          // anahtar, örn. "RequestExecuted"
    public long SonIslenenBlok { get; set; }
    public DateTime GuncellemeUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Çoklu imza onayıyla silinen kayıtlar. Silinen kayıt tespiti bunları alarm saymaz.</summary>
public class MesruSilinen
{
    public long Id { get; set; }
    public Guid KayitId { get; set; }
    public long ZincirTalepNo { get; set; }
    public DateTime SilinmeUtc { get; set; } = DateTime.UtcNow;
}
