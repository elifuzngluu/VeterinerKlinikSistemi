using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models;
using VeterinerKlinikSistemi.Models.DTOs;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers;

/// <summary>
/// Üye randevu alma akışı. Ücret, süre, durum ve MuayeneNotu istemciden alınmaz:
/// ücret/süre Hizmet kaydından, not yalnızca hekim/Admin tarafından yazılır.
/// Tüm iş kuralları (sahiplik, klinik uyumu, müsaitlik, çakışma) IRandevuService'de.
/// </summary>
[Authorize(Roles = DbInitializer.UyeRole + "," + DbInitializer.AdminRole + "," + DbInitializer.VeterinerRole)]
public class RandevuController : Controller
{
    private readonly IRandevuService _randevuService;
    private readonly IKlinikService _klinikService;
    private readonly IHizmetService _hizmetService;
    private readonly IVeterinerHekimService _hekimService;
    private readonly IEvcilHayvanService _evcilHayvanService;

    public RandevuController(
        IRandevuService randevuService,
        IKlinikService klinikService,
        IHizmetService hizmetService,
        IVeterinerHekimService hekimService,
        IEvcilHayvanService evcilHayvanService)
    {
        _randevuService = randevuService;
        _klinikService = klinikService;
        _hizmetService = hizmetService;
        _hekimService = hekimService;
        _evcilHayvanService = evcilHayvanService;
    }

    // GET: /Randevu
    public async Task<IActionResult> Index()
    {
        // IDOR: Üye için servis SQL'de SahipKullaniciId filtresi uygular.
        var sonuc = await _randevuService.ListeleAsync(User);
        if (!sonuc.Basarili)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Randevular listelenemedi.";
            return View(Array.Empty<Randevu>());
        }

        return View(sonuc.Veri ?? Array.Empty<Randevu>());
    }

    // GET: /Randevu/Details/5
    public async Task<IActionResult> Details(int id)
    {
        var sonuc = await _randevuService.DetayAsync(id, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Randevu bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(sonuc.Veri);
    }

    // GET: /Randevu/Create
    public async Task<IActionResult> Create()
    {
        var model = new RandevuOlusturmaViewModel();
        await SecenekleriYukleAsync(model);
        return View(model);
    }

    // POST: /Randevu/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind(Prefix = "Dto")] RandevuOlusturmaDto dto,
        string? baslangicZamaniYerel)
    {
        // Yalnızca güvenli DTO alanları bağlanır; seçim listeleri/JSON istemciden alınmaz.
        // ModelState anahtarları (Dto.*) form alanlarıyla aynı olduğu için hatalar yerde görünür.
        var model = new RandevuOlusturmaViewModel
        {
            Dto = dto,
            BaslangicZamaniYerel = baslangicZamaniYerel ?? string.Empty
        };
        await SecenekleriYukleAsync(model);

        // 1) DataAnnotations: istemci doğrulaması atlansa bile ModelState reddeder.
        if (!ModelState.IsValid)
            return View(model);

        // 2) Yerel tarih/saat -> UTC. datetime-local metnini invariant kültürle ayrıştırırız.
        if (!DateTime.TryParseExact(
                model.BaslangicZamaniYerel, "yyyy-MM-ddTHH:mm",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var yerelZaman))
        {
            ModelState.AddModelError(nameof(model.BaslangicZamaniYerel), "Geçerli bir tarih ve saat seçiniz.");
            return View(model);
        }

        try
        {
            // Sunucu yerel saati, kullanıcının girdiği duvar saatidir. Yaz saati geçişi
            // nedeniyle var olmayan bir saat seçilirse ArgumentException fırlatılır.
            var utcAn = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(yerelZaman, DateTimeKind.Unspecified), TimeZoneInfo.Local);
            model.Dto.BaslangicZamaniUtc = new DateTimeOffset(utcAn, TimeSpan.Zero);
        }
        catch (ArgumentException)
        {
            ModelState.AddModelError(nameof(model.BaslangicZamaniYerel),
                "Seçilen saat yaz saati geçişine denk geliyor. Farklı bir saat seçiniz.");
            return View(model);
        }

        // 3) İş kuralları ve IDOR yine serviste: ücret/süre/durum DTO'da yoktur.
        var sonuc = await _randevuService.OlusturAsync(model.Dto, User);
        if (!sonuc.Basarili)
        {
            var mesaj = sonuc.Mesaj ?? "Randevu oluşturulamadı.";

            // Çakışma ve müsaitlik hataları takvim alanında da görünsün; aynı zamanda
            // ModelOnly özetinde ve layout alert'inde gösterilir.
            ModelState.AddModelError(string.Empty, mesaj);
            if (sonuc.HataTuru is ServisHataTuru.IsKurali or ServisHataTuru.Dogrulama)
                ModelState.AddModelError(nameof(model.BaslangicZamaniYerel), mesaj);

            TempData["Hata"] = mesaj;
            return View(model);
        }

        TempData["Basari"] = sonuc.Mesaj ?? "Randevu oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = sonuc.Veri!.Id });
    }

    // POST: /Randevu/Iptal/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Iptal(int id)
    {
        // İptal de sahiplik kontrolünden geçer; başkasının randevusu silinemez.
        var sonuc = await _randevuService.SilAsync(id, User);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] =
            sonuc.Mesaj ?? (sonuc.Basarili ? "Randevu iptal edildi." : "Randevu iptal edilemedi.");

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Form listelerini servislerden doldurur. Hayvanlar IEvcilHayvanService üzerinden
    /// alındığı için Üye yalnızca kendi hayvanlarını seçebilir; klinik bazlı filtreleme
    /// tarayıcıda Yardımcı JSON ile yapılır, doğruluğu servis yine doğrular.
    /// </summary>
    private async Task SecenekleriYukleAsync(RandevuOlusturmaViewModel model)
    {
        var klinikSonuc = await _klinikService.ListeleAsync();
        var hayvanSonuc = await _evcilHayvanService.ListeleAsync(User);
        var hekimSonuc = await _hekimService.ListeleAsync();
        var hizmetSonuc = await _hizmetService.ListeleAsync();

        if (!klinikSonuc.Basarili)
            TempData["Hata"] = klinikSonuc.Mesaj ?? "Klinikler yüklenemedi.";
        if (!hayvanSonuc.Basarili)
            TempData["Hata"] = hayvanSonuc.Mesaj ?? "Evcil hayvanlar yüklenemedi.";
        if (!hekimSonuc.Basarili)
            TempData["Hata"] = hekimSonuc.Mesaj ?? "Veteriner hekimler yüklenemedi.";
        if (!hizmetSonuc.Basarili)
            TempData["Hata"] = hizmetSonuc.Mesaj ?? "Hizmetler yüklenemedi.";

        var klinikler = klinikSonuc.Veri ?? Array.Empty<Klinik>();
        var hayvanlar = hayvanSonuc.Veri ?? Array.Empty<EvcilHayvan>();
        var hekimler = hekimSonuc.Veri ?? Array.Empty<VeterinerHekim>();
        var hizmetler = hizmetSonuc.Veri ?? Array.Empty<Hizmet>();

        model.Klinikler = new SelectList(klinikler, nameof(Klinik.Id), nameof(Klinik.Ad), model.Dto.KlinikId);
        model.Hayvanlar = new SelectList(hayvanlar, nameof(EvcilHayvan.Id), nameof(EvcilHayvan.Ad), model.Dto.EvcilHayvanId);
        model.VeterinerHekimler = new SelectList(hekimler, nameof(VeterinerHekim.Id), nameof(VeterinerHekim.AdSoyad), model.Dto.VeterinerHekimId);
        model.Hizmetler = new SelectList(hizmetler, nameof(Hizmet.Id), nameof(Hizmet.Ad), model.Dto.HizmetId);

        // Klinik değişince hayvan/hekim/hizmet seçenekleri istemci tarafında daraltılır.
        // Ücret ve süre yalnızca bilgi amaçlı gösterilir; randevu servisi bunları DB'den kopyalar.
        var secenekler = klinikler.ToDictionary(klinik => klinik.Id, klinik => new
        {
            Hayvanlar = hayvanlar
                .Where(h => h.KlinikId == klinik.Id)
                .Select(h => new { h.Id, Ad = h.Ad })
                .ToList(),
            Hekimler = hekimler
                .Where(v => v.KlinikId == klinik.Id)
                .Select(v => new { v.Id, Ad = v.AdSoyad })
                .ToList(),
            Hizmetler = hizmetler
                .Where(h => h.KlinikId == klinik.Id)
                .Select(h => new { h.Id, h.Ad, h.Ucret, h.SureDakika })
                .ToList()
        });

        model.KlinikSecenekleriJson = JsonSerializer.Serialize(secenekler);
    }
}
