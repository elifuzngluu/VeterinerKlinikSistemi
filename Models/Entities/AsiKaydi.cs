using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models.Entities;

/// <summary>
/// Hayvanın aşı geçmişi. Hayvanla birlikte silinir (Cascade); aşı kaydının
/// kendisi bağımsız bir varlık değil, hayvanın tıbbi dosyasının parçasıdır.
/// </summary>
public class AsiKaydi
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    public int EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(150, ErrorMessage = "Aşı adı en fazla 150 karakter olabilir.")]
    public string AsiAdi { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")]
    public DateOnly YapildigiTarih { get; set; }

    // İş kuralı: bu tarih yaklaşınca sahibine hatırlatma üretilebilir (servis katmanı).
    [Required(ErrorMessage = "Sonraki doz tarihi zorunludur.")]
    public DateOnly SonrakiDozTarihi { get; set; }

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")]
    public string? Not { get; set; }

    public EvcilHayvan? EvcilHayvan { get; set; }
}
