using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Services.Implementations;

/// <summary>
/// Aşı kayıtları. Aşı doğrudan sahip değil hayvan üzerinden yetkilendirilir:
/// hayvan başkasına aitse kayıt listelenemez, okunamaz veya değiştirilemez.
/// </summary>
public class AsiKaydiService : IAsiKaydiService
{
    private readonly ApplicationDbContext _db;

    public AsiKaydiService(ApplicationDbContext db) => _db = db;

    /// <summary>Hayvanın sahipliğini tek noktada doğrular; IDOR kontrolünü tekrar kullanır.</summary>
    private async Task<ServisSonucu<T>?> HayvanYetkisiKontrolEtAsync<T>(
        int evcilHayvanId, ClaimsPrincipal kullanici)
    {
        var hayvan = await _db.EvcilHayvanlar.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == evcilHayvanId);

        if (hayvan is null)
            return ServisSonucu<T>.Hata("Evcil hayvan bulunamadı.", ServisHataTuru.Bulunamadi);

        return YetkilendirmeYardimcisi.SahipKontrolu<T>(kullanici, hayvan.SahipKullaniciId, "Bu evcil hayvan");
    }

    public async Task<ServisSonucu<IReadOnlyList<AsiKaydi>>> HayvanaGoreListeleAsync(
        int evcilHayvanId, ClaimsPrincipal kullanici)
    {
        var yetkiHata = await HayvanYetkisiKontrolEtAsync<IReadOnlyList<AsiKaydi>>(evcilHayvanId, kullanici);
        if (yetkiHata is not null)
            return yetkiHata;

        var kayitlar = await _db.AsiKayitlari.AsNoTracking()
            .Where(a => a.EvcilHayvanId == evcilHayvanId)
            .OrderByDescending(a => a.YapildigiTarih)
            .ToListAsync();
        return ServisSonucu<IReadOnlyList<AsiKaydi>>.Basari(kayitlar);
    }

    public async Task<ServisSonucu<AsiKaydi>> DetayAsync(int id, ClaimsPrincipal kullanici)
    {
        var asi = await _db.AsiKayitlari.AsNoTracking()
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (asi?.EvcilHayvan is null)
            return ServisSonucu<AsiKaydi>.Hata("Aşı kaydı bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu<AsiKaydi>(
            kullanici, asi.EvcilHayvan.SahipKullaniciId, "Bu aşı kaydı");
        if (yetkiHata is not null)
            return yetkiHata;

        return ServisSonucu<AsiKaydi>.Basari(asi);
    }

    public async Task<ServisSonucu<AsiKaydi>> EkleAsync(AsiKaydi asiKaydi, ClaimsPrincipal kullanici)
    {
        var yetkiHata = await HayvanYetkisiKontrolEtAsync<AsiKaydi>(asiKaydi.EvcilHayvanId, kullanici);
        if (yetkiHata is not null)
            return yetkiHata;

        var dogrulamaHata = ServisDogrulama.HataMesaji(asiKaydi);
        if (dogrulamaHata is not null)
            return ServisSonucu<AsiKaydi>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        // İş kuralı: sonraki doz, aşının yapıldığı tarihten önce olamaz.
        if (asiKaydi.SonrakiDozTarihi < asiKaydi.YapildigiTarih)
            return ServisSonucu<AsiKaydi>.Hata(
                "Sonraki doz tarihi, yapıldığı tarihten önce olamaz.", ServisHataTuru.Dogrulama);

        asiKaydi.Id = 0;
        asiKaydi.EvcilHayvan = null; // İstemciden gelen navigation nesnesi kayda yazılmaz.
        _db.AsiKayitlari.Add(asiKaydi);
        await _db.SaveChangesAsync();
        return ServisSonucu<AsiKaydi>.Basari(asiKaydi, "Aşı kaydı eklendi.");
    }

    public async Task<ServisSonucu<AsiKaydi>> GuncelleAsync(AsiKaydi asiKaydi, ClaimsPrincipal kullanici)
    {
        var mevcut = await _db.AsiKayitlari
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == asiKaydi.Id);

        if (mevcut?.EvcilHayvan is null)
            return ServisSonucu<AsiKaydi>.Hata("Güncellenecek aşı kaydı bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu<AsiKaydi>(
            kullanici, mevcut.EvcilHayvan.SahipKullaniciId, "Bu aşı kaydı");
        if (yetkiHata is not null)
            return yetkiHata;

        var dogrulamaHata = ServisDogrulama.HataMesaji(asiKaydi);
        if (dogrulamaHata is not null)
            return ServisSonucu<AsiKaydi>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        if (asiKaydi.SonrakiDozTarihi < asiKaydi.YapildigiTarih)
            return ServisSonucu<AsiKaydi>.Hata(
                "Sonraki doz tarihi, yapıldığı tarihten önce olamaz.", ServisHataTuru.Dogrulama);

        // Hayvan değiştiriliyorsa hedef hayvanın da aynı kullanıcıya ait olduğunu doğrula.
        if (asiKaydi.EvcilHayvanId != mevcut.EvcilHayvanId)
        {
            var yeniHayvanHata = await HayvanYetkisiKontrolEtAsync<AsiKaydi>(asiKaydi.EvcilHayvanId, kullanici);
            if (yeniHayvanHata is not null)
                return yeniHayvanHata;
        }

        mevcut.EvcilHayvanId = asiKaydi.EvcilHayvanId;
        mevcut.AsiAdi = asiKaydi.AsiAdi;
        mevcut.YapildigiTarih = asiKaydi.YapildigiTarih;
        mevcut.SonrakiDozTarihi = asiKaydi.SonrakiDozTarihi;
        mevcut.Not = asiKaydi.Not;
        await _db.SaveChangesAsync();
        return ServisSonucu<AsiKaydi>.Basari(mevcut, "Aşı kaydı güncellendi.");
    }

    public async Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici)
    {
        var asi = await _db.AsiKayitlari
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (asi?.EvcilHayvan is null)
            return ServisSonucu.Hata("Silinecek aşı kaydı bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu(
            kullanici, asi.EvcilHayvan.SahipKullaniciId, "Bu aşı kaydı");
        if (yetkiHata is not null)
            return yetkiHata;

        _db.AsiKayitlari.Remove(asi);
        await _db.SaveChangesAsync();
        return ServisSonucu.Basari("Aşı kaydı silindi.");
    }
}
