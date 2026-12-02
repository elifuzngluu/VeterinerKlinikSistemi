using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers.Api;

/// <summary>
/// Veteriner hekim listesi ve LINQ filtreleme ucu. Hekim tanımları herkese açık okunur.
/// Filtreleme iş kurallarını değiştirmez; yalnızca servisten gelen güvenli listeyi daraltır.
/// Gün filtresi için aktif müsaitlik kayıtları DbContext üzerinden AsNoTracking ile okunur.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Route("api/veterinerhekimler")]
public class VeterinerHekimlerApiController : ControllerBase
{
    private readonly IVeterinerHekimService _hekimService;
    private readonly ApplicationDbContext _db;

    public VeterinerHekimlerApiController(
        IVeterinerHekimService hekimService,
        ApplicationDbContext db)
    {
        _hekimService = hekimService;
        _db = db;
    }

    // GET: /api/veterinerhekimler?klinikId=1&uzmanlik=cerrahi&gun=Pazartesi
    [HttpGet]
    public async Task<IActionResult> Listele(
        [FromQuery] int? klinikId,
        [FromQuery] string? uzmanlik,
        [FromQuery] string? gun)
    {
        var sonuc = await _hekimService.ListeleAsync();
        if (!sonuc.Basarili)
            return ApiYanitYardimcisi.Hata(sonuc);

        IEnumerable<VeterinerHekim> hekimler = sonuc.Veri ?? Array.Empty<VeterinerHekim>();

        // LINQ: kliniğe göre filtre. Hekim listesi servis tarafında AsNoTracking ile okunur.
        if (klinikId.HasValue)
            hekimler = hekimler.Where(h => h.KlinikId == klinikId.Value);

        // LINQ: uzmanlık alanında büyük/küçük harf duyarsız içerik araması.
        if (!string.IsNullOrWhiteSpace(uzmanlik))
        {
            var aranan = uzmanlik.Trim();
            hekimler = hekimler.Where(h =>
                !string.IsNullOrWhiteSpace(h.UzmanlikAlani) &&
                h.UzmanlikAlani.Contains(aranan, StringComparison.OrdinalIgnoreCase));
        }

        // LINQ: yalnızca belirtilen günde aktif müsaitliği olan hekimler.
        // Müsaitlik tablosu küçük bir sorguyla AsNoTracking okunur; N+1'den kaçınılır.
        if (!string.IsNullOrWhiteSpace(gun))
        {
            var gunDegeri = GunCoz(gun);
            if (gunDegeri is null)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Geçersiz gün",
                    Detail = "gun parametresi Pazartesi..Pazar, Monday..Sunday veya 0..6 olmalıdır."
                });
            }

            var musaitHekimIdleri = await _db.HekimMusaitlikler.AsNoTracking()
                .Where(m => m.Gun == gunDegeri.Value && m.AktifMi)
                .Select(m => m.VeterinerHekimId)
                .Distinct()
                .ToListAsync();

            hekimler = hekimler.Where(h => musaitHekimIdleri.Contains(h.Id));
        }

        return Ok(hekimler.ToList());
    }

    // GET: /api/veterinerhekimler/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detay(int id)
    {
        var sonuc = await _hekimService.DetayAsync(id);
        if (!sonuc.Basarili || sonuc.Veri is null)
            return ApiYanitYardimcisi.Hata(sonuc);

        return Ok(sonuc.Veri);
    }

    /// <summary>
    /// Gün parametresini Türkçe/İngilizce ad veya 0..6 sayı olarak kabul eder.
    /// Hatalı değer null döner; controller 400 ProblemDetails üretir.
    /// </summary>
    private static DayOfWeek? GunCoz(string deger)
    {
        var temiz = deger.Trim();

        if (int.TryParse(temiz, out var sayi) && sayi is >= 0 and <= 6)
            return (DayOfWeek)sayi;

        if (Enum.TryParse<DayOfWeek>(temiz, ignoreCase: true, out var ingilizceGun))
            return ingilizceGun;

        return temiz.ToLowerInvariant() switch
        {
            "pazartesi" => DayOfWeek.Monday,
            "salı" or "sali" => DayOfWeek.Tuesday,
            "çarşamba" or "carsamba" => DayOfWeek.Wednesday,
            "perşembe" or "persembe" => DayOfWeek.Thursday,
            "cuma" => DayOfWeek.Friday,
            "cumartesi" => DayOfWeek.Saturday,
            "pazar" => DayOfWeek.Sunday,
            _ => null
        };
    }
}
