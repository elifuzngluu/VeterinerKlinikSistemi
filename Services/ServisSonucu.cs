namespace VeterinerKlinikSistemi.Services;

/// <summary>
/// Servis katmanının ortak cevap tipi. Beklenen iş kuralı hataları exception yerine
/// anlamlı mesaj + hata türü olarak döndürülür; MVC, REST API ve MCP aynı sonucu yorumlar.
/// </summary>
public enum ServisHataTuru
{
    Yok = 0,
    Dogrulama = 1,     // eksik/geçersiz istemci verisi → 400
    Yetkilendirme = 2, // IDOR veya rol ihlali → 403
    Bulunamadi = 3,    // kayıt yok → 404
    IsKurali = 4       // çakışma, müsaitlik dışı saat vb. → 400/409
}

/// <summary>Veri döndüren servis işlemlerinin sonucu.</summary>
public class ServisSonucu<T>
{
    public bool Basarili { get; }
    public string? Mesaj { get; }
    public ServisHataTuru HataTuru { get; }
    public T? Veri { get; }

    private ServisSonucu(bool basarili, string? mesaj, ServisHataTuru hataTuru, T? veri)
    {
        Basarili = basarili;
        Mesaj = mesaj;
        HataTuru = hataTuru;
        Veri = veri;
    }

    public static ServisSonucu<T> Basari(T veri, string? mesaj = null) =>
        new(true, mesaj, ServisHataTuru.Yok, veri);

    public static ServisSonucu<T> Hata(string mesaj, ServisHataTuru hataTuru) =>
        new(false, mesaj, hataTuru, default);
}

/// <summary>Silme gibi veri döndürmeyen işlemler için sonuç tipi.</summary>
public class ServisSonucu
{
    public bool Basarili { get; }
    public string? Mesaj { get; }
    public ServisHataTuru HataTuru { get; }

    private ServisSonucu(bool basarili, string? mesaj, ServisHataTuru hataTuru)
    {
        Basarili = basarili;
        Mesaj = mesaj;
        HataTuru = hataTuru;
    }

    public static ServisSonucu Basari(string? mesaj = null) =>
        new(true, mesaj, ServisHataTuru.Yok);

    public static ServisSonucu Hata(string mesaj, ServisHataTuru hataTuru) =>
        new(false, mesaj, hataTuru);
}
