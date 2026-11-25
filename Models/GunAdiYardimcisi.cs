namespace VeterinerKlinikSistemi.Models;

/// <summary>Enum gün adlarını arayüzde Türkçe göstermek için küçük dönüşüm yardımcısı.</summary>
public static class GunAdiYardimcisi
{
    public static string TurkceAdi(this DayOfWeek gun) => gun switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        DayOfWeek.Sunday => "Pazar",
        _ => gun.ToString()
    };
}
