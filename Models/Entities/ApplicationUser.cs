using Microsoft.AspNetCore.Identity;

namespace VeterinerKlinikSistemi.Models.Entities;

/// <summary>
/// ASP.NET Core Identity kullanıcısı. Admin / Veteriner / Üye rollerinden birine atanır.
/// Hayvan ve randevu kayıtları bu kullanıcının Id değeriyle eşleştirilir; dolayısıyla
/// IDOR korumasının merkezindedir. Identity'nin varsayılan alanları değiştirilmez.
/// Rol atamaları DbInitializer'da, yetkilendirme ise [Authorize(Roles = ...)] ile yapılır.
/// </summary>
public class ApplicationUser : IdentityUser
{
}
