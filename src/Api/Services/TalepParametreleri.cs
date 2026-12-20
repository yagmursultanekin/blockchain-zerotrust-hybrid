using System.Globalization;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Services;

/// <summary>
/// Bir talebin zincire muhurlenen parametre metni. Talebi acan ve dinleyici AYNI yontemle uretir;
/// SQL'deki herhangi bir alan degistirilirse hash uyusmaz ve onay/uygulama engellenir.
/// </summary>
public static class TalepParametreleri
{
    /// <summary>Eski toplu silme turunu (DB'deki ad ne olursa olsun) arayuz koduna cevirir.</summary>
    public static string Kod(string tur) =>
        tur == TalepTurleri.TopluSilme ? CalisanTalepTurleri.TopluSilme : tur;

    public static string? Kanonik(string kod, string departman, TalepAyrinti? a)
    {
        if (kod == CalisanTalepTurleri.TopluSilme) return departman;
        if (a is null) return null;

        return kod switch
        {
            CalisanTalepTurleri.CalisanEkle => string.Join("|",
                a.HedefUserId,
                a.HedefKayitId?.ToString("N"),
                (a.Email ?? "").ToLowerInvariant(),
                a.Ad,
                a.Soyad,
                a.Departman,
                Para(a.YeniMaas)),

            CalisanTalepTurleri.CalisanCikar => string.Join("|",
                a.HedefKayitId?.ToString("N"),
                a.HedefUserId,
                a.Ad,
                a.Departman),

            CalisanTalepTurleri.MaasDegistir => string.Join("|",
                a.HedefKayitId?.ToString("N"),
                a.HedefUserId,
                a.Ad,
                Para(a.EskiMaas),
                Para(a.YeniMaas)),

            _ => null
        };
    }

    private static string Para(decimal? m) =>
        m is null ? "-" : m.Value.ToString("0.00", CultureInfo.InvariantCulture);
}