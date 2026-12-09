using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers;

/// <summary>
/// Ana sayfa. Aynı URL oturum durumuna göre üç farklı dashboard üretir:
/// misafir tanıtım sayfası, Admin/Veteriner operasyon paneli ve Üye kişisel paneli.
///
/// Controller hiçbir sorguyu kendi yazmaz; tüm veriler mevcut servis arayüzlerinden
/// okunur. Böylece IDOR, rol ve iş kuralları MVC, REST API ve MCP ile aynı kalır.
/// </summary>
public class HomeController : Controller
{
    private readonly IKlinikService _klinikService;
    private readonly IHizmetService _hizmetService;
    private readonly IVeterinerHekimService _veterinerHekimService;
    private readonly IEvcilHayvanService _evcilHayvanService;
    private readonly IRandevuService _randevuService;

    public HomeController(
        IKlinikService klinikService,
        IHizmetService hizmetService,
        IVeterinerHekimService veterinerHekimService,
        IEvcilHayvanService evcilHayvanService,
        IRandevuService randevuService)
    {
        _klinikService = klinikService;
        _hizmetService = hizmetService;
        _veterinerHekimService = veterinerHekimService;
        _evcilHayvanService = evcilHayvanService;
        _randevuService = randevuService;
    }

    public async Task<IActionResult> Index()
    {
        // "Yaklaşan" karşılaştırması her zaman UTC üzerinden yapılır; veritabanındaki
        // BaslangicZamaniUtc ile sunucunun yerel saati karşılaştırılmaz.
        var simdi = DateTimeOffset.UtcNow;
        var yoneticiMi = User.IsInRole(DbInitializer.AdminRole) ||
                         User.IsInRole(DbInitializer.VeterinerRole);

        var model = new HomeDashboardViewModel
        {
            GirisYapildi = User.Identity?.IsAuthenticated == true,
            YoneticiMi = yoneticiMi,
            UyeMi = User.IsInRole(DbInitializer.UyeRole),
            KullaniciAdi = User.Identity?.Name,
            Bugun = DateTime.Now.ToString(
                "dd MMMM yyyy dddd", CultureInfo.GetCultureInfo("tr-TR"))
        };

        // 1) Misafir: kişisel veri yok; yalnızca herkese açık klinik ve hizmet özeti.
        if (!model.GirisYapildi)
        {
            model.Klinikler = VeriVeyaBos(await _klinikService.ListeleAsync());
            model.Hizmetler = VeriVeyaBos(await _hizmetService.ListeleAsync());
            return View(model);
        }

        // 2) Admin / Veteriner: sistem geneli operasyon özeti. Servis, bu iki rolü
        // "tam yetkili" kabul eder ve tüm randevuları döndürür.
        if (yoneticiMi)
        {
            model.Klinikler = VeriVeyaBos(await _klinikService.ListeleAsync());
            model.Hizmetler = VeriVeyaBos(await _hizmetService.ListeleAsync());
            model.VeterinerHekimSayisi =
                VeriVeyaBos(await _veterinerHekimService.ListeleAsync()).Count;

            var randevular = VeriVeyaBos(await _randevuService.ListeleAsync(User));
            model.BekleyenRandevuSayisi =
                randevular.Count(r => r.Durum == RandevuDurumu.Bekliyor);

            // Hızlı işlem tablosu: onay bekleyenler önce, ardından tarihi gelmemiş
            // onaylı randevular. Reddedilenler operasyon gerektirmediği için dışarıda.
            model.HizliRandevular = randevular
                .Where(r => r.Durum == RandevuDurumu.Bekliyor ||
                            (r.Durum == RandevuDurumu.Onaylandi && r.BaslangicZamaniUtc >= simdi))
                .OrderBy(r => r.Durum == RandevuDurumu.Bekliyor ? 0 : 1)
                .ThenBy(r => r.BaslangicZamaniUtc)
                .Take(8)
                .ToList();

            return View(model);
        }

        // 3) Üye (ve rolü tanımsız oturumlar): yalnızca kişisel özet. Servis katmanı
        // Üye için SQL'de SahipKullaniciId filtresi uyguladığından başka üyenin
        // hayvanı/randevusu bu listelere hiçbir şekilde girmez.
        var hayvanlar = VeriVeyaBos(await _evcilHayvanService.ListeleAsync(User));
        var uyeRandevulari = VeriVeyaBos(await _randevuService.ListeleAsync(User));

        model.EvcilHayvanSayisi = hayvanlar.Count;
        model.YaklasanRandevuSayisi = uyeRandevulari.Count(r =>
            r.Durum == RandevuDurumu.Onaylandi && r.BaslangicZamaniUtc >= simdi);
        model.UyeBekleyenRandevuSayisi = uyeRandevulari.Count(r =>
            r.Durum == RandevuDurumu.Bekliyor);

        model.YaklasanRandevular = uyeRandevulari
            .Where(r => r.Durum == RandevuDurumu.Onaylandi && r.BaslangicZamaniUtc >= simdi)
            .OrderBy(r => r.BaslangicZamaniUtc)
            .Take(3)
            .ToList();

        return View(model);
    }

    // GET: /Home/Privacy
    public IActionResult Privacy()
    {
        return View();
    }

    /// <summary>
    /// HTTP durum kodları için özel Türkçe hata sayfası döndürür.
    /// Program.cs'deki UseStatusCodePagesWithReExecute yalnızca MVC istekleri için devreye girer;
    /// /api ve /mcp istekleri bu aksiyona yönlendirilmez, ham HTTP durum kodu alır.
    /// </summary>
    /// <param name="code">HTTP durum kodu (404, 403, 500 vb.).</param>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [ActionName("StatusCode")]
    public IActionResult StatusCodeSayfasi(int code)
    {
        // Yeniden yürütme sırasında orijinal durum kodunu koru; tarayıcı/istemci doğru kodu görsün.
        Response.StatusCode = code;

        var (baslik, aciklama, ikonCss) = code switch
        {
            404 => (
                "Sayfa Bulunamadı",
                "Aradığınız sayfa taşınmış, silinmiş ya da adres yanlış yazılmış olabilir.",
                "fa-magnifying-glass"),
            403 => (
                "Erişim Reddedildi",
                "Bu sayfayı görüntüleme yetkiniz yok. Gerekliyse doğru hesapla giriş yapın.",
                "fa-lock"),
            401 => (
                "Oturum Gerekli",
                "Bu işlemi yapmak için önce oturum açmanız gerekiyor.",
                "fa-right-to-bracket"),
            500 => (
                "Sunucu Hatası",
                "İsteğiniz işlenirken beklenmeyen bir sorun oluştu. Lütfen biraz sonra tekrar deneyin.",
                "fa-triangle-exclamation"),
            _ => (
                "Bir Sorun Oluştu",
                "İsteğiniz şu anda tamamlanamadı. Lütfen tekrar deneyin.",
                "fa-circle-exclamation")
        };

        var model = new StatusCodeViewModel
        {
            Kod = code,
            Baslik = baslik,
            Aciklama = aciklama,
            IkonCss = ikonCss,
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        };

        return View(model);
    }

    /// <summary>Geriye dönük hata rotası: beklenmeyen istisnalarda genel hata sayfası gösterir.</summary>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        // Eski /Home/Error rotasını da özel durum sayfasına yönlendirerek tek bir görünüm kullanırız.
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View("StatusCode", new StatusCodeViewModel
        {
            Kod = 500,
            Baslik = "Sunucu Hatası",
            Aciklama = "İsteğiniz işlenirken beklenmeyen bir sorun oluştu. Lütfen biraz sonra tekrar deneyin.",
            IkonCss = "fa-triangle-exclamation",
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }

    /// <summary>
    /// Servis sonucu başarısızsa sayfayı düşürmek yerine boş liste döndürür.
    /// Dashboard bir özet ekranıdır; tek bir sorgunun hatası tüm sayfayı kilitlememeli.
    /// </summary>
    private static IReadOnlyList<T> VeriVeyaBos<T>(
        ServisSonucu<IReadOnlyList<T>> sonuc) =>
        sonuc.Basarili && sonuc.Veri is not null
            ? sonuc.Veri
            : Array.Empty<T>();
}

