using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models.Entities;

/// <summary>
/// Hizmet, hekim, hayvan ve randevuların bağlandığı kök (tenant) varlık.
/// DbContext'te bu varlığa giden FK'lar Restrict ile korunur; klinik silinirken
/// geçmiş hasta ve randevu kayıtları yanlışlıkla yok edilmez.
/// </summary>
public class Klinik
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(150, ErrorMessage = "Klinik adı en fazla 150 karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(500, ErrorMessage = "Adres en fazla 500 karakter olabilir.")]
    public string Adres { get; set; } = string.Empty;

    [StringLength(20, ErrorMessage = "Telefon en fazla 20 karakter olabilir.")]
    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    public string? Telefon { get; set; }

    [StringLength(200, ErrorMessage = "E-posta en fazla 200 karakter olabilir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    public string? Eposta { get; set; }

    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();
    public ICollection<VeterinerHekim> VeterinerHekimler { get; set; } = new List<VeterinerHekim>();
    public ICollection<EvcilHayvan> EvcilHayvanlar { get; set; } = new List<EvcilHayvan>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
