using System.Numerics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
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
    // Kontrattaki talep turu: tum kritik islemler ayni zincir turunu (0) kullanir, kontrat degismez.
    // Islemin gercek turu, hash'e katilan tur adi + parametrelerle baglidir (degistirilirse hash uyusmaz).
    private const int ZincirTuru = 0;

    private readonly AppDbContext _db;
    private readonly HashService _hash;
    private readonly MultiSigService _multiSig;
    private readonly IntegrityService _integrity;
    private readonly UserManager<IdentityUser> _users;
    private readonly EmailPolicy _emailPolicy;
    private readonly ILogger<KritikIslemlerController> _logger;

    public KritikIslemlerController(
        AppDbContext db,
        HashService hash,
        MultiSigService multiSig,
        IntegrityService integrity,
        UserManager<IdentityUser> users,
        EmailPolicy emailPolicy,
        ILogger<KritikIslemlerController> logger)
    {
        _db = db;
        _hash = hash;
        _multiSig = multiSig;
        _integrity = integrity;
        _users = users;
        _emailPolicy = emailPolicy;
        _logger = logger;
    }

    // Talepleri, onay durumlariyla birlikte listeler (onaylar zincirden okunur)
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var me = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));

        var talepler = await _db.KritikTalepler
            .AsNoTracking()
            .OrderByDescending(t => t.Id)
            .Take(20)
            .ToListAsync();

        var idler = talepler.Select(t => (long)t.Id).ToList();
        var ayrintilar = await _db.TalepAyrintilari
            .AsNoTracking()
            .Where(a => idler.Contains(a.TalepId))
            .ToDictionaryAsync(a => a.TalepId);

        try
        {
            var sonuc = new List<TalepDetayDto>();
            foreach (var talep in talepler)
            {
                ayrintilar.TryGetValue(talep.Id, out var ayrinti);
                sonuc.Add(await ToDtoAsync(talep, ayrinti, me));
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

    // Talep acarken secilebilecek calisanlar (yalnizca butunlugu dogrulanmis calisan kayitlari)
    [HttpGet("calisanlar")]
    public async Task<IActionResult> Calisanlar()
    {
        var kayitlar = await _db.Kayitlar
            .AsNoTracking()
            .Where(k => k.UserId != null)
            .OrderBy(k => k.Ad)
            .ToListAsync();

        string[] durumlar;
        try
        {
            durumlar = await _integrity.VerifyAllAsync(kayitlar);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Calisan kayitlari dogrulanamadi.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { mesaj = "Blokzincire ulaşılamadı; çalışan listesi okunamadı." });
        }

        var liste = kayitlar
            .Where((k, i) => durumlar[i] == Durumlar.Dogrulandi)
            .Select(k => new { kayitId = k.Id, ad = k.Ad, departman = k.Departman, maas = Math.Round(k.Tutar, 2) })
            .ToList();

        return Ok(liste);
    }

    // Toplu silme talebi. SQL'de hicbir sey silinmez (FR05). Calisan kayitlari toplu silmeye dahil degildir.
    [HttpPost("toplu-silme")]
    public async Task<IActionResult> TopluSilme(TopluSilmeRequest request)
    {
        var admin = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));
        if (admin is null) return YoneticiDegil();

        var departman = request.Departman.Trim();
        if (departman.Length == 0)
        {
            return BadRequest(new { mesaj = "Departman adı boş olamaz." });
        }

        var etkilenen = await _db.Kayitlar.CountAsync(k => k.Departman == departman && k.UserId == null);
        if (etkilenen == 0)
        {
            return BadRequest(new { mesaj = "Bu departmanda silinecek kayıt yok." });
        }

        KritikTalep talep;
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            talep = await KaydetVeZincireYazAsync(
                admin, TalepTurleri.TopluSilme, departman, departman, etkilenen, null,
                $"Toplu silme talebi: departman '{departman}', {etkilenen} kayıt etkilenecek. SQL'de henüz hiçbir şey silinmedi.");
            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Toplu silme talebi zincirde acilamadi.");
            return ZincirHatasi();
        }

        return StatusCode(StatusCodes.Status201Created, await ToDtoAsync(talep, null, admin));
    }

    // Yeni calisan hesabi talebi: hesap KAPALI (Beklemede) olusur, 3 onayla acilir.
    [HttpPost("calisan-ekle")]
    public async Task<IActionResult> CalisanEkle(CalisanEkleRequest request)
    {
        var admin = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));
        if (admin is null) return YoneticiDegil();

        var email = request.Email.Trim();
        if (!_emailPolicy.IsAllowed(email))
        {
            return BadRequest(new
            {
                mesaj = $"E-posta adresi @{_emailPolicy.Domain} uzantili olmalidir.",
                kod = "EPOSTA_ALAN_ADI"
            });
        }

        if (await _users.FindByEmailAsync(email) is not null)
        {
            return Conflict(new { mesaj = "Bu e-posta kullanilamiyor.", kod = "EPOSTA_KULLANILAMIYOR" });
        }

        var ad = Temizle(request.Ad);
        var soyad = Temizle(request.Soyad);
        var departman = Temizle(request.Departman);
        var maas = Math.Round(request.Maas, 2);

        KritikTalep talep;
        TalepAyrinti ayrinti;
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            // Gecici parola yalnizca Identity'ye gider ve orada ozetlenir; hicbir yerde acik yazilmaz
            var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var olustu = await _users.CreateAsync(user, request.GeciciParola);
            if (!olustu.Succeeded)
            {
                await tx.RollbackAsync();
                return BadRequest(new
                {
                    kod = "HESAP_OLUSTURULAMADI",
                    hatalar = olustu.Errors.Select(e => e.Description),
                    kodlar = olustu.Errors.Select(e => e.Code)
                });
            }

            await _users.AddToRoleAsync(user, Roles.StandartKullanici);

            _db.KullaniciProfilleri.Add(new KullaniciProfili
            {
                UserId = user.Id,
                Ad = ad,
                Soyad = soyad,
                Durum = HesapDurumlari.Beklemede,
                GuncellemeUtc = DateTime.UtcNow
            });

            ayrinti = new TalepAyrinti
            {
                HedefUserId = user.Id,
                HedefKayitId = Guid.NewGuid(),
                Ad = ad,
                Soyad = soyad,
                Email = email,
                Departman = departman,
                YeniMaas = maas
            };

            var kanonik = TalepParametreleri.Kanonik(CalisanTalepTurleri.CalisanEkle, departman, ayrinti)!;
            talep = await KaydetVeZincireYazAsync(
                admin, CalisanTalepTurleri.CalisanEkle, kanonik, departman, 1, ayrinti,
                $"Yeni çalışan talebi: {ad} {soyad} ({departman}). Hesap 3 onaya kadar kapalı.");
            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Calisan ekleme talebi acilamadi.");
            return ZincirHatasi();
        }

        return StatusCode(StatusCodes.Status201Created, await ToDtoAsync(talep, ayrinti, admin));
    }

    // Calisanin kaydini silme (ve hesabini kapatma) talebi
    [HttpPost("calisan-cikar")]
    public async Task<IActionResult> CalisanCikar(CalisanCikarRequest request)
    {
        var admin = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));
        if (admin is null) return YoneticiDegil();

        var (kayit, hata) = await DogrulanmisCalisanKaydiAsync(request.KayitId);
        if (hata is not null) return hata;

        var ayrinti = new TalepAyrinti
        {
            HedefUserId = kayit!.UserId,
            HedefKayitId = kayit.Id,
            Ad = kayit.Ad,
            Departman = kayit.Departman
        };

        KritikTalep talep;
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var kanonik = TalepParametreleri.Kanonik(CalisanTalepTurleri.CalisanCikar, kayit.Departman, ayrinti)!;
            talep = await KaydetVeZincireYazAsync(
                admin, CalisanTalepTurleri.CalisanCikar, kanonik, kayit.Departman, 1, ayrinti,
                $"Çalışan çıkarma talebi: {kayit.Ad} ({kayit.Departman}). Kayıt 3 onaya kadar silinmez.");
            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Calisan cikarma talebi acilamadi.");
            return ZincirHatasi();
        }

        return StatusCode(StatusCodes.Status201Created, await ToDtoAsync(talep, ayrinti, admin));
    }

    // Maas degistirme (zam / dusus) talebi
    [HttpPost("maas-degistir")]
    public async Task<IActionResult> MaasDegistir(MaasDegistirRequest request)
    {
        var admin = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));
        if (admin is null) return YoneticiDegil();

        var (kayit, hata) = await DogrulanmisCalisanKaydiAsync(request.KayitId);
        if (hata is not null) return hata;

        var eski = Math.Round(kayit!.Tutar, 2);
        var yeni = Math.Round(request.YeniMaas, 2);
        if (eski == yeni)
        {
            return BadRequest(new { mesaj = "Yeni maaş mevcut maaşla aynı.", kod = "AYNI_MAAS" });
        }

        var ayrinti = new TalepAyrinti
        {
            HedefUserId = kayit.UserId,
            HedefKayitId = kayit.Id,
            Ad = kayit.Ad,
            Departman = kayit.Departman,
            EskiMaas = eski,
            YeniMaas = yeni
        };

        KritikTalep talep;
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var kanonik = TalepParametreleri.Kanonik(CalisanTalepTurleri.MaasDegistir, kayit.Departman, ayrinti)!;
            talep = await KaydetVeZincireYazAsync(
                admin, CalisanTalepTurleri.MaasDegistir, kanonik, kayit.Departman, 1, ayrinti,
                $"Maaş değişikliği talebi: {kayit.Ad} ({kayit.Departman}). Maaş 3 onaya kadar değişmez.");
            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Maas degistirme talebi acilamadi.");
            return ZincirHatasi();
        }

        return StatusCode(StatusCodes.Status201Created, await ToDtoAsync(talep, ayrinti, admin));
    }

    // Giris yapan yoneticinin cuzdaniyla talebi onaylar
    [HttpPost("{id:long}/onayla")]
    public async Task<IActionResult> Onayla(long id)
    {
        var admin = _multiSig.FindAdmin(User.FindFirstValue(ClaimTypes.Email));
        if (admin is null) return YoneticiDegil();

        var talep = await _db.KritikTalepler.FirstOrDefaultAsync(t => t.Id == id);
        if (talep is null)
        {
            return NotFound(new { mesaj = "Talep bulunamadı." });
        }

        var ayrinti = await _db.TalepAyrintilari.FirstOrDefaultAsync(a => a.TalepId == id);

        try
        {
            var mevcut = await ToDtoAsync(talep, ayrinti, admin);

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
            return Ok(await ToDtoAsync(talep, ayrinti, admin));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Onay islemi basarisiz: talep {TalepNo}", talep.ZincirTalepNo);
            return StatusCode(StatusCodes.Status502BadGateway,
                new { mesaj = "Onay zincire iletilemedi. Blokzincir (Anvil) çalışıyor mu?" });
        }
    }

    // Talebi zincirde acar, SQL'e yazar, denetim satiri ve diger yoneticilere bildirim ekler.
    // Cagiran, islemi (transaction) baslatir ve tamamlar.
    private async Task<KritikTalep> KaydetVeZincireYazAsync(
        AdminWallet admin,
        string tur,
        string kanonik,
        string departman,
        int etkilenen,
        TalepAyrinti? ayrinti,
        string denetimDetay)
    {
        var hash = _hash.ComputeAction(tur, kanonik);
        var zincir = await _multiSig.SubmitAsync(admin, ZincirTuru, hash);

        var talep = new KritikTalep
        {
            ZincirTalepNo = (long)zincir.Id,
            Tur = tur,
            Departman = departman,
            ParametreHash = Convert.ToHexString(hash).ToLowerInvariant(),
            EtkilenenKayit = etkilenen,
            Olusturan = admin.Email,
            TalepTx = zincir.TxHash
        };
        _db.KritikTalepler.Add(talep);
        await _db.SaveChangesAsync();

        if (ayrinti is not null)
        {
            ayrinti.TalepId = talep.Id;
            _db.TalepAyrintilari.Add(ayrinti);
        }

        _db.DenetimKayitlari.Add(new DenetimKaydi
        {
            Olay = DenetimOlaylari.KritikTalepAcildi,
            Kullanici = admin.Email,
            Detay = $"#{talep.ZincirTalepNo}: {denetimDetay}"
        });

        // Diger yoneticilere "talep onayiniz bekleniyor" bildirimi
        var kod = TalepParametreleri.Kod(tur);
        foreach (var diger in _multiSig.Admins.Where(a =>
                     !string.Equals(a.Email, admin.Email, StringComparison.OrdinalIgnoreCase)))
        {
            var hedef = await _users.FindByEmailAsync(diger.Email);
            if (hedef is not null)
            {
                _db.BildirimEkle(hedef.Id, "KRITIK_TALEP_ACILDI",
                    new { no = talep.ZincirTalepNo, tur = kod, acan = admin.Email });
            }
        }

        await _db.SaveChangesAsync();
        return talep;
    }

    // Hedef calisan kaydi var mi, bir calisana bagli mi ve butunlugu saglam mi (talep acmadan once)
    private async Task<(KurumsalKayit? Kayit, IActionResult? Hata)> DogrulanmisCalisanKaydiAsync(Guid kayitId)
    {
        var kayit = await _db.Kayitlar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == kayitId);
        if (kayit is null)
        {
            return (null, NotFound(new { mesaj = "Kayıt bulunamadı." }));
        }

        if (kayit.UserId is null)
        {
            return (null, BadRequest(new { mesaj = "Bu kayıt bir çalışana bağlı değil.", kod = "CALISAN_DEGIL" }));
        }

        string durum;
        try
        {
            durum = await _integrity.VerifyAsync(kayit);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Calisan kaydi dogrulanamadi.");
            return (null, StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { mesaj = "Blokzincire ulaşılamadı. Doğrulama yapılamadığı için talep açılamadı." }));
        }

        if (durum != Durumlar.Dogrulandi)
        {
            return (null, Conflict(new { mesaj = "Kaydın bütünlüğü doğrulanamadığı için talep açılamaz.", kod = "BUTUNLUK_BOZUK" }));
        }

        return (kayit, null);
    }

    private async Task<TalepDetayDto> ToDtoAsync(KritikTalep t, TalepAyrinti? a, AdminWallet? me)
    {
        var talepNo = new BigInteger(t.ZincirTalepNo);

        var onaylayanlar = await _multiSig.GetApproversAsync(talepNo);
        var zincirHash = await _multiSig.GetSubmittedActionHashAsync(talepNo);

        // SQL'deki parametrelerden hash uretilip zincirdeki mühürle karsilastirilir
        var kod = TalepParametreleri.Kod(t.Tur);
        var kanonik = TalepParametreleri.Kanonik(kod, t.Departman, a);
        var saglam = zincirHash is not null
                     && kanonik is not null
                     && CryptographicOperations.FixedTimeEquals(zincirHash, _hash.ComputeAction(t.Tur, kanonik));

        var durum = t.Uygulandi
            ? "Uygulandi"
            : onaylayanlar.Count >= MultiSigService.RequiredApprovals ? "Onaylandi" : "Bekliyor";

        return new TalepDetayDto(
            t.Id,
            t.ZincirTalepNo,
            kod,
            t.Departman,
            t.EtkilenenKayit,
            t.Olusturan,
            DateTime.SpecifyKind(t.OlusturmaUtc, DateTimeKind.Utc),
            onaylayanlar.Count,
            MultiSigService.RequiredApprovals,
            onaylayanlar.Select(x => x.Email).ToList(),
            durum,
            saglam,
            me is not null && onaylayanlar.Any(x => x.Address == me.Address),
            t.SilinenKayit,
            a?.Ad,
            a?.Soyad,
            a?.Email,
            a?.EskiMaas,
            a?.YeniMaas);
    }

    private static string Temizle(string metin) => metin.Trim().Normalize(NormalizationForm.FormC);

    private IActionResult YoneticiDegil() =>
        StatusCode(StatusCodes.Status403Forbidden,
            new { mesaj = "Bu hesap zincirde tanımlı bir yönetici cüzdanına bağlı değil." });

    private IActionResult ZincirHatasi() =>
        StatusCode(StatusCodes.Status502BadGateway,
            new { mesaj = "Talep zincirde açılamadı. Blokzincir (Anvil) çalışıyor mu?", kod = "ZINCIR_HATASI" });
}