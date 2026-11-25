using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers;

/// <summary>
/// Admin ve Veteriner için randevu yönetim paneli.
/// Durum değişikliği ve muayene notu yazma işlemleri doğrudan DbContext'e değil,
/// IDOR/iş kuralı denetimlerini içeren IRandevuService üzerinden yapılır.
/// </summary>
[Authorize(Roles = "Admin,Veteriner")]
public class RandevuYonetimController : Controller
{
    private readonly IRandevuService _randevuService;

    public RandevuYonetimController(IRandevuService randevuService)
        => _randevuService = randevuService;

    // GET: /RandevuYonetim
    public async Task<IActionResult> Index()
    {
        // Servis, TamYetkili kullanıcı için tüm randevuları getirir; Üye rolü bu action'a giremez.
        var sonuc = await _randevuService.ListeleAsync(User);
        if (!sonuc.Basarili)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Randevular listelenemedi.";
            return View(Array.Empty<Randevu>());
        }

        return View(sonuc.Veri ?? Array.Empty<Randevu>());
    }

    // POST: /RandevuYonetim/DurumGuncelle
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DurumGuncelle(int id, RandevuDurumu durum)
    {
        // Arayüzde yalnızca Onaylandi/Reddedildi seçenekleri vardır; sunucu da bunları zorunlu kılar.
        if (durum != RandevuDurumu.Onaylandi && durum != RandevuDurumu.Reddedildi)
        {
            TempData["Hata"] = "Geçersiz randevu durumu.";
            return RedirectToAction(nameof(Index));
        }

        // Durum yetkisi serviste kontrol edilir; Üye rolü buraya erişemez (controller + servis).
        var sonuc = await _randevuService.DurumGuncelleAsync(id, durum, User);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] =
            sonuc.Mesaj ?? (sonuc.Basarili ? "Randevu durumu güncellendi." : "Randevu durumu güncellenemedi.");

        return RedirectToAction(nameof(Index));
    }

    // GET: /RandevuYonetim/NotDuzenle/5
    public async Task<IActionResult> NotDuzenle(int id)
    {
        var sonuc = await _randevuService.DetayAsync(id, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Randevu bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(FormaDonustur(sonuc.Veri));
    }

    // POST: /RandevuYonetim/NotDuzenle/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NotDuzenle(RandevuNotViewModel model)
    {
        // StringLength kuralı hem jQuery Validation hem ModelState tarafından uygulanır.
        if (!ModelState.IsValid)
            return View(model);

        // Kaydı yeniden servisten okuruz: hayvan/hekim/klinik alanları formdan gelmez,
        // IDOR kontrolü de yine ClaimsPrincipal üzerinden yapılır.
        var sonuc = await _randevuService.DetayAsync(model.Id, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Randevu bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        var randevu = sonuc.Veri;
        randevu.MuayeneNotu = model.MuayeneNotu;

        // GuncelleAsync yalnızca yetkili kullanıcı için notu yazar; diğer alanlar korunur.
        var guncelleme = await _randevuService.GuncelleAsync(randevu, User);
        if (!guncelleme.Basarili)
        {
            ModelState.AddModelError(string.Empty, guncelleme.Mesaj ?? "Muayene notu kaydedilemedi.");
            TempData["Hata"] = guncelleme.Mesaj ?? "Muayene notu kaydedilemedi.";
            return View(model);
        }

        TempData["Basari"] = "Muayene notu kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Randevu varlığını yalnızca formda gösterilebilir alanlarla eşler.</summary>
    private static RandevuNotViewModel FormaDonustur(Randevu randevu) => new()
    {
        Id = randevu.Id,
        MuayeneNotu = randevu.MuayeneNotu,
        HastaAdi = randevu.EvcilHayvan?.Ad ?? "-",
        HekimAdi = randevu.VeterinerHekim?.AdSoyad ?? "-",
        KlinikAdi = randevu.Klinik?.Ad ?? "-",
        HizmetAdi = randevu.Hizmet?.Ad ?? "-",
        BaslangicZamani = randevu.BaslangicZamaniUtc,
        Durum = randevu.Durum
    };
}
