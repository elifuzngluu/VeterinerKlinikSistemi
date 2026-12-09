using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace VeterinerKlinikSistemi.Infrastructure;

/// <summary>
/// Ondalık (decimal/double/float) alanları hem nokta hem virgül ile ayrıştırır.
/// Neden: tr-TR tarayıcı/istemci virgül (4,5) gönderirken bazı ortamlarda nokta (4.5) gelir;
/// tek kültüre bağlı bağlama yanlış çarpıma (45) veya doğrulama hatasına yol açabilir.
/// Bu binder, değerleri kültürden bağımsız normalize ederek veri bütünlüğünü korur.
/// </summary>
public sealed class OndalikModelBinder : IModelBinder
{
    private static readonly HashSet<Type> DesteklenenTipler =
    [
        typeof(decimal), typeof(decimal?),
        typeof(double), typeof(double?),
        typeof(float), typeof(float?)
    ];

    public static bool Destekler(Type tip) => DesteklenenTipler.Contains(tip);

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var valueProviderResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valueProviderResult == ValueProviderResult.None)
            return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueProviderResult);
        var hamDeger = valueProviderResult.FirstValue;

        // Boş değer: nullable ise null, değilse [Required] kendi mesajını üretsin.
        if (string.IsNullOrWhiteSpace(hamDeger))
        {
            if (Nullable.GetUnderlyingType(bindingContext.ModelType) is not null ||
                !bindingContext.ModelType.IsValueType)
            {
                bindingContext.Result = ModelBindingResult.Success(null);
            }

            return Task.CompletedTask;
        }

        // Binlik ayırıcıları (boşluk, NBSP, ince boşluk) temizle; ondalık ayırıcıyı noktaya normalize et.
        var temiz = hamDeger.Trim()
            .Replace(" ", string.Empty)
            .Replace("\u00A0", string.Empty)
            .Replace("\u202F", string.Empty);

        // Hem "4,5" hem "4.5" kabul edilir. Birden fazla ayırıcı varsa sonuncusu ondalık kabul edilir.
        var sonVirgul = temiz.LastIndexOf(',');
        var sonNokta = temiz.LastIndexOf('.');
        if (sonVirgul >= 0 && sonNokta >= 0)
        {
            // "1.234,56" veya "1,234.56" gibi binlik+ondalık karışımı: binlikleri sil, ondalığı noktaya çevir.
            if (sonVirgul > sonNokta)
                temiz = temiz.Replace(".", string.Empty).Replace(',', '.');
            else
                temiz = temiz.Replace(",", string.Empty);
        }
        else if (sonVirgul >= 0)
        {
            temiz = temiz.Replace(',', '.');
        }

        var hedefTip = Nullable.GetUnderlyingType(bindingContext.ModelType) ?? bindingContext.ModelType;

        try
        {
            object? donusturulen = hedefTip switch
            {
                Type t when t == typeof(decimal) => decimal.Parse(temiz, NumberStyles.Number, CultureInfo.InvariantCulture),
                Type t when t == typeof(double) => double.Parse(temiz, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture),
                Type t when t == typeof(float) => float.Parse(temiz, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture),
                _ => null
            };

            if (donusturulen is not null)
            {
                bindingContext.Result = ModelBindingResult.Success(donusturulen);
                return Task.CompletedTask;
            }
        }
        catch (FormatException)
        {
            // Aşağıda standart model hatası eklenir.
        }
        catch (OverflowException)
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Girilen sayı izin verilen aralığın dışında.");
            return Task.CompletedTask;
        }

        bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Geçerli bir sayı giriniz. Nokta veya virgül kullanabilirsiniz.");
        return Task.CompletedTask;
    }
}

/// <summary>
/// Ondalık model binder'ını ilgili tipler için MVC model binding boru hattına ekler.
/// </summary>
public sealed class OndalikModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return OndalikModelBinder.Destekler(context.Metadata.ModelType)
            ? new OndalikModelBinder()
            : null;
    }
}
