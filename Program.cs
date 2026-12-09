using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinikSistemi.Data;
using VeterinerKlinikSistemi.Infrastructure;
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

// API isteklerinde cookie middleware'inin login sayfasına 302 yönlendirmesi yerine
// standart REST yanıtları (401/403) dönmesi sağlanır. MVC ekranları etkilenmez.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Events.OnRedirectToLogin = context =>
    {
        // MCP istemcileri HTML login sayfasını takip edemez; /mcp için de 401 döneriz.
        if (context.Request.Path.StartsWithSegments("/api") ||
            context.Request.Path.StartsWithSegments("/mcp"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };

    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api") ||
            context.Request.Path.StartsWithSegments("/mcp"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

// Önce MVC kurulur; REST API (Gün 6) ve MCP aynı servis katmanını paylaşır.
// Klinik/hayvan/randevu entity'leri birbirine navigation property ile bağlıdır;
// IgnoreCycles, döngüsel referansta sonsuz JSON üretilmesini engeller.
builder.Services.AddControllersWithViews(options =>
    {
        // Ondalık alanlar (Kilo, Ücret vb.) nokta/virgül ayrımından bağımsız bağlansın;
        // böylece "4.5" ve "4,5" aynı değere ayrıştırılır, yanlış çarpım (45) oluşmaz.
        options.ModelBinderProviders.Insert(0, new OndalikModelBinderProvider());
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    });

// Swagger/OpenAPI yalnızca Development ortamında etkinleştirilir; üretimde
// API şeması dışarıya açılmaz. Swashbuckle, controller'lardaki [ApiController]
// rotalarını ve DTO şemalarını otomatik keşfeder.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
}

// İş mantığı servis katmanında toplanır: MVC, REST API ve MCP aynı örnekleri kullanır.
// Scoped yaşam süresi DbContext ile aynıdır; bir istek boyunca tek context/transaction akışı olur
// ve IDOR/iş kuralı kontrolleri her kanalda aynı şekilde uygulanır.
builder.Services.AddScoped<IKlinikService, KlinikService>();
builder.Services.AddScoped<IHizmetService, HizmetService>();
builder.Services.AddScoped<IVeterinerHekimService, VeterinerHekimService>();
builder.Services.AddScoped<IEvcilHayvanService, EvcilHayvanService>();
builder.Services.AddScoped<IAsiKaydiService, AsiKaydiService>();
builder.Services.AddScoped<IRandevuService, RandevuService>();

// MCP sunucusu: Streamable HTTP taşıması ve [McpServerToolType] işaretli sınıfların
// otomatik keşfi. Araç sınıfı DbContext'e değil, yukarıdaki scoped servis arayüzlerine
// bağımlıdır; böylece MVC/REST/MCP aynı iş kurallarını kullanır.
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();

var app = builder.Build();

// HTTP hattı: hata yönetimi, HTTPS yönlendirme, routing, kimlik doğrulama ve yetkilendirme sırası.
if (!app.Environment.IsDevelopment())
{
    // Üretimde yakalanmayan istisnalar 500 durum sayfasına yönlendirilir; /Home/Error da geriye dönük bırakılır.
    app.UseExceptionHandler("/Home/StatusCode?code=500");
    app.UseHsts();
}
// Swagger UI: https://localhost:7230/swagger (Development profili).
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Veteriner Klinik Sistemi API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();

// Kullanıcı tarafından çalışma zamanında yüklenen fotoğraflar static asset manifestinde
// bulunmaz; MapStaticAssets'ın yanında UseStaticFiles bunların wwwroot'tan servis edilmesini sağlar.
app.UseStaticFiles();

// /api ve /mcp istekleri HTML hata sayfasına düşmemeli; REST/MCP istemcileri JSON/HTTP durum kodu bekler.
// Bu nedenle durum kodu sayfası yeniden yürütmesi yalnızca MVC (HTML) isteklerine uygulanır.
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api")
               && !context.Request.Path.StartsWithSegments("/mcp"),
    branch => branch.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}"));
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

// MCP uç noktası (Streamable HTTP). Güvenlik kararları:
// - RequireAuthorization: MCP üzerinden randevu oluşturma/durum değiştirme gibi yazma
//   işlemleri yapılabildiği için uç nokta anonim bırakılmaz; oturum zorunludur.
// - DisableAntiforgery: MCP JSON-RPC POST gövdesi form/antiforgery token'ı taşımaz;
//   CSRF koruması cookie kimlik doğrulaması ve SameSite davranışıyla sağlanır.
app.MapMcp("/mcp")
    .DisableAntiforgery()
    .RequireAuthorization();

// Roller ve ilk Admin uygulama açılırken seed'lenir (idempotent: tekrar çağrı güvenlidir).
// Seed çağrısı Build() sonrasındadır: 'dotnet ef' tasarım zamanında host'u çalıştırmaz,
// böylece migration oluştururken veritabanına yazma yapılmaz.
await app.Services.SeedIdentityAsync();

app.Run();
