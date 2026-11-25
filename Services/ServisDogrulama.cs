using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinikSistemi.Services;

/// <summary>
/// DataAnnotations kurallarını sunucu tarafında da çalıştırır. İstemci tarafındaki
/// jQuery Validation atlansa bile (REST/MCP çağrısı) servis geçersiz veriyi kabul etmez.
/// </summary>
internal static class ServisDogrulama
{
    internal static string? HataMesaji<T>(T model) where T : class
    {
        ArgumentNullException.ThrowIfNull(model);

        var hatalar = new List<ValidationResult>();
        var gecerli = Validator.TryValidateObject(
            model,
            new ValidationContext(model),
            hatalar,
            validateAllProperties: true);

        if (gecerli)
            return null;

        return string.Join(" ", hatalar
            .Select(h => h.ErrorMessage)
            .Where(m => !string.IsNullOrWhiteSpace(m)));
    }
}
