using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VeterinerKlinikSistemi.Models.Entities;

public enum RandevuDurumu
{
    [Display(Name = "Bekliyor")]
    Bekliyor = 0,

    [Display(Name = "Onaylandı")]
    Onaylandi = 1,

    [Display(Name = "Reddedildi")]
    Reddedildi = 2
}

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

    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")]
    public DateTime BaslangicZamaniUtc { get; set; }

    [Range(1, 1440, ErrorMessage = "Süre 1 ile 1440 dakika arasında olmalıdır.")]
    public int SureDakika { get; set; }

    [Range(0, 1_000_000, ErrorMessage = "Ücret 0 ile 1.000.000 arasında olmalıdır.")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal Ucret { get; set; }

    [Required(ErrorMessage = "Randevu durumu zorunludur.")]
    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;

    [StringLength(2000, ErrorMessage = "Muayene notu en fazla 2000 karakter olabilir.")]
    public string? MuayeneNotu { get; set; }

    [Required(ErrorMessage = "Sahip bilgisi zorunludur.")]
    [StringLength(450, ErrorMessage = "Sahip kullanıcı kimliği en fazla 450 karakter olabilir.")]
    public string SahipKullaniciId { get; set; } = string.Empty;

    public Klinik? Klinik { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }
    public VeterinerHekim? VeterinerHekim { get; set; }
    public Hizmet? Hizmet { get; set; }
}
