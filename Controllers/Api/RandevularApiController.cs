using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.DTOs;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Controllers.Api;

/// <summary>
/// Randevu REST ucu. Listeleme ve detayda IDOR filtresi IRandevuService'te uygulanır:
/// Üye yalnızca kendi randevularını görür, Admin/Veteriner tümünü görebilir.
/// Oluşturma ve durum güncelleme iş kuralları da servis katmanındadır; controller
/// yalnızca DTO'yu servise iletir ve ServisHataTuru'nu HTTP koduna eşler.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Route("api/randevular")]
[Authorize]
public class RandevularApiController : ControllerBase
{
    private readonly IRandevuService _randevuService;

    public RandevularApiController(IRandevuService randevuService)
        => _randevuService = randevuService;

    // GET: /api/randevular?tarih=2026-12-01&durum=Onaylandi&hekimId=3
    [HttpGet]
    public async Task<IActionResult> Listele(
        [FromQuery] DateOnly? tarih,
        [FromQuery] RandevuDurumu? durum,
        [FromQuery] int? hekimId)
    {
        // Servis önce rol/IDOR filtresini uygular; controller yalnızca sonucu daraltır.
        var sonuc = await _randevuService.ListeleAsync(User);
        if (!sonuc.Basarili)
            return ApiYanitYardimcisi.Hata(sonuc);

        IEnumerable<Randevu> randevular = sonuc.Veri ?? Array.Empty<Randevu>();

        // LINQ: seçilen klinik gününü Türkiye saatinde UTC aralığına çevirip filtreler.
        // Doğrudan UTC tarihine bakmak, gece yarısına yakın randevuları yanlış güne düşürür.
        if (tarih.HasValue)
        {
            var (gunBaslangiciUtc, gunBitisiUtc) = GunAraligiUtc(tarih.Value);
            randevular = randevular.Where(r =>
                r.BaslangicZamaniUtc >= gunBaslangiciUtc &&
                r.BaslangicZamaniUtc < gunBitisiUtc);
        }

        if (durum.HasValue)
            randevular = randevular.Where(r => r.Durum == durum.Value);

        if (hekimId.HasValue)
            randevular = randevular.Where(r => r.VeterinerHekimId == hekimId.Value);

        return Ok(randevular.ToList());
    }

    // GET: /api/randevular/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detay(int id)
    {
        // IDOR: Üye başka bir üyenin randevusunu isterse 403 döner.
        var sonuc = await _randevuService.DetayAsync(id, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
            return ApiYanitYardimcisi.Hata(sonuc);

        return Ok(sonuc.Veri);
    }

    // POST: /api/randevular
    [HttpPost]
    public async Task<IActionResult> Olustur([FromBody] RandevuOlusturmaDto dto)
    {
        // Ücret, süre, durum ve sahip bilgisi DTO'da yoktur; servis bunları güvenilir
        // kaynaklardan (Hizmet kaydı ve oturum kullanıcısı) okur. Başarıda 201 Created.
        var sonuc = await _randevuService.OlusturAsync(dto, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
            return ApiYanitYardimcisi.Hata(sonuc);

        return CreatedAtAction(nameof(Detay), new { id = sonuc.Veri.Id }, sonuc.Veri);
    }

    // PATCH: /api/randevular/5/durum  |  PUT: /api/randevular/5/durum
    [HttpPatch("{id:int}/durum")]
    [HttpPut("{id:int}/durum")]
    [Authorize(Roles = DbInitializer.AdminRole + "," + DbInitializer.VeterinerRole)]
    public async Task<IActionResult> DurumGuncelle(
        int id,
        [FromBody] RandevuDurumGuncelleDto dto)
    {
        // [ApiController] eksik gövdeyi otomatik 400 yapar; yine de savunmacı kontrol:
        // servise hiçbir zaman geçersiz bir enum değeri iletilmez.
        if (dto.Durum is null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Geçersiz istek",
                Detail = "Randevu durumu zorunludur."
            });
        }

        // Rol kontrolü hem [Authorize] hem servis içinde yapılır; Üye 403 alır.
        var sonuc = await _randevuService.DurumGuncelleAsync(id, dto.Durum.Value, User);
        if (!sonuc.Basarili || sonuc.Veri is null)
            return ApiYanitYardimcisi.Hata(sonuc);

        return Ok(sonuc.Veri);
    }

    /// <summary>
    /// Klinik saat dilimindeki bir günün UTC başlangıç/bitiş sınırlarını üretir.
    /// Türkiye'de yaz saati uygulaması olmadığı için sabit +03:00 varsayımı yerine
    /// TimeZoneInfo kullanılır; böylece kural yaz saati değişikliklerine dayanıklıdır.
    /// </summary>
    private static (DateTimeOffset BaslangicUtc, DateTimeOffset BitisUtc) GunAraligiUtc(DateOnly tarih)
    {
        var saatDilimi = KlinikSaatDilimi();
        var yerelBaslangic = tarih.ToDateTime(TimeOnly.MinValue);
        var yerelBitis = yerelBaslangic.AddDays(1);

        var baslangicUtc = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(yerelBaslangic, DateTimeKind.Unspecified), saatDilimi);
        var bitisUtc = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(yerelBitis, DateTimeKind.Unspecified), saatDilimi);

        return (new DateTimeOffset(baslangicUtc, TimeSpan.Zero),
                new DateTimeOffset(bitisUtc, TimeSpan.Zero));
    }

    /// <summary>IANA kaydı yoksa sunucu yerel saatine güvenli düşüş yapar.</summary>
    private static TimeZoneInfo KlinikSaatDilimi()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Local;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Local;
        }
    }
}
