using System.Security.Claims;
using VeterinerKlinikSistemi.Models.DTOs;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;

namespace VeterinerKlinikSistemi.Services.Interfaces;

/// <summary>
/// Randevu iş kurallarının tamamı burada toplanır: klinik/hekim uyumu, müsaitlik,
/// çakışma, hizmetten süre/ücret kopyalama ve SahipKullaniciId üzerinden IDOR kontrolü.
/// </summary>
public interface IRandevuService
{
    Task<ServisSonucu<IReadOnlyList<Randevu>>> ListeleAsync(ClaimsPrincipal kullanici);
    Task<ServisSonucu<Randevu>> DetayAsync(int id, ClaimsPrincipal kullanici);

    // Girdi DTO'sunda süre/ücret yoktur: değerler Hizmet kaydından alınır.
    Task<ServisSonucu<Randevu>> OlusturAsync(RandevuOlusturmaDto dto, ClaimsPrincipal kullanici);

    Task<ServisSonucu<Randevu>> GuncelleAsync(Randevu randevu, ClaimsPrincipal kullanici);
    Task<ServisSonucu<Randevu>> DurumGuncelleAsync(
        int id, RandevuDurumu durum, ClaimsPrincipal kullanici);
    Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici);
}
