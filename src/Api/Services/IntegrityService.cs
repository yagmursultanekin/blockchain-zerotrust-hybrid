using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Services;

/// <summary>
/// Kayitlarin SQL'deki anlik halini zincirdeki muhurle karsilastirir (FR03) ve
/// butunluk olaylarini denetim izine yazar (FR04, FR07).
/// </summary>
public class IntegrityService
{
    // Arka plan izleyici ile sayfa istegi ayni anda alarm yazmasin diye islemler siraya girer
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private readonly AppDbContext _db;
    private readonly HashService _hash;
    private readonly ChainService _chain;
    private readonly ILogger<IntegrityService> _logger;

    public IntegrityService(
        AppDbContext db,
        HashService hash,
        ChainService chain,
        ILogger<IntegrityService> logger)
    {
        _db = db;
        _hash = hash;
        _chain = chain;
        _logger = logger;
    }

    public async Task<string> VerifyAsync(KurumsalKayit kayit)
    {
        var (zincirHash, muhurZamani) = await _chain.GetRecordAsync(kayit.Id);
        if (muhurZamani is null)
        {
            return Durumlar.Muhursuz;
        }

        return _hash.Verify(kayit, zincirHash) ? Durumlar.Dogrulandi : Durumlar.Bozulmus;
    }

    public Task<string[]> VerifyAllAsync(IReadOnlyList<KurumsalKayit> kayitlar)
    {
        return Task.WhenAll(kayitlar.Select(VerifyAsync));
    }

    /// <summary>Zincirde en az bir kez muhurlenmis tum kayit kimlikleri.</summary>
    public Task<HashSet<Guid>> GetSealedIdsAsync()
    {
        return _chain.GetSealedRecordIdsAsync();
    }

    /// <summary>
    /// Bozulan veya silinen kayit icin bir kez alarm, duzelen kayit icin bir kez "yeniden saglandi" olayi yazar.
    /// Ayni durum surdukce tekrar satir yazilmaz.
    /// </summary>
    public async Task RecordIncidentsAsync(
        IReadOnlyList<KurumsalKayit> kayitlar,
        string[] durumlar,
        string? kullanici)
    {
        if (kayitlar.Count == 0)
        {
            return;
        }

        await Gate.WaitAsync();
        try
        {
            var ids = kayitlar.Select(k => k.Id).ToList();

            var olaylar = await _db.DenetimKayitlari
                .AsNoTracking()
                .Where(d => d.KayitId != null
                            && ids.Contains((Guid)d.KayitId)
                            && (d.Olay == DenetimOlaylari.ManipulasyonAlarmi
                                || d.Olay == DenetimOlaylari.KayitSilinmis
                                || d.Olay == DenetimOlaylari.ButunlukYenidenSaglandi))
                .OrderBy(d => d.Id)
                .Select(d => new { d.KayitId, d.Olay })
                .ToListAsync();

            // Olay sirasina gore hangi kayitlarda alarm hala "acik"?
            // Silinip sonra geri yuklenen kayit da, dogrulaninca "yeniden saglandi" ile kapanir.
            var acikAlarm = new HashSet<Guid>();
            foreach (var o in olaylar)
            {
                var id = o.KayitId!.Value;
                if (o.Olay == DenetimOlaylari.ManipulasyonAlarmi || o.Olay == DenetimOlaylari.KayitSilinmis)
                {
                    acikAlarm.Add(id);
                }
                else
                {
                    acikAlarm.Remove(id);
                }
            }

            var degisti = false;
            for (var i = 0; i < kayitlar.Count; i++)
            {
                var id = kayitlar[i].Id;

                if (durumlar[i] == Durumlar.Bozulmus && !acikAlarm.Contains(id))
                {
                    _db.DenetimKayitlari.Add(new DenetimKaydi
                    {
                        Olay = DenetimOlaylari.ManipulasyonAlarmi,
                        KayitId = id,
                        Kullanici = kullanici,
                        Detay = "SQL verisinin HMAC özeti zincirdeki mühürle uyuşmuyor; veri erişimi engellendi."
                    });
                    _logger.LogWarning("Butunluk alarmi: kayit {KayitId} zincirdeki muhurle uyusmuyor.", id);
                    degisti = true;
                }
                else if (durumlar[i] == Durumlar.Dogrulandi && acikAlarm.Contains(id))
                {
                    _db.DenetimKayitlari.Add(new DenetimKaydi
                    {
                        Olay = DenetimOlaylari.ButunlukYenidenSaglandi,
                        KayitId = id,
                        Kullanici = kullanici,
                        Detay = "SQL verisi zincirdeki mühürle yeniden uyuşuyor."
                    });
                    _logger.LogInformation("Butunluk yeniden saglandi: kayit {KayitId}.", id);
                    degisti = true;
                }
            }

            if (degisti)
            {
                await _db.SaveChangesAsync();
            }
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>
    /// Zincirde muhurlu ama SQL'de olmayan kayitlar icin bir kez KAYIT_SILINMIS alarmi yazar.
    /// Onayli toplu silmeyle (MesruSilinenler) kaldirilan kayitlar alarm sayilmaz.
    /// </summary>
    public async Task RecordDeletionsAsync(
        HashSet<Guid> muhurluIdler,
        IReadOnlyCollection<Guid> mevcutIdler,
        string? kullanici)
    {
        if (muhurluIdler.Count == 0)
        {
            return;
        }

        await Gate.WaitAsync();
        try
        {
            var mesru = await _db.MesruSilinenler
                .AsNoTracking()
                .Select(m => m.KayitId)
                .ToListAsync();

            var eksik = muhurluIdler
                .Except(mevcutIdler)
                .Except(mesru)
                .ToList();

            if (eksik.Count == 0)
            {
                return;
            }

            var olaylar = await _db.DenetimKayitlari
                .AsNoTracking()
                .Where(d => d.KayitId != null
                            && eksik.Contains((Guid)d.KayitId)
                            && (d.Olay == DenetimOlaylari.KayitSilinmis
                                || d.Olay == DenetimOlaylari.ButunlukYenidenSaglandi))
                .OrderBy(d => d.Id)
                .Select(d => new { d.KayitId, d.Olay })
                .ToListAsync();

            var acikAlarm = new HashSet<Guid>();
            foreach (var o in olaylar)
            {
                var id = o.KayitId!.Value;
                if (o.Olay == DenetimOlaylari.KayitSilinmis)
                {
                    acikAlarm.Add(id);
                }
                else
                {
                    acikAlarm.Remove(id);
                }
            }

            var degisti = false;
            foreach (var id in eksik)
            {
                if (acikAlarm.Contains(id))
                {
                    continue; // alarm zaten acik, tekrar yazilmaz
                }

                _db.DenetimKayitlari.Add(new DenetimKaydi
                {
                    Olay = DenetimOlaylari.KayitSilinmis,
                    KayitId = id,
                    Kullanici = kullanici,
                    Detay = "Zincirde mühürlü kayıt SQL'de bulunamıyor ve onaylı toplu silme listesinde yok (doğrudan silinmiş olabilir)."
                });
                _logger.LogWarning("Silinen kayit alarmi: {KayitId} zincirde muhurlu ama SQL'de yok.", id);
                degisti = true;
            }

            if (degisti)
            {
                await _db.SaveChangesAsync();
            }
        }
        finally
        {
            Gate.Release();
        }
    }
}