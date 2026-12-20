using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;
using ZeroTrust.Api.Services;

namespace ZeroTrust.Api.Controllers;

[ApiController]
[Route("api/kayitlar")]
[Authorize(Roles = Roles.StandartKullanici + "," + Roles.SistemYoneticisi)]
public class KayitlarController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly HashService _hash;
    private readonly ChainService _chain;
    private readonly IntegrityService _integrity;
    private readonly ILogger<KayitlarController> _logger;

    public KayitlarController(
        AppDbContext db,
        HashService hash,
        ChainService chain,
        IntegrityService integrity,
        ILogger<KayitlarController> logger)
    {
        _db = db;
        _hash = hash;
        _chain = chain;
        _integrity = integrity;
        _logger = logger;
    }

    // UC03 + UC04: kayitlari sorgular; her kayit zincire karsi dogrulanir (FR03, FR04).
    // Yonetici hepsini, standart kullanici YALNIZCA kendi kaydini gorur (filtre sunucuda uygulanir).
    [HttpGet]
    public async Task<ActionResult<List<KayitDto>>> List()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        IQueryable<KurumsalKayit> sorgu = _db.Kayitlar.AsNoTracking();
        if (!User.IsInRole(Roles.SistemYoneticisi))
        {
            sorgu = sorgu.Where(k => k.UserId == userId);
        }

        var kayitlar = await sorgu
            .OrderByDescending(k => k.GuncellemeTarihiUtc)
            .ToListAsync();

        // Zero Trust: SQL'deki anlik veriden hash uretilir, zincirdeki muhurle karsilastirilir
        var sw = Stopwatch.StartNew();
        string[] durumlar;
        try
        {
            durumlar = await _integrity.VerifyAllAsync(kayitlar);
        }
        catch (Exception ex)
        {
            // Dogrulanamiyorsa guvenilmez: veri gosterilmez
            _logger.LogError(ex, "Zincire ulasilamadi; dogrulama yapilamadi.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { mesaj = "Blokzincire ulaşılamadı. Doğrulama yapılamadığı için veri gösterilmedi." });
        }
        sw.Stop();

        await _integrity.RecordIncidentsAsync(kayitlar, durumlar, User.FindFirstValue(ClaimTypes.Email));

        Response.Headers["X-Dogrulama-Suresi-Ms"] = sw.ElapsedMilliseconds.ToString();
        return Ok(kayitlar.Select((k, i) => ToDto(k, durumlar[i])).ToList());
    }

    // UC01 + UC02: eski tip kurumsal kayit girisi (calisan kayitlari talep ile olusur). Yalnizca yonetici.
    [HttpPost]
    [Authorize(Roles = Roles.SistemYoneticisi)]
    public async Task<ActionResult<KayitDto>> Create(KayitRequest request)
    {
        var kayit = new KurumsalKayit
        {
            Ad = request.Ad.Trim(),
            Departman = request.Departman.Trim(),
            // Veritabani 4 ondalik tutar (hash'te de 4 ondalik); ayni degeri yazmak icin yuvarliyoruz
            Tutar = Math.Round(request.Tutar, 4),
            Surum = 1,
            GuncellemeTarihiUtc = DateTime.UtcNow
        };

        var hash = _hash.Compute(kayit);

        // Zincire yazilamazsa kayit da olusturulmaz (yarim kayit kalmaz)
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.Kayitlar.Add(kayit);
            await _db.SaveChangesAsync();

            var (txHash, sealedAt) = await _chain.SealAsync(kayit.Id, hash);
            kayit.MuhurTx = txHash;
            kayit.MuhurZamaniUtc = sealedAt;

            _db.DenetimKayitlari.Add(new DenetimKaydi
            {
                Olay = DenetimOlaylari.Muhurleme,
                KayitId = kayit.Id,
                Kullanici = User.FindFirstValue(ClaimTypes.Email),
                Detay = $"tx={txHash}"
            });
            await _db.SaveChangesAsync();

            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Muhurleme basarisiz, kayit geri alindi: {KayitId}", kayit.Id);
            return StatusCode(StatusCodes.Status502BadGateway,
                new { mesaj = "Kayıt zincire mühürlenemedi, kayıt oluşturulmadı." });
        }

        return StatusCode(StatusCodes.Status201Created, ToDto(kayit, Durumlar.Dogrulandi));
    }

    // UC01: eski tip kaydi gunceller. Calisana bagli kayitlar (maas) yalnizca 3 onayli talep ile degisir.
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.SistemYoneticisi)]
    public async Task<ActionResult<KayitDto>> Update(Guid id, KayitGuncelleRequest request)
    {
        var kayit = await _db.Kayitlar.FirstOrDefaultAsync(k => k.Id == id);
        if (kayit is null)
        {
            return NotFound(new { mesaj = "Kayıt bulunamadı." });
        }

        if (kayit.UserId is not null)
        {
            return Conflict(new
            {
                mesaj = "Çalışan kayıtları yalnızca 3 onaylı talep ile değiştirilir.",
                kod = "TALEP_GEREKLI"
            });
        }

        // Zero Trust: guncellemeden once mevcut kaydin butunlugu dogrulanir
        string durum;
        try
        {
            durum = await _integrity.VerifyAsync(kayit);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Zincire ulasilamadi; guncelleme icin dogrulama yapilamadi.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { mesaj = "Blokzincire ulaşılamadı. Doğrulama yapılamadığı için güncelleme yapılmadı." });
        }

        if (durum != Durumlar.Dogrulandi)
        {
            return Conflict(new { mesaj = "Kaydın bütünlüğü doğrulanamadığı için güncellenemez." });
        }

        // Aynı kaydi baska biri degistirdiyse sessizce ezmeyiz
        if (kayit.Surum != request.Surum)
        {
            return Conflict(new { mesaj = "Kayıt bu arada değişmiş. Lütfen sayfayı yenileyip tekrar deneyin." });
        }

        var oncekiSurum = kayit.Surum;
        kayit.Ad = request.Ad.Trim();
        kayit.Departman = request.Departman.Trim();
        kayit.Tutar = Math.Round(request.Tutar, 4);
        kayit.Surum = oncekiSurum + 1;
        kayit.GuncellemeTarihiUtc = DateTime.UtcNow;

        var hash = _hash.Compute(kayit);

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            await _db.SaveChangesAsync();

            var (txHash, sealedAt) = await _chain.SealAsync(kayit.Id, hash);
            kayit.MuhurTx = txHash;
            kayit.MuhurZamaniUtc = sealedAt;

            _db.DenetimKayitlari.Add(new DenetimKaydi
            {
                Olay = DenetimOlaylari.KayitGuncellendi,
                KayitId = kayit.Id,
                Kullanici = User.FindFirstValue(ClaimTypes.Email),
                Detay = $"sürüm {oncekiSurum} -> {kayit.Surum}; tx={txHash}"
            });
            await _db.SaveChangesAsync();

            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Guncelleme muhurlenemedi, geri alindi: {KayitId}", kayit.Id);
            return StatusCode(StatusCodes.Status502BadGateway,
                new { mesaj = "Güncelleme zincire mühürlenemedi, değişiklik yapılmadı." });
        }

        return Ok(ToDto(kayit, Durumlar.Dogrulandi));
    }

    private static KayitDto ToDto(KurumsalKayit k, string durum)
    {
        var bozuk = durum == Durumlar.Bozulmus;
        return new KayitDto(
            k.Id,
            bozuk ? null : k.Ad,
            bozuk ? null : k.Departman,
            bozuk ? (decimal?)null : k.Tutar,
            k.Surum,
            DateTime.SpecifyKind(k.GuncellemeTarihiUtc, DateTimeKind.Utc),
            k.MuhurTx,
            k.MuhurZamaniUtc is null ? null : DateTime.SpecifyKind(k.MuhurZamaniUtc.Value, DateTimeKind.Utc),
            durum);
    }
}