using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;
using ZeroTrust.Api.Services;

var builder = WebApplication.CreateBuilder(args);

string Require(string key) =>
    builder.Configuration[key]
    ?? throw new InvalidOperationException($"{key} ayari bulunamadi (appsettings veya user-secrets).");

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default bulunamadi.");
var jwtKey = Require("Jwt:Key");
var chainId = builder.Configuration.GetValue("Chain:ChainId", 31337);

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString));

// Hash ve zincir servisleri (anahtarlar yalnizca user-secrets'ten okunur)
builder.Services.AddSingleton(new HashService(Convert.FromBase64String(Require("Hash:Key"))));
builder.Services.AddSingleton(new ChainService(
    Require("Chain:RpcUrl"),
    Require("Chain:HashRegistryAddress"),
    Require("Chain:WriterPrivateKey").Trim(),
    chainId));

// 3/4 Multi-Sig: dort yonetici cuzdani (e-posta + ozel anahtar) yalnizca user-secrets'ten okunur
var adminWallets = builder.Configuration.GetSection("Chain:Admins").GetChildren()
    .Select(c => (Email: c["Email"] ?? "", PrivateKey: c["PrivateKey"] ?? ""))
    .Where(a => a.Email.Length > 0 && a.PrivateKey.Length > 0)
    .ToList();
if (adminWallets.Count != 4)
{
    throw new InvalidOperationException(
        "Chain:Admins altinda 4 yonetici (Email ve PrivateKey) tanimlanmalidir (user-secrets).");
}
builder.Services.AddSingleton(new MultiSigService(
    Require("Chain:RpcUrl"),
    Require("Chain:MultiSigAddress"),
    adminWallets,
    chainId));

// Butunluk dogrulamasi ve arka plan izleyici (FR03, FR04)
builder.Services.AddScoped<IntegrityService>();
builder.Services.AddHostedService<IntegrityMonitor>();
builder.Services.AddHostedService<RequestExecutedListener>();

// Kimlik yonetimi: parola ozeti, tuzlama ve hesap kilitleme hazir kutuphaneden gelir (FR08)
builder.Services.AddIdentityCore<IdentityUser>(o =>
    {
        o.Password.RequiredLength = 12;
        o.Password.RequireDigit = true;
        o.Password.RequireLowercase = true;
        o.Password.RequireUppercase = true;
        o.Password.RequireNonAlphanumeric = true;

        o.Lockout.AllowedForNewUsers = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

        o.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddSignInManager()
    .AddEntityFrameworkStores<AppDbContext>();

// Her istekte belirtecin imzasi, suresi, yayinlayani ve hedefi dogrulanir (FR09)
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Convert.FromBase64String(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddScoped<TokenService>();
builder.Services.AddSingleton<EmailPolicy>();
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    // Roller yoksa olusturulur
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var role in new[] { Roles.StandartKullanici, Roles.SistemYoneticisi })
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }

    // Ilk yonetici hesabi: bilgiler yalnizca user-secrets'ten okunur, kodda/repoda yoktur
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
    var adminEmail = app.Configuration["Seed:AdminEmail"];
    var adminPassword = app.Configuration["Seed:AdminPassword"];
    if (!string.IsNullOrEmpty(adminEmail)
        && !string.IsNullOrEmpty(adminPassword)
        && await userManager.FindByEmailAsync(adminEmail) is null)
    {
        var admin = new IdentityUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
        var created = await userManager.CreateAsync(admin, adminPassword);
        if (created.Succeeded)
        {
            await userManager.AddToRoleAsync(admin, Roles.SistemYoneticisi);
        }
    }

    // Demo icin standart kullanici (yetki ayrimini gostermek icin): bilgiler yalnizca user-secrets'ten okunur
    var userEmail = app.Configuration["Seed:UserEmail"];
    var userPassword = app.Configuration["Seed:UserPassword"];
    if (!string.IsNullOrEmpty(userEmail) && !string.IsNullOrEmpty(userPassword))
    {
        if (await userManager.FindByEmailAsync(userEmail) is null)
        {
            var standart = new IdentityUser { UserName = userEmail, Email = userEmail, EmailConfirmed = true };
            var olusturuldu = await userManager.CreateAsync(standart, userPassword);
            if (olusturuldu.Succeeded)
            {
                await userManager.AddToRoleAsync(standart, Roles.StandartKullanici);
                app.Logger.LogInformation("Standart kullanici olusturuldu: {Email}", userEmail);
            }
            else
            {
                foreach (var hata in olusturuldu.Errors)
                {
                    app.Logger.LogError("Standart kullanici olusturulamadi: {Hata}", hata.Description);
                }
            }
        }
    }
    else
    {
        app.Logger.LogWarning("Seed:UserEmail veya Seed:UserPassword ayari yok; standart kullanici olusturulmadi.");
    }
}

// Acilista: ayarlardaki yonetici cuzdanlari kontratta gercekten yonetici mi?
try
{
    var problems = await app.Services.GetRequiredService<MultiSigService>().ValidateAsync();
    foreach (var problem in problems)
    {
        app.Logger.LogError("Multi-Sig dogrulama sorunu: {Sorun}", problem);
    }
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Multi-Sig kontrati dogrulanamadi (zincir kapali olabilir).");
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Guvenlik basliklari: sayfa yalnizca kendi sunucusundan gelen kodu calistirir
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'";
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();