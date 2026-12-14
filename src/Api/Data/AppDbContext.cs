using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ZeroTrust.Api.Models;

namespace ZeroTrust.Api.Data;

public class AppDbContext : IdentityDbContext<IdentityUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<KurumsalKayit> Kayitlar => Set<KurumsalKayit>();
    public DbSet<DenetimKaydi> DenetimKayitlari => Set<DenetimKaydi>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<KurumsalKayit>(e =>
        {
            e.HasKey(k => k.Id);
            e.Property(k => k.Ad).IsRequired().HasMaxLength(200);
            e.Property(k => k.Departman).IsRequired().HasMaxLength(100);
            // Hash'te tutar 4 ondalikla yazildigi icin veritabani da 4 ondalik tutar (aksi halde yuvarlama farki hash'i bozar)
            e.Property(k => k.Tutar).HasPrecision(18, 4);
            e.Property(k => k.MuhurTx).HasMaxLength(66);
        });

        builder.Entity<DenetimKaydi>(e =>
        {
            e.HasKey(d => d.Id);
            e.Property(d => d.Olay).IsRequired().HasMaxLength(50);
            e.Property(d => d.Kullanici).HasMaxLength(256);
            e.Property(d => d.Detay).HasMaxLength(500);
            e.HasIndex(d => d.ZamanUtc);
        });
    }
}