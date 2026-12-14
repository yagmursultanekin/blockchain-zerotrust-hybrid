using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Controllers;

[ApiController]
[Route("api/denetim")]
[Authorize(Roles = Roles.SistemYoneticisi)]
public class DenetimController : ControllerBase
{
    private readonly AppDbContext _db;

    public DenetimController(AppDbContext db)
    {
        _db = db;
    }

    // UC08: denetim izi. Yalnizca okunur; silme veya guncelleme ucu yoktur.
    [HttpGet]
    public async Task<ActionResult<List<DenetimDto>>> List()
    {
        var kayitlar = await _db.DenetimKayitlari
            .AsNoTracking()
            .OrderByDescending(d => d.Id)
            .Take(50)
            .ToListAsync();

        return Ok(kayitlar
            .Select(d => new DenetimDto(
                d.Id,
                DateTime.SpecifyKind(d.ZamanUtc, DateTimeKind.Utc),
                d.Olay,
                d.KayitId,
                d.Kullanici,
                d.Detay))
            .ToList());
    }
}