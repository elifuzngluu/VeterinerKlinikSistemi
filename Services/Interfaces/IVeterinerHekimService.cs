using System.Security.Claims;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;

namespace VeterinerKlinikSistemi.Services.Interfaces;

/// <summary>
/// Hekim tanımları ve haftalık müsaitlik kayıtları. Müsaitlik, randevu çakışma
/// kontrolünün girdilerinden biridir; bu yüzden yönetimi de servis katmanındadır.
/// </summary>
public interface IVeterinerHekimService
{
    Task<ServisSonucu<IReadOnlyList<VeterinerHekim>>> ListeleAsync();
    Task<ServisSonucu<IReadOnlyList<VeterinerHekim>>> KlinikeGoreListeleAsync(int klinikId);
    Task<ServisSonucu<VeterinerHekim>> DetayAsync(int id);
    Task<ServisSonucu<VeterinerHekim>> EkleAsync(VeterinerHekim hekim, ClaimsPrincipal kullanici);
    Task<ServisSonucu<VeterinerHekim>> GuncelleAsync(VeterinerHekim hekim, ClaimsPrincipal kullanici);
    Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici);

    Task<ServisSonucu<IReadOnlyList<HekimMusaitlik>>> MusaitlikleriGetirAsync(int veterinerHekimId);
    Task<ServisSonucu<HekimMusaitlik>> MusaitlikEkleAsync(
        int veterinerHekimId, HekimMusaitlik musaitlik, ClaimsPrincipal kullanici);
    Task<ServisSonucu> MusaitlikSilAsync(int musaitlikId, ClaimsPrincipal kullanici);
}
