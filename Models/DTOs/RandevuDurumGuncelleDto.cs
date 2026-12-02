using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using VeterinerKlinikSistemi.Models.Entities;

namespace VeterinerKlinikSistemi.Models.DTOs;

/// <summary>
/// Randevu durum güncelleme isteğinin gövdesi. Durum yalnızca Admin/Veteriner tarafından
/// değiştirilebilir; bu kural controller'da değil, IRandevuService.DurumGuncelleAsync içinde
/// uygulanır. Nullable enum + Required, eksik gövdenin 400 ile reddedilmesini sağlar.
/// </summary>
public class RandevuDurumGuncelleDto
{
    [Required(ErrorMessage = "Randevu durumu zorunludur.")]
    // JSON'da "Onaylandi" gibi metin değerleri de kabul edilir; sayısal değerler korunur.
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public RandevuDurumu? Durum { get; set; }
}
