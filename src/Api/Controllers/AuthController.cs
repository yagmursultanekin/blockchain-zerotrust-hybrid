using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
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

    public AuthController(
        UserManager<IdentityUser> users,
        SignInManager<IdentityUser> signIn,
        TokenService tokens,
        ILogger<AuthController> logger)
    {
        _users = users;
        _signIn = signIn;
        _tokens = tokens;
        _logger = logger;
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
        return Unauthorized(new { mesaj = "E-posta veya parola hatali." });
    }

    // Yeni kullanici: yalnizca Sistem Yoneticisi olusturabilir (FR09)
    [HttpPost("register")]
    [Authorize(Roles = Roles.SistemYoneticisi)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (request.Role is not (Roles.StandartKullanici or Roles.SistemYoneticisi))
        {
            return BadRequest(new { mesaj = "Gecersiz rol." });
        }

        var user = new IdentityUser { UserName = request.Email, Email = request.Email };
        var created = await _users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return BadRequest(new { hatalar = created.Errors.Select(e => e.Description) });
        }

        await _users.AddToRoleAsync(user, request.Role);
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