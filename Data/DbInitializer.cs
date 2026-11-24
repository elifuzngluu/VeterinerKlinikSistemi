using Microsoft.AspNetCore.Identity;
using VeterinerKlinikSistemi.Models.Entities;

namespace VeterinerKlinikSistemi.Data;

/// <summary>
/// Uygulama açılırken üç rolü ve ödevde belirtilen başlangıç Admin hesabını oluşturur.
/// Idempotent olduğu için her açılışta çağrılabilir: var olan rol/kullanıcı tekrar eklenmez.
/// </summary>
public static class DbInitializer
{
    // Rol adları tek kaynak: sonraki günlerdeki [Authorize(Roles = ...)] denetimleri de bunları kullanır.
    public const string AdminRole = "Admin";
    public const string VeterinerRole = "Veteriner";
    public const string UyeRole = "Üye";

    // Ödevin başlangıç hesabı; üretimde Seed:AdminEmail / Seed:AdminPassword ile ezilebilir.
    // Veritabanı şifresi ve API anahtarları gibi değerler appsettings.json'a yazılmaz;
    // buradaki demo şifresi yalnızca ödevin ilk giriş hesabıdır, user-secrets ile değiştirilebilir.
    private const string VarsayilanAdminEposta = "b251210379@sakarya.edu.tr";
    private const string VarsayilanAdminSifre = "sau";

    /// <summary>
    /// Rolleri ve Admin kullanıcısını eksikse oluşturur; mevcut kayıtları değiştirmez.
    /// </summary>
    public static async Task SeedIdentityAsync(this IServiceProvider services)
    {
        // UserManager/RoleManager scoped servislerdir; root provider'dan doğrudan çözümlenemez.
        using var scope = services.CreateScope();
        var scopedServices = scope.ServiceProvider;

        var roleManager = scopedServices.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scopedServices.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scopedServices.GetRequiredService<IConfiguration>();

        // Roller idempotent olarak oluşturulur; üç rol de yetkilendirme kurallarının temelidir.
        foreach (var rolAdi in new[] { AdminRole, VeterinerRole, UyeRole })
        {
            if (await roleManager.RoleExistsAsync(rolAdi))
                continue;

            var rolSonucu = await roleManager.CreateAsync(new IdentityRole(rolAdi));
            if (!rolSonucu.Succeeded)
                throw new InvalidOperationException($"Rol oluşturulamadı ({rolAdi}): {HataMesajlari(rolSonucu)}");
        }

        // Ödev değerleri varsayılandır; ortam/user-secrets ile farklı bir Admin tanımlanabilir.
        var adminEposta = configuration["Seed:AdminEmail"] ?? VarsayilanAdminEposta;
        var adminSifre = configuration["Seed:AdminPassword"] ?? VarsayilanAdminSifre;

        if (string.IsNullOrWhiteSpace(adminEposta))
            throw new InvalidOperationException("'Seed:AdminEmail' yapılandırılmamış.");

        if (string.IsNullOrWhiteSpace(adminSifre))
            throw new InvalidOperationException(
                "'Seed:AdminPassword' yapılandırılmamış. " +
                "dotnet user-secrets set \"Seed:AdminPassword\" \"...\" ile tanımlayın.");

        var admin = await userManager.FindByEmailAsync(adminEposta);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEposta,
                Email = adminEposta,
                // Seed admin ilk açılışta giriş yapabilsin; normal üyelerde e-posta doğrulaması gerekir.
                EmailConfirmed = true
            };

            // Program.cs'teki PasswordOptions "sau" şifresini kabul edecek şekilde ayarlıdır.
            var kullaniciSonucu = await userManager.CreateAsync(admin, adminSifre);
            if (!kullaniciSonucu.Succeeded)
                throw new InvalidOperationException($"Admin kullanıcısı oluşturulamadı: {HataMesajlari(kullaniciSonucu)}");
        }

        // Idempotent rol ataması: kullanıcı zaten Admin ise tekrar ekleme yapılmaz.
        if (!await userManager.IsInRoleAsync(admin, AdminRole))
        {
            var rolAtamaSonucu = await userManager.AddToRoleAsync(admin, AdminRole);
            if (!rolAtamaSonucu.Succeeded)
                throw new InvalidOperationException($"Admin rolü atanamadı: {HataMesajlari(rolAtamaSonucu)}");
        }
    }

    private static string HataMesajlari(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(e => e.Description));
}
