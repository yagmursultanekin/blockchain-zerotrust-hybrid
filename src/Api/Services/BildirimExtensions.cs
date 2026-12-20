using System.Text.Json;
using ZeroTrust.Api.Data;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Services;

public static class BildirimExtensions
{
    /// <summary>
    /// Bildirimi veritabanına ekler. Kaydetme işini çağıran yapar (SaveChangesAsync),
    /// böylece asıl işlem (ör. maaş değişimi) ve bildirim TEK işlemde kaydolur.
    /// </summary>
    public static void BildirimEkle(this AppDbContext db, string userId, string tur, object? veri = null)
    {
        db.Bildirimler.Add(new Bildirim
        {
            UserId = userId,
            Tur = tur,
            Veri = veri is null ? "{}" : JsonSerializer.Serialize(veri),
            OlusturmaUtc = DateTime.UtcNow
        });
    }
}