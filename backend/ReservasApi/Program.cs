using System.Text.Json.Serialization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ReservasApi.Data;
using ReservasApi.Services;

// Evita el error típico de Npgsql con DateTime.UtcNow vs timestamp without time zone
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});

builder.Services.AddControllers();
builder.Services.AddDbContext<ReservasDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Reservas UES FMO API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT: Bearer {token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

//cambio para alinear con AuthServices (usar mismas constantes/variables)
var jwtKey = builder.Configuration["Jwt:Key"] ?? "UES_FMO_Reservas_Clave_Secreta_Minimo_32_Caracteres_2026";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "ReservasApi";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "ReservasClient";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization();

var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
    ?? new[] { "http://localhost:4200", "http://127.0.0.1:4200" };
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Asegurar datos mínimos (roles, carreras, áreas) para que el registro no falle
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ReservasDbContext>();
    try
    {
        if (await db.Database.CanConnectAsync())
        {
            Console.WriteLine("OK PostgreSQL conectado");
            await SeedMinimoAsync(db);
        }
        else
        {
            Console.WriteLine("WARN No se pudo conectar a PostgreSQL");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine("WARN BD: " + ex.Message);
    }
}

static async Task SeedMinimoAsync(ReservasDbContext db)
{
    // Roles
    if (!await db.Roles.AnyAsync())
    {
        db.Roles.AddRange(
            new ReservasApi.Models.RolModel { IdRol = 1, NombreRol = "estudiante" },
            new ReservasApi.Models.RolModel { IdRol = 2, NombreRol = "docente" },
            new ReservasApi.Models.RolModel { IdRol = 3, NombreRol = "encargado" });
        await db.SaveChangesAsync();
        Console.WriteLine("Seed: roles creados");
    }

    // Carreras
    if (!await db.Carreras.AnyAsync())
    {
        db.Carreras.AddRange(
            new ReservasApi.Models.CarreraModel { Nombre = "Ingeniería de Sistemas Informáticos" },
            new ReservasApi.Models.CarreraModel { Nombre = "Ingeniería Industrial" },
            new ReservasApi.Models.CarreraModel { Nombre = "Licenciatura en Informática" });
        await db.SaveChangesAsync();
        Console.WriteLine("Seed: carreras creadas");
    }

    // Áreas
    if (!await db.AreasAcademicas.AnyAsync())
    {
        db.AreasAcademicas.AddRange(
            new ReservasApi.Models.AreaAcademicaModel { Nombre = "Área de Informática" },
            new ReservasApi.Models.AreaAcademicaModel { Nombre = "Área de Ingeniería" },
            new ReservasApi.Models.AreaAcademicaModel { Nombre = "Área de Ciencias Básicas" });
        await db.SaveChangesAsync();
        Console.WriteLine("Seed: áreas creadas");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
