using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models.Entities;

/// <summary>
/// Hekimin haftalık tekrar eden çalışma saatleri. Randevu çakışma kontrolü
/// bu kayıtlar ile o gün oluşturulmuş randevular karşılaştırılarak yapılacak.
/// </summary>
public class HekimMusaitlik
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    public int VeterinerHekimId { get; set; }

    [Required(ErrorMessage = "Gün bilgisi zorunludur.")]
    public DayOfWeek Gun { get; set; }

    // TimeOnly → Postgres 'time': tarih içermez, her hafta aynı gün için geçerlidir.
    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    public TimeOnly BaslangicSaati { get; set; }

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    public TimeOnly BitisSaati { get; set; }

    // Pasif günler silinmez; geçmiş planlama kayıtlarının anlamı korunur.
    public bool AktifMi { get; set; } = true;

    public VeterinerHekim? VeterinerHekim { get; set; }
}
