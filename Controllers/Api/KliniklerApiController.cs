using Microsoft.AspNetCore.Mvc;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers.Api;

/// <summary>
/// Klinik tanımlarının salt okunur REST ucu. İş mantığı ve doğrulama IKlinikService'te;
/// controller yalnızca servis sonucunu HTTP yanıtına çevirir.
/// [Route("api/[controller]")] ile birlikte "api/klinikler" kısa yolu da tanımlıdır:
/// controller sınıfı "Api" soneki taşıdığı için [controller] değeri "KliniklerApi" olur.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Route("api/klinikler")]
public class KliniklerApiController : ControllerBase
{
    private readonly IKlinikService _klinikService;

    public KliniklerApiController(IKlinikService klinikService)
        => _klinikService = klinikService;

    // GET: /api/klinikler
    [HttpGet]
    public async Task<IActionResult> Listele()
    {
        var sonuc = await _klinikService.ListeleAsync();
        if (!sonuc.Basarili)
            return ApiYanitYardimcisi.Hata(sonuc);

        return Ok(sonuc.Veri ?? Array.Empty<Klinik>());
    }

    // GET: /api/klinikler/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detay(int id)
    {
        var sonuc = await _klinikService.DetayAsync(id);
        if (!sonuc.Basarili || sonuc.Veri is null)
            return ApiYanitYardimcisi.Hata(sonuc);

        return Ok(sonuc.Veri);
    }
}
