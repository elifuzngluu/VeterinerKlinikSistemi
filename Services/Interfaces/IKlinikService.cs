using System.Security.Claims;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;

namespace VeterinerKlinikSistemi.Services.Interfaces;

/// <summary>
/// Klinik tanımlarının okunması ve Admin tarafından yönetimi.
/// Okuma herkese açıktır; yazma yetkisi servis katmanında zorunlu kılınır.
/// </summary>
public interface IKlinikService
{
    Task<ServisSonucu<IReadOnlyList<Klinik>>> ListeleAsync();
    Task<ServisSonucu<Klinik>> DetayAsync(int id);
    Task<ServisSonucu<Klinik>> EkleAsync(Klinik klinik, ClaimsPrincipal kullanici);
    Task<ServisSonucu<Klinik>> GuncelleAsync(Klinik klinik, ClaimsPrincipal kullanici);
    Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici);
}
