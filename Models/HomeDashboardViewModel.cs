using VeterinerKlinikSistemi.Models.Entities;

namespace VeterinerKlinikSistemi.Models;

/// <summary>
/// Ana sayfa dashboard'unun tek veri sözleşmesi.
///
/// Aynı sayfa üç farklı deneyim ürettiği için model yalnızca görünümün ihtiyaç duyduğu
/// özetleri taşır: misafir için klinik/hizmet listesi, personel için operasyon sayaçları,
/// üye için yalnızca kendi hayvan ve randevu özeti. Veriler her zaman servis katmanından
/// doldurulur; controller doğrudan DbContext'e dokunmaz.
/// </summary>
public class HomeDashboardViewModel
{
    // Oturum ve rol bilgisi: View bu üç bayrağa göre misafir / personel / üye dalını seçer.
    public bool GirisYapildi { get; set; }
    public bool YoneticiMi { get; set; } // Admin veya Veteriner
    public bool UyeMi { get; set; }
    public string? KullaniciAdi { get; set; }
    public string Bugun { get; set; } = string.Empty;

    // Misafir özeti ve personel sayaçları için ortak listeler.
    public IReadOnlyList<Klinik> Klinikler { get; set; } = Array.Empty<Klinik>();
    public IReadOnlyList<Hizmet> Hizmetler { get; set; } = Array.Empty<Hizmet>();

    // Sayaçlar listeden türetilir; ayrı bir alanda tutmak iki değerin birbirinden
    // sapmasına yol açabileceği için tek kaynak (liste) kullanılır.
    public int KlinikSayisi => Klinikler.Count;
    public int HizmetSayisi => Hizmetler.Count;

    // Admin / Veteriner paneline ait özetler.
    public int VeterinerHekimSayisi { get; set; }
    public int BekleyenRandevuSayisi { get; set; }
    public IReadOnlyList<Randevu> HizliRandevular { get; set; } = Array.Empty<Randevu>();

    // Üye paneline ait özetler. Bu listeler servis tarafından IDOR filtresinden geçirilir;
    // üye yalnızca kendi hayvan ve randevularını görür.
    public int EvcilHayvanSayisi { get; set; }
    public int YaklasanRandevuSayisi { get; set; }
    public int UyeBekleyenRandevuSayisi { get; set; }
    public IReadOnlyList<Randevu> YaklasanRandevular { get; set; } = Array.Empty<Randevu>();
}
