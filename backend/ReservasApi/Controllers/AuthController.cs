using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReservasApi.Services;

namespace ReservasApi.Controllers;

[ApiController]
[Route("api/auth")]

//cumplimos el req nf 3 con seguridad de acceso (endpoints protegidos por defecto salvo los marcadores con [AllowAnonymous])
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;
    public AuthController(AuthService auth)
    {
        
        _auth = auth;   
    }

    public record LoginBody(string Correo, string Contrasenia);
    public record RegisterBody(string NombreUsuario, string CorreoUsuario, string Contrasenia, short IdRol = 1, int? IdCarrera = null, int? IdArea = null);

    [HttpPost("login")]
    [AllowAnonymous] //atributo que indica que no requiere autenticación ni autorización para ser accedido, el cual permite iniciar sesión con credenciales sin token previo req 2
    public async Task<IActionResult> Login([FromBody] LoginBody body)
    {
        //validacion de credenciales obligatorias antes de autentificar req 2
        if (string.IsNullOrWhiteSpace(body.Correo) || string.IsNullOrWhiteSpace(body.Contrasenia))
            return BadRequest(new { error = "Correo y contraseña requeridos" });
        
        //verificar usuario, estado de cuenta y hash de contraseña en authservice req 2 y 3
        var r = await _auth.LoginAsync(body.Correo, body.Contrasenia);
        if (r is null)
        {
            //rechaza acceso si las credenciales son inválidas o la cuenta está desactivada req 2
             return Unauthorized(new { error = "Correo o contraseña incorrectos" });
        }
       
        return Ok(r);
    }

    [HttpPost("solicitar-acceso")]
    [AllowAnonymous] //req 22 endpoint público de autorregistro de usuario
    public async Task<IActionResult> Register([FromBody] RegisterBody body)
    {
        //valida campos obligatorios para el registro req 22
        if(string.IsNullOrWhiteSpace(body.NombreUsuario) || string.IsNullOrWhiteSpace(body.CorreoUsuario) || string.IsNullOrWhiteSpace(body.Contrasenia))
        {
            return BadRequest(new {error = "Nombre, correo y contraseña requeridos"});
        }

        //validación de dominio institucional y datos académicos según rol req 22, 25 y rn 14
        var correoNormalizado = body.CorreoUsuario.Trim().ToLowerInvariant();
        if (!correoNormalizado.EndsWith("@ues.edu.sv"))
        {
            return BadRequest(new { error = "Debe utilizar un correo institucional (@ues.edu.sv)" });
        }
        if (body.IdRol == 1 && !body.IdCarrera.HasValue)
        {
            return BadRequest(new { error = "Debe indicar la carrera para el rol de estudiante" });
        }
        if (body.IdRol == 2 && !body.IdArea.HasValue)
        {
            return BadRequest(new { error = "Debe indicar el área académica para el rol de docente" });
        }

        try
        {
            //req 22 y req no funcional 3;; crea el usuario en el sistema (el hasheo de contraseña se realiza en authservice)
            var u = await _auth.RegisterAsync(body.NombreUsuario, body.CorreoUsuario, body.Contrasenia, body.IdRol, body.IdCarrera, body.IdArea);
            
            return StatusCode(201, new { message = "Cuenta creada. Ya puedes iniciar sesión.", user = u });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch(InvalidOperationException ex)
        {
            //evita duplicidad de cuentas en el mismo correo req 22
            return Conflict(new {error = ex.Message });
        }
    }

    [HttpGet("me")]
    [Authorize] //consulta identidad y rol del usuario autentificado req 1, 2 y req no funcional 3
    public IActionResult Me()
    {
        //expone claims del token para restringir vistas y acciones según el rol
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
