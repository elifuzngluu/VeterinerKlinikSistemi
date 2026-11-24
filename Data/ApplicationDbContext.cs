using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Models.Entities;

namespace VeterinerKlinikSistemi.Data;

/// <summary>
/// Tek DbContext: hem klinik varlıkları hem Identity tabloları (AspNetUsers/AspNetRoles).
/// Böylece kullanıcı, rol ve iş verileri aynı migration akışında ve aynı transaction'da yönetilir.
/// MVC, REST API ve MCP aynı context'i paylaşacağı için iş kuralları tek yerde toplanır.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // DbSet'ler EF Core'un değişiklik takibini başlatır; her varlık için bir giriş noktasıdır.
    public DbSet<Klinik> Klinikler => Set<Klinik>();
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<VeterinerHekim> VeterinerHekimler => Set<VeterinerHekim>();
    public DbSet<HekimMusaitlik> HekimMusaitlikler => Set<HekimMusaitlik>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();

    /// <summary>
    /// DataAnnotations yalnızca UI/validation içindir; veritabanı garantisi Fluent API ile verilir.
    /// Zorunluluk, uzunluk, ilişki, silme davranışı ve kolon tipleri burada merkezî tanımlanır.
    /// base çağrısı Identity tablolarının şemasını da kurar.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Klinik>(entity =>
        {
            // Kısıtlar DB tarafında da tekrarlanır: validation atlansa bile veri bozulmaz.
            entity.Property(e => e.Ad).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Adres).IsRequired().HasMaxLength(500);
        });

        modelBuilder.Entity<Hizmet>(entity =>
        {
            entity.Property(e => e.Ad).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Ucret).HasColumnType("decimal(18,2)");

            // Restrict: hizmet silinirse geçmiş randevuların referansı kaybolmasın.
            entity.HasOne(e => e.Klinik)
                .WithMany(k => k.Hizmetler)
                .HasForeignKey(e => e.KlinikId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<VeterinerHekim>(entity =>
        {
            entity.Property(e => e.AdSoyad).IsRequired().HasMaxLength(150);

            // Restrict: hekim silinirse geçmiş randevuların hekim bilgisi korunur.
            entity.HasOne(e => e.Klinik)
                .WithMany(k => k.VeterinerHekimler)
                .HasForeignKey(e => e.KlinikId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HekimMusaitlik>(entity =>
        {
            // time kolonu: saat bilgisi haftalık desen olduğu için tarih taşımaz.
            entity.Property(e => e.BaslangicSaati).HasColumnType("time");
            entity.Property(e => e.BitisSaati).HasColumnType("time");

            // Cascade: müsaitlik hekimin bağımlı verisi, hekim gidince anlamını yitirir.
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
            // 450: Identity'de AspNetUsers.Id (nvarchar/varchar) uzunluğuyla uyumlu olmalı.
            entity.Property(e => e.SahipKullaniciId).IsRequired().HasMaxLength(450);

            entity.HasOne(e => e.Klinik)
                .WithMany(k => k.EvcilHayvanlar)
                .HasForeignKey(e => e.KlinikId)
                .OnDelete(DeleteBehavior.Restrict);

            // IDOR filtresi her listede bu alanla çalışır; indeks sorguları hızlandırır.
            entity.HasIndex(e => e.SahipKullaniciId);
        });

        modelBuilder.Entity<AsiKaydi>(entity =>
        {
            entity.Property(e => e.AsiAdi).IsRequired().HasMaxLength(150);
            entity.Property(e => e.YapildigiTarih).HasColumnType("date");
            entity.Property(e => e.SonrakiDozTarihi).HasColumnType("date");

            // Cascade: aşı kaydı hayvan olmadan anlamsızdır, birlikte silinmelidir.
            entity.HasOne(e => e.EvcilHayvan)
                .WithMany(h => h.AsiKayitlari)
                .HasForeignKey(e => e.EvcilHayvanId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Randevu>(entity =>
        {
            // DateTimeOffset + timestamptz: saat dilimi kaynaklı Kind hatalarını önler.
            entity.Property(e => e.BaslangicZamaniUtc).HasColumnType("timestamp with time zone");
            entity.Property(e => e.Ucret).HasColumnType("decimal(18,2)");
            // Enum int olarak saklanır: isim değişikliği mevcut veriyi bozmaz.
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

            // Sahip filtresi IDOR kontrolü, tarih indeksi takvim/çakışma sorguları içindir.
            entity.HasIndex(e => e.SahipKullaniciId);
            entity.HasIndex(e => e.BaslangicZamaniUtc);
        });
    }
}
