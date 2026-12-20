using System.Numerics;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Services;

/// <summary>
/// Zincirdeki RequestExecuted olaylarını (3/4 onay tamamlandı) okuyup talebi SQL'de uygular (UC07):
/// toplu silme, yeni çalışan hesabını etkinleştirme, çalışan çıkarma, maaş değiştirme.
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
                    await ApplyAsync(db, scope.ServiceProvider, id, actionHash, ct);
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

    private async Task ApplyAsync(
        AppDbContext db, IServiceProvider sp, BigInteger zincirNo, byte[] actionHash, CancellationToken ct)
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

        var ayrinti = await db.TalepAyrintilari.FirstOrDefaultAsync(a => a.TalepId == talep.Id, ct);
        var kod = TalepParametreleri.Kod(talep.Tur);
        var kanonik = TalepParametreleri.Kanonik(kod, talep.Departman, ayrinti);

        if (kanonik is null)
        {
            Alarm(db, $"Talep #{no}: tür '{talep.Tur}' için ayrıntı bulunamadı veya tür desteklenmiyor; işlem uygulanmadı.");
            await db.SaveChangesAsync(ct);
            _logger.LogWarning("Talep {No} icin ayrinti yok veya tur desteklenmiyor: {Tur}", no, talep.Tur);
            return;
        }

        // SQL'deki parametrelerden uretilen HMAC, zincirdeki muhurle eslesmeli
        var beklenen = _hash.ComputeAction(talep.Tur, kanonik);
        if (!CryptographicOperations.FixedTimeEquals(beklenen, actionHash))
        {
            Alarm(db, $"Talep #{no}: SQL'deki parametre zincirdeki mühürle uyuşmuyor; işlem uygulanmadı.");
            await db.SaveChangesAsync(ct);
            _logger.LogWarning("Talep {No} parametre butunlugu bozuk, islem uygulanmadi.", no);
            return;
        }

        switch (kod)
        {
            case CalisanTalepTurleri.TopluSilme:
                await TopluSilmeUygulaAsync(db, talep, no, ct);
                break;
            case CalisanTalepTurleri.CalisanEkle:
                await CalisanEkleUygulaAsync(db, sp, talep, ayrinti!, no, ct);
                break;
            case CalisanTalepTurleri.CalisanCikar:
                await CalisanCikarUygulaAsync(db, sp, talep, ayrinti!, no, ct);
                break;
            case CalisanTalepTurleri.MaasDegistir:
                await MaasDegistirUygulaAsync(db, sp, talep, ayrinti!, no, ct);
                break;
        }
    }

    private async Task TopluSilmeUygulaAsync(AppDbContext db, KritikTalep talep, long no, CancellationToken ct)
    {
        // Calisan kayitlari toplu silmeye dahil degildir (onlar kendi talep turuyle silinir)
        var silinecek = await db.Kayitlar
            .Where(k => k.Departman == talep.Departman && k.UserId == null)
            .ToListAsync(ct);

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

    // Yeni calisan: kapali hesap acilir, calisanin kaydi olusturulup zincire muhurlenir
    private async Task CalisanEkleUygulaAsync(
        AppDbContext db, IServiceProvider sp, KritikTalep talep, TalepAyrinti a, long no, CancellationToken ct)
    {
        var profil = await db.KullaniciProfilleri.FirstOrDefaultAsync(p => p.UserId == a.HedefUserId, ct);
        if (profil is null || profil.Durum != HesapDurumlari.Beklemede || a.HedefKayitId is null)
        {
            Alarm(db, $"Talep #{no}: etkinleştirilecek bekleyen hesap bulunamadı; işlem uygulanmadı.");
            await db.SaveChangesAsync(ct);
            return;
        }

        var kayit = new KurumsalKayit
        {
            Id = a.HedefKayitId.Value,
            UserId = a.HedefUserId,
            Ad = $"{a.Ad} {a.Soyad}".Trim(),
            Departman = a.Departman ?? "",
            Tutar = Math.Round(a.YeniMaas ?? 0m, 4),
            Surum = 1,
            GuncellemeTarihiUtc = DateTime.UtcNow
        };
        var hash = _hash.Compute(kayit);
        var chain = sp.GetRequiredService<ChainService>();

        // Hata olursa hicbir sey kaydedilmez; isaretci ilerlemedigi icin bir sonraki turda yeniden denenir
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            db.Kayitlar.Add(kayit);
            profil.Durum = HesapDurumlari.Aktif;
            profil.GuncellemeUtc = DateTime.UtcNow;
            talep.Uygulandi = true;
            talep.UygulamaUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            var (txHash, sealedAt) = await chain.SealAsync(kayit.Id, hash);
            kayit.MuhurTx = txHash;
            kayit.MuhurZamaniUtc = sealedAt;

            db.DenetimKayitlari.Add(new DenetimKaydi
            {
                Olay = DenetimOlaylari.KritikTalepUygulandi,
                KayitId = kayit.Id,
                Kullanici = Kullanici,
                Detay = $"Talep #{no}: yeni çalışan hesabı etkinleştirildi: {kayit.Ad} ({kayit.Departman}); tx={txHash}"
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }

        _logger.LogInformation("Talep {No} uygulandi: yeni calisan hesabi etkinlestirildi.", no);
    }

    // Calisan cikarma: kayit silinir (mesru silme), hesap "Cikarildi" olur, calisana bildirim yazilir
    private async Task CalisanCikarUygulaAsync(
        AppDbContext db, IServiceProvider sp, KritikTalep talep, TalepAyrinti a, long no, CancellationToken ct)
    {
        var kayit = await db.Kayitlar.FirstOrDefaultAsync(k => k.Id == a.HedefKayitId, ct);
        if (kayit is null || kayit.UserId != a.HedefUserId)
        {
            Alarm(db, $"Talep #{no}: silinecek çalışan kaydı bulunamadı veya çalışanla eşleşmiyor; işlem uygulanmadı.");
            await db.SaveChangesAsync(ct);
            return;
        }

        // Zero Trust: silmeden once kaydin butunlugu dogrulanir
        var durum = await sp.GetRequiredService<IntegrityService>().VerifyAsync(kayit);
        if (durum != Durumlar.Dogrulandi)
        {
            Alarm(db, $"Talep #{no}: çalışan kaydının bütünlüğü bozuk; çıkarma uygulanmadı.");
            await db.SaveChangesAsync(ct);
            return;
        }

        db.MesruSilinenler.Add(new MesruSilinen { KayitId = kayit.Id, ZincirTalepNo = no });
        db.Kayitlar.Remove(kayit);

        var profil = await db.KullaniciProfilleri.FirstOrDefaultAsync(p => p.UserId == a.HedefUserId, ct);
        if (profil is not null)
        {
            profil.Durum = HesapDurumlari.Cikarildi;
            profil.GuncellemeUtc = DateTime.UtcNow;
        }

        db.BildirimEkle(a.HedefUserId!, "ISTEN_CIKARILDI");

        talep.Uygulandi = true;
        talep.UygulamaUtc = DateTime.UtcNow;
        talep.SilinenKayit = 1;

        db.DenetimKayitlari.Add(new DenetimKaydi
        {
            Olay = DenetimOlaylari.KritikTalepUygulandi,
            Kullanici = Kullanici,
            Detay = $"Talep #{no}: çalışan kaydı silindi, hesap kapatıldı: {kayit.Ad} ({kayit.Departman}) (3/4 onay)."
        });

        await db.SaveChangesAsync(ct);
        _logger.LogInformation("Talep {No} uygulandi: calisan kaydi silindi.", no);
    }

    // Maas degistirme: yeni surum hash'lenip zincire muhurlenir, calisana zam/dusus bildirimi yazilir
    private async Task MaasDegistirUygulaAsync(
        AppDbContext db, IServiceProvider sp, KritikTalep talep, TalepAyrinti a, long no, CancellationToken ct)
    {
        var kayit = await db.Kayitlar.FirstOrDefaultAsync(k => k.Id == a.HedefKayitId, ct);
        if (kayit is null || kayit.UserId != a.HedefUserId || a.YeniMaas is null)
        {
            Alarm(db, $"Talep #{no}: maaşı değişecek çalışan kaydı bulunamadı veya çalışanla eşleşmiyor; işlem uygulanmadı.");
            await db.SaveChangesAsync(ct);
            return;
        }

        // Zero Trust: degistirmeden once kaydin butunlugu dogrulanir
        var durum = await sp.GetRequiredService<IntegrityService>().VerifyAsync(kayit);
        if (durum != Durumlar.Dogrulandi)
        {
            Alarm(db, $"Talep #{no}: çalışan kaydının bütünlüğü bozuk; maaş değişikliği uygulanmadı.");
            await db.SaveChangesAsync(ct);
            return;
        }

        var eski = kayit.Tutar;
        var yeni = Math.Round(a.YeniMaas.Value, 4);
        var chain = sp.GetRequiredService<ChainService>();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (yeni != eski)
            {
                kayit.Tutar = yeni;
                kayit.Surum += 1;
                kayit.GuncellemeTarihiUtc = DateTime.UtcNow;
            }

            talep.Uygulandi = true;
            talep.UygulamaUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            if (yeni != eski)
            {
                var (txHash, sealedAt) = await chain.SealAsync(kayit.Id, _hash.Compute(kayit));
                kayit.MuhurTx = txHash;
                kayit.MuhurZamaniUtc = sealedAt;

                db.BildirimEkle(
                    a.HedefUserId!,
                    yeni > eski ? "MAAS_ARTTI" : "MAAS_DUSTU",
                    new { eski = Math.Round(eski, 2), yeni = Math.Round(yeni, 2) });
            }

            db.DenetimKayitlari.Add(new DenetimKaydi
            {
                Olay = DenetimOlaylari.KritikTalepUygulandi,
                KayitId = kayit.Id,
                Kullanici = Kullanici,
                Detay = $"Talep #{no}: {kayit.Ad} çalışanının maaşı değiştirildi, yeni sürüm zincire mühürlendi (3/4 onay)."
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }

        _logger.LogInformation("Talep {No} uygulandi: maas degistirildi.", no);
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