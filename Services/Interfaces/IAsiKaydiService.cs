using System.Security.Claims;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;

namespace VeterinerKlinikSistemi.Services.Interfaces;

/// <summary>
/// Aşı kayıtları hayvanın tıbbi dosyasının parçasıdır. Hayvan üzerinden
/// sahiplik (IDOR) doğrulaması yapılmadan kayıt döndürülmez veya değiştirilmez.
/// </summary>
public interface IAsiKaydiService
{
    Task<ServisSonucu<IReadOnlyList<AsiKaydi>>> HayvanaGoreListeleAsync(
        int evcilHayvanId, ClaimsPrincipal kullanici);
    Task<ServisSonucu<AsiKaydi>> DetayAsync(int id, ClaimsPrincipal kullanici);
    Task<ServisSonucu<AsiKaydi>> EkleAsync(AsiKaydi asiKaydi, ClaimsPrincipal kullanici);
    Task<ServisSonucu<AsiKaydi>> GuncelleAsync(AsiKaydi asiKaydi, ClaimsPrincipal kullanici);
    Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici);
}
