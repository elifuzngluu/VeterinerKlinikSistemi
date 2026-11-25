using System.Security.Claims;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;

namespace VeterinerKlinikSistemi.Services.Interfaces;

/// <summary>
/// Hayvan kayıtları. Tüm metotlar ClaimsPrincipal alır: Üye rolü yalnızca
/// SahipKullaniciId'si kendi Id'si olan kayıtları görebilir/değiştirebilir.
/// </summary>
public interface IEvcilHayvanService
{
    Task<ServisSonucu<IReadOnlyList<EvcilHayvan>>> ListeleAsync(ClaimsPrincipal kullanici);
    Task<ServisSonucu<EvcilHayvan>> DetayAsync(int id, ClaimsPrincipal kullanici);
    Task<ServisSonucu<EvcilHayvan>> EkleAsync(EvcilHayvan evcilHayvan, ClaimsPrincipal kullanici);
    Task<ServisSonucu<EvcilHayvan>> GuncelleAsync(EvcilHayvan evcilHayvan, ClaimsPrincipal kullanici);
    Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici);
}
