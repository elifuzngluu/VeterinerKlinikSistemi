using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.DTOs;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Services.Implementations;

/// <summary>
/// Randevu iş kurallarının tek uygulama noktası. MVC, REST API ve MCP aynı servisi
/// çağırır; böylece çakışma/müsaitlik/fiyat kuralları hiçbir kanaldan atlanamaz.
/// </summary>
public class RandevuService : IRandevuService
{
    private readonly ApplicationDbContext _db;

    public RandevuService(ApplicationDbContext db) => _db = db;

    /// <summary>
    /// Müsaitlik kayıtları kliniğin yerel saatiyle (Europe/Istanbul) tutulur; randevu
    /// UTC anı olarak gelir. Karşılaştırmadan önce UTC → klinik saati dönüşümü şarttır.
    /// Ortamda IANA kaydı yoksa sunucu yerel saatine güvenli düşüş yapılır.
    /// </summary>
    private static TimeZoneInfo KlinikSaatDilimi()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Local;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Local;
        }
    }

    public async Task<ServisSonucu<IReadOnlyList<Randevu>>> ListeleAsync(ClaimsPrincipal kullanici)
    {
        IQueryable<Randevu> sorgu = _db.Randevular.AsNoTracking()
            .Include(r => r.Klinik)
            .Include(r => r.EvcilHayvan)
            .Include(r => r.VeterinerHekim)
            .Include(r => r.Hizmet);

        if (!YetkilendirmeYardimcisi.TamYetkiliMi(kullanici))
        {
            var kullaniciId = YetkilendirmeYardimcisi.KullaniciIdAl(kullanici);
            if (kullaniciId is null)
                return ServisSonucu<IReadOnlyList<Randevu>>.Hata(
                    "Oturum açmış kullanıcı bulunamadı.", ServisHataTuru.Yetkilendirme);

            // IDOR: Üye yalnızca kendi randevularını görür; filtre SQL'de uygulanır.
            sorgu = sorgu.Where(r => r.SahipKullaniciId == kullaniciId);
        }

        var randevular = await sorgu.OrderBy(r => r.BaslangicZamaniUtc).ToListAsync();
        return ServisSonucu<IReadOnlyList<Randevu>>.Basari(randevular);
    }

    public async Task<ServisSonucu<Randevu>> DetayAsync(int id, ClaimsPrincipal kullanici)
    {
        var randevu = await _db.Randevular.AsNoTracking()
            .Include(r => r.Klinik)
            .Include(r => r.EvcilHayvan)
            .Include(r => r.VeterinerHekim)
            .Include(r => r.Hizmet)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (randevu is null)
            return ServisSonucu<Randevu>.Hata("Randevu bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu<Randevu>(
            kullanici, randevu.SahipKullaniciId, "Bu randevu");
        if (yetkiHata is not null)
            return yetkiHata;

        return ServisSonucu<Randevu>.Basari(randevu);
    }

    public async Task<ServisSonucu<Randevu>> OlusturAsync(
        RandevuOlusturmaDto dto, ClaimsPrincipal kullanici)
    {
        var kullaniciId = YetkilendirmeYardimcisi.KullaniciIdAl(kullanici);
        if (kullaniciId is null)
            return ServisSonucu<Randevu>.Hata(
                "Oturum açmış kullanıcı bulunamadı.", ServisHataTuru.Yetkilendirme);

        var dogrulamaHata = ServisDogrulama.HataMesaji(dto);
        if (dogrulamaHata is not null)
            return ServisSonucu<Randevu>.Hata(dogrulamaHata, ServisHataTuru.Dogrulama);

        if (dto.BaslangicZamaniUtc == default)
            return ServisSonucu<Randevu>.Hata(
                "Geçerli bir randevu tarihi ve saati seçiniz.", ServisHataTuru.Dogrulama);

        var (kuralHata, hizmet) = await KurallariKontrolEtAsync(
            dto.KlinikId, dto.EvcilHayvanId, dto.VeterinerHekimId, dto.HizmetId,
            dto.BaslangicZamaniUtc, kullanici);

        if (kuralHata is not null)
            return HatayaCevir<Randevu>(kuralHata);

        var randevu = new Randevu
        {
            KlinikId = dto.KlinikId,
            EvcilHayvanId = dto.EvcilHayvanId,
            VeterinerHekimId = dto.VeterinerHekimId,
            HizmetId = dto.HizmetId,
            BaslangicZamaniUtc = dto.BaslangicZamaniUtc,

            // İş kuralı: süre ve ücret istemciden değil, seçilen Hizmet kaydından alınır.
            SureDakika = hizmet!.SureDakika,
            Ucret = hizmet.Ucret,

            Durum = RandevuDurumu.Bekliyor, // Durum da istemci tarafından belirlenemez.
            SahipKullaniciId = kullaniciId   // Sahip oturumdan gelir; URL/JSON güvenilmez.
        };

        _db.Randevular.Add(randevu);
        await _db.SaveChangesAsync();
        return ServisSonucu<Randevu>.Basari(randevu, "Randevu oluşturuldu.");
    }

    public async Task<ServisSonucu<Randevu>> GuncelleAsync(Randevu randevu, ClaimsPrincipal kullanici)
    {
        var mevcut = await _db.Randevular.FindAsync(randevu.Id);
        if (mevcut is null)
            return ServisSonucu<Randevu>.Hata("Güncellenecek randevu bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu<Randevu>(
            kullanici, mevcut.SahipKullaniciId, "Bu randevu");
        if (yetkiHata is not null)
            return yetkiHata;

        // Güncellemede de aynı kurallar uygulanır; çakışma sorgusunda kendi Id'si dışlanır.
        var (kuralHata, hizmet) = await KurallariKontrolEtAsync(
            randevu.KlinikId, randevu.EvcilHayvanId, randevu.VeterinerHekimId, randevu.HizmetId,
            randevu.BaslangicZamaniUtc, kullanici, haricTutulanId: mevcut.Id);

        if (kuralHata is not null)
            return HatayaCevir<Randevu>(kuralHata);

        // Hizmet değişmediyse geçmiş fiyat/süre snapshot'ı korunur; değiştiyse yeni
        // hizmetin kayıtlı değerleri kopyalanır. İstemci alanları asla okunmaz.
        if (mevcut.HizmetId != randevu.HizmetId)
        {
            mevcut.SureDakika = hizmet!.SureDakika;
            mevcut.Ucret = hizmet.Ucret;
        }

        mevcut.KlinikId = randevu.KlinikId;
        mevcut.EvcilHayvanId = randevu.EvcilHayvanId;
        mevcut.VeterinerHekimId = randevu.VeterinerHekimId;
        mevcut.HizmetId = randevu.HizmetId;
        mevcut.BaslangicZamaniUtc = randevu.BaslangicZamaniUtc;

        // Tıbbi not yalnızca hekim/Admin tarafından yazılabilir; Üye kendi randevusunu
        // güncellese bile hekim notunu değiştiremez.
        if (YetkilendirmeYardimcisi.TamYetkiliMi(kullanici))
            mevcut.MuayeneNotu = randevu.MuayeneNotu;

        // Durum değişimi yetkili onay işlemidir; burada istemci değeri dikkate alınmaz.
        await _db.SaveChangesAsync();
        return ServisSonucu<Randevu>.Basari(mevcut, "Randevu güncellendi.");
    }

    public async Task<ServisSonucu<Randevu>> DurumGuncelleAsync(
        int id, RandevuDurumu durum, ClaimsPrincipal kullanici)
    {
        if (!YetkilendirmeYardimcisi.TamYetkiliMi(kullanici))
            return ServisSonucu<Randevu>.Hata(
                "Randevu durumu yalnızca Admin veya Veteriner tarafından değiştirilebilir.",
                ServisHataTuru.Yetkilendirme);

        if (!Enum.IsDefined(durum))
            return ServisSonucu<Randevu>.Hata("Geçersiz randevu durumu.", ServisHataTuru.Dogrulama);

        var randevu = await _db.Randevular.FindAsync(id);
        if (randevu is null)
            return ServisSonucu<Randevu>.Hata("Randevu bulunamadı.", ServisHataTuru.Bulunamadi);

        // Reddedilen randevular çakışma kontrolüne girmediği için takvimi serbest bırakır.
        randevu.Durum = durum;
        await _db.SaveChangesAsync();
        return ServisSonucu<Randevu>.Basari(randevu, "Randevu durumu güncellendi.");
    }

    public async Task<ServisSonucu> SilAsync(int id, ClaimsPrincipal kullanici)
    {
        var randevu = await _db.Randevular.FindAsync(id);
        if (randevu is null)
            return ServisSonucu.Hata("Silinecek randevu bulunamadı.", ServisHataTuru.Bulunamadi);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu(
            kullanici, randevu.SahipKullaniciId, "Bu randevu");
        if (yetkiHata is not null)
            return yetkiHata;

        _db.Randevular.Remove(randevu);
        await _db.SaveChangesAsync();
        return ServisSonucu.Basari("Randevu silindi.");
    }

    /// <summary>
    /// Oluşturma ve güncellemenin ortak kural zinciri. Sıra önemlidir: önce sahiplik
    /// (IDOR), sonra klinik/hekim uyumu, müsaitlik ve en son çakışma kontrolü yapılır.
    /// Dönen Hizmet, süre/ücretin güvenilir kaynağı olarak kullanılır.
    /// </summary>
    private async Task<(ServisSonucu? Hata, Hizmet? Hizmet)> KurallariKontrolEtAsync(
        int klinikId, int evcilHayvanId, int veterinerHekimId, int hizmetId,
        DateTimeOffset baslangic, ClaimsPrincipal kullanici, int haricTutulanId = 0)
    {
        // IDOR: başkasına ait hayvan için randevu oluşturulamaz/güncellenemez.
        var hayvan = await _db.EvcilHayvanlar.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == evcilHayvanId);
        if (hayvan is null)
            return (ServisSonucu.Hata("Evcil hayvan bulunamadı.", ServisHataTuru.Bulunamadi), null);

        var yetkiHata = YetkilendirmeYardimcisi.SahipKontrolu(
            kullanici, hayvan.SahipKullaniciId, "Bu evcil hayvan");
        if (yetkiHata is not null)
            return (yetkiHata, null);

        if (hayvan.KlinikId != klinikId)
            return (ServisSonucu.Hata("Evcil hayvan bu kliniğe kayıtlı değil.", ServisHataTuru.IsKurali), null);

        // Kural 1: hekim, seçilen klinikte çalışıyor mu? Hekim başka kliniğe aitse
        // randevu kaydı iki farklı kliniği birbirine bağlar ve veri tutarsız olur.
        var hekim = await _db.VeterinerHekimler.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == veterinerHekimId);
        if (hekim is null)
            return (ServisSonucu.Hata("Seçilen veteriner hekim bulunamadı.", ServisHataTuru.Bulunamadi), null);

        if (hekim.KlinikId != klinikId)
            return (ServisSonucu.Hata(
                "Seçilen veteriner hekim bu klinikte çalışmıyor.", ServisHataTuru.IsKurali), null);

        // Kural 4'ün kaynağı: ücret ve süre yalnızca Hizmet kaydından okunur.
        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null)
            return (ServisSonucu.Hata("Seçilen hizmet bulunamadı.", ServisHataTuru.Bulunamadi), null);

        if (hizmet.KlinikId != klinikId)
            return (ServisSonucu.Hata("Seçilen hizmet bu kliniğe ait değil.", ServisHataTuru.IsKurali), null);

        if (hizmet.SureDakika <= 0)
            return (ServisSonucu.Hata(
                "Seçilen hizmet için geçerli bir süre tanımlanmamış.", ServisHataTuru.IsKurali), null);

        var bitis = baslangic.AddMinutes(hizmet.SureDakika);
        var saatDilimi = KlinikSaatDilimi();
        var yerelBaslangic = TimeZoneInfo.ConvertTime(baslangic, saatDilimi);
        var yerelBitis = TimeZoneInfo.ConvertTime(bitis, saatDilimi);

        // Müsaitlik haftalık ve gün bazlı tutulduğu için randevunun aynı gün içinde
        // bitmesi gerekir; gece yarısını aşan randevu tek bir mesai aralığına sığmaz.
        if (yerelBaslangic.Date != yerelBitis.Date)
            return (ServisSonucu.Hata(
                "Randevu aynı gün içinde tamamlanmalıdır.", ServisHataTuru.IsKurali), null);

        // Kural 2: o gün (DayOfWeek) ve o saat aralığında aktif mesai var mı?
        // Aralık tamamen mesai içinde olmalıdır: başlangıç mesaiden önce veya bitiş
        // mesaiden sonra ise randevu verilmez.
        var musaitlikler = await _db.HekimMusaitlikler.AsNoTracking()
            .Where(m => m.VeterinerHekimId == hekim.Id
                     && m.Gun == yerelBaslangic.DayOfWeek
                     && m.AktifMi)
            .ToListAsync();

        var baslangicSaati = TimeOnly.FromDateTime(yerelBaslangic.DateTime);
        var bitisSaati = TimeOnly.FromDateTime(yerelBitis.DateTime);
        var mesaiVar = musaitlikler.Any(m =>
            m.BaslangicSaati <= baslangicSaati && m.BitisSaati >= bitisSaati);

        if (!mesaiVar)
            return (ServisSonucu.Hata(
                $"Seçilen hekimin {yerelBaslangic:dd.MM.yyyy HH:mm} - {yerelBitis:HH:mm} saatleri arasında aktif mesaisi yok.",
                ServisHataTuru.IsKurali), null);

        // Kural 3: çakışma kontrolü (yarı açık aralık [başlangıç, bitiş)).
        // İki aralık ancak MEVCUT_BAŞ < YENİ_BİTİŞ ve YENİ_BAŞ < MEVCUT_BİTİŞ ise çakışır.
        // Eşitlikte çakışma yoktur: 10:00 biten randevu ile 10:00 başlayan randevu ardışıktır.
        // Reddedilmiş randevular takvimi bloke etmez; güncellemede kendi kaydı dışlanır.
        var adaylar = await _db.Randevular.AsNoTracking()
            .Where(r => r.VeterinerHekimId == hekim.Id
                     && r.Durum != RandevuDurumu.Reddedildi
                     && r.Id != haricTutulanId
                     && r.BaslangicZamaniUtc < bitis.AddDays(1)
                     && r.BaslangicZamaniUtc > baslangic.AddDays(-1))
            .Select(r => new { r.Id, r.BaslangicZamaniUtc, r.SureDakika })
            .ToListAsync();

        var cakisan = adaylar.FirstOrDefault(r =>
            r.BaslangicZamaniUtc < bitis &&
            baslangic < r.BaslangicZamaniUtc.AddMinutes(r.SureDakika));

        if (cakisan is not null)
        {
            var cakisanSaat = TimeZoneInfo.ConvertTime(cakisan.BaslangicZamaniUtc, saatDilimi)
                .ToString("HH:mm");
            return (ServisSonucu.Hata(
                $"Seçilen hekim {cakisanSaat} başlangıçlı mevcut randevuyla çakışıyor. Lütfen farklı bir saat seçiniz.",
                ServisHataTuru.IsKurali), null);
        }

        // Not: eşzamanlı iki istekte kontrol ile INSERT arasında yarış olabilir.
        // Üretimde bu servis serializable transaction veya DB exclusion constraint ile
        // desteklenmelidir; ödev kapsamında tek istek akışı doğrulanmıştır.
        return (null, hizmet);
    }

    private static ServisSonucu<T> HatayaCevir<T>(ServisSonucu hata) =>
        ServisSonucu<T>.Hata(hata.Mesaj ?? "İşlem gerçekleştirilemedi.", hata.HataTuru);
}
