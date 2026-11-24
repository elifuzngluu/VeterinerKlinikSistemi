using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models.Entities;

/// <summary>
/// Bir kliniğe kayıtlı hayvan ve sahibinin Identity kullanıcısı.
/// SahipKullaniciId, IDOR korumasının dayanağıdır: MVC, REST ve MCP katmanları
/// her sorguda bu değeri giriş yapan kullanıcıyla eşleştirmek zorundadır.
/// </summary>
public class EvcilHayvan
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hayvan adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Hayvan adı en fazla 100 karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(50, ErrorMessage = "Tür en fazla 50 karakter olabilir.")]
    public string Tur { get; set; } = string.Empty;

    [Required(ErrorMessage = "Irk zorunludur.")]
    [StringLength(100, ErrorMessage = "Irk en fazla 100 karakter olabilir.")]
    public string Irk { get; set; } = string.Empty;

    // Saat bilgisi anlamsız olduğu için DateOnly kullanılır; Postgres 'date' kolonuna eşlenir.
    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    public DateOnly DogumTarihi { get; set; }

    [Range(0.01, 1000, ErrorMessage = "Kilo 0.01 ile 1000 arasında olmalıdır.")]
    public decimal Kilo { get; set; }

    // Görselin kendisi DB'de tutulmaz; yalnızca wwwroot altındaki dosya yolu saklanır.
    [StringLength(500, ErrorMessage = "Fotoğraf yolu en fazla 500 karakter olabilir.")]
    public string? FotografYolu { get; set; }

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    public int KlinikId { get; set; }

    // Yetkilendirme anahtarı: servis katmanı bu alanı ClaimsPrincipal üzerindeki
    // NameIdentifier ile filtreler. URL'den gelen Id tek başına asla yeterli değildir.
    [Required(ErrorMessage = "Sahip bilgisi zorunludur.")]
    [StringLength(450, ErrorMessage = "Sahip kullanıcı kimliği en fazla 450 karakter olabilir.")]
    public string SahipKullaniciId { get; set; } = string.Empty;

    public Klinik? Klinik { get; set; }
    public ICollection<AsiKaydi> AsiKayitlari { get; set; } = new List<AsiKaydi>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
