using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers;

/// <summary>
/// Hizmet tanımlarının Admin paneli. Ücret ve süre burada tanımlanır; randevu servisi
/// bu değerleri istemciden değil veritabanındaki hizmet kaydından kopyalar.
/// </summary>
[Authorize(Roles = DbInitializer.AdminRole)]
public class HizmetController : Controller
{
    private readonly IHizmetService _hizmetService;
    private readonly IKlinikService _klinikService;

    public HizmetController(IHizmetService hizmetService, IKlinikService klinikService)
    {
        _hizmetService = hizmetService;
        _klinikService = klinikService;
    }

    // GET: /Hizmet
    public async Task<IActionResult> Index()
    {
        var sonuc = await _hizmetService.ListeleAsync();
        if (!sonuc.Basarili)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Hizmetler listelenemedi.";
            return View(Array.Empty<Hizmet>());
        }

        return View(sonuc.Veri ?? Array.Empty<Hizmet>());
    }

    // GET: /Hizmet/Create
    public async Task<IActionResult> Create()
    {
        await KlinikleriYukleAsync();
        return View(new Hizmet());
    }

    // POST: /Hizmet/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Ad", "Aciklama", "Ucret", "SureDakika", "KlinikId")] Hizmet hizmet)
    {
        if (!ModelState.IsValid)
        {
            await KlinikleriYukleAsync();
            return View(hizmet);
        }

        var sonuc = await _hizmetService.EkleAsync(hizmet, User);
        if (!sonuc.Basarili)
        {
            await KlinikleriYukleAsync();
            return IslemBasarisiz(hizmet, sonuc.Mesaj);
        }

        TempData["Basari"] = sonuc.Mesaj ?? "Hizmet eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Hizmet/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var sonuc = await _hizmetService.DetayAsync(id);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Hizmet bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        await KlinikleriYukleAsync();
        return View(sonuc.Veri);
    }

    // POST: /Hizmet/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("Id", "Ad", "Aciklama", "Ucret", "SureDakika", "KlinikId")] Hizmet hizmet)
    {
        if (id != hizmet.Id)
        {
            TempData["Hata"] = "Hizmet kimliği ile form verisi uyuşmuyor.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            await KlinikleriYukleAsync();
            return View(hizmet);
        }

        var sonuc = await _hizmetService.GuncelleAsync(hizmet, User);
        if (!sonuc.Basarili)
        {
            await KlinikleriYukleAsync();
            return IslemBasarisiz(hizmet, sonuc.Mesaj);
        }

        TempData["Basari"] = sonuc.Mesaj ?? "Hizmet güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Hizmet/Delete/5
    public async Task<IActionResult> Delete(int id)
    {
        var sonuc = await _hizmetService.DetayAsync(id);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Hizmet bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(sonuc.Veri);
    }

    // POST: /Hizmet/Delete/5
    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Bağlı randevu varsa servis silmeyi reddeder; hata TempData ile kullanıcıya taşınır.
        var sonuc = await _hizmetService.SilAsync(id, User);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] =
            sonuc.Mesaj ?? (sonuc.Basarili ? "Hizmet silindi." : "Hizmet silinemedi.");

        return RedirectToAction(nameof(Index));
    }

    /// <summary>Klinik seçim listesi her form gösteriminde servisten yeniden okunur.</summary>
    private async Task KlinikleriYukleAsync()
    {
        var sonuc = await _klinikService.ListeleAsync();
        ViewBag.Klinikler = new SelectList(sonuc.Veri ?? Array.Empty<Klinik>(), "Id", "Ad");
    }

    private IActionResult IslemBasarisiz(Hizmet hizmet, string? mesaj)
    {
        var aciklama = mesaj ?? "İşlem gerçekleştirilemedi.";
        ModelState.AddModelError(string.Empty, aciklama);
        TempData["Hata"] = aciklama;
        return View(hizmet);
    }
}
