using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Services.Implementations;

/// <summary>
/// Hayvan kayıtlarının yönetimi. IDOR koruması iki katmanda uygulanır:
/// listelemede SQL Where ile filtre, tek kayıt işlemlerinde SahipKullaniciId karşılaştırması.
/// Admin ve Veteriner rollerine sahip kullanıcılar tüm kayıtları görebilir.
/// </summary>
public class EvcilHayvanService : IEvcilHayvanService
{
    private readonly ApplicationDbContext _db;

    public EvcilHayvanService(ApplicationDbContext db) => _db = db;

    public async Task<ServisSonucu<IReadOnlyList<EvcilHayvan>>> ListeleAsync(ClaimsPrincipal kullanici)
    {
        IQueryable<EvcilHayvan> sorgu = _db.EvcilHayvanlar.AsNoTracking().Include(e => e.Klinik);

        if (!YetkilendirmeYardimcisi.TamYetkiliMi(kullanici))
        {
            var kullaniciId = YetkilendirmeYardimcisi.KullaniciIdAl(kullanici);
            if (kullaniciId is null)
                return ServisSonucu<IReadOnlyList<EvcilHayvan>>.Hata(
                    "Oturum açmış kullanıcı bulunamadı.", ServisHataTuru.Yetkilendirme);

            // Filtre veritabanında uygulanır: tüm hayvanları çekip sonradan elemek
            // başka kullanıcıların verisinin belleğe sızmasına yol açabilir.
            sorgu = sorgu.Where(e => e.SahipKullaniciId == kullaniciId);
        }

        var hayvanlar = await sorgu.OrderBy(e => e.Ad).ToListAsync();
        return ServisSonucu<IReadOnlyList<EvcilHayvan>>.Basari(hayvanlar);
    }

    public async Task<ServisSonucu<EvcilHayvan>> DetayAsync(int id, ClaimsPrincipal kullanici)
    {
        var hayvan = await _db.EvcilHayvanlar.AsNoTracking()
            .Include(e => e.Klinik)
            .Include(e => e.AsiKayitlari)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (hayvan is null)
            return ServisSonucu<EvcilHayvan>.Hata("Evcil hayvan bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu<EvcilHayvan>(
            kullanici, hayvan.SahipKullaniciId, "Bu evcil hayvan");
        if (yetkiHata is not null)
            return yetkiHata;

        return ServisSonucu<EvcilHayvan>.Basari(hayvan);
    }

    public async Task<ServisSonucu<EvcilHayvan>> EkleAsync(EvcilHayvan evcilHayvan, ClaimsPrincipal kullanici)
    {
        var kullaniciId = YetkilendirmeYardimcisi.KullaniciIdAl(kullanici);
        if (kullaniciId is null)
            return ServisSonucu<EvcilHayvan>.Hata(
                "Oturum açmış kullanıcı bulunamadı.", ServisHataTuru.Yetkilendirme);

        // Sahip bilgisi oturumdan alınır: istemci başkasının Id'sini gönderse bile ezilir.
        evcilHayvan.SahipKullaniciId = kullaniciId;

        var dogrulamaHata = ServisDogrulama.HataMesaji(evcilHayvan);
        if (dogrulamaHata is not null)
            return ServisSonucu<EvcilHayvan>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        if (!await _db.Klinikler.AnyAsync(k => k.Id == evcilHayvan.KlinikId))
            return ServisSonucu<EvcilHayvan>.Hata("Seçilen klinik bulunamadı.", ServisHataTuru.Bulunamadi);

        evcilHayvan.Id = 0;
        _db.EvcilHayvanlar.Add(evcilHayvan);
        await _db.SaveChangesAsync();
        return ServisSonucu<EvcilHayvan>.Basari(evcilHayvan, "Evcil hayvan eklendi.");
    }

    public async Task<ServisSonucu<EvcilHayvan>> GuncelleAsync(EvcilHayvan evcilHayvan, ClaimsPrincipal kullanici)
    {
        var mevcut = await _db.EvcilHayvanlar.FindAsync(evcilHayvan.Id);
        if (mevcut is null)
            return ServisSonucu<EvcilHayvan>.Hata("Güncellenecek evcil hayvan bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu<EvcilHayvan>(
            kullanici, mevcut.SahipKullaniciId, "Bu evcil hayvan");
        if (yetkiHata is not null)
            return yetkiHata;

        // IDOR'un ikinci yüzü: sahip alanı güncelleme isteğiyle değiştirilemez.
        evcilHayvan.SahipKullaniciId = mevcut.SahipKullaniciId;

        var dogrulamaHata = ServisDogrulama.HataMesaji(evcilHayvan);
        if (dogrulamaHata is not null)
            return ServisSonucu<EvcilHayvan>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        if (!await _db.Klinikler.AnyAsync(k => k.Id == evcilHayvan.KlinikId))
            return ServisSonucu<EvcilHayvan>.Hata("Seçilen klinik bulunamadı.", ServisHataTuru.Bulunamadi);

        mevcut.Ad = evcilHayvan.Ad;
        mevcut.Tur = evcilHayvan.Tur;
        mevcut.Irk = evcilHayvan.Irk;
        mevcut.DogumTarihi = evcilHayvan.DogumTarihi;
        mevcut.Kilo = evcilHayvan.Kilo;
        mevcut.FotografYolu = evcilHayvan.FotografYolu;
        mevcut.KlinikId = evcilHayvan.KlinikId;
        await _db.SaveChangesAsync();
        return ServisSonucu<EvcilHayvan>.Basari(mevcut, "Evcil hayvan güncellendi.");
    }

    public async Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici)
    {
        var hayvan = await _db.EvcilHayvanlar.FindAsync(id);
        if (hayvan is null)
            return ServisSonucu.Hata("Silinecek evcil hayvan bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu(
            kullanici, hayvan.SahipKullaniciId, "Bu evcil hayvan");
        if (yetkiHata is not null)
            return yetkiHata;

        // Randevular Restrict ile korunur; geçmiş randevuların hayvan bilgisi kaybolmasın.
        if (await _db.Randevular.AnyAsync(r => r.EvcilHayvanId == id))
            return ServisSonucu.Hata(
                "Bu hayvana ait randevular var; hayvan silinemiyor.",
                ServisHataTuru.IsKurali);

        _db.EvcilHayvanlar.Remove(hayvan);
        await _db.SaveChangesAsync();
        return ServisSonucu.Basari("Evcil hayvan silindi.");
    }
}
