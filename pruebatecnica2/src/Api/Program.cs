using Api.Endpoints;
using Application.Interfaces;
using Application.Services;
using Infrastructure.ExternalApi;
using Infrastructure.Sql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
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
builder.Services.AddScoped<IAuthService, AuthService>();

// --- JWT Authentication ---
var jwtKey = builder.Configuration["Jwt:Key"] 
    ?? throw new InvalidOperationException("JWT Key not configured");
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.Zero // Sin tolerancia de tiempo para expiración
    };
});

builder.Services.AddAuthorization();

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
app.UseOutputCache(); // Antes de auth para servir respuestas cacheadas sin validar JWT
app.UseAuthentication();
app.UseAuthorization();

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
app.MapAuthEndpoints();
app.MapUserEndpoints();

app.Run();