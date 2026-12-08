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
        // BaslangicZamaniUtc ile sunucunun yerel saati karıştırılmaz.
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

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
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
