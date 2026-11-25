using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers;

/// <summary>
/// Klinik tanımlarının Admin paneli. Controller yalnızca MVC iş akışını yönetir;
/// yetki ve iş kuralı kontrolleri servis katmanında tekrar yapılır (REST/MCP ile aynı kural).
/// </summary>
[Authorize(Roles = DbInitializer.AdminRole)]
public class KlinikController : Controller
{
    private readonly IKlinikService _klinikService;

    public KlinikController(IKlinikService klinikService) => _klinikService = klinikService;

    // GET: /Klinik
    public async Task<IActionResult> Index()
    {
        var sonuc = await _klinikService.ListeleAsync();
        if (!sonuc.Basarili)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Klinikler listelenemedi.";
            return View(Array.Empty<Klinik>());
        }

        return View(sonuc.Veri ?? Array.Empty<Klinik>());
    }

    // GET: /Klinik/Create
    public IActionResult Create() => View(new Klinik());

    // POST: /Klinik/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Ad", "Adres", "Telefon", "Eposta")] Klinik klinik)
    {
        // ModelState: sunucu tarafı DataAnnotations doğrulaması (ileri/model binding sonrası).
        if (!ModelState.IsValid)
            return View(klinik);

        // Bind ile yalnızca formdaki alanlar bağlanır; gezinti koleksiyonlarının
        // istemciden gönderilerek veri yapısının değiştirilmesi (overposting) engellenir.
        var sonuc = await _klinikService.EkleAsync(klinik, User);
        if (!sonuc.Basarili)
            return IslemBasarisiz(klinik, sonuc.Mesaj);

        TempData["Basari"] = sonuc.Mesaj ?? "Klinik eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Klinik/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var sonuc = await _klinikService.DetayAsync(id);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Klinik bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(sonuc.Veri);
    }

    // POST: /Klinik/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("Id", "Ad", "Adres", "Telefon", "Eposta")] Klinik klinik)
    {
        // URL'deki Id ile formdaki Id uyuşmuyorsa işlem yapılmaz (IDOR/tutarlılık kontrolü).
        if (id != klinik.Id)
        {
            TempData["Hata"] = "Klinik kimliği ile form verisi uyuşmuyor.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
            return View(klinik);

        var sonuc = await _klinikService.GuncelleAsync(klinik, User);
        if (!sonuc.Basarili)
            return IslemBasarisiz(klinik, sonuc.Mesaj);

        TempData["Basari"] = sonuc.Mesaj ?? "Klinik güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Klinik/Delete/5
    public async Task<IActionResult> Delete(int id)
    {
        var sonuc = await _klinikService.DetayAsync(id);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Klinik bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(sonuc.Veri);
    }

    // POST: /Klinik/Delete/5
    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var sonuc = await _klinikService.SilAsync(id, User);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] =
            sonuc.Mesaj ?? (sonuc.Basarili ? "Klinik silindi." : "Klinik silinemedi.");

        return RedirectToAction(nameof(Index));
    }

    /// <summary>Servis hata mesajını hem ModelState'e hem layout'taki TempData alert'e taşır.</summary>
    private IActionResult IslemBasarisiz(Klinik klinik, string? mesaj)
    {
        var aciklama = mesaj ?? "İşlem gerçekleştirilemedi.";
        ModelState.AddModelError(string.Empty, aciklama);
        TempData["Hata"] = aciklama;
        return View(klinik);
    }
}
