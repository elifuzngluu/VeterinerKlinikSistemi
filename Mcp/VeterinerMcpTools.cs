using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;
using VeterinerKlinikSistemi.Models;
using VeterinerKlinikSistemi.Models.DTOs;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Interfaces;

namespace VeterinerKlinikSistemi.Mcp;

/// <summary>
/// MCP (Model Context Protocol) araçlarının tek giriş noktası.
///
/// Mimari kararı: Bu sınıf DbContext'e hiç dokunmaz. Tüm işlemler mevcut servis
/// arayüzleri üzerinden yapılır; böylece MVC, REST API ve MCP aynı iş kurallarını
/// (çakışma, müsaitlik, IDOR, fiyat/süre kopyalama) paylaşır. Bir MCP çağrısı,
/// REST uç noktasına göre daha az kural uygulayamaz.
///
/// Yetkilendirme: SDK, tool metotlarına <see cref="ClaimsPrincipal"/> parametresini
/// otomatik olarak HTTP isteğindeki kullanıcıdan bağlar. Böylece kullanıcı kimliği
/// JSON parametresinden değil, güvenilir oturumdan okunur (IDOR koruması).
/// </summary>
[McpServerToolType]
public sealed class VeterinerMcpTools
{
    private readonly IKlinikService _klinikService;
    private readonly IHizmetService _hizmetService;
    private readonly IVeterinerHekimService _veterinerHekimService;
    private readonly IEvcilHayvanService _evcilHayvanService;
    private readonly IRandevuService _randevuService;

    public VeterinerMcpTools(
        IKlinikService klinikService,
        IHizmetService hizmetService,
        IVeterinerHekimService veterinerHekimService,
        IEvcilHayvanService evcilHayvanService,
        IRandevuService randevuService)
    {
        _klinikService = klinikService;
        _hizmetService = hizmetService;
        _veterinerHekimService = veterinerHekimService;
        _evcilHayvanService = evcilHayvanService;
        _randevuService = randevuService;
    }

    // ---------------------------------------------------------------------
    // 1) KlinikleriListele
    // ---------------------------------------------------------------------

    [McpServerTool(Name = "KlinikleriListele")]
    [Description("Sistemdeki tüm klinikleri adres/iletişim bilgileriyle ve her kliniğe tanımlı hizmetlerle birlikte listeler. Randevu oluşturmadan önce klinik, hizmet ve hekim kimliklerini keşfetmek için kullanılır.")]
    public async Task<object> KlinikleriListele()
    {
        var klinikSonuc = await _klinikService.ListeleAsync();
        if (!klinikSonuc.Basarili || klinikSonuc.Veri is not { } klinikler)
            return Hata(klinikSonuc.Mesaj ?? "Klinikler listelenemedi.");

        var hizmetSonuc = await _hizmetService.ListeleAsync();
        if (!hizmetSonuc.Basarili || hizmetSonuc.Veri is not { } hizmetler)
            return Hata(hizmetSonuc.Mesaj ?? "Hizmetler listelenemedi.");

        // Hizmetleri klinik Id'sine göre gruplayarak tek yanıtta birleştiriyoruz.
        // Böylece istemci her klinik için ayrı ayrı hizmet çağrısı yapmak zorunda kalmaz.
        var liste = klinikler.Select(k => new
        {
            k.Id,
            k.Ad,
            k.Adres,
            k.Telefon,
            k.Eposta,
            Hizmetler = hizmetler
                .Where(h => h.KlinikId == k.Id)
                .Select(h => new
                {
                    h.Id,
                    h.Ad,
                    h.SureDakika,
                    h.Ucret
                })
                .ToList()
        }).ToList();

        return Basari(liste);
    }

    // ---------------------------------------------------------------------
    // 2) VeterinerHekimleriListele
    // ---------------------------------------------------------------------

    [McpServerTool(Name = "VeterinerHekimleriListele")]
    [Description("Veteriner hekimleri isteğe bağlı klinik ID ve uzmanlık alanı filtresiyle listeler; her hekimin haftalık aktif müsaitlik (mesai) saatlerini de döndürür.")]
    public async Task<object> VeterinerHekimleriListele(
        [Description("Yalnızca bu kliniğe bağlı hekimleri getirir. Boş bırakılırsa tüm kliniklerdeki hekimler listelenir.")]
        int? klinikId = null,
        [Description("Uzmanlık alanı içinde büyük/küçük harf duyarsız arama metni (örn. 'cerrahi', 'dahiliye').")]
        string? uzmanlikAlani = null)
    {
        if (klinikId is <= 0)
            return Hata("klinikId pozitif bir tam sayı olmalıdır.");

        // Filtreleme iş kuralını değiştirmez; servis katmanının döndürdüğü güvenli
        // listeyi daraltır. Klinik filtresi veritabanı sorgusuna, uzmanlık filtresi
        // belleğe uygulanır çünkü servis arayüzünde uzmanlık parametresi yoktur.
        var hekimSonuc = klinikId.HasValue
            ? await _veterinerHekimService.KlinikeGoreListeleAsync(klinikId.Value)
            : await _veterinerHekimService.ListeleAsync();

        if (!hekimSonuc.Basarili || hekimSonuc.Veri is not { } hekimler)
            return Hata(hekimSonuc.Mesaj ?? "Veteriner hekimler listelenemedi.");

        var aranan = uzmanlikAlani?.Trim();
        IEnumerable<VeterinerHekim> filtrelenmis = hekimler;

        if (!string.IsNullOrWhiteSpace(aranan))
        {
            filtrelenmis = filtrelenmis.Where(h =>
                !string.IsNullOrWhiteSpace(h.UzmanlikAlani) &&
                h.UzmanlikAlani.Contains(aranan, StringComparison.OrdinalIgnoreCase));
        }

        var liste = new List<object>();

        // Müsaitlik ayrı bir servis metodundan okunur; DbContext'e doğrudan erişilmez.
        // Yalnızca AktifMi = true kayıtlar randevu verilebilir mesaiyi temsil eder.
        foreach (var hekim in filtrelenmis)
        {
            var musaitlikSonuc = await _veterinerHekimService.MusaitlikleriGetirAsync(hekim.Id);

            var musaitlikler = new List<object>();
            if (musaitlikSonuc.Basarili && musaitlikSonuc.Veri is { } kayitlar)
            {
                foreach (var musaitlik in kayitlar
                    .Where(m => m.AktifMi)
                    .OrderBy(m => m.Gun)
                    .ThenBy(m => m.BaslangicSaati))
                {
                    musaitlikler.Add(new
                    {
                        Gun = musaitlik.Gun.TurkceAdi(),
                        Baslangic = musaitlik.BaslangicSaati.ToString("HH:mm"),
                        Bitis = musaitlik.BitisSaati.ToString("HH:mm")
                    });
                }
            }

            liste.Add(new
            {
                hekim.Id,
                hekim.AdSoyad,
                hekim.UzmanlikAlani,
                hekim.Telefon,
                hekim.Eposta,
                hekim.KlinikId,
                Klinik = hekim.Klinik?.Ad,
                HaftalikMusaitlik = musaitlikler
            });
        }

        return Basari(liste);
    }

    // ---------------------------------------------------------------------
    // 3) RandevulariListele
    // ---------------------------------------------------------------------

    [McpServerTool(Name = "RandevulariListele")]
    [Description("Randevuları isteğe bağlı tarih (yyyy-MM-dd veya dd.MM.yyyy) ve durum (Bekliyor/Onaylandi/Reddedildi) filtresiyle listeler. Üye rolü yalnızca kendi randevularını görür; Admin ve Veteriner tümünü görür.")]
    public async Task<object> RandevulariListele(
        ClaimsPrincipal kullanici,
        [Description("Klinik yerel saatine göre gün filtresi. Örnek: 2026-12-10 veya 10.12.2026. Boş bırakılırsa tüm tarihler gelir.")]
        string? tarih = null,
        [Description("Randevu durumu: Bekliyor, Onaylandi veya Reddedildi. Boş bırakılırsa tüm durumlar gelir.")]
        string? durum = null)
    {
        // Endpoint [Authorize] ile korunur; yine de savunmacı kontrol: oturum yoksa
        // servis katmanına boş bir kullanıcı göndermek yerine anlaşılır hata döneriz.
        if (!GirisYapilmisMi(kullanici))
            return Hata("Randevuları listelemek için oturum açmış bir kullanıcı gerekir.");

        // IDOR filtresi servis içinde uygulanır: Üye yalnızca kendi randevularını alır.
        var sonuc = await _randevuService.ListeleAsync(kullanici);
        if (!sonuc.Basarili || sonuc.Veri is not { } randevular)
            return Hata(sonuc.Mesaj ?? "Randevular listelenemedi.");

        IEnumerable<Randevu> filtrelenmis = randevular;

        if (!string.IsNullOrWhiteSpace(tarih))
        {
            if (!TryParseTarih(tarih, out var filtreTarihi))
                return Hata("tarih parametresi yyyy-MM-dd veya dd.MM.yyyy biçiminde olmalıdır.");

            // Tarih, klinik saat diliminde bir güne karşılık gelir; UTC aralığına
            // çevirmeden filtrelemek gece yarısına yakın randevuları yanlış güne düşürür.
            var (gunBaslangiciUtc, gunBitisiUtc) = GunAraligiUtc(filtreTarihi);
            filtrelenmis = filtrelenmis.Where(r =>
                r.BaslangicZamaniUtc >= gunBaslangiciUtc &&
                r.BaslangicZamaniUtc < gunBitisiUtc);
        }

        if (!string.IsNullOrWhiteSpace(durum))
        {
            var filtreDurumu = DurumCoz(durum);
            if (filtreDurumu is null)
                return Hata("durum parametresi Bekliyor, Onaylandi veya Reddedildi olmalıdır.");

            filtrelenmis = filtrelenmis.Where(r => r.Durum == filtreDurumu.Value);
        }

        var saatDilimi = KlinikSaatDilimi();
        var liste = filtrelenmis.Select(r => new
        {
            r.Id,
            TarihSaat = TimeZoneInfo.ConvertTime(r.BaslangicZamaniUtc, saatDilimi)
                .ToString("dd.MM.yyyy HH:mm"),
            Durum = DurumAdi(r.Durum),
            Klinik = r.Klinik?.Ad,
            KlinikId = r.KlinikId,
            EvcilHayvan = r.EvcilHayvan?.Ad,
            EvcilHayvanId = r.EvcilHayvanId,
            VeterinerHekim = r.VeterinerHekim?.AdSoyad,
            VeterinerHekimId = r.VeterinerHekimId,
            Hizmet = r.Hizmet?.Ad,
            HizmetId = r.HizmetId,
            r.SureDakika,
            r.Ucret
        }).ToList();

        return Basari(liste);
    }

    // ---------------------------------------------------------------------
    // 4) RandevuOlustur
    // ---------------------------------------------------------------------

    [McpServerTool(Name = "RandevuOlustur")]
    [Description("Evcil hayvan, veteriner hekim, hizmet ve başlangıç zamanı bilgileriyle yeni randevu oluşturur. Mevcut RandevuService'in klinik/hekim uyumu, haftalık müsaitlik, çakışma ve IDOR kurallarını aynen uygular. Ücret ve süre istemciden alınmaz; Hizmet kaydından okunur.")]
    public async Task<object> RandevuOlustur(
        ClaimsPrincipal kullanici,
        [Description("Randevunun oluşturulacağı klinik ID'si.")]
        int klinikId,
        [Description("Randevu verilecek evcil hayvan ID'si. Hayvan oturumdaki kullanıcıya ait olmalıdır (Admin/Veteriner istisnası serviste uygulanır).")]
        int evcilHayvanId,
        [Description("Randevuyu verecek veteriner hekim ID'si. Hekim seçilen klinikte çalışıyor olmalıdır.")]
        int veterinerHekimId,
        [Description("Seçilen kliniğe ait hizmet ID'si. Süre ve ücret bu kayıttan kopyalanır.")]
        int hizmetId,
        [Description("Randevu başlangıç zamanı. Örnek: 2026-12-10T14:30:00+03:00. Saat dilimi belirtilmezse Europe/Istanbul (klinik saati) kabul edilir.")]
        string baslangicZamani)
    {
        if (!GirisYapilmisMi(kullanici))
            return Hata("Randevu oluşturmak için oturum açmış bir kullanıcı gerekir.");

        if (klinikId <= 0 || evcilHayvanId <= 0 || veterinerHekimId <= 0 || hizmetId <= 0)
            return Hata("Klinik, evcil hayvan, veteriner hekim ve hizmet ID'leri pozitif olmalıdır.");

        if (!TryParseBaslangicZamani(baslangicZamani, out var baslangicUtc))
            return Hata("baslangicZamani geçerli bir tarih/saat olmalıdır. Örnek: 2026-12-10T14:30:00+03:00 veya 10.12.2026 14:30.");

        // IDOR'u erkenden ve anlaşılır biçimde yakalamak için hayvan sahipliği
        // IEvcilHayvanService üzerinden doğrulanır. RandevuService aynı kontrolü
        // tekrar yapar; bu iki katmanlı savunma bilinçli bir tercihtir.
        var hayvanSonuc = await _evcilHayvanService.DetayAsync(evcilHayvanId, kullanici);
        if (!hayvanSonuc.Basarili || hayvanSonuc.Veri is not { } hayvan)
            return Hata(hayvanSonuc.Mesaj ?? "Evcil hayvan bulunamadı veya bu kayda erişim yetkiniz yok.");

        // DTO'da SureDakika/Ucret/Durum/SahipKullaniciId yoktur. Bu alanların
        // istemciden gönderilmesi engellenir; servis güvenilir kaynaklardan doldurur.
        var dto = new RandevuOlusturmaDto
        {
            KlinikId = klinikId,
            EvcilHayvanId = evcilHayvanId,
            VeterinerHekimId = veterinerHekimId,
            HizmetId = hizmetId,
            BaslangicZamaniUtc = baslangicUtc
        };

        // Çakışma, müsaitlik, klinik/hekim uyumu ve fiyat/süre kopyalama kuralları
        // burada değil RandevuService içinde uygulanır (tek doğruluk kaynağı).
        var sonuc = await _randevuService.OlusturAsync(dto, kullanici);
        if (!sonuc.Basarili || sonuc.Veri is not { } randevu)
            return Hata(sonuc.Mesaj ?? "Randevu oluşturulamadı.");

        var yerelBaslangic = TimeZoneInfo.ConvertTime(
            randevu.BaslangicZamaniUtc, KlinikSaatDilimi());

        return Basari(new
        {
            randevu.Id,
            TarihSaat = yerelBaslangic.ToString("dd.MM.yyyy HH:mm"),
            Durum = DurumAdi(randevu.Durum),
            EvcilHayvan = hayvan.Ad,
            randevu.KlinikId,
            randevu.VeterinerHekimId,
            randevu.HizmetId,
            randevu.SureDakika,
            randevu.Ucret
        }, sonuc.Mesaj);
    }

    // ---------------------------------------------------------------------
    // 5) RandevuDurumuGuncelle
    // ---------------------------------------------------------------------

    [McpServerTool(Name = "RandevuDurumuGuncelle")]
    [Description("Belirtilen randevunun durumunu Onaylandi veya Reddedildi olarak günceller. Bu işlem yalnızca Admin ve Veteriner rollerine açıktır; kural servis katmanında zorunlu kılınır.")]
    public async Task<object> RandevuDurumuGuncelle(
        ClaimsPrincipal kullanici,
        [Description("Durumu değiştirilecek randevunun ID'si.")]
        int randevuId,
        [Description("Yeni durum: Onaylandi (Onaylandı) veya Reddedildi. Başka bir değer kabul edilmez.")]
        string durum)
    {
        if (!GirisYapilmisMi(kullanici))
            return Hata("Randevu durumunu güncellemek için oturum açmış bir kullanıcı gerekir.");

        if (randevuId <= 0)
            return Hata("randevuId pozitif bir tam sayı olmalıdır.");

        var yeniDurum = DurumGuncellemeCoz(durum);
        if (yeniDurum is null)
            return Hata("durum parametresi yalnızca Onaylandi veya Reddedildi olabilir.");

        // Rol kontrolü (Admin/Veteriner) ve randevu varlığı servis içinde denetlenir.
        var sonuc = await _randevuService.DurumGuncelleAsync(randevuId, yeniDurum.Value, kullanici);
        if (!sonuc.Basarili || sonuc.Veri is not { } randevu)
            return Hata(sonuc.Mesaj ?? "Randevu durumu güncellenemedi.");

        return Basari(new
        {
            randevu.Id,
            Durum = DurumAdi(randevu.Durum)
        }, sonuc.Mesaj);
    }

    // ---------------------------------------------------------------------
    // Yardımcı metotlar
    // ---------------------------------------------------------------------

    private static object Basari(object veri, string? mesaj = null) =>
        new { Basarili = true, Mesaj = mesaj, Veri = veri };

    private static object Hata(string mesaj) =>
        new { Basarili = false, Mesaj = mesaj };

    private static bool GirisYapilmisMi(ClaimsPrincipal? kullanici) =>
        kullanici?.Identity?.IsAuthenticated == true;

    /// <summary>
    /// Durum metnini enum'a çevirir. Türkçe karakterli ("Onaylandı") ve ASCII
    /// ("Onaylandi") yazımların ikisi de kabul edilir; sayısal/geçersiz değerler reddedilir.
    /// </summary>
    private static RandevuDurumu? DurumCoz(string deger)
    {
        var temiz = deger.Trim();

        var durum = temiz.ToLowerInvariant() switch
        {
            "onaylandi" or "onaylandı" => RandevuDurumu.Onaylandi,
            "reddedildi" => RandevuDurumu.Reddedildi,
            "bekliyor" => RandevuDurumu.Bekliyor,
            _ => (RandevuDurumu?)null
        };

        if (durum is not null)
            return durum;

        return Enum.TryParse<RandevuDurumu>(temiz, ignoreCase: true, out var parsed) &&
               Enum.IsDefined(parsed)
            ? parsed
            : null;
    }

    /// <summary>
    /// Durum güncellemede yalnızca yaşam döngüsündeki onay kararları kabul edilir.
    /// "Bekliyor"a geri döndürme bu aracın sözleşmesi dışındadır.
    /// </summary>
    private static RandevuDurumu? DurumGuncellemeCoz(string deger)
    {
        var durum = DurumCoz(deger);
        return durum is RandevuDurumu.Onaylandi or RandevuDurumu.Reddedildi
            ? durum
            : null;
    }

    private static string DurumAdi(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Onaylandi => "Onaylandı",
        RandevuDurumu.Reddedildi => "Reddedildi",
        RandevuDurumu.Bekliyor => "Bekliyor",
        _ => durum.ToString()
    };

    private static bool TryParseTarih(string deger, out DateOnly tarih)
    {
        var temiz = deger.Trim();
        var turkce = CultureInfo.GetCultureInfo("tr-TR");

        return DateOnly.TryParse(temiz, turkce, DateTimeStyles.None, out tarih) ||
               DateOnly.TryParse(temiz, CultureInfo.InvariantCulture, DateTimeStyles.None, out tarih);
    }

    /// <summary>
    /// Randevu başlangıcını UTC'ye çevirir. Açık ofset (Z veya +03:00) varsa doğrudan
    /// kullanılır; yoksa değer klinik yerel saati kabul edilip Europe/Istanbul'a göre
    /// UTC'ye dönüştürülür. Böylece "10.12.2026 14:30" gibi doğal girdiler de doğru olur.
    /// </summary>
    private static bool TryParseBaslangicZamani(string deger, out DateTimeOffset utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(deger))
            return false;

        var temiz = deger.Trim();
        var turkce = CultureInfo.GetCultureInfo("tr-TR");
        var ofsetVar = temiz.EndsWith('Z') || temiz.EndsWith('z') ||
                       Regex.IsMatch(temiz, @"[+-]\d{2}:?\d{2}$");

        if (ofsetVar &&
            DateTimeOffset.TryParse(temiz, turkce, DateTimeStyles.AllowWhiteSpaces, out var offsetli))
        {
            utc = offsetli.ToUniversalTime();
            return true;
        }

        if (DateTime.TryParse(temiz, turkce, DateTimeStyles.AllowWhiteSpaces, out var yerel))
        {
            // DateTime.TryParse "Kind" bilgisini ortama göre belirler; saat dilimi
            // dönüşümü için Unspecified yapmak belirsizliği ortadan kaldırır.
            yerel = DateTime.SpecifyKind(yerel, DateTimeKind.Unspecified);
            var utcZaman = TimeZoneInfo.ConvertTimeToUtc(yerel, KlinikSaatDilimi());
            utc = new DateTimeOffset(utcZaman, TimeSpan.Zero);
            return true;
        }

        return false;
    }

    /// <summary>Klinik saat dilimindeki bir günün UTC başlangıç/bitiş sınırlarını üretir.</summary>
    private static (DateTimeOffset BaslangicUtc, DateTimeOffset BitisUtc) GunAraligiUtc(
        DateOnly tarih)
    {
        var saatDilimi = KlinikSaatDilimi();
        var yerelBaslangic = tarih.ToDateTime(TimeOnly.MinValue);
        var yerelBitis = yerelBaslangic.AddDays(1);

        var baslangicUtc = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(yerelBaslangic, DateTimeKind.Unspecified), saatDilimi);
        var bitisUtc = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(yerelBitis, DateTimeKind.Unspecified), saatDilimi);

        return (new DateTimeOffset(baslangicUtc, TimeSpan.Zero),
                new DateTimeOffset(bitisUtc, TimeSpan.Zero));
    }

    /// <summary>IANA kaydı yoksa sunucu yerel saatine güvenli düşüş yapar.</summary>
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
}
