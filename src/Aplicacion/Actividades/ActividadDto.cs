

namespace ServiciosEstudiantiles.Aplicacion.Actividades;

public record ActividadDto(
    int Id,
    string Nombre,
    int DeporteId,
    string Deporte,
    string Horario,
    int? CoachId,
    string Coach,
    string? Instructor,
    int CupoMaximo,
    int CupoDisponible,
    IReadOnlyList<int> TiposDocumentoRequeridos);

public record GuardarActividadSolicitud(
    string Nombre,
    int DeporteId,
    string Horario,
    int CupoMaximo,
    List<int>? TiposDocumentoRequeridos,
    int? CoachId,
    string? DeporteNuevo = null);
