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
    public DbSet<KritikTalep> KritikTalepler => Set<KritikTalep>();
        public DbSet<ZincirIsaretcisi> ZincirIsaretleri => Set<ZincirIsaretcisi>();
    public DbSet<MesruSilinen> MesruSilinenler => Set<MesruSilinen>();
    public DbSet<KullaniciProfili> KullaniciProfilleri => Set<KullaniciProfili>();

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

        builder.Entity<KritikTalep>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.Tur).IsRequired().HasMaxLength(50);
            e.Property(t => t.Departman).IsRequired().HasMaxLength(100);
            e.Property(t => t.ParametreHash).IsRequired().HasMaxLength(64);
            e.Property(t => t.Olusturan).IsRequired().HasMaxLength(256);
            e.Property(t => t.TalepTx).HasMaxLength(66);
            e.HasIndex(t => t.ZincirTalepNo).IsUnique();
        });

                builder.Entity<ZincirIsaretcisi>(e =>
        {
            e.HasKey(z => z.Ad);
            e.Property(z => z.Ad).HasMaxLength(50);
        });

        builder.Entity<MesruSilinen>(e =>
        {
            e.HasKey(m => m.Id);
            e.HasIndex(m => m.KayitId);
        });
                builder.Entity<KullaniciProfili>(e =>
        {
            e.HasKey(p => p.UserId);
            e.Property(p => p.UserId).HasMaxLength(450);   // AspNetUsers.Id ile aynı tip
            e.Property(p => p.Ad).IsRequired().HasMaxLength(100);
            e.Property(p => p.Soyad).IsRequired().HasMaxLength(100);
            e.Property(p => p.Maas).HasPrecision(18, 2);
            e.HasOne<IdentityUser>().WithOne()
                .HasForeignKey<KullaniciProfili>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}