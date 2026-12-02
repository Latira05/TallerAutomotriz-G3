using System.Security.Cryptography;
using System.Text;
using AOTech.Data.Contexto;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var cadena = builder.Configuration.GetConnectionString("AOTechBD")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'AOTechBD'.");

builder.Services.AddDbContext<AOTechDbContext>(opciones =>
    opciones.UseSqlServer(cadena));

// Clave compartida con AOTech.Web. En producción es obligatoria: la API no tiene login propio.
var apiKey = builder.Configuration["ApiKey"];

if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(apiKey))
{
    throw new InvalidOperationException("Falta 'ApiKey'. Configúrala en las variables de entorno del servidor.");
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Rechaza cualquier llamada que no traiga la clave correcta (si hay una configurada)
if (!string.IsNullOrWhiteSpace(apiKey))
{
    var esperada = Encoding.UTF8.GetBytes(apiKey);

    app.Use(async (contexto, siguiente) =>
    {
        var recibida = contexto.Request.Headers["X-Api-Key"].ToString();
        var recibidaBytes = Encoding.UTF8.GetBytes(recibida);

        if (recibidaBytes.Length != esperada.Length ||
            !CryptographicOperations.FixedTimeEquals(recibidaBytes, esperada))
        {
            contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await contexto.Response.WriteAsJsonAsync(new { mensaje = "No autorizado." });
            return;
        }

        await siguiente();
    });
}

app.UseAuthorization();

app.MapControllers();

app.Run();