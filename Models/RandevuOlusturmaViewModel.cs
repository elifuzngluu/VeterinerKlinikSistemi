using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinikSistemi.Models.DTOs;

namespace VeterinerKlinikSistemi.Models;

/// <summary>
/// Üye randevu formu. DTO doğrudan forma bağlanır; ek olarak kullanıcının girdiği
/// yerel tarih/saat tutulur ve controller tarafından UTC'ye çevrilip servise iletilir.
/// </summary>
public class RandevuOlusturmaViewModel
{
    public RandevuOlusturmaDto Dto { get; set; } = new();

    // datetime-local değeri metin olarak bağlanır: tr-TR gibi kültürlerde doğrudan
    // DateTime model binding 'yyyy-MM-ddTHH:mm' biçimini çözmeyebilir. Invariant kültürle
    // controller'da ayrıştırılır; regex hem istemci hem sunucu doğrulamasında çalışır.
    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")]
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$",
        ErrorMessage = "Tarih ve saat yyyy-MM-ddTHH:mm biçiminde olmalıdır.")]
    [Display(Name = "Randevu Tarihi ve Saati")]
    public string BaslangicZamaniYerel { get; set; } = string.Empty;

    // Seçim listeleri servislerden yeniden doldurulur; istemciden gelen listeler kullanılmaz.
    public SelectList? Klinikler { get; set; }
    public SelectList? Hayvanlar { get; set; }
    public SelectList? VeterinerHekimler { get; set; }
    public SelectList? Hizmetler { get; set; }

    // Klinik seçildiğinde hayvan/hekim/hizmet listelerini tarayıcıda filtrelemek için kullanılır.
    public string KlinikSecenekleriJson { get; set; } = "{}";
}
