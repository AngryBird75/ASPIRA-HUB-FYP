using System.Globalization;
using AspiraHub.Data;
using AspiraHub.Repositories;
using AspiraHub.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ── Force English (US) culture everywhere ───────────────────
// Without this, DateTime.ToString("MMM"/"dddd"/etc.) and other
// culture-aware formatting fall back to the server/OS's regional
// settings. On machines set to Urdu (Pakistan), that silently
// renders month/day names in Urdu even though every string in
// this project is written in English -- that was the "roadmap
// completion date shows in Urdu" bug.
var fixedCulture = new CultureInfo("en-US");
CultureInfo.DefaultThreadCurrentCulture = fixedCulture;
CultureInfo.DefaultThreadCurrentUICulture = fixedCulture;

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(fixedCulture, fixedCulture);
    options.SupportedCultures = new List<CultureInfo> { fixedCulture };
    options.SupportedUICultures = new List<CultureInfo> { fixedCulture };
});

// ── MVC ───────────────────────────────────────────────────────
builder.Services.AddControllersWithViews()
    .AddNewtonsoftJson();

// ── Database ─────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ── Session (used for UserId / Role across the app) ─────────
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(
        builder.Configuration.GetValue<int?>("AppSettings:SessionTimeoutMinutes") ?? 60);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddHttpContextAccessor();

// ── Repositories ─────────────────────────────────────────────
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();

// ── Application services ─────────────────────────────────────
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICareerService, CareerService>();
builder.Services.AddScoped<IChatBotService, ChatBotService>();
builder.Services.AddScoped<IDegreeService, DegreeService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IJobService, JobService>();
builder.Services.AddScoped<ILearningService, LearningService>();
builder.Services.AddScoped<IPlatformSettingsService, PlatformSettingsService>();
builder.Services.AddScoped<IRoadmapService, RoadmapService>();
builder.Services.AddScoped<ISkillCatalogService, SkillCatalogService>();
builder.Services.AddScoped<UniqueKeyService>();

var app = builder.Build();

// ── Middleware pipeline ───────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseRequestLocalization();
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Auth}/{action=Index}/{id?}");

app.Run();
