using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReservasApi.Services;

namespace ReservasApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;
    private readonly ILogger<AuthController> _log;

    public AuthController(AuthService auth, ILogger<AuthController> log)
    {
        _auth = auth;
        _log = log;
    }

    public record LoginBody(string Correo, string Contrasenia);
    public record RegisterBody(string NombreUsuario, string CorreoUsuario, short IdRol = 1, int? IdCarrera = null, int? IdArea = null);
    public record ConfirmarBody(string Correo, string Codigo);
    public record EstablecerContrasenaBody(string Correo, string Codigo, string Contrasenia);
    public record ReenviarBody(string Correo);

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginBody body)
    {
        if (string.IsNullOrWhiteSpace(body.Correo) || string.IsNullOrWhiteSpace(body.Contrasenia))
            return BadRequest(new { error = "Correo y contraseña requeridos" });

        try
        {
            var r = await _auth.LoginAsync(body.Correo, body.Contrasenia);
            if (r is null)
                return Unauthorized(new { error = "Correo o contraseña incorrectos, o la cuenta aún no está confirmada/activada" });
            return Ok(r);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error en login");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("solicitar-acceso")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterBody body)
    {
        if (string.IsNullOrWhiteSpace(body.NombreUsuario) || string.IsNullOrWhiteSpace(body.CorreoUsuario))
            return BadRequest(new { error = "Nombre y correo requeridos" });

        var correoNormalizado = body.CorreoUsuario.Trim().ToLowerInvariant();
        if (!correoNormalizado.EndsWith("@ues.edu.sv"))
            return BadRequest(new { error = "Debe utilizar un correo institucional (@ues.edu.sv)" });

        if (body.IdRol == 1 && body.IdCarrera is null)
            return BadRequest(new { error = "Debe indicar la carrera para el rol de estudiante" });

        if (body.IdRol == 2 && body.IdArea is null)
            return BadRequest(new { error = "Debe indicar el área académica para el rol de docente" });

        try
        {
            var (u, _) = await _auth.RegisterAsync(
                body.NombreUsuario, body.CorreoUsuario, body.IdRol, body.IdCarrera, body.IdArea);

            return StatusCode(201, new
            {
                message = "Cuenta creada. Revisá la consola del backend para el código de verificación. Después confirmá el correo y creá tu contraseña.",
                user = u
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            // Evita duplicidad de cuentas en el mismo correo (req 22)
            return Conflict(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            // Devolver el mensaje real para poder depurar (FK, timestamp, etc.)
            _log.LogError(ex, "Error en registro");
            var detail = ex.InnerException?.Message ?? ex.Message;
            return StatusCode(500, new { error = detail });
        }
    }

    [HttpPost("confirmar-correo")]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmarCorreo([FromBody] ConfirmarBody body)
    {
        if (string.IsNullOrWhiteSpace(body.Correo) || string.IsNullOrWhiteSpace(body.Codigo))
            return BadRequest(new { error = "Correo y código requeridos" });

        try
        {
            await _auth.ConfirmarCorreoAsync(body.Correo, body.Codigo);
            return Ok(new { message = "Correo confirmado correctamente. Ahora puedes crear tu contraseña." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error en confirmar correo");
            return StatusCode(500, new { error = ex.InnerException?.Message ?? ex.Message });
        }
    }

    [HttpGet("confirmar-correo")]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmarCorreoGet([FromQuery] string correo, [FromQuery] string codigo)
    {
        if (string.IsNullOrWhiteSpace(correo) || string.IsNullOrWhiteSpace(codigo))
            return BadRequest(new { error = "Correo y código requeridos" });

        try
        {
            await _auth.ConfirmarCorreoAsync(correo, codigo);
            return Ok(new { message = "Correo confirmado correctamente. Ahora puedes crear tu contraseña." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.InnerException?.Message ?? ex.Message });
        }
    }

    [HttpPost("establecer-contrasena")]
    [AllowAnonymous]
    public async Task<IActionResult> EstablecerContrasena([FromBody] EstablecerContrasenaBody body)
    {
        if (string.IsNullOrWhiteSpace(body.Correo) || string.IsNullOrWhiteSpace(body.Codigo) || string.IsNullOrWhiteSpace(body.Contrasenia))
            return BadRequest(new { error = "Correo, código y contraseña requeridos" });

        try
        {
            await _auth.EstablecerContrasenaAsync(body.Correo, body.Codigo, body.Contrasenia);
            return Ok(new { message = "Contraseña establecida. Ya puedes iniciar sesión." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error en establecer contraseña");
            return StatusCode(500, new { error = ex.InnerException?.Message ?? ex.Message });
        }
    }

    [HttpPost("reenviar-codigo")]
    [AllowAnonymous]
    public async Task<IActionResult> ReenviarCodigo([FromBody] ReenviarBody body)
    {
        if (string.IsNullOrWhiteSpace(body.Correo))
            return BadRequest(new { error = "Correo requerido" });

        try
        {
            await _auth.ReenviarCodigoAsync(body.Correo);
            return Ok(new { message = "Se ha enviado un nuevo código de verificación. Revisá la consola del backend." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.InnerException?.Message ?? ex.Message });
        }
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        return Ok(new
        {
            id_usuario = User.FindFirstValue(ClaimTypes.NameIdentifier),
            nombre_usuario = User.FindFirstValue(ClaimTypes.Name),
            correo_usuario = User.FindFirstValue(ClaimTypes.Email),
            id_rol = User.FindFirstValue(ClaimTypes.Role),
            nombre_rol = User.FindFirstValue("nombre_rol")
        });
    }
}
