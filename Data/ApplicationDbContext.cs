using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Models.Entities;

namespace VeterinerKlinikSistemi.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Klinik> Klinikler => Set<Klinik>();
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<VeterinerHekim> VeterinerHekimler => Set<VeterinerHekim>();
    public DbSet<HekimMusaitlik> HekimMusaitlikler => Set<HekimMusaitlik>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Klinik>(entity =>
        {
            entity.Property(e => e.Ad).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Adres).IsRequired().HasMaxLength(500);
        });

        modelBuilder.Entity<Hizmet>(entity =>
        {
            entity.Property(e => e.Ad).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Ucret).HasColumnType("decimal(18,2)");

            entity.HasOne(e => e.Klinik)
                .WithMany(k => k.Hizmetler)
                .HasForeignKey(e => e.KlinikId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<VeterinerHekim>(entity =>
        {
            entity.Property(e => e.AdSoyad).IsRequired().HasMaxLength(150);

            entity.HasOne(e => e.Klinik)
                .WithMany(k => k.VeterinerHekimler)
                .HasForeignKey(e => e.KlinikId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HekimMusaitlik>(entity =>
        {
            entity.Property(e => e.BaslangicSaati).HasColumnType("time");
            entity.Property(e => e.BitisSaati).HasColumnType("time");

            entity.HasOne(e => e.VeterinerHekim)
                .WithMany(v => v.Musaitlikler)
                .HasForeignKey(e => e.VeterinerHekimId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EvcilHayvan>(entity =>
        {
            entity.Property(e => e.Ad).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Tur).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Irk).IsRequired().HasMaxLength(100);
            entity.Property(e => e.DogumTarihi).HasColumnType("date");
            entity.Property(e => e.Kilo).HasColumnType("decimal(6,2)");
            entity.Property(e => e.SahipKullaniciId).IsRequired().HasMaxLength(450);

            entity.HasOne(e => e.Klinik)
                .WithMany(k => k.EvcilHayvanlar)
                .HasForeignKey(e => e.KlinikId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.SahipKullaniciId);
        });

        modelBuilder.Entity<AsiKaydi>(entity =>
        {
            entity.Property(e => e.AsiAdi).IsRequired().HasMaxLength(150);
            entity.Property(e => e.YapildigiTarih).HasColumnType("date");
            entity.Property(e => e.SonrakiDozTarihi).HasColumnType("date");

            entity.HasOne(e => e.EvcilHayvan)
                .WithMany(h => h.AsiKayitlari)
                .HasForeignKey(e => e.EvcilHayvanId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Randevu>(entity =>
        {
            entity.Property(e => e.BaslangicZamaniUtc).HasColumnType("timestamp with time zone");
            entity.Property(e => e.Ucret).HasColumnType("decimal(18,2)");
            entity.Property(e => e.Durum).HasConversion<int>();
            entity.Property(e => e.SahipKullaniciId).IsRequired().HasMaxLength(450);

            entity.HasOne(e => e.Klinik)
                .WithMany(k => k.Randevular)
                .HasForeignKey(e => e.KlinikId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.EvcilHayvan)
                .WithMany(h => h.Randevular)
                .HasForeignKey(e => e.EvcilHayvanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.VeterinerHekim)
                .WithMany(v => v.Randevular)
                .HasForeignKey(e => e.VeterinerHekimId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Hizmet)
                .WithMany(h => h.Randevular)
                .HasForeignKey(e => e.HizmetId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.SahipKullaniciId);
            entity.HasIndex(e => e.BaslangicZamaniUtc);
        });
    }
}
