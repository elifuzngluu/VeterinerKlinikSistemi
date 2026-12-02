using Microsoft.AspNetCore.Mvc;
using VeterinerKlinikSistemi.Services;

namespace VeterinerKlinikSistemi.Controllers.Api;

/// <summary>
/// Servis katmanının <see cref="ServisHataTuru"/> değerlerini REST HTTP durum kodlarına çevirir.
/// Böylece MVC, REST API ve MCP aynı iş kurallarını kullanırken API tarafında tutarlı bir
/// hata sözleşmesi (ProblemDetails) üretilir. Hata türü controller içinde yeniden yorumlanmaz;
/// yalnızca servis sonucundaki tür HTTP koduna eşlenir.
/// </summary>
internal static class ApiYanitYardimcisi
{
    internal static IActionResult Hata(ServisHataTuru hataTuru, string? mesaj)
    {
        // 400: eksik/geçersiz istemci verisi, 403: IDOR/rol ihlali,
        // 404: kayıt yok, 409: çakışma veya iş kuralı ihlali.
        var durumKodu = hataTuru switch
        {
            ServisHataTuru.Dogrulama => StatusCodes.Status400BadRequest,
            ServisHataTuru.Yetkilendirme => StatusCodes.Status403Forbidden,
            ServisHataTuru.Bulunamadi => StatusCodes.Status404NotFound,
            ServisHataTuru.IsKurali => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        };

        var baslik = durumKodu switch
        {
            StatusCodes.Status400BadRequest => "Geçersiz istek",
            StatusCodes.Status403Forbidden => "Yetkisiz erişim",
            StatusCodes.Status404NotFound => "Kayıt bulunamadı",
            StatusCodes.Status409Conflict => "İş kuralı çakışması",
            _ => "Sunucu hatası"
        };

        var problem = new ProblemDetails
        {
            Status = durumKodu,
            Title = baslik,
            Detail = mesaj
        };

        return new ObjectResult(problem) { StatusCode = durumKodu };
    }

    internal static IActionResult Hata<T>(ServisSonucu<T> sonuc) =>
        Hata(sonuc.HataTuru, sonuc.Mesaj);

    internal static IActionResult Hata(ServisSonucu sonuc) =>
        Hata(sonuc.HataTuru, sonuc.Mesaj);
}
