using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models.DTOs;

/// <summary>
/// Randevu oluşturma isteği. SureDakika ve Ucret alanları BİLEREK bulunmaz:
/// istemci bu değerleri gönderemez; servis seçilen Hizmet kaydından okur.
/// Böylece fiyat/süre tarafında manipülasyon (handcrafted REST/MCP isteği) mümkün olmaz.
/// </summary>
public class RandevuOlusturmaDto
{
    // [Required] tek başına int için 0'ı geçerli sayar; Range ile "Seçiniz" (0) reddedilir.
    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Klinik seçimi zorunludur.")]
    public int KlinikId { get; set; }

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    public int EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    public int VeterinerHekimId { get; set; }

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçimi zorunludur.")]
    public int HizmetId { get; set; }

    // UTC anı taşır; hekimin haftalık müsaitliği klinik saat diliminde tutulduğu için
    // karşılaştırma servis katmanında yapılır.
    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")]
    public DateTimeOffset BaslangicZamaniUtc { get; set; }
}
