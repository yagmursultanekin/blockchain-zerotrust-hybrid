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
    private readonly ILogger<KayitlarController> _logger;

    public KayitlarController(
        AppDbContext db,
        HashService hash,
        ChainService chain,
        ILogger<KayitlarController> logger)
    {
        _db = db;
        _hash = hash;
        _chain = chain;
        _logger = logger;
    }

    // UC03: kayitlari sorgular
    [HttpGet]
    public async Task<ActionResult<List<KayitDto>>> List()
    {
        var kayitlar = await _db.Kayitlar
            .AsNoTracking()
            .OrderByDescending(k => k.GuncellemeTarihiUtc)
            .ToListAsync();

        return Ok(kayitlar.Select(ToDto).ToList());
    }

    // UC01 + UC02: veri girisi, hash uretimi ve zincire muhurleme
    [HttpPost]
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

        return StatusCode(StatusCodes.Status201Created, ToDto(kayit));
    }

    private static KayitDto ToDto(KurumsalKayit k) => new(
        k.Id,
        k.Ad,
        k.Departman,
        k.Tutar,
        k.Surum,
        DateTime.SpecifyKind(k.GuncellemeTarihiUtc, DateTimeKind.Utc),
        k.MuhurTx,
        k.MuhurZamaniUtc is null ? null : DateTime.SpecifyKind(k.MuhurZamaniUtc.Value, DateTimeKind.Utc));
}