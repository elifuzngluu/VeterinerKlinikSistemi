using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models.Entities;

/// <summary>
/// Kliniğe bağlı çalışan hekim. Haftalık müsaitliği ve randevuları üzerinden
/// takvim planlaması yapılır; aynı saate iki randevu verilmemesi servis katmanında kontrol edilir.
/// </summary>
public class VeterinerHekim
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(150, ErrorMessage = "Ad soyad en fazla 150 karakter olabilir.")]
    public string AdSoyad { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Uzmanlık alanı en fazla 100 karakter olabilir.")]
    public string? UzmanlikAlani { get; set; }

    [StringLength(20, ErrorMessage = "Telefon en fazla 20 karakter olabilir.")]
    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    public string? Telefon { get; set; }

    [StringLength(200, ErrorMessage = "E-posta en fazla 200 karakter olabilir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    public string? Eposta { get; set; }

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    public int KlinikId { get; set; }

    public Klinik? Klinik { get; set; }
    // Müsaitlik hekimin bağımlı verisi olduğu için Cascade; randevular ise geçmiş
    // kayıtları korumak amacıyla Restrict ile silinmeye karşı korunur (bkz. ApplicationDbContext).
    public ICollection<HekimMusaitlik> Musaitlikler { get; set; } = new List<HekimMusaitlik>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
