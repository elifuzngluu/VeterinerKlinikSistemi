using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models;
using VeterinerKlinikSistemi.Models.Entities;

namespace VeterinerKlinikSistemi.Controllers;

/// <summary>
/// Oturum açma/kapatma ve erişim reddi sayfaları.
/// Şifre doğrulaması ASP.NET Core Identity ile yapılır; şifre kendi kodumuzla karşılaştırılmaz.
/// </summary>
public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    // GET: /Account/Login
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        // Giriş yapmış kullanıcı tekrar giriş formunu görmesin; rol değiştirmek için önce çıkış gerekir.
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    // POST: /Account/Login
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        // Sunucu tarafı doğrulama: istemci jQuery Validation atlansa bile eksik veri kabul edilmez.
        if (!ModelState.IsValid)
            return View(model);

        // Kullanıcı yokken de aynı mesajı veririz; hesabın varlığı dışarı sızdırılmaz.
        var kullanici = await _userManager.FindByEmailAsync(model.Email);
        if (kullanici is null)
            return GirisBasarisiz(model);

        var sonuc = await _signInManager.PasswordSignInAsync(
            kullanici, model.Password, model.RememberMe, lockoutOnFailure: false);

        if (!sonuc.Succeeded)
            return GirisBasarisiz(model);

        TempData["Basari"] = "Giriş başarılı. Hoş geldiniz.";

        // Open redirect engeli: yalnızca uygulama içi (yerel) URL'lere yönlendirme yapılır.
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        // Rol bazlı varsayılan panel: Admin yönetim, Veteriner randevu, Üye ana sayfa.
        var roller = await _userManager.GetRolesAsync(kullanici);
        if (roller.Contains(DbInitializer.AdminRole))
            return RedirectToAction("Index", "Klinik");
        if (roller.Contains(DbInitializer.VeterinerRole))
            return RedirectToAction("Index", "RandevuYonetim");

        return RedirectToAction("Index", "Home");
    }

    // POST: /Account/Logout
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        // CSRF ile tetiklenememesi için çıkış yalnızca antiforgery token'lı POST ile yapılır.
        await _signInManager.SignOutAsync();
        TempData["Basari"] = "Oturumunuz kapatıldı.";
        return RedirectToAction("Index", "Home");
    }

    // GET: /Account/AccessDenied
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    /// <summary>Hatalı girişte aynı mesajı hem formda hem TempData alert'inde gösterir.</summary>
    private IActionResult GirisBasarisiz(LoginViewModel model)
    {
        const string mesaj = "E-posta veya şifre hatalı.";
        ModelState.AddModelError(string.Empty, mesaj);
        TempData["Hata"] = mesaj;
        return View(model);
    }
}
