using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Controllers;

[ApiController]
[Route("api/kayitlar")]
[Authorize(Roles = Roles.StandartKullanici + "," + Roles.SistemYoneticisi)]
public class KayitlarController : ControllerBase
{
    private readonly AppDbContext _db;

    public KayitlarController(AppDbContext db)
    {
        _db = db;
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

    // UC01: yeni veri girisi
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

        _db.Kayitlar.Add(kayit);
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, ToDto(kayit));
    }

    private static KayitDto ToDto(KurumsalKayit k) => new(
        k.Id,
        k.Ad,
        k.Departman,
        k.Tutar,
        k.Surum,
        DateTime.SpecifyKind(k.GuncellemeTarihiUtc, DateTimeKind.Utc));
}