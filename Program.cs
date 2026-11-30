using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Models.Entities;
using VeterinerKlinikSistemi.Services.Implementations;
using VeterinerKlinikSistemi.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// Bağlantı dizesi appsettings'e yazılmaz: Development'ta user-secrets,
// diğer ortamlarda environment variable / secret store kullanılır.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
// appsettings.json'da boş yer tutucu bırakıldığı için null kontrolü tek başına yeterli değil;
// boş değer de aynı şekilde user-secrets eksikliği olarak ele alınır.
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "'ConnectionStrings:DefaultConnection' boş. " +
        "dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"...\" ile tanımlayın.");

// MVC, REST API ve MCP aynı DbContext örneğini kullanır; iş mantığı tek yerde toplanır.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

// Identity aynı DbContext üzerinde çalışır; roller: Admin, Veteriner, Üye.
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Ödevin başlangıç admin şifresi "sau" olduğu için kurallar ona göre gevşetildi:
    // 3 karakter, en az bir küçük harf zorunlu; rakam/büyük harf/özel karakter istenmez.
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 3;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Önce MVC kurulur; REST API (Gün 4) ve MCP (Gün 5) aynı servis katmanını paylaşacak.
builder.Services.AddControllersWithViews();

// İş mantığı servis katmanında toplanır: MVC, REST API ve MCP aynı örnekleri kullanır.
// Scoped yaşam süresi DbContext ile aynıdır; bir istek boyunca tek context/transaction akışı olur
// ve IDOR/iş kuralı kontrolleri her kanalda aynı şekilde uygulanır.
builder.Services.AddScoped<IKlinikService, KlinikService>();
builder.Services.AddScoped<IHizmetService, HizmetService>();
builder.Services.AddScoped<IVeterinerHekimService, VeterinerHekimService>();
builder.Services.AddScoped<IEvcilHayvanService, EvcilHayvanService>();
builder.Services.AddScoped<IAsiKaydiService, AsiKaydiService>();
builder.Services.AddScoped<IRandevuService, RandevuService>();

var app = builder.Build();

// HTTP hattı: hata yönetimi, HTTPS yönlendirme, routing, kimlik doğrulama ve yetkilendirme sırası.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Kullanıcı tarafından çalışma zamanında yüklenen fotoğraflar static asset manifestinde
// bulunmaz; MapStaticAssets'ın yanında UseStaticFiles bunların wwwroot'tan servis edilmesini sağlar.
app.UseStaticFiles();
app.UseRouting();

// Kimlik doğrulama yetkilendirmeden ÖNCE çalışmalı.
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Varsayılan MVC rotası; yetkilendirme controller/action seviyesinde [Authorize] ile yapılır.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Roller ve ilk Admin uygulama açılırken seed'lenir (idempotent: tekrar çağrı güvenlidir).
// Seed çağrısı Build() sonrasındadır: 'dotnet ef' tasarım zamanında host'u çalıştırmaz,
// böylece migration oluştururken veritabanına yazma yapılmaz.
await app.Services.SeedIdentityAsync();

app.Run();
