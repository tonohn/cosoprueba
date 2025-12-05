using Api.Endpoints;
using Application.Interfaces;
using Application.Services;
using Infrastructure.ExternalApi;
using Infrastructure.Sql;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// --- 1. Capa Infrastructure ---
builder.Services.AddSingleton<IConfiguration>(builder.Configuration);
builder.Services.AddTransient<SqlConnectionFactory>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IExternalUserService, ExternalUserService>();

// Configuraci�n HTTP Client para la API externa
builder.Services.AddHttpClient("JsonPlaceholder", client =>
{
    client.BaseAddress = new Uri("https://jsonplaceholder.typicode.com/");
});

// --- 2. Capa Application ---
builder.Services.AddScoped<UserImportService>();

// --- 3. Servicios Cross-Cutting (Rate Limit, Cache) ---
builder.Services.AddOutputCache();

// Configuraci�n de Rate Limiting por IP
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            factory: partition => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 100,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1)
            }));
});

var app = builder.Build();

// --- Pipeline de Middlewares ---
app.UseRateLimiter();
app.UseOutputCache();

// Middleware de manejo de errores global
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        context.Response.ContentType = "application/json";

        // Mapeo de errores a c�digos HTTP
        var statusCode = ex switch
        {
            KeyNotFoundException => 404, // Recurso no encontrado
            System.Data.DBConcurrencyException => 409, // Conflicto de concurrencia (RowVersion)
            _ => 500 // Error interno
        };

        context.Response.StatusCode = statusCode;

        // Respuesta JSON consistente
        await context.Response.WriteAsJsonAsync(new
        {
            error = ex.Message,
            traceId = context.TraceIdentifier
        });
    }
});

// Registro de Endpoints
app.MapUserEndpoints();

app.Run();