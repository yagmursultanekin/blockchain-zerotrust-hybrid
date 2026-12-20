using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Controllers;

/// <summary>Bildirim kutusu: her kullanici yalnizca kendi bildirimlerini gorur ve okundu isaretler.</summary>
[ApiController]
[Route("api/bildirimler")]
[Authorize]
public class BildirimlerController : ControllerBase
{
    private readonly AppDbContext _db;

    public BildirimlerController(AppDbContext db)
    {
        _db = db;
    }

    // Son 50 bildirim + okunmamis sayisi
    [HttpGet]
    public async Task<IActionResult> Liste()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var bildirimler = await _db.Bildirimler.AsNoTracking()
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.OlusturmaUtc)
            .Take(50)
            .Select(b => new BildirimDto(b.Id, b.Tur, b.Veri, b.OlusturmaUtc, b.Okundu))
            .ToListAsync();

        var okunmamis = await _db.Bildirimler.CountAsync(b => b.UserId == userId && !b.Okundu);

        return Ok(new { okunmamis, bildirimler });
    }

    // Tek bildirimi okundu yap (baskasinin bildirimi bulunamaz: UserId eslesmesi sart)
    [HttpPost("{id:guid}/okundu")]
    public async Task<IActionResult> Okundu(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var adet = await _db.Bildirimler
            .Where(b => b.Id == id && b.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Okundu, true));

        return adet == 0 ? NotFound() : Ok();
    }

    // Hepsini okundu yap
    [HttpPost("okundu-hepsi")]
    public async Task<IActionResult> OkunduHepsi()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await _db.Bildirimler
            .Where(b => b.UserId == userId && !b.Okundu)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Okundu, true));

        return Ok();
    }
}