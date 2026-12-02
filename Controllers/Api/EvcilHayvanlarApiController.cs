using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers.Api;

/// <summary>
/// Evcil hayvanların REST ucu. IDOR kontrolü controller içinde tekrar yazılmaz:
/// IEvcilHayvanService, Üye için SahipKullaniciId filtresini SQL'de uygular ve
/// detay isteğinde kayıt sahibini oturum kullanıcısıyla karşılaştırır.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Route("api/evcilhayvanlar")]
[Authorize]
public class EvcilHayvanlarApiController : ControllerBase
{
    private readonly IEvcilHayvanService _evcilHayvanService;

    public EvcilHayvanlarApiController(IEvcilHayvanService evcilHayvanService)
        => _evcilHayvanService = evcilHayvanService;

    // GET: /api/evcilhayvanlar
    [HttpGet]
    public async Task<IActionResult> Listele([FromQuery] int? klinikId)
    {
        // Servis, Üye için yalnızca kendi hayvanlarını döndürür; Admin/Veteriner tümünü görür.
        var sonuc = await _evcilHayvanService.ListeleAsync(User);
        if (!sonuc.Basarili)
            return ApiYanitYardimcisi.Hata(sonuc);

        IEnumerable<EvcilHayvan> hayvanlar = sonuc.Veri ?? Array.Empty<EvcilHayvan>();

        // İsteğe bağlı LINQ filtresi; sahiplik filtresi servis tarafında zaten uygulanmıştır.
        if (klinikId.HasValue)
            hayvanlar = hayvanlar.Where(h => h.KlinikId == klinikId.Value);

        return Ok(hayvanlar.ToList());
    }

    // GET: /api/evcilhayvanlar/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detay(int id)
    {
        // IDOR: başka üyenin hayvanı istenirse servis Yetkilendirme hatası döndürür (403).
        var sonuc = await _evcilHayvanService.DetayAsync(id, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
            return ApiYanitYardimcisi.Hata(sonuc);

        return Ok(sonuc.Veri);
    }
}
