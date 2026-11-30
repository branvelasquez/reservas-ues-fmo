
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;
using ReservasApi.Models;

namespace ReservasApi.Services;

public class CatalogoInicialService
{
    private readonly ReservasDbContext _db;

    public CatalogoInicialService(ReservasDbContext db)
    {
        _db = db;
    }

    public async Task IntegrarCatalogoAsync(
        string[] contrasenas)
    {
        if (contrasenas.Length != 5 ||
            contrasenas.Any(c =>
                string.IsNullOrWhiteSpace(c) ||
                c.Length < 12 ||
                System.Text.Encoding.UTF8.GetByteCount(c) > 72) ||
            contrasenas.Distinct().Count() != 5)
        {
            throw new InvalidOperationException(
                "Se requieren cinco contraseñas diferentes y validas."
            );
        }

        await using var transaccion =
            await _db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable
            );

        if (await _db.Espacios.AnyAsync())
        {
            throw new InvalidOperationException("El catalogo ya contiene espacios. No se modificaron registros existentes.");
        }

        if (!await _db.Roles.AnyAsync(r => r.IdRol == 3))
        {
            throw new InvalidOperationException(
                "No existe el rol de encargado."
            );
        }

        var carreras = await _db.Carreras
            .Select(c => c.IdCarrera)
            .ToListAsync();

        var areas = await _db.AreasAcademicas
            .Select(a => a.IdArea)
            .ToListAsync();

        if (carreras.Count == 0 || areas.Count == 0)
        {
            throw new InvalidOperationException(
                "No existen carreras o areas academicas registradas."
            );
        }

        // Registrar los encargados.

        var mirian = await CrearEncargadoAsync(
            "Mirian Rosales",
            "mirianrosales@ues.edu.sv",
            contrasenas[0]
        );

        var quimica = await CrearEncargadoAsync(
            "Encargado de Química",
            "quimica@ues.edu.sv",
            contrasenas[1]
        );

        var jazmin = await CrearEncargadoAsync(
            "Ing. Jazmín",
            "jazmin@ues.edu.sv",
            contrasenas[2]
        );

        var biologia = await CrearEncargadoAsync(
            "Encargado de Biología",
            "biologia@ues.edu.sv",
            contrasenas[3]
        );

        var astrid = await CrearEncargadoAsync(
            "Astrid Hernández",
            "astridhernandes@ues.edu.sv",
            contrasenas[4]
        );

        const string ciencias =
            "Departamento de Ciencias Naturales y Matemática";

        // LABORATORIO DE FISICA

        var labFisica = await CrearEspacioAsync(
            "Laboratorio de Física",
            "laboratorio",
            ciencias,
            25,
            mirian.IdUsuario
        );

        await RegistrarEquiposAsync(labFisica.IdEspacio,
            new string[]
            {
                "Vasos de precipitados",
                "Probeta",
                "Tubo Pitot",
                "Cronómetro",
                "Termómetro",
                "Resorte",
                "Péndulo",
                "Cubetas de ondas",
                "Polea"
            }
        );

        // LABORATORIO DE QUIMICA

        var labQuimica = await CrearEspacioAsync(
            "Laboratorio de Química",
            "laboratorio",
            ciencias,
            50,
            quimica.IdUsuario
        );

        await RegistrarEquiposAsync(labQuimica.IdEspacio,
            new string[]
            {
                "Tubos de ensayo",
                "Matraces aforados",
                "Pipetas volumétricas",
                "Vasos de precipitados",
                "Buretas",
                "Mechero Bunsen",
                "Pinzas para tubos de ensayo",
                "Soportes de buretas",
                "Microscopios",
                "Crisoles",
                "Embudos de separación",
                "Desecadores",
                "Centrífugas",
                "Recipientes de almacenamiento",
                "Pinzas para crisol",
                "Varillas de agitación",
                "Tubos de Nessler",
                "Bastoncillos de vidrio",
                "Pinzas para buretas",
                "Condensadores"
            }
        );

        // LABORATORIO DE INDUSTRIAL

        var labIndustrial = await CrearEspacioAsync(
            "Laboratorio de Industrial",
            "laboratorio",
            "Departamento de Ingeniería y Arquitectura",
            25,
            jazmin.IdUsuario
        );

        await RegistrarEquiposAsync(labIndustrial.IdEspacio,
            new string[]
            {
                "Llaves fijas",
                "Llaves ajustables",
                "Destornilladores",
                "Alicates",
                "Llaves Allen",
                "Martillos",
                "Seguetas",
                "Cinceles",
                "Limas",
                "Tijeras para metal",
                "Cinta métrica",
                "Regla metálica",
                "Escuadra",
                "Transportador",
                "Nivel de burbuja",
                "Prensas manuales",
                "Tornillos de banco",
                "Sargentos",
                "Pinzas de presión",
                "Mordazas"
            }
        );

        // LABORATORIO DE BIOLOGIA

        var labBiologia = await CrearEspacioAsync(
            "Laboratorio de Biología",
            "laboratorio",
            ciencias,
            25,
            biologia.IdUsuario
        );

        await RegistrarEquiposAsync(labBiologia.IdEspacio,
            new string[]
            {
                "Microscopio óptico",
                "Centrífuga",
                "Balanza analítica",
                "Incubadora",
                "Autoclave",
                "Medidor de pH",
                "Baño María",
                "Refrigerador de laboratorio",
                "Vasos de precipitados",
                "Probetas",
                "Matraces",
                "Tubos de ensayo",
                "Pipetas",
                "Micropipetas",
                "Cuentagotas",
                "Propipetas",
                "Pinzas",
                "Tijeras",
                "Bisturíes",
                "Agujas de disección",
                "Placas Petri",
                "Portaobjetos",
                "Cubreobjetos",
                "Gradillas"
            }
        );

        // LABORATORIO DE REALIDAD VIRTUAL

        var labVirtual = await CrearEspacioAsync(
            "Laboratorio de Realidad Virtual",
            "laboratorio",
            "Biblioteca",
            25,
            astrid.IdUsuario
        );

        await RegistrarEquiposAsync(labVirtual.IdEspacio,
            new string[]
            {
                "Lentes de realidad virtual"
            }
        );

        // AULA DE COMPUTO A

        var computoA = await CrearEspacioAsync(
            "Aula de cómputo A",
            "aula_computo",
            "Edificio de Biblioteca",
            35,
            astrid.IdUsuario
        );

        await RegistrarComputadorasAsync(
            computoA.IdEspacio, 35
        );

        // AULA DE COMPUTO B

        var computoB = await CrearEspacioAsync(
            "Aula de cómputo B",
            "aula_computo",
            "Edificio de Biblioteca",
            40,
            astrid.IdUsuario
        );

        await RegistrarComputadorasAsync(
            computoB.IdEspacio, 40
        );

        // AULA DE COMPUTO C

        var computoC = await CrearEspacioAsync(
            "Aula de cómputo C",
            "aula_computo",
            "Edificio de Biblioteca",
            50,
            astrid.IdUsuario
        );

        await RegistrarComputadorasAsync(
            computoC.IdEspacio, 50
        );

        // Permisos iniciales para pruebas locales.

        var espacios = new EspacioModel[]
        {
            labFisica,
            labQuimica,
            labIndustrial,
            labBiologia,
            labVirtual,
            computoA,
            computoB,
            computoC
        };

        foreach (var espacio in espacios)
        {
            await RegistrarAccesosAsync(
                espacio.IdEspacio,
                carreras,
                areas
            );
        }

        await _db.SaveChangesAsync();

        await transaccion.CommitAsync();

        Console.WriteLine();
        Console.WriteLine("======================================");
        Console.WriteLine(" CATALOGO INTEGRADO CORRECTAMENTE");
        Console.WriteLine("======================================");
        Console.WriteLine("Encargados: 5");
        Console.WriteLine("Laboratorios: 5");
        Console.WriteLine("Aulas de computo: 3");
        Console.WriteLine("Espacios: 8");
        Console.WriteLine("Capacidad total: 275");
        Console.WriteLine("Computadoras: 125");
        Console.WriteLine("Permisos de acceso registrados");
        Console.WriteLine("======================================");
    }

    // Crear encargado sin duplicar cuentas.

    private async Task<UsuarioModel> CrearEncargadoAsync(
        string nombre,
        string correo,
        string contrasena)
    {
        var existente = await _db.Usuarios
            .FirstOrDefaultAsync(
                u => u.CorreoInstitucional.ToLower() == correo
            );

        if (existente != null)
        {
            if (existente.IdRol != 3 ||
                existente.EstadoCuenta != "activa" ||
                existente.Nombre != nombre)
            {
                throw new InvalidOperationException(
                    $"La cuenta {correo} requiere revision."
                );
            }

            throw new InvalidOperationException($"Ya existe la cuenta {correo}; no se reemplazara su contraseña.");
        }

        var encargado = new UsuarioModel
        {
            Nombre = nombre,
            CorreoInstitucional = correo,
            IdRol = 3,
            IdCarrera = null,
            IdArea = null,
            EstadoCuenta = "activa",

            ContrasenaHash =
                BCrypt.Net.BCrypt.HashPassword(contrasena),

            CreadoEn = DateTime.SpecifyKind(
                DateTime.Now,
                DateTimeKind.Unspecified
            )
        };

        _db.Usuarios.Add(encargado);

        await _db.SaveChangesAsync();

        return encargado;
    }

    // Crear espacio sin modificar espacios existentes.

    private async Task<EspacioModel> CrearEspacioAsync(
        string nombre,
        string tipo,
        string ubicacion,
        int capacidad,
        int idEncargado)
    {
        var existente = await _db.Set<EspacioModel>()
            .FirstOrDefaultAsync(
                e => e.Nombre.ToLower() == nombre.ToLower()
            );

        if (existente != null)
        {
            if (existente.IdEncargado != idEncargado ||
                existente.Tipo != tipo)
            {
                throw new InvalidOperationException(
                    $"El espacio {nombre} requiere revision."
                );
            }

            return existente;
        }

        var espacio = new EspacioModel
        {
            Nombre = nombre,
            Tipo = tipo,
            Ubicacion = ubicacion,
            Capacidad = capacidad,
            IdEncargado = idEncargado,
            Estado = "activo"
        };

        _db.Set<EspacioModel>().Add(espacio);

        await _db.SaveChangesAsync();

        return espacio;
    }

    // Registrar los equipos de cada espacio.

    private async Task RegistrarEquiposAsync(
        int idEspacio,
        string[] nombres)
    {
        var existentes = await _db.Set<EquipoModel>()
            .Where(e => e.IdEspacio == idEspacio)
            .Select(e => e.Nombre)
            .ToListAsync();

        var registrados = new HashSet<string>(
            existentes,
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var nombre in nombres)
        {
            if (registrados.Add(nombre))
            {
                var equipo = new EquipoModel
                {
                    IdEspacio = idEspacio,
                    Nombre = nombre,
                    Estado = "disponible"
                };

                _db.Set<EquipoModel>().Add(equipo);
            }
        }

        await _db.SaveChangesAsync();
    }

    // Registrar las computadoras individualmente.

    private async Task RegistrarComputadorasAsync(
        int idEspacio,
        int cantidad)
    {
        var nombres = new List<string>();

        for (int i = 1; i <= cantidad; i++)
        {
            nombres.Add($"PC-{i:D3}");
        }

        await RegistrarEquiposAsync(
            idEspacio,
            nombres.ToArray()
        );
    }

    // Registrar permisos por carrera y area academica.

    private async Task RegistrarAccesosAsync(
        int idEspacio,
        List<int> carreras,
        List<int> areas)
    {
        var accesos = await _db.Set<AccesoEspacioModel>()
            .Where(a => a.IdEspacio == idEspacio)
            .ToListAsync();

        foreach (var idCarrera in carreras)
        {
            bool existe = accesos.Any(
                a => a.IdCarrera == idCarrera &&
                     a.IdArea == null
            );

            if (!existe)
            {
                _db.Set<AccesoEspacioModel>().Add(
                    new AccesoEspacioModel
                    {
                        IdEspacio = idEspacio,
                        IdCarrera = idCarrera,
                        IdArea = null
                    }
                );
            }
        }

        foreach (var idArea in areas)
        {
            bool existe = accesos.Any(
                a => a.IdArea == idArea &&
                     a.IdCarrera == null
            );

            if (!existe)
            {
                _db.Set<AccesoEspacioModel>().Add(
                    new AccesoEspacioModel
                    {
                        IdEspacio = idEspacio,
                        IdCarrera = null,
                        IdArea = idArea
                    }
                );
            }
        }

        await _db.SaveChangesAsync();
    }
}
