namespace ReservasApi.DTOs;

public record CrearSolicitudDto(
    int IdEspacio,
    int? IdCarrera,
    string Fecha,
    string HoraInicio,
    string HoraFin,
    string Asignatura,
    string DocenteResponsable,
    int Participantes,
    string Motivo,
    string? Tipo
);

public record DecisionSolicitudDto(short IdEstado, string? Motivo);

public record SolicitarCambioDto(string NuevaFecha, string NuevaHoraInicio, string NuevaHoraFin);

public record ResolverCambioDto(bool Aprobar, string? Motivo);

public record CancelarSolicitudDto(string? Motivo);

public class CambioPendienteDto
{
    public int IdCambio { get; set; }
    public string NuevaFecha { get; set; } = string.Empty;
    public string NuevaHoraInicio { get; set; } = string.Empty;
    public string NuevaHoraFin { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
}

public class ReservaListadoDto
{
    public int IdSolicitud { get; set; }
    public int IdEspacio { get; set; }
    public int? IdCarrera { get; set; }
    public string Asignatura { get; set; } = string.Empty;
    public string DocenteResponsable { get; set; } = string.Empty;
    public string Motivo { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public string Fecha { get; set; } = string.Empty;
    public string HoraInicio { get; set; } = string.Empty;
    public string HoraFin { get; set; } = string.Empty;
    public int Participantes { get; set; }
    public short IdEstado { get; set; }
    public string CodigoEstado { get; set; } = string.Empty;
    public string NombreEstado { get; set; } = string.Empty;
    public string NombreEspacio { get; set; } = string.Empty;
    public string NombreCarrera { get; set; } = string.Empty;
    public string Solicitante { get; set; } = string.Empty;
    public string? MotivoDecision { get; set; }
    public CambioPendienteDto? CambioPendiente { get; set; }
}

public class HistorialEstadoItemDto
{
    public int IdHistorial { get; set; }
    public int IdUsuario { get; set; }
    public string Usuario { get; set; } = string.Empty;
    public short? EstadoAnterior { get; set; }
    public string? NombreEstadoAnterior { get; set; }
    public short EstadoNuevo { get; set; }
    public string NombreEstadoNuevo { get; set; } = string.Empty;
    public string? Motivo { get; set; }
    public string FechaHora { get; set; } = string.Empty;
}

public class DecisionItemDto
{
    public int IdDecision { get; set; }
    public int? IdCambio { get; set; }
    public string TipoDecision { get; set; } = string.Empty;
    public int IdEncargado { get; set; }
    public string Encargado { get; set; } = string.Empty;
    public string Resultado { get; set; } = string.Empty;
    public string? Motivo { get; set; }
    public string FechaHora { get; set; } = string.Empty;
}

public class CambioHorarioItemDto
{
    public int IdCambio { get; set; }
    public string NuevaFecha { get; set; } = string.Empty;
    public string NuevaHoraInicio { get; set; } = string.Empty;
    public string NuevaHoraFin { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string FechaSolicitud { get; set; } = string.Empty;
}

public class HistorialSolicitudDto
{
    public int IdSolicitud { get; set; }
    public List<HistorialEstadoItemDto> HistorialEstados { get; set; } = new();
    public List<DecisionItemDto> Decisiones { get; set; } = new();
    public List<CambioHorarioItemDto> CambiosHorario { get; set; } = new();
}