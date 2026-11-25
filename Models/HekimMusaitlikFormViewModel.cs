using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models;

/// <summary>
/// Haftalık müsaitlik formu. Saatler metin olarak alınır ve sunucuda TimeOnly'ye
/// dönüştürülür; Regex hem istemci hem sunucu tarafında aynı biçim kuralını uygular.
/// </summary>
public class HekimMusaitlikFormViewModel
{
    [Required(ErrorMessage = "Gün seçimi zorunludur.")]
    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; } = DayOfWeek.Monday;

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Saat HH:mm biçiminde olmalıdır.")]
    [Display(Name = "Başlangıç Saati")]
    public string BaslangicSaati { get; set; } = "09:00";

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Saat HH:mm biçiminde olmalıdır.")]
    [Display(Name = "Bitiş Saati")]
    public string BitisSaati { get; set; } = "18:00";

    [Display(Name = "Aktif")]
    public bool AktifMi { get; set; } = true;
}
