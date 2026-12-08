using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers;

/// <summary>
/// Üye kendi hayvanlarını ve aşı takvimini buradan yönetir. Controller hiçbir
/// sahiplik kararını kendi vermez; tüm okuma/yazma servis katmanından geçer.
/// Admin ve Veteriner de rol sabitleriyle aynı ekranları kullanabilir; servis
/// onlar için IDOR muafiyetini merkezî olarak uygular.
/// </summary>
[Authorize(Roles = DbInitializer.UyeRole + "," + DbInitializer.AdminRole + "," + DbInitializer.VeterinerRole)]
public class EvcilHayvanController : Controller
{
    // Yükleme güvenliği: uzantı beyaz listesi, içerik türü ve boyut sınırı birlikte uygulanır.
    private static readonly string[] IzinliUzantilar = { ".jpg", ".jpeg", ".png", ".webp" };
    private static readonly string[] IzinliIcerikTurleri = { "image/jpeg", "image/jpg", "image/png", "image/webp" };
    private const long MaxFotografBoyutu = 5 * 1024 * 1024; // 5 MB
    private const string FotografKlasoru = "uploads/hayvanlar";

    private readonly IEvcilHayvanService _evcilHayvanService;
    private readonly IAsiKaydiService _asiKaydiService;
    private readonly IKlinikService _klinikService;
    private readonly IWebHostEnvironment _ortam;

    public EvcilHayvanController(
        IEvcilHayvanService evcilHayvanService,
        IAsiKaydiService asiKaydiService,
        IKlinikService klinikService,
        IWebHostEnvironment ortam)
    {
        _evcilHayvanService = evcilHayvanService;
        _asiKaydiService = asiKaydiService;
        _klinikService = klinikService;
        _ortam = ortam;
    }

    // GET: /EvcilHayvan
    public async Task<IActionResult> Index()
    {
        // Servis, Üye için SQL Where ile yalnızca kendi hayvanlarını döndürür.
        var sonuc = await _evcilHayvanService.ListeleAsync(User);
        if (!sonuc.Basarili)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Evcil hayvanlar listelenemedi.";
            return View(Array.Empty<EvcilHayvan>());
        }

        return View(sonuc.Veri ?? Array.Empty<EvcilHayvan>());
    }

    // GET: /EvcilHayvan/Details/5
    public async Task<IActionResult> Details(int id) => await DetayGorunumuAsync(id);

    // GET: /EvcilHayvan/Create
    public async Task<IActionResult> Create()
    {
        await KlinikleriYukleAsync();
        ViewBag.MevcutFotograf = null;
        return View(new EvcilHayvan { DogumTarihi = DateOnly.FromDateTime(DateTime.Today) });
    }

    // POST: /EvcilHayvan/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Ad", "Tur", "Irk", "DogumTarihi", "Kilo", "KlinikId")] EvcilHayvan hayvan,
        IFormFile? fotograf)
    {
        await KlinikleriYukleAsync();
        ViewBag.MevcutFotograf = null;

        // Sahiplik alanı formdan gelmez ([Bind] dışında). Boş kalan bu alan [Required]
        // yüzünden ModelState'i geçersiz kılıyordu; sahibi servis oturumdan yazdığı için
        // MVC doğrulamasını kaldırıyoruz. IDOR kontrolü servis katmanında devam eder.
        ModelState.Remove(nameof(EvcilHayvan.SahipKullaniciId));

        var fotografHata = FotografHataGetir(fotograf);
        if (fotografHata is not null)
            ModelState.AddModelError("fotograf", fotografHata);
        if (!ModelState.IsValid)
            return View(hayvan);

        // Dosya adı istemciden alınmaz: rastgele isim + sabit klasör, path traversal'ı engeller.
        string? kaydedilenYol = null;
        if (fotograf is not null)
        {
            kaydedilenYol = await FotografiKaydetAsync(fotograf);
            hayvan.FotografYolu = kaydedilenYol;
        }

        // SahipKullaniciId serviste oturumdan yazılır; formdan gelen bir sahiplik alanı yoktur.
        var sonuc = await _evcilHayvanService.EkleAsync(hayvan, User);
        if (!sonuc.Basarili)
        {
            if (kaydedilenYol is not null)
                FotografiSil(kaydedilenYol); // Başarısız kayıt sonrası boşa dosya bırakılmaz.
            IslemBasarisiz(sonuc.Mesaj);
            return View(hayvan);
        }

        TempData["Basari"] = sonuc.Mesaj ?? "Evcil hayvan eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /EvcilHayvan/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var sonuc = await _evcilHayvanService.DetayAsync(id, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Evcil hayvan bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        await KlinikleriYukleAsync();
        ViewBag.MevcutFotograf = sonuc.Veri.FotografYolu;
        return View(sonuc.Veri);
    }

    // POST: /EvcilHayvan/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("Id", "Ad", "Tur", "Irk", "DogumTarihi", "Kilo", "KlinikId")] EvcilHayvan hayvan,
        IFormFile? fotograf)
    {
        // URL Id'si ile form Id'si uyuşmuyorsa işlem yapılmaz.
        if (id != hayvan.Id)
        {
            TempData["Hata"] = "Hayvan kimliği ile form verisi uyuşmuyor.";
            return RedirectToAction(nameof(Index));
        }

        // Mevcut kaydı servisten okuruz: hem IDOR kontrolü hem eski fotoğraf yolu buradan gelir.
        var mevcutSonuc = await _evcilHayvanService.DetayAsync(id, User);
        if (!mevcutSonuc.Basarili || mevcutSonuc.Veri is null)
        {
            TempData["Hata"] = mevcutSonuc.Mesaj ?? "Evcil hayvan bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        await KlinikleriYukleAsync();
        var eskiYol = mevcutSonuc.Veri.FotografYolu;
        ViewBag.MevcutFotograf = eskiYol;

        var fotografHata = FotografHataGetir(fotograf);
        if (fotografHata is not null)
            ModelState.AddModelError("fotograf", fotografHata);

        // Güncellemede de sahiplik alanı formdan gelmez; sahibi servis mevcut kayıttan korur.
        ModelState.Remove(nameof(EvcilHayvan.SahipKullaniciId));

        if (!ModelState.IsValid)
            return View(hayvan);

        string? yeniYol = null;
        if (fotograf is not null)
        {
            yeniYol = await FotografiKaydetAsync(fotograf);
            hayvan.FotografYolu = yeniYol;
        }
        else
        {
            // Yeni dosya seçilmediyse mevcut görsel korunur (formda gizli alan gönderilmez).
            hayvan.FotografYolu = eskiYol;
        }

        var sonuc = await _evcilHayvanService.GuncelleAsync(hayvan, User);
        if (!sonuc.Basarili)
        {
            if (yeniYol is not null)
                FotografiSil(yeniYol);
            IslemBasarisiz(sonuc.Mesaj);
            return View(hayvan);
        }

        if (yeniYol is not null && !string.Equals(yeniYol, eskiYol, StringComparison.Ordinal))
            FotografiSil(eskiYol); // Eski görsel artık referans edilmiyor.

        TempData["Basari"] = sonuc.Mesaj ?? "Evcil hayvan güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /EvcilHayvan/Delete/5
    public async Task<IActionResult> Delete(int id)
    {
        var sonuc = await _evcilHayvanService.DetayAsync(id, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Evcil hayvan bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(sonuc.Veri);
    }

    // POST: /EvcilHayvan/Delete/5
    [HttpPost]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        // Detay servisi aynı IDOR kontrolünden geçer; fotoğraf yolunu silmeden önce okuruz.
        var detay = await _evcilHayvanService.DetayAsync(id, User);
        if (!detay.Basarili || detay.Veri is null)
        {
            TempData["Hata"] = detay.Mesaj ?? "Silinecek evcil hayvan bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        // Silme yetkisi serviste SahipKullaniciId karşılaştırmasıyla tekrar kontrol edilir.
        // Servis randevu varsa silmeyi reddeder; yalnızca başarılı silmede dosyayı kaldırırız.
        var sonuc = await _evcilHayvanService.SilAsync(id, User);
        if (sonuc.Basarili)
            FotografiSil(detay.Veri.FotografYolu);

        TempData[sonuc.Basarili ? "Basari" : "Hata"] =
            sonuc.Mesaj ?? (sonuc.Basarili ? "Evcil hayvan silindi." : "Evcil hayvan silinemedi.");
        return RedirectToAction(nameof(Index));
    }

    // POST: /EvcilHayvan/AsiEkle/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AsiEkle(int id, EvcilHayvanDetayViewModel model)
    {
        // Form alanları 'YeniAsi.*' önekiyle bağlanır; ModelState hataları aynı alanların
        // altında görünür. model.Hayvan/AsiKayitlari kullanılmaz, servisten yeniden okunur.
        var asi = model.YeniAsi;

        // IDOR: hayvan Id'si URL'den gelir. Formda bu alan bulunmaz, istemci başkasının
        // hayvanına aşı ekleyemez; servis yine sahipliği bağımsız olarak doğrular.
        asi.EvcilHayvanId = id;

        if (!ModelState.IsValid)
            return await DetayGorunumuAsync(id, asi);

        var sonuc = await _asiKaydiService.EkleAsync(asi, User);
        if (!sonuc.Basarili)
        {
            IslemBasarisiz(sonuc.Mesaj);
            return await DetayGorunumuAsync(id, asi);
        }

        TempData["Basari"] = sonuc.Mesaj ?? "Aşı kaydı eklendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /EvcilHayvan/AsiSil/7
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AsiSil(int id, int evcilHayvanId)
    {
        // evcilHayvanId yalnızca geri dönüş URL'si içindir; yetki aşı kaydı üzerinden serviste kontrol edilir.
        var sonuc = await _asiKaydiService.SilAsync(id, User);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] =
            sonuc.Mesaj ?? (sonuc.Basarili ? "Aşı kaydı silindi." : "Aşı kaydı silinemedi.");

        return RedirectToAction(nameof(Details), new { id = evcilHayvanId });
    }

    /// <summary>Detay sayfasını hayvan servisi + aşı servisi ile yeniden kurar.</summary>
    private async Task<IActionResult> DetayGorunumuAsync(int id, AsiKaydi? yeniAsi = null)
    {
        var sonuc = await _evcilHayvanService.DetayAsync(id, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
        {
            TempData["Hata"] = sonuc.Mesaj ?? "Evcil hayvan bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        var asilar = await _asiKaydiService.HayvanaGoreListeleAsync(id, User);
        if (!asilar.Basarili)
            TempData["Hata"] = asilar.Mesaj ?? "Aşı kayıtları listelenemedi.";

        return View("Details", new EvcilHayvanDetayViewModel
        {
            Hayvan = sonuc.Veri,
            AsiKayitlari = asilar.Veri ?? Array.Empty<AsiKaydi>(),
            YeniAsi = yeniAsi ?? new AsiKaydi
            {
                EvcilHayvanId = id,
                YapildigiTarih = DateOnly.FromDateTime(DateTime.Today),
                SonrakiDozTarihi = DateOnly.FromDateTime(DateTime.Today.AddMonths(1))
            }
        });
    }

    private async Task KlinikleriYukleAsync()
    {
        var sonuc = await _klinikService.ListeleAsync();
        ViewBag.Klinikler = new SelectList(sonuc.Veri ?? Array.Empty<Klinik>(), "Id", "Ad");
    }

    /// <summary>Servis/iş kuralı hatasını hem formda hem layout alert'inde gösterir.</summary>
    private void IslemBasarisiz(string? mesaj)
    {
        var aciklama = mesaj ?? "İşlem gerçekleştirilemedi.";
        ModelState.AddModelError(string.Empty, aciklama);
        TempData["Hata"] = aciklama;
    }

    /// <summary>Uzantı, içerik türü ve boyut konturları; hiçbiri tek başına güvenli değildir.</summary>
    private static string? FotografHataGetir(IFormFile? dosya)
    {
        if (dosya is null || dosya.Length == 0)
            return null; // Fotoğraf isteğe bağlıdır.

        if (dosya.Length > MaxFotografBoyutu)
            return "Fotoğraf boyutu en fazla 5 MB olabilir.";

        // Path.GetFileName, istemcinin '../' içeren yol göndermesini etkisiz kılar.
        var uzanti = Path.GetExtension(Path.GetFileName(dosya.FileName)).ToLowerInvariant();
        if (!IzinliUzantilar.Contains(uzanti))
            return "Yalnızca .jpg, .jpeg, .png ve .webp dosyaları yükleyebilirsiniz.";

        if (!IzinliIcerikTurleri.Contains(dosya.ContentType?.ToLowerInvariant() ?? string.Empty))
            return "Dosya içeriği geçerli bir görsel olmalıdır.";

        return null;
    }

    /// <summary>Görseli sabit klasöre rastgele isimle yazar; dönen yol veritabanına kaydedilir.</summary>
    private async Task<string> FotografiKaydetAsync(IFormFile dosya)
    {
        var webRoot = _ortam.WebRootPath
            ?? throw new InvalidOperationException("wwwroot yolu bulunamadı; fotoğraf kaydedilemedi.");

        var uzanti = Path.GetExtension(Path.GetFileName(dosya.FileName)).ToLowerInvariant();
        var dosyaAdi = $"{Guid.NewGuid():N}{uzanti}";
        var klasor = Path.Combine(webRoot, FotografKlasoru.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(klasor);

        await using var akis = new FileStream(Path.Combine(klasor, dosyaAdi), FileMode.CreateNew, FileAccess.Write);
        await dosya.CopyToAsync(akis);

        return "/" + FotografKlasoru + "/" + dosyaAdi;
    }

    /// <summary>Yalnızca uygulamanın kendi yükleme klasöründeki dosyalar silinir.</summary>
    private void FotografiSil(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol) || !yol.StartsWith("/" + FotografKlasoru + "/", StringComparison.OrdinalIgnoreCase))
            return;

        var webRoot = _ortam.WebRootPath;
        if (webRoot is null)
            return;

        var tamYol = Path.Combine(webRoot, FotografKlasoru.Replace('/', Path.DirectorySeparatorChar), Path.GetFileName(yol));
        // ControllerBase.File ile karışmaması için System.IO.File kullanılır.
        if (System.IO.File.Exists(tamYol))
            System.IO.File.Delete(tamYol);
    }
}
