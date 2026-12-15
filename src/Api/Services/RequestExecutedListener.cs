using System.Numerics;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Services;

/// <summary>
/// Zincirdeki RequestExecuted olaylarını (3/4 onay tamamlandı) okuyup toplu silmeyi SQL'de uygular (UC07).
/// Son işlenen blok SQL'de saklanır; API kapanıp açılırsa kaldığı yerden devam eder, hiçbir olay kaçmaz.
/// </summary>
public class RequestExecutedListener : BackgroundService
{
    private const string IsaretciAdi = "RequestExecuted";
    private const int BlokAraligi = 2000;
    private const string Kullanici = "sistem (olay dinleyici)";

    private readonly IServiceScopeFactory _scopes;
    private readonly MultiSigService _multiSig;
    private readonly HashService _hash;
    private readonly ILogger<RequestExecutedListener> _logger;
    private readonly TimeSpan _interval;

    public RequestExecutedListener(
        IServiceScopeFactory scopes,
        MultiSigService multiSig,
        HashService hash,
        IConfiguration config,
        ILogger<RequestExecutedListener> logger)
    {
        _scopes = scopes;
        _multiSig = multiSig;
        _hash = hash;
        _logger = logger;
        _interval = TimeSpan.FromSeconds(Math.Max(2, config.GetValue("Listener:IntervalSeconds", 5)));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);
        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // uygulama kapaniyor
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            var latest = await _multiSig.GetLatestBlockAsync();

            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var isaretci = await db.ZincirIsaretleri.FirstOrDefaultAsync(z => z.Ad == IsaretciAdi, ct);
            if (isaretci is null)
            {
                isaretci = new ZincirIsaretcisi { Ad = IsaretciAdi, SonIslenenBlok = -1 };
                db.ZincirIsaretleri.Add(isaretci);
            }

            if (latest < isaretci.SonIslenenBlok)
            {
                // Zincir sifirlanmis olabilir; sessizce isaretci geri alinmaz (guvenlik)
                _logger.LogWarning(
                    "Zincirin son blogu ({Latest}) isaretciden ({Isaretci}) kucuk. Zincir sifirlandiysa ZincirIsaretleri satirini silin.",
                    latest, isaretci.SonIslenenBlok);
                return;
            }

            var from = isaretci.SonIslenenBlok + 1;
            while (from <= latest)
            {
                var to = Math.Min(from + BlokAraligi - 1, latest);

                var olaylar = await _multiSig.GetExecutedAsync(from, to);
                foreach (var (id, actionHash) in olaylar)
                {
                    await ApplyAsync(db, id, actionHash, ct);
                }

                isaretci.SonIslenenBlok = to;
                isaretci.GuncellemeUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);

                from = to + 1;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Zincir veya SQL gecici kapali olabilir; isaretci ilerlemedigi icin bir sonraki turda ayni yerden denenir
            _logger.LogWarning(ex, "Olay dinleyici turu tamamlanamadi.");
        }
    }

    private async Task ApplyAsync(AppDbContext db, BigInteger zincirNo, byte[] actionHash, CancellationToken ct)
    {
        var no = (long)zincirNo;
        var talep = await db.KritikTalepler.FirstOrDefaultAsync(t => t.ZincirTalepNo == no, ct);

        if (talep is null)
        {
            Alarm(db, $"Zincirde onaylanan talep #{no} SQL'de bulunamadı; işlem uygulanmadı.");
            await db.SaveChangesAsync(ct);
            return;
        }

        if (talep.Uygulandi)
        {
            return; // idempotent: ayni talep iki kez uygulanmaz
        }

        if (talep.Tur != TalepTurleri.TopluSilme)
        {
            _logger.LogWarning("Talep #{No} icin desteklenmeyen tur: {Tur}", no, talep.Tur);
            return;
        }

        // SQL'deki parametreden uretilen HMAC, zincirdeki muhurle eslesmeli
        var beklenen = _hash.ComputeAction(talep.Tur, talep.Departman);
        if (!CryptographicOperations.FixedTimeEquals(beklenen, actionHash))
        {
            Alarm(db, $"Talep #{no}: SQL'deki parametre zincirdeki mühürle uyuşmuyor; silme yapılmadı.");
            await db.SaveChangesAsync(ct);
            _logger.LogWarning("Talep {No} parametre butunlugu bozuk, silme yapilmadi.", no);
            return;
        }

        var silinecek = await db.Kayitlar.Where(k => k.Departman == talep.Departman).ToListAsync(ct);

        foreach (var kayit in silinecek)
        {
            db.MesruSilinenler.Add(new MesruSilinen { KayitId = kayit.Id, ZincirTalepNo = no });
        }
        db.Kayitlar.RemoveRange(silinecek);

        talep.Uygulandi = true;
        talep.UygulamaUtc = DateTime.UtcNow;
        talep.SilinenKayit = silinecek.Count;

        db.DenetimKayitlari.Add(new DenetimKaydi
        {
            Olay = DenetimOlaylari.KritikTalepUygulandi,
            Kullanici = Kullanici,
            Detay = $"Talep #{no}: '{talep.Departman}' departmanından {silinecek.Count} kayıt silindi (3/4 onay)."
        });

        // Silme, bayrak, mesru silinenler ve denetim satiri tek SaveChanges (tek SQL islemi) ile yazilir
        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Talep {No} uygulandi: {Sayi} kayit silindi.", no, silinecek.Count);
    }

    private static void Alarm(AppDbContext db, string detay)
    {
        db.DenetimKayitlari.Add(new DenetimKaydi
        {
            Olay = DenetimOlaylari.KritikParametreAlarmi,
            Kullanici = Kullanici,
            Detay = detay
        });
    }
}