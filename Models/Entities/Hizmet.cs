using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VeterinerKlinikSistemi.Models.Entities;

/// <summary>
/// Kliniğe özel hizmet tanımı (muayene, aşı vb.). Fiyat ve süre burada tanımlanır;
/// randevu oluşturulurken bu değerler randevuya kopyalanır.
/// </summary>
public class Hizmet
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(150, ErrorMessage = "Hizmet adı en fazla 150 karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Açıklama en fazla 1000 karakter olabilir.")]
    public string? Aciklama { get; set; }

    // Para tutarı asla double/float kullanılmaz; ondalık hassasiyet için decimal(18,2) şarttır.
    [Range(0, 1_000_000, ErrorMessage = "Ücret 0 ile 1.000.000 arasında olmalıdır.")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal Ucret { get; set; }

    [Range(1, 1440, ErrorMessage = "Süre 1 ile 1440 dakika arasında olmalıdır.")]
    public int SureDakika { get; set; }

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    public int KlinikId { get; set; }

    public Klinik? Klinik { get; set; }
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
