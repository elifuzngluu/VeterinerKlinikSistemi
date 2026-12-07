using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Models;

/// <summary>
/// Üye kayıt formunun ViewModel'i. Identity kullanıcı varlığı doğrudan forma
/// bağlanmaz; istemci yalnızca kayıt için gerekli alanları gönderir (overposting engeli).
/// </summary>
public class RegisterViewModel
{
    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = string.Empty;

    // Program.cs'deki Identity Password seçenekleriyle birebir aynı: RequiredLength = 3,
    // RequireLowercase = true; rakam/büyük harf/özel karakter istenmez.
    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az 3, en fazla 100 karakter olabilir.")]
    // İstemci tarafındaki jQuery Unobtrusive doğrulaması regex'in tüm değeri kaplamasını ister.
    // Bu yüzden desen "tüm şifre boyunca en az bir küçük harf" olacak şekilde yazılır; sadece
    // "[a-z]" yazılsaydı istemci yalnızca tek karakterlik şifreleri kabul ederdi.
    [RegularExpression(@"^[\s\S]*[a-z][\s\S]*$", ErrorMessage = "Şifre en az bir küçük harf içermelidir.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Password { get; set; } = string.Empty;

    // Şifre tekrarı Identity'ye gönderilmez; yalnızca Password ile eşitliği doğrulanır.
    // İki değer eşit olduğu için Password'ün min. uzunluk/küçük harf kuralları burada da geçerlidir.
    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
    [Compare(nameof(Password), ErrorMessage = "Şifreler eşleşmiyor.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre Tekrarı")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
