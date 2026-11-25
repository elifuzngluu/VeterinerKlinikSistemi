using System.Security.Claims;
using VeterinerKlinikSistemi.Data;

namespace VeterinerKlinikSistemi.Services;

/// <summary>
/// IDOR korumasının tek noktası. Kullanıcı Id'si ve roller yalnızca oturumdaki
/// ClaimsPrincipal'dan okunur; URL/JSON ile gelen SahipKullaniciId asla güvenilmez.
/// Admin ve Veteriner kayıtları genel olarak görebilir; Üye yalnızca kendi kayıtlarına erişir.
/// </summary>
internal static class YetkilendirmeYardimcisi
{
    internal static string? KullaniciIdAl(ClaimsPrincipal kullanici) =>
        kullanici.FindFirstValue(ClaimTypes.NameIdentifier);

    internal static bool TamYetkiliMi(ClaimsPrincipal kullanici) =>
        kullanici.IsInRole(DbInitializer.AdminRole) || kullanici.IsInRole(DbInitializer.VeterinerRole);

    internal static bool AdminMi(ClaimsPrincipal kullanici) =>
        kullanici.IsInRole(DbInitializer.AdminRole);

    /// <summary>
    /// Kayıt sahibiyle oturum kullanıcısını karşılaştırır. Admin/Veteriner muaf tutulur;
    /// aksi halde başkasının hayvanı/randevusu URL'den Id değiştirilerek okunamaz.
    /// </summary>
    internal static ServisSonucu<T>? SahipKontrolu<T>(
        ClaimsPrincipal kullanici, string kayitSahibiId, string kayitAdi)
    {
        if (TamYetkiliMi(kullanici))
            return null;

        var kullaniciId = KullaniciIdAl(kullanici);
        if (kullaniciId is not null && string.Equals(kullaniciId, kayitSahibiId, StringComparison.Ordinal))
            return null;

        return ServisSonucu<T>.Hata(
            $"{kayitAdi} yalnızca sahibi tarafından görüntülenebilir veya değiştirilebilir.",
            ServisHataTuru.Yetkilendirme);
    }

    internal static ServisSonucu? SahipKontrolu(
        ClaimsPrincipal kullanici, string kayitSahibiId, string kayitAdi)
    {
        if (TamYetkiliMi(kullanici))
            return null;

        var kullaniciId = KullaniciIdAl(kullanici);
        if (kullaniciId is not null && string.Equals(kullaniciId, kayitSahibiId, StringComparison.Ordinal))
            return null;

        return ServisSonucu.Hata(
            $"{kayitAdi} yalnızca sahibi tarafından görüntülenebilir veya değiştirilebilir.",
            ServisHataTuru.Yetkilendirme);
    }
}
