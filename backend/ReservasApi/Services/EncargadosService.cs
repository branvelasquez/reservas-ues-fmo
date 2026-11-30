
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;
using ReservasApi.Models;

namespace ReservasApi.Services;

public class EncargadosService
{
    private readonly ReservasDbContext _db;

    public EncargadosService(ReservasDbContext db)
    {
        _db = db;
    }

    // Consultar los espacios y sus encargados actuales.
    public async Task MostrarEspaciosAsync()
    {
        var espacios = await _db.Set<EspacioModel>()
            .AsNoTracking()
            .Include(e => e.Encargado)
            .OrderBy(e => e.IdEspacio)
            .ToListAsync();

        Console.WriteLine();
        Console.WriteLine("ESPACIOS REGISTRADOS");
        Console.WriteLine("----------------------------------------");

        foreach (var espacio in espacios)
        {
            Console.WriteLine($"ID: {espacio.IdEspacio}");
            Console.WriteLine($"Espacio: {espacio.Nombre}");
            Console.WriteLine($"Ubicacion: {espacio.Ubicacion}");
            Console.WriteLine($"Estado: {espacio.Estado}");
            Console.WriteLine(
                $"Encargado: {espacio.Encargado?.Nombre ?? "No disponible"}"
            );

            Console.WriteLine("----------------------------------------");
        }

        if (espacios.Count == 0)
        {
            Console.WriteLine("No existen espacios registrados.");
        }
    }

    // Crear una cuenta de encargado y asignarle un espacio.
    public async Task CrearEncargadoAsync(
        string nombre,
        string correo,
        string contrasena,
        int idEspacio,
        int idEncargadoAnterior)
    {
        nombre = nombre.Trim();
        correo = correo.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new InvalidOperationException(
                "El nombre es obligatorio."
            );
        }

        if (!System.Net.Mail.MailAddress.TryCreate(
                correo, out var direccion) ||
            direccion.Address != correo ||
            !correo.EndsWith("@ues.edu.sv"))
        {
            throw new InvalidOperationException(
                "Debe ingresar un correo institucional valido."
            );
        }

        if (string.IsNullOrWhiteSpace(contrasena) ||
            contrasena.Length < 12 ||
            System.Text.Encoding.UTF8.GetByteCount(contrasena) > 72)
        {
            throw new InvalidOperationException(
                "La contraseña debe tener al menos 12 caracteres y un maximo de 72 bytes."
            );
        }

        await using var transaccion =
            await _db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable
            );

        var existeCorreo = await _db.Usuarios.AnyAsync(
            u => u.CorreoInstitucional.ToLower() == correo
        );

        if (existeCorreo)
        {
            throw new InvalidOperationException(
                "Ya existe un usuario con ese correo."
            );
        }

        var existeRol = await _db.Roles.AnyAsync(
            r => r.IdRol == 3
        );

        if (!existeRol)
        {
            throw new InvalidOperationException(
                "El rol de encargado no existe."
            );
        }

        var espacio = await _db.Set<EspacioModel>()
            .FirstOrDefaultAsync(
                e => e.IdEspacio == idEspacio
            );

        if (espacio == null)
        {
            throw new InvalidOperationException(
                "El espacio seleccionado no existe."
            );
        }

        if (espacio.IdEncargado != idEncargadoAnterior)
        {
            throw new InvalidOperationException(
                "La asignacion del espacio ha cambiado. Consulte nuevamente."
            );
        }

        var encargado = new UsuarioModel
        {
            Nombre = nombre,

            CorreoInstitucional = correo,

            IdRol = 3,

            IdCarrera = null,

            IdArea = null,

            ContrasenaHash =
                BCrypt.Net.BCrypt.HashPassword(contrasena),

            EstadoCuenta = "activa",

            CreadoEn = DateTime.SpecifyKind(
                DateTime.Now,
                DateTimeKind.Unspecified
            )
        };

        _db.Usuarios.Add(encargado);

        await _db.SaveChangesAsync();

        // Asociar el espacio con el nuevo encargado.
        espacio.IdEncargado = encargado.IdUsuario;

        await _db.SaveChangesAsync();

        await transaccion.CommitAsync();

        Console.WriteLine();
        Console.WriteLine("========================================");
        Console.WriteLine(" ENCARGADO REGISTRADO CORRECTAMENTE");
        Console.WriteLine("========================================");
        Console.WriteLine($"ID: {encargado.IdUsuario}");
        Console.WriteLine($"Nombre: {encargado.Nombre}");
        Console.WriteLine($"Correo: {encargado.CorreoInstitucional}");
        Console.WriteLine("Rol: Encargado");
        Console.WriteLine("Estado: Activa");
        Console.WriteLine($"Espacio asignado: {espacio.Nombre}");
        Console.WriteLine("========================================");
    }
}
