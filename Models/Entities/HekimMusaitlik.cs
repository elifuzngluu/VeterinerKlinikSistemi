using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models.Entities;

public class HekimMusaitlik
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    public int VeterinerHekimId { get; set; }

    [Required(ErrorMessage = "Gün bilgisi zorunludur.")]
    public DayOfWeek Gun { get; set; }

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    public TimeOnly BaslangicSaati { get; set; }

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    public TimeOnly BitisSaati { get; set; }

    public bool AktifMi { get; set; } = true;

    public VeterinerHekim? VeterinerHekim { get; set; }
}
