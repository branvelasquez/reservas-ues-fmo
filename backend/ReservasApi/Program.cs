
using System.Text.Json.Serialization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ReservasApi.Data;
using ReservasApi.Services;

AppContext.SetSwitch(
    "Npgsql.EnableLegacyTimestampBehavior", true
);

// Identificar comandos administrativos.
var comando = args.Length > 0 ? args[0] : "";

var esComandoAdministrativo =
    comando == "listar-espacios" ||
    comando == "crear-encargado" ||
    comando == "integrar-catalogo";

var builder = WebApplication.CreateBuilder(
    esComandoAdministrativo ? Array.Empty<string>() : args
);

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.ReferenceHandler =
        ReferenceHandler.IgnoreCycles;
});

// La sesión de PostgreSQL usa la zona horaria de El Salvador.
// Los triggers usan CURRENT_DATE y LOCALTIME; el contenedor de Docker
// trabaja en UTC y, sin este ajuste, rechazaría reservas válidas del
// mismo día por la tarde (UTC-6). No modifica la estructura de la BD.
var connectionString = builder.Configuration.GetConnectionString(
    "DefaultConnection"
) ?? "";

if (!string.IsNullOrWhiteSpace(connectionString))
{
    var csb = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);

    if (string.IsNullOrWhiteSpace(csb.Timezone))
    {
        csb.Timezone = builder.Configuration["App:TimeZone"]
            ?? "America/El_Salvador";
    }

    connectionString = csb.ConnectionString;
}

builder.Services.AddDbContext<ReservasDbContext>(opt =>
    opt.UseNpgsql(connectionString)
);

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IEmailService, EmailService>();

// Nuevo servicio administrativo.
builder.Services.AddScoped<EncargadosService>();
builder.Services.AddScoped<CatalogoInicialService>();
builder.Services.AddScoped<NotificacionesService>();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Reservas UES FMO API",
        Version = "v1"
    });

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
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? "";

if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Configure Jwt__Key con al menos 32 bytes.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? "ReservasApi";

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? "ReservasClient";

builder.Services.AddAuthentication(
    JwtBearerDefaults.AuthenticationScheme
)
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

        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtKey)
        ),

        RoleClaimType = ClaimTypes.Role
    };
});

builder.Services.AddAuthorization();

var origins = builder.Configuration
    .GetSection("Cors:Origins")
    .Get<string[]>()
    ?? new[]
    {
        "http://localhost:4200",
        "http://127.0.0.1:4200"
    };

builder.Services.AddCors(o =>
    o.AddDefaultPolicy(p =>
        p.WithOrigins(origins)
         .AllowAnyHeader()
         .AllowAnyMethod()
    )
);

var app = builder.Build();

// Ejecutar comandos administrativos sin iniciar el servidor web.
if (esComandoAdministrativo)
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<ReservasDbContext>();

    var servicio = scope.ServiceProvider
        .GetRequiredService<EncargadosService>();

    try
    {
        if (!await db.Database.CanConnectAsync())
        {
            Console.WriteLine(
                "No se pudo conectar a PostgreSQL."
            );

            Environment.ExitCode = 1;
            return;
        }

        if (comando == "listar-espacios")
        {
            await servicio.MostrarEspaciosAsync();
        }
        else if (comando == "integrar-catalogo")
        {
            Console.WriteLine("Catalogo local de prueba: 8 espacios, 5 encargados.");
            Console.WriteLine("Se concedera acceso a todas las carreras y areas existentes.");
            Console.WriteLine("Los correos y el inventario no verificado son datos de prueba.");
            Console.Write("Escriba SI para autorizar estos registros: ");
            if (!string.Equals(Console.ReadLine()?.Trim(), "SI", StringComparison.OrdinalIgnoreCase)) return;
            var nombres = new[] { "Mirian Rosales", "Encargado de Quimica", "Ing. Jazmin", "Encargado de Biologia", "Astrid Hernandez" };
            var claves = new string[nombres.Length];
            for (int i = 0; i < nombres.Length; i++)
            {
                Console.Write($"Contraseña de {nombres[i]} (minimo 12 caracteres): ");
                claves[i] = LeerContrasena();
                Console.Write("Confirmar contraseña: ");
                if (claves[i] != LeerContrasena())
                    throw new InvalidOperationException("Las contraseñas no coinciden. No se guardaron datos.");
            }
            await scope.ServiceProvider.GetRequiredService<CatalogoInicialService>().IntegrarCatalogoAsync(claves);
        }
        else if (comando == "crear-encargado")
        {
            await servicio.MostrarEspaciosAsync();

            Console.WriteLine();
            Console.WriteLine("REGISTRO DE ENCARGADO");
            Console.WriteLine("--------------------------------");

            Console.Write("Nombre completo: ");
            string nombre = Console.ReadLine() ?? "";

            Console.Write("Correo institucional: ");
            string correo = Console.ReadLine() ?? "";

            Console.Write("ID del espacio: ");

            if (!int.TryParse(
                Console.ReadLine(), out int idEspacio
            ) || idEspacio <= 0)
            {
                Console.WriteLine("ID de espacio invalido.");
                return;
            }

            var espacio = await db.Set<ReservasApi.Models.EspacioModel>()
                .AsNoTracking()
                .Include(e => e.Encargado)
                .FirstOrDefaultAsync(
                    e => e.IdEspacio == idEspacio
                );

            if (espacio == null)
            {
                Console.WriteLine("El espacio no existe.");
                return;
            }

            Console.Write("Contraseña: ");
            string contrasena = LeerContrasena();

            Console.Write("Confirmar contraseña: ");
            string confirmacion = LeerContrasena();

            if (contrasena != confirmacion)
            {
                Console.WriteLine(
                    "Las contraseñas no coinciden."
                );
                return;
            }

            Console.WriteLine();
            Console.WriteLine("CONFIRMAR REGISTRO");
            Console.WriteLine("--------------------------------");

            Console.WriteLine($"Nombre: {nombre}");
            Console.WriteLine($"Correo: {correo}");
            Console.WriteLine("Rol: Encargado");
            Console.WriteLine($"Espacio: {espacio.Nombre}");

            Console.WriteLine(
                $"Encargado actual: {espacio.Encargado?.Nombre}"
            );

            Console.WriteLine();
            Console.WriteLine(
                "Esta operacion reemplazara al encargado asignado al espacio."
            );

            Console.Write(
                "Escriba SI para confirmar: "
            );

            string respuesta = Console.ReadLine() ?? "";

            if (respuesta.Trim().ToUpperInvariant() != "SI")
            {
                Console.WriteLine("Operacion cancelada.");
                return;
            }

            await servicio.CrearEncargadoAsync(
                nombre,
                correo,
                contrasena,
                idEspacio,
                espacio.IdEncargado
            );
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error: {ex.Message}");
        Environment.ExitCode = 1;
    }

    return;
}

// Verificar la conexion y los datos minimos.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<ReservasDbContext>();

    try
    {
        if (await db.Database.CanConnectAsync())
        {
            Console.WriteLine("OK PostgreSQL conectado");

            await SeedMinimoAsync(db);

            await AsegurarCarrerasYAreasAsync(db);
        }
        else
        {
            Console.WriteLine(
                "WARN No se pudo conectar a PostgreSQL"
            );
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine("WARN BD: " + ex.Message);
    }
}

static async Task SeedMinimoAsync(ReservasDbContext db)
{
    // Roles.
    if (!await db.Roles.AnyAsync())
    {
        db.Roles.AddRange(
            new ReservasApi.Models.RolModel
            {
                IdRol = 1,
                NombreRol = "estudiante"
            },

            new ReservasApi.Models.RolModel
            {
                IdRol = 2,
                NombreRol = "docente"
            },

            new ReservasApi.Models.RolModel
            {
                IdRol = 3,
                NombreRol = "encargado"
            }
        );

        await db.SaveChangesAsync();

        Console.WriteLine("Seed: roles creados");
    }

    // Carreras.
    if (!await db.Carreras.AnyAsync())
    {
        db.Carreras.AddRange(
            new ReservasApi.Models.CarreraModel
            {
                Nombre = "Ingeniería de Sistemas Informáticos"
            },

            new ReservasApi.Models.CarreraModel
            {
                Nombre = "Ingeniería Industrial"
            },

            new ReservasApi.Models.CarreraModel
            {
                Nombre = "Licenciatura en Informática"
            }
        );

        await db.SaveChangesAsync();

        Console.WriteLine("Seed: carreras creadas");
    }

    // Areas academicas.
    if (!await db.AreasAcademicas.AnyAsync())
    {
        db.AreasAcademicas.AddRange(
            new ReservasApi.Models.AreaAcademicaModel
            {
                Nombre = "Área de Informática"
            },

            new ReservasApi.Models.AreaAcademicaModel
            {
                Nombre = "Área de Ingeniería"
            },

            new ReservasApi.Models.AreaAcademicaModel
            {
                Nombre = "Área de Ciencias Básicas"
            }
        );

        await db.SaveChangesAsync();

        Console.WriteLine("Seed: áreas creadas");
    }
}

// Registrar las carreras y áreas académicas de la facultad si aún no existen.
// Solo inserta lo que falta (no modifica ni elimina registros). Las nuevas
// carreras y áreas reciben acceso provisional a todos los espacios, igual que
// las existentes, para que sus usuarios puedan consultar y reservar.
static async Task AsegurarCarrerasYAreasAsync(ReservasDbContext db)
{
    var nombresCarreras = new[]
    {
        "Ingeniería Industrial",
        "Licenciatura en Física",
        "Licenciatura en Biología",
        "Licenciatura en Química"
    };

    var nombresAreas = new[]
    {
        "Departamento de Ciencias Naturales y Matemática",
        "Departamento de Ingeniería y Arquitectura",
        "Edificio de Biblioteca"
    };

    await using var tx = await db.Database.BeginTransactionAsync();

    var nuevasCarreras = new List<ReservasApi.Models.CarreraModel>();
    foreach (var nombre in nombresCarreras)
    {
        if (!await db.Carreras.AnyAsync(c => c.Nombre == nombre))
        {
            var carrera = new ReservasApi.Models.CarreraModel { Nombre = nombre };
            db.Carreras.Add(carrera);
            nuevasCarreras.Add(carrera);
        }
    }

    var nuevasAreas = new List<ReservasApi.Models.AreaAcademicaModel>();
    foreach (var nombre in nombresAreas)
    {
        if (!await db.AreasAcademicas.AnyAsync(a => a.Nombre == nombre))
        {
            var area = new ReservasApi.Models.AreaAcademicaModel { Nombre = nombre };
            db.AreasAcademicas.Add(area);
            nuevasAreas.Add(area);
        }
    }

    if (nuevasCarreras.Count == 0 && nuevasAreas.Count == 0)
    {
        return;
    }

    await db.SaveChangesAsync();

    var espacios = await db.Espacios.Select(e => e.IdEspacio).ToListAsync();
    foreach (var idEspacio in espacios)
    {
        foreach (var carrera in nuevasCarreras)
        {
            db.AccesosEspacio.Add(new ReservasApi.Models.AccesoEspacioModel
            {
                IdEspacio = idEspacio,
                IdCarrera = carrera.IdCarrera
            });
        }

        foreach (var area in nuevasAreas)
        {
            db.AccesosEspacio.Add(new ReservasApi.Models.AccesoEspacioModel
            {
                IdEspacio = idEspacio,
                IdArea = area.IdArea
            });
        }
    }

    await db.SaveChangesAsync();
    await tx.CommitAsync();

    Console.WriteLine($"Catálogo: {nuevasCarreras.Count} carreras y {nuevasAreas.Count} áreas agregadas con acceso a {espacios.Count} espacios.");
}

// Leer una contraseña sin mostrar sus caracteres.
static string LeerContrasena()
{
    var contrasena = new StringBuilder();

    while (true)
    {
        var tecla = Console.ReadKey(true);

        if (tecla.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            break;
        }

        if (tecla.Key == ConsoleKey.Backspace)
        {
            if (contrasena.Length > 0)
            {
                contrasena.Length--;

                Console.Write("\b \b");
            }
        }
        else if (!char.IsControl(tecla.KeyChar))
        {
            contrasena.Append(tecla.KeyChar);

            Console.Write("*");
        }
    }

    return contrasena.ToString();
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