using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Services.Implementations;

/// <summary>
/// Hizmet tanımlarının yönetimi. Ücret ve sürenin güvenilir kaynağı bu kayıttır;
/// randevu servisi istemciden gelen değerleri değil buradaki değerleri kopyalar.
/// </summary>
public class HizmetService : IHizmetService
{
    private readonly ApplicationDbContext _db;

    public HizmetService(ApplicationDbContext db) => _db = db;

    public async Task<ServisSonucu<IReadOnlyList<Hizmet>>> ListeleAsync()
    {
        var hizmetler = await _db.Hizmetler.AsNoTracking()
            .Include(h => h.Klinik)
            .OrderBy(h => h.Ad)
            .ToListAsync();
        return ServisSonucu<IReadOnlyList<Hizmet>>.Basari(hizmetler);
    }

    public async Task<ServisSonucu<IReadOnlyList<Hizmet>>> KlinikeGoreListeleAsync(int klinikId)
    {
        var hizmetler = await _db.Hizmetler.AsNoTracking()
            .Where(h => h.KlinikId == klinikId)
            .OrderBy(h => h.Ad)
            .ToListAsync();
        return ServisSonucu<IReadOnlyList<Hizmet>>.Basari(hizmetler);
    }

    public async Task<ServisSonucu<Hizmet>> DetayAsync(int id)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == id);

        return hizmet is null
            ? ServisSonucu<Hizmet>.Hata("Hizmet bulunamadı.", ServisHataTuru.Bulunamadi)
            : ServisSonucu<Hizmet>.Basari(hizmet);
    }

    public async Task<ServisSonucu<Hizmet>> EkleAsync(Hizmet hizmet, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu<Hizmet>.Hata("Hizmet ekleme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var dogrulamaHata = ServisDogrulama.HataMesaji(hizmet);
        if (dogrulamaHata is not null)
            return ServisSonucu<Hizmet>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        if (!await _db.Klinikler.AnyAsync(k => k.Id == hizmet.KlinikId))
            return ServisSonucu<Hizmet>.Hata("Seçilen klinik bulunamadı.", ServisHataTuru.Bulunamadi);

        hizmet.Id = 0;
        _db.Hizmetler.Add(hizmet);
        await _db.SaveChangesAsync();
        return ServisSonucu<Hizmet>.Basari(hizmet, "Hizmet eklendi.");
    }

    public async Task<ServisSonucu<Hizmet>> GuncelleAsync(Hizmet hizmet, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu<Hizmet>.Hata("Hizmet güncelleme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var dogrulamaHata = ServisDogrulama.HataMesaji(hizmet);
        if (dogrulamaHata is not null)
            return ServisSonucu<Hizmet>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        var mevcut = await _db.Hizmetler.FindAsync(hizmet.Id);
        if (mevcut is null)
            return ServisSonucu<Hizmet>.Hata("Güncellenecek hizmet bulunamadı.", ServisHataTuru.Bulunamadi);

        if (!await _db.Klinikler.AnyAsync(k => k.Id == hizmet.KlinikId))
            return ServisSonucu<Hizmet>.Hata("Seçilen klinik bulunamadı.", ServisHataTuru.Bulunamadi);

        // Fiyat/süre değişikliği yeni randevulara uygulanır; geçmiş randevuların
        // kopyalanmış (snapshot) değerleri korunur.
        mevcut.Ad = hizmet.Ad;
        mevcut.Aciklama = hizmet.Aciklama;
        mevcut.Ucret = hizmet.Ucret;
        mevcut.SureDakika = hizmet.SureDakika;
        mevcut.KlinikId = hizmet.KlinikId;
        await _db.SaveChangesAsync();
        return ServisSonucu<Hizmet>.Basari(mevcut, "Hizmet güncellendi.");
    }

    public async Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu.Hata("Hizmet silme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var hizmet = await _db.Hizmetler.FindAsync(id);
        if (hizmet is null)
            return ServisSonucu.Hata("Silinecek hizmet bulunamadı.", ServisHataTuru.Bulunamadi);

        if (await _db.Randevular.AnyAsync(r => r.HizmetId == id))
            return ServisSonucu.Hata(
                "Bu hizmete ait randevular var; hizmet silinemiyor.",
                ServisHataTuru.IsKurali);

        _db.Hizmetler.Remove(hizmet);
        await _db.SaveChangesAsync();
        return ServisSonucu.Basari("Hizmet silindi.");
    }
}
