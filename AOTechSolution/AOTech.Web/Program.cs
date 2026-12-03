using AOTech.Data.Contexto;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Globalization;


CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

var cadena = builder.Configuration.GetConnectionString("AOTechBD")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'AOTechBD'. Configúrala con user-secrets (local) o en las variables de entorno del servidor.");

builder.Services.AddDbContext<AOTechDbContext>(opciones =>
    opciones.UseSqlServer(cadena));

// Cliente HTTP para consumir AOTech.API
var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("Falta 'ApiBaseUrl' (dirección de AOTech.API, con / al final).");
var apiKey = builder.Configuration["ApiKey"];

builder.Services.AddHttpClient("AOTechApi", cliente =>
{
    cliente.BaseAddress = new Uri(apiBaseUrl);

    // Clave compartida con la API: sin ella, la API publicada rechaza las solicitudes
    if (!string.IsNullOrWhiteSpace(apiKey))
    {
        cliente.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
    }
});

// Autenticación por cookies
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "AOTech.Auth";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
// Añadido middleware de autenticación
app.UseAuthentication();
app.UseAuthorization();

// La página de entrada es el sitio público (Inicio); el panel interno es /Home
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Inicio}/{action=Index}/{id?}");

app.Run();