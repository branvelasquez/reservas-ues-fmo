using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ReservasApi.Data;
using ReservasApi.Models;

namespace ReservasApi.Services;

public record AuthUserDto(int IdUsuario, string NombreUsuario, string CorreoUsuario, short IdRol, string NombreRol);
public record LoginResponse(string Token, AuthUserDto User);

/// <summary>
/// Autenticación alineada al esquema de reservas_ues_fmo.sql:
/// - usuario.estado_cuenta: pendiente_verificacion | activa | desactivada
/// - ck_usuario_perfil_rol: rol 1 + carrera, rol 2 + area, rol 3 sin ambos
/// - token_correo.tipo: verificacion | recuperacion
/// </summary>
public class AuthService
{
    private readonly ReservasDbContext _db;
    private readonly IConfiguration _cfg;
    private readonly IEmailService _email;
    private readonly ILogger<AuthService> _log;

    private static readonly Dictionary<string, string> DemoPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["admin@ues.edu.sv"] = "Admin123!",
        ["encargada@ues.edu.sv"] = "Encargado123!",
        ["academica@ues.edu.sv"] = "Academica123!",
        ["docente1@ues.edu.sv"] = "Docente123!",
        ["docente2@ues.edu.sv"] = "Docente123!",
    };

    public AuthService(ReservasDbContext db, IConfiguration cfg, IEmailService email, ILogger<AuthService> log)
    {
        _db = db;
        _cfg = cfg;
        _email = email;
        _log = log;
    }

    /// <summary>TIMESTAMP without time zone en PostgreSQL → Kind Unspecified.</summary>
    private static DateTime NowDb() =>
        DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);

    public async Task<LoginResponse?> LoginAsync(string correo, string pass)
    {

        var user = await _db.Usuarios.Include(u => u.Rol)
            .FirstOrDefaultAsync(u => u.CorreoInstitucional.ToLower() == correo.ToLower());

        // Solo estado_cuenta = 'activa' puede entrar (CHECK de la BD)
        if (user is null || user.EstadoCuenta != "activa") return null;

        if (!OkPassword(correo, pass, user.ContrasenaHash)) return null;

        var dto = new AuthUserDto(
            user.IdUsuario, user.Nombre, user.CorreoInstitucional,
            user.IdRol, user.Rol?.NombreRol ?? "");
        return new LoginResponse(MakeToken(dto), dto);
    }

    public async Task<(AuthUserDto User, string Codigo)> RegisterAsync(
        string nombre, string correo, short idRol = 1, int? idCarrera = null, int? idArea = null)
    {
        var correoNorm = correo.Trim().ToLowerInvariant();

        // Índice único ux_usuario_correo (lower)
        if (await _db.Usuarios.AnyAsync(u => u.CorreoInstitucional.ToLower() == correoNorm))
            throw new InvalidOperationException("Ya existe un usuario con ese correo");

        // Auto-registro solo estudiante (1) o docente (2). Encargado (3) no se auto-registra.
        if (idRol is not (1 or 2))
            throw new InvalidOperationException("Solo se permite registro de estudiantes (rol 1) o docentes (rol 2)");

        if (!await _db.Roles.AnyAsync(r => r.IdRol == idRol))
            throw new InvalidOperationException(
                "No existen roles en la base de datos. Ejecutá el script db/reservas_ues_fmo.sql o reiniciá el API para el seed automático.");

        // Respetar CONSTRAINT ck_usuario_perfil_rol exactamente
        int? carreraFinal = null;
        int? areaFinal = null;

        if (idRol == 1)
        {
            // Estudiante: id_carrera NOT NULL, id_area NULL
            carreraFinal = await ResolverCarreraAsync(idCarrera);
            areaFinal = null;
        }
        else
        {
            // Docente: id_area NOT NULL, id_carrera NULL
            areaFinal = await ResolverAreaAsync(idArea);
            carreraFinal = null;
        }

        // contrasena_hash es NOT NULL → placeholder hasta que confirme y cree su clave
        var placeholderHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N"));


        var u = new UsuarioModel
        {
            IdRol = idRol,
            Nombre = nombre.Trim(),

            CorreoInstitucional = correo.Trim(),
            ContrasenaHash = placeholderHash,
            EstadoCuenta = "pendiente_verificacion", // DEFAULT de la BD
            IdCarrera = carreraFinal,
            IdArea = areaFinal,
            CreadoEn = NowDb()
        };

        _db.Usuarios.Add(u);
        await _db.SaveChangesAsync(); // genera id_usuario (IDENTITY)

        string nombreRol = idRol == 1 ? "estudiante" : "docente";
        try
        {
            await _db.Entry(u).Reference(x => x.Rol).LoadAsync();
            if (u.Rol != null) nombreRol = u.Rol.NombreRol;
        }
        catch { /* no crítico */ }

        // token_correo.tipo CHECK: solo 'verificacion' | 'recuperacion'
        var codigoCorto = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        var token = new TokenCorreoModel
        {
            IdUsuario = u.IdUsuario,
            Tipo = "verificacion",
            Codigo = codigoCorto,
            FechaExpira = NowDb().AddHours(24),
            Usado = false,
            CreadoEn = NowDb()
        };
        _db.TokensCorreo.Add(token);
        await _db.SaveChangesAsync();

        var baseUrl = _cfg["App:FrontendUrl"] ?? "http://localhost:4200";
        var link = $"{baseUrl}/confirmar?correo={Uri.EscapeDataString(u.CorreoInstitucional)}&codigo={codigoCorto}";

        try
        {
            await _email.EnviarCorreoVerificacionAsync(u.CorreoInstitucional, u.Nombre, codigoCorto, link);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Correo no enviado; código impreso en consola");
        }

        // Siempre mostrar código en consola del API (desarrollo)
        Console.WriteLine("========================================");
        Console.WriteLine(" CÓDIGO DE VERIFICACIÓN");
        Console.WriteLine($" Correo : {u.CorreoInstitucional}");
        Console.WriteLine($" Código : {codigoCorto}");
        Console.WriteLine($" Expira : {token.FechaExpira}");
        Console.WriteLine("========================================");

        var dto = new AuthUserDto(u.IdUsuario, u.Nombre, u.CorreoInstitucional, u.IdRol, nombreRol);
        return (dto, codigoCorto);
    }

    private async Task<int> ResolverCarreraAsync(int? idCarrera)
    {
        if (idCarrera.HasValue)
        {
            var exists = await _db.Carreras.AnyAsync(c => c.IdCarrera == idCarrera.Value);
            if (exists) return idCarrera.Value;
        }

        var primera = await _db.Carreras.OrderBy(c => c.IdCarrera).FirstOrDefaultAsync();
        if (primera != null) return primera.IdCarrera;

        // Crear una carrera mínima si la tabla está vacía (no se ejecutó el seed SQL)
        var nueva = new CarreraModel { Nombre = "Ingeniería de Sistemas Informáticos" };
        _db.Carreras.Add(nueva);
        await _db.SaveChangesAsync();
        return nueva.IdCarrera;
    }

    private async Task<int> ResolverAreaAsync(int? idArea)
    {
        if (idArea.HasValue)
        {
            var exists = await _db.AreasAcademicas.AnyAsync(a => a.IdArea == idArea.Value);
            if (exists) return idArea.Value;
        }

        var primera = await _db.AreasAcademicas.OrderBy(a => a.IdArea).FirstOrDefaultAsync();
        if (primera != null) return primera.IdArea;

        var nueva = new AreaAcademicaModel { Nombre = "Área de Informática" };
        _db.AreasAcademicas.Add(nueva);
        await _db.SaveChangesAsync();
        return nueva.IdArea;
    }

    public async Task ConfirmarCorreoAsync(string correo, string codigo)
    {
        var correoNorm = correo.Trim().ToLowerInvariant();
        var user = await _db.Usuarios
            .FirstOrDefaultAsync(u => u.CorreoInstitucional.ToLower() == correoNorm)
            ?? throw new InvalidOperationException("Usuario no encontrado");

        if (user.EstadoCuenta == "activa")
            throw new InvalidOperationException("La cuenta ya está activa");
        if (user.EstadoCuenta == "desactivada")
            throw new InvalidOperationException("La cuenta está desactivada");

        var ahora = NowDb();
        var token = await _db.TokensCorreo
            .Where(t => t.IdUsuario == user.IdUsuario
                        && t.Tipo == "verificacion"
                        && t.Codigo == codigo.Trim()
                        && !t.Usado
                        && t.FechaExpira > ahora)
            .OrderByDescending(t => t.CreadoEn)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Código inválido o expirado");

        token.Usado = true;
        await _db.SaveChangesAsync();
    }

    public async Task EstablecerContrasenaAsync(string correo, string codigo, string contrasena)
    {
        if (string.IsNullOrWhiteSpace(contrasena) || contrasena.Length < 8)
            throw new InvalidOperationException("La contraseña debe tener al menos 8 caracteres");

        var correoNorm = correo.Trim().ToLowerInvariant();
        var user = await _db.Usuarios
            .FirstOrDefaultAsync(u => u.CorreoInstitucional.ToLower() == correoNorm)
            ?? throw new InvalidOperationException("Usuario no encontrado");

        if (user.EstadoCuenta == "activa")
            throw new InvalidOperationException("La cuenta ya tiene contraseña y está activa");
        if (user.EstadoCuenta == "desactivada")
            throw new InvalidOperationException("La cuenta está desactivada");

        var ahora = NowDb();
        var token = await _db.TokensCorreo
            .Where(t => t.IdUsuario == user.IdUsuario
                        && t.Tipo == "verificacion"
                        && t.Codigo == codigo.Trim()
                        && t.FechaExpira > ahora)
            .OrderByDescending(t => t.CreadoEn)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Código inválido o expirado. Confirmá el correo primero.");

        token.Usado = true;
        user.ContrasenaHash = BCrypt.Net.BCrypt.HashPassword(contrasena);
        user.EstadoCuenta = "activa";
        await _db.SaveChangesAsync();
    }

    public async Task ReenviarCodigoAsync(string correo)
    {
        var correoNorm = correo.Trim().ToLowerInvariant();
        var user = await _db.Usuarios
            .FirstOrDefaultAsync(u => u.CorreoInstitucional.ToLower() == correoNorm)
            ?? throw new InvalidOperationException("Usuario no encontrado");

        if (user.EstadoCuenta == "activa")
            throw new InvalidOperationException("La cuenta ya está activa");

        var anteriores = await _db.TokensCorreo
            .Where(t => t.IdUsuario == user.IdUsuario && t.Tipo == "verificacion" && !t.Usado)
            .ToListAsync();
        foreach (var t in anteriores) t.Usado = true;

        var codigoCorto = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        _db.TokensCorreo.Add(new TokenCorreoModel
        {
            IdUsuario = user.IdUsuario,
            Tipo = "verificacion",
            Codigo = codigoCorto,
            FechaExpira = NowDb().AddHours(24),
            Usado = false,
            CreadoEn = NowDb()
        });
        await _db.SaveChangesAsync();

        var baseUrl = _cfg["App:FrontendUrl"] ?? "http://localhost:4200";
        var link = $"{baseUrl}/confirmar?correo={Uri.EscapeDataString(user.CorreoInstitucional)}&codigo={codigoCorto}";
        await _email.EnviarCorreoVerificacionAsync(user.CorreoInstitucional, user.Nombre, codigoCorto, link);

        Console.WriteLine("========================================");
        Console.WriteLine(" CÓDIGO REENVIADO");
        Console.WriteLine($" Correo : {user.CorreoInstitucional}");
        Console.WriteLine($" Código : {codigoCorto}");
        Console.WriteLine("========================================");
    }

    private static bool OkPassword(string correo, string plain, string hash)
    {
        if (!string.IsNullOrEmpty(hash) && hash.StartsWith("$2")
            && !hash.Contains("REEMPLAZAR", StringComparison.OrdinalIgnoreCase))
        {
            try { if (BCrypt.Net.BCrypt.Verify(plain, hash)) return true; }
            catch { }
        }
        if (DemoPasswords.TryGetValue(correo.Trim(), out var expected) && plain == expected)
            return true;
        if (hash.Contains("REEMPLAZAR", StringComparison.OrdinalIgnoreCase) && plain == "Admin123!")
            return true;
        return false;
    }

    private string MakeToken(AuthUserDto u)
    {
        var keyText = _cfg["Jwt:Key"] ?? "UES_FMO_Reservas_Clave_Secreta_Minimo_32_Caracteres_2026";
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var hours = int.Parse(_cfg["Jwt:ExpiresHours"] ?? "8");
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, u.IdUsuario.ToString()),
            new Claim(ClaimTypes.Email, u.CorreoUsuario),
            new Claim(ClaimTypes.Name, u.NombreUsuario),
            new Claim(ClaimTypes.Role, u.IdRol.ToString()),
            new Claim("nombre_rol", u.NombreRol)
        };
        var token = new JwtSecurityToken(
            _cfg["Jwt:Issuer"] ?? "ReservasApi",
            _cfg["Jwt:Audience"] ?? "ReservasClient",
            claims,
            expires: DateTime.UtcNow.AddHours(hours),
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
