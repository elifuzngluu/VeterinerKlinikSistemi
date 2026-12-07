using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Services.Implementations;

/// <summary>
/// Hekimler ve haftalık müsaitlik kayıtları. Müsaitlik bilgisi randevu oluşturmanın
/// zorunlu girdisidir; pasif (AktifMi = false) kayıtlar randevuya izin vermez.
/// </summary>
public class VeterinerHekimService : IVeterinerHekimService
{
    private readonly ApplicationDbContext _db;

    public VeterinerHekimService(ApplicationDbContext db) => _db = db;

    public async Task<ServisSonucu<IReadOnlyList<VeterinerHekim>>> ListeleAsync()
    {
        var hekimler = await _db.VeterinerHekimler.AsNoTracking()
            .Include(v => v.Klinik)
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();
        return ServisSonucu<IReadOnlyList<VeterinerHekim>>.Basari(hekimler);
    }

    public async Task<ServisSonucu<IReadOnlyList<VeterinerHekim>>> KlinikeGoreListeleAsync(int klinikId)
    {
        var hekimler = await _db.VeterinerHekimler.AsNoTracking()
            // MCP/API yanıtlarında "Klinik" adı da döndüğü için ilişki burada da yüklenir;
            // aksi halde klinik filtresiyle çağrıldığında navigasyon alanı null kalırdı.
            .Include(v => v.Klinik)
            .Where(v => v.KlinikId == klinikId)
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();
        return ServisSonucu<IReadOnlyList<VeterinerHekim>>.Basari(hekimler);
    }

    public async Task<ServisSonucu<VeterinerHekim>> DetayAsync(int id)
    {
        var hekim = await _db.VeterinerHekimler.AsNoTracking()
            .Include(v => v.Musaitlikler)
            .FirstOrDefaultAsync(v => v.Id == id);

        return hekim is null
            ? ServisSonucu<VeterinerHekim>.Hata("Veteriner hekim bulunamadı.", ServisHataTuru.Bulunamadi)
            : ServisSonucu<VeterinerHekim>.Basari(hekim);
    }

    public async Task<ServisSonucu<VeterinerHekim>> EkleAsync(VeterinerHekim hekim, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu<VeterinerHekim>.Hata("Hekim ekleme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var dogrulamaHata = ServisDogrulama.HataMesaji(hekim);
        if (dogrulamaHata is not null)
            return ServisSonucu<VeterinerHekim>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        if (!await _db.Klinikler.AnyAsync(k => k.Id == hekim.KlinikId))
            return ServisSonucu<VeterinerHekim>.Hata("Seçilen klinik bulunamadı.", ServisHataTuru.Bulunamadi);

        hekim.Id = 0;
        _db.VeterinerHekimler.Add(hekim);
        await _db.SaveChangesAsync();
        return ServisSonucu<VeterinerHekim>.Basari(hekim, "Veteriner hekim eklendi.");
    }

    public async Task<ServisSonucu<VeterinerHekim>> GuncelleAsync(VeterinerHekim hekim, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu<VeterinerHekim>.Hata("Hekim güncelleme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var dogrulamaHata = ServisDogrulama.HataMesaji(hekim);
        if (dogrulamaHata is not null)
            return ServisSonucu<VeterinerHekim>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        var mevcut = await _db.VeterinerHekimler.FindAsync(hekim.Id);
        if (mevcut is null)
            return ServisSonucu<VeterinerHekim>.Hata("Güncellenecek hekim bulunamadı.", ServisHataTuru.Bulunamadi);

        // Klinik değişikliği geçmiş randevuların "hekim o klinikte çalışıyor mu" varsayımını
        // bozabileceği için yeni kliniğin varlığı doğrulanır (iş kuralı: kontrol serviste).
        if (!await _db.Klinikler.AnyAsync(k => k.Id == hekim.KlinikId))
            return ServisSonucu<VeterinerHekim>.Hata("Seçilen klinik bulunamadı.", ServisHataTuru.Bulunamadi);

        mevcut.AdSoyad = hekim.AdSoyad;
        mevcut.UzmanlikAlani = hekim.UzmanlikAlani;
        mevcut.Telefon = hekim.Telefon;
        mevcut.Eposta = hekim.Eposta;
        mevcut.KlinikId = hekim.KlinikId;
        await _db.SaveChangesAsync();
        return ServisSonucu<VeterinerHekim>.Basari(mevcut, "Veteriner hekim güncellendi.");
    }

    public async Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu.Hata("Hekim silme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var hekim = await _db.VeterinerHekimler.FindAsync(id);
        if (hekim is null)
            return ServisSonucu.Hata("Silinecek hekim bulunamadı.", ServisHataTuru.Bulunamadi);

        // Randevular Restrict ile korunur; müsaitlikler ise cascade ile silinir.
        if (await _db.Randevular.AnyAsync(r => r.VeterinerHekimId == id))
            return ServisSonucu.Hata(
                "Bu hekime ait randevular var; hekim silinemiyor.",
                ServisHataTuru.IsKurali);

        _db.VeterinerHekimler.Remove(hekim);
        await _db.SaveChangesAsync();
        return ServisSonucu.Basari("Veteriner hekim silindi.");
    }

    public async Task<ServisSonucu<IReadOnlyList<HekimMusaitlik>>> MusaitlikleriGetirAsync(int veterinerHekimId)
    {
        if (!await _db.VeterinerHekimler.AnyAsync(v => v.Id == veterinerHekimId))
            return ServisSonucu<IReadOnlyList<HekimMusaitlik>>.Hata(
                "Veteriner hekim bulunamadı.", ServisHataTuru.Bulunamadi);

        var musaitlikler = await _db.HekimMusaitlikler.AsNoTracking()
            .Where(m => m.VeterinerHekimId == veterinerHekimId)
            .OrderBy(m => m.Gun).ThenBy(m => m.BaslangicSaati)
            .ToListAsync();
        return ServisSonucu<IReadOnlyList<HekimMusaitlik>>.Basari(musaitlikler);
    }

    public async Task<ServisSonucu<HekimMusaitlik>> MusaitlikEkleAsync(
        int veterinerHekimId, HekimMusaitlik musaitlik, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu<HekimMusaitlik>.Hata(
                "Müsaitlik tanımlama yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        if (!Enum.IsDefined(musaitlik.Gun))
            return ServisSonucu<HekimMusaitlik>.Hata("Geçersiz gün bilgisi.", ServisHataTuru.Dogrulama);

        if (musaitlik.BaslangicSaati >= musaitlik.BitisSaati)
            return ServisSonucu<HekimMusaitlik>.Hata(
                "Başlangıç saati bitiş saatinden önce olmalıdır.", ServisHataTuru.Dogrulama);

        if (!await _db.VeterinerHekimler.AnyAsync(v => v.Id == veterinerHekimId))
            return ServisSonucu<HekimMusaitlik>.Hata(
                "Veteriner hekim bulunamadı.", ServisHataTuru.Bulunamadi);

        // Hekim Id'sini istemci değil metot parametresi (yetkili çağrı) belirler.
        musaitlik.Id = 0;
        musaitlik.VeterinerHekimId = veterinerHekimId;
        _db.HekimMusaitlikler.Add(musaitlik);
        await _db.SaveChangesAsync();
        return ServisSonucu<HekimMusaitlik>.Basari(musaitlik, "Müsaitlik kaydı eklendi.");
    }

    public async Task<ServisSonucu> MusaitlikSilAsync(int musaitlikId, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.AdminMi(kullanici))
            return ServisSonucu.Hata("Müsaitlik silme yetkisi yalnızca Admin'dedir.", ServisHataTuru.Yetkilendirme);

        var musaitlik = await _db.HekimMusaitlikler.FindAsync(musaitlikId);
        if (musaitlik is null)
            return ServisSonucu.Hata("Müsaitlik kaydı bulunamadı.", ServisHataTuru.Bulunamadi);

        _db.HekimMusaitlikler.Remove(musaitlik);
        await _db.SaveChangesAsync();
        return ServisSonucu.Basari("Müsaitlik kaydı silindi.");
    }
}
