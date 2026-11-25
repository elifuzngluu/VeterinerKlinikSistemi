using System.ComponentModel.DataAnnotations;
using VeterinerKlinikSistemi.Models.Entities;

namespace VeterinerKlinikSistemi.Models;

/// <summary>
/// Muayene notu giriş formu. Randevunun klinik/hekim/hayvan bilgileri salt okunur
/// olarak gösterilir; POST'ta yalnızca Id ve MuayeneNotu güvenilir kabul edilir.
/// </summary>
public class RandevuNotViewModel
{
    public int Id { get; set; }

    [StringLength(2000, ErrorMessage = "Muayene notu en fazla 2000 karakter olabilir.")]
    [Display(Name = "Muayene Notu")]
    public string? MuayeneNotu { get; set; }

    // Salt okunur bilgiler: görüntüleme içindir, istemci tarafından değiştirilemez.
    public string HastaAdi { get; set; } = "-";
    public string HekimAdi { get; set; } = "-";
    public string KlinikAdi { get; set; } = "-";
    public string HizmetAdi { get; set; } = "-";
    public DateTimeOffset BaslangicZamani { get; set; }
    public RandevuDurumu Durum { get; set; }
}
