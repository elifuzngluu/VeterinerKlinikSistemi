using System.Security.Claims;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;

namespace VeterinerKlinikSistemi.Services.Interfaces;

/// <summary>
/// Kliniğe özel hizmet tanımları. Ücret ve sürenin tek kaynağı Hizmet kaydıdır;
/// randevu servisi bu değerleri buradan okur.
/// </summary>
public interface IHizmetService
{
    Task<ServisSonucu<IReadOnlyList<Hizmet>>> ListeleAsync();
    Task<ServisSonucu<IReadOnlyList<Hizmet>>> KlinikeGoreListeleAsync(int klinikId);
    Task<ServisSonucu<Hizmet>> DetayAsync(int id);
    Task<ServisSonucu<Hizmet>> EkleAsync(Hizmet hizmet, ClaimsPrincipal kullanici);
    Task<ServisSonucu<Hizmet>> GuncelleAsync(Hizmet hizmet, ClaimsPrincipal kullanici);
    Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici);
}
