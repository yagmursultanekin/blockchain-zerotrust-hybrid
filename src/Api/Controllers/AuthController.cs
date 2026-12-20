using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;
using ZeroTrust.Api.Services;

namespace ZeroTrust.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<IdentityUser> _users;
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly TokenService _tokens;
    private readonly ILogger<AuthController> _logger;
    private readonly AppDbContext _db;
    private readonly EmailPolicy _emailPolicy;

    public AuthController(
        UserManager<IdentityUser> users,
        SignInManager<IdentityUser> signIn,
        TokenService tokens,
        ILogger<AuthController> logger,
        AppDbContext db,
        EmailPolicy emailPolicy)
    {
        _users = users;
        _signIn = signIn;
        _tokens = tokens;
        _logger = logger;
        _db = db;
        _emailPolicy = emailPolicy;
    }

    // UC09: Kimlik dogrulama ve oturum acma
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await _users.FindByEmailAsync(request.Email);
        if (user is not null)
        {
            // lockoutOnFailure: true -> 5 hatali denemeden sonra hesap 15 dk kilitlenir
            var result = await _signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
            if (result.Succeeded)
            {
                // Parola dogru ama hesap henuz 3 onayla etkinlestirilmemis: giris yok.
                // Parola dogrulandigi icin bu cevap hesap varligini baskalarina sizdirmaz.
                var profil = await _db.KullaniciProfilleri.FindAsync(user.Id);
                if (profil?.Durum == HesapDurumlari.Beklemede)
                {
                    _logger.LogWarning("Etkinlestirilmemis hesap girisi engellendi: {UserId}", user.Id);
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        mesaj = "Hesap su anda kullanilamiyor.",
                        kod = "HESAP_PASIF"
                    });
                }

                var roles = await _users.GetRolesAsync(user);
                var (token, expires) = _tokens.CreateToken(user, roles);
                _logger.LogInformation("Basarili giris: {UserId}", user.Id);
                return Ok(new { token, expiresAtUtc = expires });
            }

            if (result.IsLockedOut)
            {
                _logger.LogWarning("Hesap kilitlendi: {UserId}", user.Id);
            }
        }

        // Hesap yok, parola yanlis veya hesap kilitli: hepsinde ayni cevap (hesap varligi sizdirilmaz)
        _logger.LogWarning("Basarisiz giris denemesi");
        return Unauthorized(new { mesaj = "E-posta veya parola hatali.", kod = "GIRIS_HATALI" });
    }

    // Yalnizca YONETICI hesabi acar. Calisanlar tek bir yoneticinin elinde degil, 3 onayli talep ile acilir.
    [HttpPost("register")]
    [Authorize(Roles = Roles.SistemYoneticisi)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (request.Role != Roles.SistemYoneticisi)
        {
            return BadRequest(new
            {
                mesaj = "Standart kullanicilar yalnizca 3 onayli talep ile acilir.",
                kod = "KULLANICI_TALEP_ILE_ACILIR"
            });
        }

        var email = request.Email.Trim();
        if (!_emailPolicy.IsAllowed(email))
        {
            return BadRequest(new
            {
                mesaj = $"E-posta adresi @{_emailPolicy.Domain} uzantili olmalidir.",
                kod = "EPOSTA_ALAN_ADI"
            });
        }

        // Kullanici, rol ve profil TEK islemde olusur (yarim hesap kalmaz)
        await using var tx = await _db.Database.BeginTransactionAsync();

        var user = new IdentityUser { UserName = email, Email = email };
        var created = await _users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return BadRequest(new
            {
                hatalar = created.Errors.Select(e => e.Description),
                kodlar = created.Errors.Select(e => e.Code)
            });
        }

        await _users.AddToRoleAsync(user, request.Role);

        _db.KullaniciProfilleri.Add(new KullaniciProfili
        {
            UserId = user.Id,
            Ad = request.Ad.Trim().Normalize(NormalizationForm.FormC),
            Soyad = request.Soyad.Trim().Normalize(NormalizationForm.FormC),
            GuncellemeUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(new { mesaj = "Kullanici olusturuldu.", email = user.Email, rol = request.Role });
    }

    // Belirtecteki kimligi gosterir
    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        return Ok(new
        {
            email = User.FindFirstValue(ClaimTypes.Email),
            roller = User.FindAll(ClaimTypes.Role).Select(c => c.Value)
        });
    }
}