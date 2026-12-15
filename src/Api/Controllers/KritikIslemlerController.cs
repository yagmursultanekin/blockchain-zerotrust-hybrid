using System.Numerics;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;
using ZeroTrust.Api.Services;

namespace ZeroTrust.Api.Controllers;

[ApiController]
[Route("api/kritik-islemler")]
[Authorize(Roles = Roles.SistemYoneticisi)]
public class KritikIslemlerController : ControllerBase
{
    private const int BulkDeleteActionType = 0; // kontrattaki ActionType.BulkDelete

    private readonly AppDbContext _db;
    private readonly HashService _hash;
    private readonly MultiSigService _multiSig;
    private readonly ILogger<KritikIslemlerController> _logger;

    public KritikIslemlerController(
        AppDbContext db,
        HashService hash,
        MultiSigService multiSig,
        ILogger<KritikIslemlerController> logger)
    {
        _db = db;
        _hash = hash;
        _multiSig = multiSig;
        _logger = logger;
    }

    // UC05/UC06: talepleri, onay durumlariyla birlikte listeler (onaylar zincirden okunur)
    [HttpGet]
    public async Task<ActionResult<List<TalepDto>>> List()
    {
        var me = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));

        var talepler = await _db.KritikTalepler
            .AsNoTracking()
            .OrderByDescending(t => t.Id)
            .Take(20)
            .ToListAsync();

        try
        {
            var sonuc = new List<TalepDto>();
            foreach (var talep in talepler)
            {
                sonuc.Add(await ToDtoAsync(talep, me));
            }

            return Ok(sonuc);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kritik talepler zincirden okunamadi.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { mesaj = "Blokzincire ulaşılamadı; onay durumları okunamadı." });
        }
    }

    // UC05: toplu silme talebi acar. SQL'de hicbir sey silinmez (FR05).
    [HttpPost("toplu-silme")]
    public async Task<ActionResult<TalepDto>> TopluSilme(TopluSilmeRequest request)
    {
        var admin = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));
        if (admin is null)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new { mesaj = "Bu hesap zincirde tanımlı bir yönetici cüzdanına bağlı değil." });
        }

        var departman = request.Departman.Trim();
        if (departman.Length == 0)
        {
            return BadRequest(new { mesaj = "Departman adı boş olamaz." });
        }

        var etkilenen = await _db.Kayitlar.CountAsync(k => k.Departman == departman);
        if (etkilenen == 0)
        {
            return BadRequest(new { mesaj = "Bu departmanda silinecek kayıt yok." });
        }

        var hash = _hash.ComputeAction(TalepTurleri.TopluSilme, departman);

        (BigInteger Id, string TxHash) zincir;
        try
        {
            zincir = await _multiSig.SubmitAsync(admin, BulkDeleteActionType, hash);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kritik talep zincirde acilamadi.");
            return StatusCode(StatusCodes.Status502BadGateway,
                new { mesaj = "Talep zincirde açılamadı. Blokzincir (Anvil) çalışıyor mu?" });
        }

        var talep = new KritikTalep
        {
            ZincirTalepNo = (long)zincir.Id,
            Tur = TalepTurleri.TopluSilme,
            Departman = departman,
            ParametreHash = Convert.ToHexString(hash).ToLowerInvariant(),
            EtkilenenKayit = etkilenen,
            Olusturan = admin.Email,
            TalepTx = zincir.TxHash
        };
        _db.KritikTalepler.Add(talep);

        _db.DenetimKayitlari.Add(new DenetimKaydi
        {
            Olay = DenetimOlaylari.KritikTalepAcildi,
            Kullanici = admin.Email,
            Detay = $"Toplu silme talebi #{talep.ZincirTalepNo}: departman '{departman}', {etkilenen} kayıt etkilenecek. SQL'de henüz hiçbir şey silinmedi."
        });
        await _db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, await ToDtoAsync(talep, admin));
    }

    // UC06: giris yapan yoneticinin cuzdaniyla talebi onaylar
    [HttpPost("{id:long}/onayla")]
    public async Task<ActionResult<TalepDto>> Onayla(long id)
    {
        var admin = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));
        if (admin is null)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new { mesaj = "Bu hesap zincirde tanımlı bir yönetici cüzdanına bağlı değil." });
        }

        var talep = await _db.KritikTalepler.FirstOrDefaultAsync(t => t.Id == id);
        if (talep is null)
        {
            return NotFound(new { mesaj = "Talep bulunamadı." });
        }

        try
        {
            var mevcut = await ToDtoAsync(talep, admin);

            // Zero Trust: onaydan once talebin parametresi zincirdeki mühürle karsilastirilir
            if (!mevcut.ParametreSaglam)
            {
                return Conflict(new { mesaj = "Talep parametresi zincirdeki mühürle uyuşmuyor; onay verilemez." });
            }
            if (mevcut.Durum != "Bekliyor")
            {
                return Conflict(new { mesaj = "Bu talep zaten onaylanmış." });
            }
            if (mevcut.BenOnayladim)
            {
                return Conflict(new { mesaj = "Bu talebi zaten onayladınız." });
            }

            var (tx, sayi, tamamlandi) = await _multiSig.ApproveAsync(admin, new BigInteger(talep.ZincirTalepNo));

            _db.DenetimKayitlari.Add(new DenetimKaydi
            {
                Olay = DenetimOlaylari.KritikOnayVerildi,
                Kullanici = admin.Email,
                Detay = $"Talep #{talep.ZincirTalepNo}: onay {sayi}/{MultiSigService.RequiredApprovals}; tx={tx}"
            });

            if (tamamlandi)
            {
                _db.DenetimKayitlari.Add(new DenetimKaydi
                {
                    Olay = DenetimOlaylari.KritikTalepOnaylandi,
                    Kullanici = admin.Email,
                    Detay = $"Talep #{talep.ZincirTalepNo}: {MultiSigService.RequiredApprovals}/4 onaya ulaşıldı, kontrat talebi onaylı işaretledi."
                });
            }

            await _db.SaveChangesAsync();
            return Ok(await ToDtoAsync(talep, admin));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Onay islemi basarisiz: talep {TalepNo}", talep.ZincirTalepNo);
            return StatusCode(StatusCodes.Status502BadGateway,
                new { mesaj = "Onay zincire iletilemedi. Blokzincir (Anvil) çalışıyor mu?" });
        }
    }

    private async Task<TalepDto> ToDtoAsync(KritikTalep t, AdminWallet? me)
    {
        var talepNo = new BigInteger(t.ZincirTalepNo);

        var onaylayanlar = await _multiSig.GetApproversAsync(talepNo);
        var zincirHash = await _multiSig.GetSubmittedActionHashAsync(talepNo);

        // SQL'deki parametreden hash uretilip zincirdeki mühürle karsilastirilir
        var beklenen = _hash.ComputeAction(t.Tur, t.Departman);
        var saglam = zincirHash is not null && CryptographicOperations.FixedTimeEquals(zincirHash, beklenen);

        var durum = t.Uygulandi
            ? "Uygulandi"
            : onaylayanlar.Count >= MultiSigService.RequiredApprovals ? "Onaylandi" : "Bekliyor";

        return new TalepDto(
            t.Id,
            t.ZincirTalepNo,
            t.Tur,
            t.Departman,
            t.EtkilenenKayit,
            t.Olusturan,
            DateTime.SpecifyKind(t.OlusturmaUtc, DateTimeKind.Utc),
            onaylayanlar.Count,
            MultiSigService.RequiredApprovals,
            onaylayanlar.Select(a => a.Email).ToList(),
            durum,
            saglam,
            me is not null && onaylayanlar.Any(a => a.Address == me.Address),
            t.SilinenKayit);
    }
}