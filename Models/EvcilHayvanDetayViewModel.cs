using VeterinerKlinikSistemi.Models.Entities;

namespace VeterinerKlinikSistemi.Models;

/// <summary>
/// Hayvan detay/aşı takvimi sayfasının modeli. Hayvan ve aşı listesi servislerden
/// okunur; YeniAsi ise formun bağlandığı alanları taşır (IDOR için EvcilHayvanId
/// formdan değil URL'den alınır).
/// </summary>
public class EvcilHayvanDetayViewModel
{
    public EvcilHayvan Hayvan { get; set; } = new();
    public IReadOnlyList<AsiKaydi> AsiKayitlari { get; set; } = Array.Empty<AsiKaydi>();
    public AsiKaydi YeniAsi { get; set; } = new();
}
