using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VeterinerKlinikSistemi.Models.Entities;

/// <summary>
/// Randevu yaşam döngüsü: Bekliyor → Onaylandı / Reddedildi.
/// DbContext'te int'e çevrilerek saklanır; enum adı değişse bile eski kayıtların anlamı bozulmaz.
/// </summary>
public enum RandevuDurumu
{
    [Display(Name = "Bekliyor")]
    Bekliyor = 0,

    [Display(Name = "Onaylandı")]
    Onaylandi = 1,

    [Display(Name = "Reddedildi")]
    Reddedildi = 2
}

/// <summary>
/// Klinik, hekim, hizmet ve hayvan birleşimini tek kayıtta tutan randevu.
/// Hem SahipKullaniciId hem de Durum alanları yetkilendirme ve iş akışının merkezindedir.
/// </summary>
public class Randevu
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    public int KlinikId { get; set; }

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    public int EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    public int VeterinerHekimId { get; set; }

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
    public int HizmetId { get; set; }

    // DateTimeOffset, Npgsql'in 'timestamp with time zone' tipiyle birebir eşleşir.
    // DateTime kullanılsaydı Kind (Utc/Local) farkı çalışma zamanında hata üretirdi.
    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")]
    public DateTimeOffset BaslangicZamaniUtc { get; set; }

    // Ücret ve süre hizmet tanımından kopyalanır (snapshot): hizmet fiyatı sonradan
    // değişse bile geçmiş randevunun mali bilgileri sabit kalır.
    [Range(1, 1440, ErrorMessage = "Süre 1 ile 1440 dakika arasında olmalıdır.")]
    public int SureDakika { get; set; }

    [Range(0, 1_000_000, ErrorMessage = "Ücret 0 ile 1.000.000 arasında olmalıdır.")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal Ucret { get; set; }

    [Required(ErrorMessage = "Randevu durumu zorunludur.")]
    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;

    // Hasta mahremiyeti: bu not yalnızca ilgili hekim ve Admin tarafından görüntülenebilir.
    [StringLength(2000, ErrorMessage = "Muayene notu en fazla 2000 karakter olabilir.")]
    public string? MuayeneNotu { get; set; }

    // IDOR koruması: üye rolü yalnızca kendi SahipKullaniciId değerine sahip
    // randevuları görebilir; Admin/Veteriner rol bazlı istisnalar servis katmanında yönetilir.
    [Required(ErrorMessage = "Sahip bilgisi zorunludur.")]
    [StringLength(450, ErrorMessage = "Sahip kullanıcı kimliği en fazla 450 karakter olabilir.")]
    public string SahipKullaniciId { get; set; } = string.Empty;

    public Klinik? Klinik { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }
    public VeterinerHekim? VeterinerHekim { get; set; }
    public Hizmet? Hizmet { get; set; }
}
