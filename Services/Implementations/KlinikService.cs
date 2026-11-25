using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Services.Implementations;

/// <summary>
/// Klinik CRUD. Listeleme/detay herkese açık; yazma işlemleri Admin'e özeldir.
/// Yetki kontrolü controller'da değil burada yapılır; REST ve MCP aynı kuraldan kaçamaz.
/// </summary>
public class KlinikService : IKlinikService
{
    private readonly ApplicationDbContext _db;

    public KlinikService(ApplicationDbContext db) => _db = db;

    public async Task<ServisSonucu<IReadOnlyList<Klinik>>> ListeleAsync()
    {
        var klinikler = await _db.Klinikler.AsNoTracking().OrderBy(k => k.Ad).ToListAsync();
        return ServisSonucu<IReadOnlyList<Klinik>>.Basari(klinikler);
    }

    public async Task<ServisSonucu<Klinik>> DetayAsync(int id)
    {
        var klinik = await _db.Klinikler.AsNoTracking().FirstOrDefaultAsync(k => k.Id == id);

        return klinik is null
            ? ServisSonucu<Klinik>.Hata("Klinik bulunamadı.", ServisHataTuru.Bulunamadi)
            : ServisSonucu<Klinik>.Basari(klinik);
    }

    public async Task<ServisSonucu<Klinik>> EkleAsync(Klinik klinik, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu<Klinik>.Hata("Klinik ekleme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        // Sunucu tarafı validation: istemci validation'ı atlansa bile veri doğrulanır.
        var dogrulamaHata = ServisDogrulama.HataMesaji(klinik);
        if (dogrulamaHata is not null)
            return ServisSonucu<Klinik>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        klinik.Id = 0; // Id istemciden gelirse yeni kayıt olarak eklenmelidir.
        _db.Klinikler.Add(klinik);
        await _db.SaveChangesAsync();
        return ServisSonucu<Klinik>.Basari(klinik, "Klinik eklendi.");
    }

    public async Task<ServisSonucu<Klinik>> GuncelleAsync(Klinik klinik, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu<Klinik>.Hata("Klinik güncelleme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var dogrulamaHata = ServisDogrulama.HataMesaji(klinik);
        if (dogrulamaHata is not null)
            return ServisSonucu<Klinik>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        if (!await _db.Klinikler.AnyAsync(k => k.Id == klinik.Id))
            return ServisSonucu<Klinik>.Hata("Güncellenecek klinik bulunamadı.", ServisHataTuru.Bulunamadi);

        _db.Klinikler.Update(klinik);
        await _db.SaveChangesAsync();
        return ServisSonucu<Klinik>.Basari(klinik, "Klinik güncellendi.");
    }

    public async Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu.Hata("Klinik silme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var klinik = await _db.Klinikler.FindAsync(id);
        if (klinik is null)
            return ServisSonucu.Hata("Silinecek klinik bulunamadı.", ServisHataTuru.Bulunamadi);

        // FK'lar Restrict olduğu için bağlı kayıt varken DB exception fırlatır;
        // kullanıcıya anlamlı mesaj vermek için bağımlılığı servis kontrol eder.
        var bagliKayitVar =
            await _db.Hizmetler.AnyAsync(h => h.KlinikId == id) ||
            await _db.VeterinerHekimler.AnyAsync(v => v.KlinikId == id) ||
            await _db.EvcilHayvanlar.AnyAsync(e => e.KlinikId == id) ||
            await _db.Randevular.AnyAsync(r => r.KlinikId == id);

        if (bagliKayitVar)
            return ServisSonucu.Hata(
                "Bu kliniğe bağlı hizmet, hekim, hayvan veya randevu kayıtları var; klinik silinemiyor.",
                ServisHataTuru.IsKurali);

        _db.Klinikler.Remove(klinik);
        await _db.SaveChangesAsync();
        return ServisSonucu.Basari("Klinik silindi.");
    }
}
