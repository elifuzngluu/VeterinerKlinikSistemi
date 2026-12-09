namespace VeterinerKlinikSistemi.Models;

/// <summary>
/// Özel HTTP durum sayfaları (404/403/500 vb.) için görünüm modeli.
/// Kullanıcıya Türkçe ve anlaşılır mesaj gösterirken teknik takip numarasını da taşır.
/// </summary>
public class StatusCodeViewModel
{
    /// <summary>HTTP durum kodu.</summary>
    public int Kod { get; set; }

    /// <summary>Kullanıcıya gösterilecek kısa başlık.</summary>
    public string Baslik { get; set; } = "Bir Sorun Oluştu";

    /// <summary>Kullanıcıya gösterilecek açıklama.</summary>
    public string Aciklama { get; set; } = "İsteğiniz şu anda tamamlanamadı.";

    /// <summary>Font Awesome ikon sınıfı (görsel ipucu).</summary>
    public string IkonCss { get; set; } = "fa-circle-exclamation";

    /// <summary>Hata takip numarası (isteğe bağlı).</summary>
    public string? RequestId { get; set; }

    /// <summary>Takip numarası varsa göster.</summary>
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
