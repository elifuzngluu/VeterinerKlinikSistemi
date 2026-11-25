using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers;

/// <summary>
/// Hekim tanımları ve haftalık çalışma saatleri (HekimMusaitlik) Admin paneli.
/// Müsaitlik randevu çakışma kontrolünün girdisi olduğu için yazma yetkisi Admin'dedir.
/// </summary>
[Authorize(Roles = DbInitializer.AdminRole)]
public class VeterinerHekimController : Controller
{
    private readonly IVeterinerHekimService _hekimService;
    private readonly IKlinikService _klinikService;

    public VeterinerHekimController(
        IVeterinerHekimService hekimService,
        IKlinikService klinikService)
    {
        _hekimService = hekimService;
        _klinikService = klinikService;
    }

    // GET: /VeterinerHekim
    public async Task<IActionResult> Index()
    {
        var sonuc = await _hekimService.ListeleAsync();
        if (!sonuc.Basarili)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Hekimler listelenemedi.";
            return View(Array.Empty<VeterinerHekim>());
        }

        return View(sonuc.Veri ?? Array.Empty<VeterinerHekim>());
    }

    // GET: /VeterinerHekim/Create
    public async Task<IActionResult> Create()
    {
        await KlinikleriYukleAsync();
        return View(new VeterinerHekim());
    }

    // POST: /VeterinerHekim/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("AdSoyad", "UzmanlikAlani", "Telefon", "Eposta", "KlinikId")] VeterinerHekim hekim)
    {
        if (!ModelState.IsValid)
        {
            await KlinikleriYukleAsync();
            return View(hekim);
        }

        var sonuc = await _hekimService.EkleAsync(hekim, User);
        if (!sonuc.Basarili)
        {
            await KlinikleriYukleAsync();
            return IslemBasarisiz(hekim, sonuc.Mesaj);
        }

        TempData["Basari"] = sonuc.Mesaj ?? "Veteriner hekim eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /VeterinerHekim/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var sonuc = await _hekimService.DetayAsync(id);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Veteriner hekim bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        await KlinikleriYukleAsync();
        return View(sonuc.Veri);
    }

    // POST: /VeterinerHekim/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("Id", "AdSoyad", "UzmanlikAlani", "Telefon", "Eposta", "KlinikId")] VeterinerHekim hekim)
    {
        if (id != hekim.Id)
        {
            TempData["Hata"] = "Hekim kimliği ile form verisi uyuşmuyor.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            await KlinikleriYukleAsync();
            return View(hekim);
        }

        var sonuc = await _hekimService.GuncelleAsync(hekim, User);
        if (!sonuc.Basarili)
        {
            await KlinikleriYukleAsync();
            return IslemBasarisiz(hekim, sonuc.Mesaj);
        }

        TempData["Basari"] = sonuc.Mesaj ?? "Veteriner hekim güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /VeterinerHekim/Delete/5
    public async Task<IActionResult> Delete(int id)
    {
        var sonuc = await _hekimService.DetayAsync(id);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Veteriner hekim bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(sonuc.Veri);
    }

    // POST: /VeterinerHekim/Delete/5
    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Randevusu olan hekim servis tarafından silinmez; hata mesajı alert'te gösterilir.
        var sonuc = await _hekimService.SilAsync(id, User);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] =
            sonuc.Mesaj ?? (sonuc.Basarili ? "Veteriner hekim silindi." : "Veteriner hekim silinemedi.");

        return RedirectToAction(nameof(Index));
    }

    // GET: /VeterinerHekim/Musaitlikler/5
    public async Task<IActionResult> Musaitlikler(int id)
    {
        var hekim = await _hekimService.DetayAsync(id);
        if (!hekim.Basarili || hekim.Veri is null)
        {
            TempData["Hata"] = hekim.Mesaj ?? "Veteriner hekim bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        var musaitlikler = await _hekimService.MusaitlikleriGetirAsync(id);
        if (!musaitlikler.Basarili)
            TempData["Hata"] = musaitlikler.Mesaj ?? "Müsaitlikler listelenemedi.";

        ViewBag.HekimId = hekim.Veri.Id;
        ViewBag.HekimAdi = hekim.Veri.AdSoyad;
        return View(musaitlikler.Veri ?? Array.Empty<HekimMusaitlik>());
    }

    // GET: /VeterinerHekim/MusaitlikEkle/5
    public async Task<IActionResult> MusaitlikEkle(int id)
    {
        var hekim = await _hekimService.DetayAsync(id);
        if (!hekim.Basarili || hekim.Veri is null)
        {
            TempData["Hata"] = hekim.Mesaj ?? "Veteriner hekim bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.HekimId = hekim.Veri.Id;
        ViewBag.HekimAdi = hekim.Veri.AdSoyad;
        return View(new HekimMusaitlikFormViewModel());
    }

    // POST: /VeterinerHekim/MusaitlikEkle/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikEkle(int id, HekimMusaitlikFormViewModel model)
    {
        var hekim = await _hekimService.DetayAsync(id);
        if (!hekim.Basarili || hekim.Veri is null)
        {
            TempData["Hata"] = hekim.Mesaj ?? "Veteriner hekim bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.HekimId = hekim.Veri.Id;
        ViewBag.HekimAdi = hekim.Veri.AdSoyad;

        // 1) DataAnnotations (istemci + sunucu), 2) enum ve saat aralığı doğrulaması.
        if (!ModelState.IsValid)
            return View(model);

        if (!Enum.IsDefined(model.Gun))
            ModelState.AddModelError(nameof(model.Gun), "Geçersiz gün seçimi.");

        if (!TimeOnly.TryParseExact(model.BaslangicSaati, "HH:mm",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var baslangic))
            ModelState.AddModelError(nameof(model.BaslangicSaati), "Başlangıç saati HH:mm biçiminde olmalıdır.");

        if (!TimeOnly.TryParseExact(model.BitisSaati, "HH:mm",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var bitis))
            ModelState.AddModelError(nameof(model.BitisSaati), "Bitiş saati HH:mm biçiminde olmalıdır.");

        if (ModelState.IsValid && baslangic >= bitis)
            ModelState.AddModelError(nameof(model.BitisSaati), "Bitiş saati başlangıç saatinden sonra olmalıdır.");

        if (!ModelState.IsValid)
            return View(model);

        // Hekim Id'si URL'den alınır; formda bu alan bulunmaz (istemci belirleyemez).
        var musaitlik = new HekimMusaitlik
        {
            Gun = model.Gun,
            BaslangicSaati = baslangic,
            BitisSaati = bitis,
            AktifMi = model.AktifMi
        };

        var sonuc = await _hekimService.MusaitlikEkleAsync(id, musaitlik, User);
        if (!sonuc.Basarili)
        {
            ModelState.AddModelError(string.Empty, sonuc.Mesaj ?? "Müsaitlik eklenemedi.");
            TempData["Hata"] = sonuc.Mesaj ?? "Müsaitlik eklenemedi.";
            return View(model);
        }

        TempData["Basari"] = sonuc.Mesaj ?? "Müsaitlik kaydı eklendi.";
        return RedirectToAction(nameof(Musaitlikler), new { id });
    }

    // POST: /VeterinerHekim/MusaitlikSil/7
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikSil(int id, int hekimId)
    {
        // hekimId yalnızca geri dönüş URL'si için kullanılır; yetki serviste kontrol edilir.
        var sonuc = await _hekimService.MusaitlikSilAsync(id, User);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] =
            sonuc.Mesaj ?? (sonuc.Basarili ? "Müsaitlik kaydı silindi." : "Müsaitlik kaydı silinemedi.");

        return RedirectToAction(nameof(Musaitlikler), new { id = hekimId });
    }

    private async Task KlinikleriYukleAsync()
    {
        var sonuc = await _klinikService.ListeleAsync();
        ViewBag.Klinikler = new SelectList(sonuc.Veri ?? Array.Empty<Klinik>(), "Id", "Ad");
    }

    private IActionResult IslemBasarisiz(VeterinerHekim hekim, string? mesaj)
    {
        var aciklama = mesaj ?? "İşlem gerçekleştirilemedi.";
        ModelState.AddModelError(string.Empty, aciklama);
        TempData["Hata"] = aciklama;
        return View(hekim);
    }
}
