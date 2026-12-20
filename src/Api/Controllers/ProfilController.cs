using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;
using ZeroTrust.Api.Services;

namespace ZeroTrust.Api.Controllers;

/// <summary>
/// Kullanicinin KENDI hesabi. Hesap, URL'den degil belirtecteki kimlikten bulunur;
/// bu yuzden baskasinin hesabina ulasmanin bir yolu yoktur.
/// </summary>
[ApiController]
[Route("api/profil")]
[Authorize]
public class ProfilController : ControllerBase
{
    private readonly UserManager<IdentityUser> _users;
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly AppDbContext _db;
    private readonly EmailPolicy _emailPolicy;
    private readonly HashSet<string> _yoneticiCuzdanEpostalari;

    public ProfilController(
        UserManager<IdentityUser> users,
        SignInManager<IdentityUser> signIn,
        AppDbContext db,
        EmailPolicy emailPolicy,
        IConfiguration config)
    {
        _users = users;
        _signIn = signIn;
        _db = db;
        _emailPolicy = emailPolicy;

        // Zincirdeki yonetici cuzdanlarina bagli e-postalar (Program.cs ile ayni ayar)
        _yoneticiCuzdanEpostalari = config.GetSection("Chain:Admins").GetChildren()
            .Select(c => c["Email"] ?? "")
            .Where(e => e.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    // Kendi bilgilerini goster
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized();

        return Ok(await BuildDtoAsync(user, yenidenGirisGerekli: false));
    }

    // Yalnizca ad, soyad ve e-posta degisir.
    [HttpPut]
    public async Task<IActionResult> Update(ProfilGuncelleRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized();

        var email = request.Email.Trim();
        var epostaDegisiyor = !string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase);

        if (epostaDegisiyor)
        {
            // 1) Yonetici cuzdanina bagli e-postalar sabit: ne degistirilebilir, ne de baskasi o adrese gecebilir
            if (EpostaYoneticiCuzdanina(user.Email) || EpostaYoneticiCuzdanina(email))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    mesaj = "Bu e-posta degistirilemez.",
                    kod = "EPOSTA_DEGISTIRILEMEZ"
                });
            }

            // 2) @nebula kurali
            if (!_emailPolicy.IsAllowed(email))
            {
                return BadRequest(new
                {
                    mesaj = $"E-posta adresi @{_emailPolicy.Domain} uzantili olmalidir.",
                    kod = "EPOSTA_ALAN_ADI"
                });
            }

            // 3) Parola tekrar sorulur (calinmis bir belirtec tek basina e-postayi degistiremesin).
            //    lockoutOnFailure: true -> yanlis denemeler hesabi kilitler (kaba kuvvet engeli)
            if (string.IsNullOrEmpty(request.MevcutParola))
            {
                return BadRequest(new { mesaj = "E-posta degisikligi icin mevcut parola gerekli.", kod = "PAROLA_GEREKLI" });
            }

            var parola = await _signIn.CheckPasswordSignInAsync(user, request.MevcutParola, lockoutOnFailure: true);
            if (!parola.Succeeded)
            {
                // 401 degil 400: arayuz 401'i "oturum doldu" sayip cikis yaptirir
                return BadRequest(new { mesaj = "Mevcut parola hatali.", kod = "PAROLA_HATALI" });
            }

            // 4) Benzersizlik
            var mevcut = await _users.FindByEmailAsync(email);
            if (mevcut is not null && mevcut.Id != user.Id)
            {
                return Conflict(new { mesaj = "Bu e-posta kullanilamiyor.", kod = "EPOSTA_KULLANILAMIYOR" });
            }
        }

        // E-posta, kullanici adi ve profil TEK islemde degisir (yarim guncelleme kalmaz)
        await using var tx = await _db.Database.BeginTransactionAsync();

        if (epostaDegisiyor)
        {
            var e1 = await _users.SetEmailAsync(user, email);
            var e2 = await _users.SetUserNameAsync(user, email);
            if (!e1.Succeeded || !e2.Succeeded)
            {
                return BadRequest(new
                {
                    hatalar = e1.Errors.Concat(e2.Errors).Select(e => e.Description),
                    kodlar = e1.Errors.Concat(e2.Errors).Select(e => e.Code)
                });
            }
        }

        var profil = await ProfilBulVeyaOlusturAsync(user.Id);
        profil.Ad = request.Ad.Trim().Normalize(NormalizationForm.FormC);
        profil.Soyad = request.Soyad.Trim().Normalize(NormalizationForm.FormC);
        if (epostaDegisiyor) profil.EpostaGuncellendi = true;
        profil.GuncellemeUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        // E-posta degistiyse eski belirtecteki e-posta eskir: istemci yeniden giris yaptirir
        return Ok(await BuildDtoAsync(user, yenidenGirisGerekli: epostaDegisiyor));
    }

    // Parola degistirme: eski parola dogrulanir, yeni parola iki kez ayni girilmelidir
    [HttpPost("parola")]
    public async Task<IActionResult> ChangePassword(ParolaDegistirRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null) return Unauthorized();

        if (request.YeniParola != request.YeniParolaTekrar)
        {
            return BadRequest(new { mesaj = "Yeni parolalar eslesmiyor.", kod = "PAROLALAR_UYUSMUYOR" });
        }

        if (request.YeniParola == request.MevcutParola)
        {
            return BadRequest(new { mesaj = "Yeni parola eskisinden farkli olmali.", kod = "AYNI_PAROLA" });
        }

        // Eski parola kontrolu: yanlis denemeler sayilir, 5'te hesap kilitlenir
        var kontrol = await _signIn.CheckPasswordSignInAsync(user, request.MevcutParola, lockoutOnFailure: true);
        if (!kontrol.Succeeded)
        {
            return BadRequest(new { mesaj = "Mevcut parola hatali.", kod = "PAROLA_HATALI" });
        }

        // Parola kurallari (12 karakter, buyuk/kucuk harf, rakam, sembol) Identity tarafindan denetlenir
        var sonuc = await _users.ChangePasswordAsync(user, request.MevcutParola, request.YeniParola);
        if (!sonuc.Succeeded)
        {
            return BadRequest(new
            {
                mesaj = "Yeni parola kurallara uymuyor.",
                kod = "PAROLA_ZAYIF",
                hatalar = sonuc.Errors.Select(e => e.Description)
            });
        }

        var profil = await ProfilBulVeyaOlusturAsync(user.Id);
        profil.ParolaGuncellendi = true;
        profil.GuncellemeUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new { mesaj = "Parola degistirildi.", yenidenGirisGerekli = true });
    }

    private bool EpostaYoneticiCuzdanina(string? email) =>
        !string.IsNullOrEmpty(email) && _yoneticiCuzdanEpostalari.Contains(email);

    // Profili olmayan eski hesaplar (ornegin baslangic hesaplari) icin bos profil olusturur
    private async Task<KullaniciProfili> ProfilBulVeyaOlusturAsync(string userId)
    {
        var profil = await _db.KullaniciProfilleri.FindAsync(userId);
        if (profil is null)
        {
            profil = new KullaniciProfili { UserId = userId };
            _db.KullaniciProfilleri.Add(profil);
        }
        return profil;
    }

    // Belirtecteki kullanici. Henuz etkinlestirilmemis hesabin belirteci gecerli olsa bile reddedilir.
    private async Task<IdentityUser?> GetCurrentUserAsync()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(id)) return null;

        var user = await _users.FindByIdAsync(id);
        if (user is null) return null;

        var profil = await _db.KullaniciProfilleri.FindAsync(user.Id);
        return profil?.Durum == HesapDurumlari.Beklemede ? null : user;
    }

    private async Task<ProfilDto> BuildDtoAsync(IdentityUser user, bool yenidenGirisGerekli)
    {
        var profil = await _db.KullaniciProfilleri.FindAsync(user.Id);
        var roller = await _users.GetRolesAsync(user);

        // Gecici e-posta ve parolayla giren CALISAN, ikisini de degistirene kadar uyarilir
        var standart = roller.Contains(Roles.StandartKullanici);
        var guvenlikUyarisi = standart
            && !((profil?.EpostaGuncellendi ?? false) && (profil?.ParolaGuncellendi ?? false));

        return new ProfilDto(
            Email: user.Email ?? "",
            Ad: profil?.Ad ?? "",
            Soyad: profil?.Soyad ?? "",
            Roller: roller.ToArray(),
            EpostaDegistirilebilir: !EpostaYoneticiCuzdanina(user.Email),
            GuvenlikUyarisiGerekli: guvenlikUyarisi,
            YenidenGirisGerekli: yenidenGirisGerekli);
    }
}