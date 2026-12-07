
using ServiciosEstudiantiles.Aplicacion.Actividades;
using ServiciosEstudiantiles.Aplicacion.Auth;
using ServiciosEstudiantiles.Aplicacion.Comun;
using ServiciosEstudiantiles.Aplicacion.Inscripciones;
using ServiciosEstudiantiles.Dominio.Asistencias;
using ServiciosEstudiantiles.Dominio.Comun;

namespace ServiciosEstudiantiles.Aplicacion.Asistencias;

public interface IAsistenciaRepositorio : IRepositorio<Asistencia> { }

public record AsistenciaItem(int AlumnoId, bool Presente);
public record RegistrarAsistenciaSolicitud(DateOnly Fecha, List<AsistenciaItem>? Asistencias);
public record AsistenciaAlumnoDto(int AlumnoId, string Nombre, string Correo, bool? Presente);

public record HistorialAlumnoDto(
    int AlumnoId,
    string Nombre,
    string Correo,
    int TotalPresentes,
    int TotalAusencias,
    double PorcentajeAsistencia
);

public record HistorialRegistroDto(
    int AlumnoId,
    string Nombre,
    string Correo,
    DateOnly Fecha,
    bool Presente
);

public record HistorialAsistenciaDto(
    string Actividad,
    IReadOnlyList<DateOnly> Fechas,
    IReadOnlyList<HistorialAlumnoDto> Alumnos,
    IReadOnlyList<HistorialRegistroDto> Registros
);

/// Pase de lista digital y consulta de historial (RF12).
public class AsistenciaServicio
{
    private readonly IAsistenciaRepositorio _asistencias;
    private readonly IActividadRepositorio _actividades;
    private readonly IInscripcionRepositorio _inscripciones;
    private readonly IUsuarioRepositorio _usuarios;
    private readonly TimeProvider _reloj;

    public AsistenciaServicio(
        IAsistenciaRepositorio asistencias,
        IActividadRepositorio actividades,
        IInscripcionRepositorio inscripciones,
        IUsuarioRepositorio usuarios,
        TimeProvider reloj)
    {
        _asistencias = asistencias;
        _actividades = actividades;
        _inscripciones = inscripciones;
        _usuarios = usuarios;
        _reloj = reloj;
    }

    public async Task<IReadOnlyList<AsistenciaAlumnoDto>> ListaAsync(
        UsuarioActual coach,
        int actividadId,
        DateOnly fecha)
    {
        await ValidarActividadDelCoachAsync(coach, actividadId);

        var inscripciones = await _inscripciones.BuscarAsync(
            i => i.ActividadId == actividadId && !i.Cancelada);

        var registradas = await _asistencias.BuscarAsync(
            a => a.ActividadId == actividadId && a.Fecha == fecha);

        var lista = new List<AsistenciaAlumnoDto>();

        foreach (var inscripcion in inscripciones.OrderBy(i => i.Fecha))
        {
            var alumno = await _usuarios.ObtenerAsync(inscripcion.AlumnoId);

            if (alumno is null)
                continue;

            var registro = registradas.FirstOrDefault(
                a => a.AlumnoId == alumno.Id);

            lista.Add(new AsistenciaAlumnoDto(
                alumno.Id,
                alumno.NombreCompleto,
                alumno.Correo,
                registro?.Presente));
        }

        return lista;
    }

    public async Task RegistrarAsync(
        UsuarioActual coach,
        int actividadId,
        RegistrarAsistenciaSolicitud solicitud)
    {
        await ValidarActividadDelCoachAsync(coach, actividadId);

        var hoy = DateOnly.FromDateTime(
            _reloj.GetUtcNow().UtcDateTime);

        if (solicitud.Fecha > hoy)
        {
            throw new ReglaNegocioException(
                "No se puede pasar lista en una fecha futura.");
        }

        if (solicitud.Asistencias is null ||
            solicitud.Asistencias.Count == 0)
        {
            throw new ReglaNegocioException(
                "No hay alumnos en la lista.");
        }

        var inscripciones = await _inscripciones.BuscarAsync(
            i => i.ActividadId == actividadId && !i.Cancelada);

        var idsInscritos = inscripciones
            .Select(i => i.AlumnoId)
            .ToHashSet();

        var idsSolicitados = solicitud.Asistencias
            .Select(a => a.AlumnoId)
            .ToList();

        // Rechazar alumnos duplicados.
        if (idsSolicitados.Count != idsSolicitados.Distinct().Count())
        {
            throw new ReglaNegocioException(
                "La lista contiene alumnos duplicados.");
        }

        var idsEnviados = idsSolicitados.ToHashSet();

        // Rechazar alumnos que no están inscritos.
        if (idsEnviados.Except(idsInscritos).Any())
        {
            throw new ReglaNegocioException(
                "Hay alumnos que no están inscritos en esta actividad.");
        }

        // Exigir exactamente todos los alumnos inscritos.
        if (!idsInscritos.SetEquals(idsEnviados))
        {
            throw new ReglaNegocioException(
                "La lista debe incluir a todos los alumnos inscritos.");
        }

        // Consultar registros existentes después de validar
        // toda la solicitud y antes de comenzar a guardar.
        var existentes = await _asistencias.BuscarAsync(
            a => a.ActividadId == actividadId &&
                 a.Fecha == solicitud.Fecha);

        foreach (var item in solicitud.Asistencias)
        {
            var existente = existentes.FirstOrDefault(
                a => a.AlumnoId == item.AlumnoId);

            if (existente is null)
            {
                await _asistencias.AgregarAsync(new Asistencia
                {
                    ActividadId = actividadId,
                    AlumnoId = item.AlumnoId,
                    Fecha = solicitud.Fecha,
                    Presente = item.Presente,
                    RegistradoPorId = coach.Id
                });
            }
            else
            {
                // Permitir corregir un pase previamente registrado.
                existente.Presente = item.Presente;
                existente.RegistradoPorId = coach.Id;

                await _asistencias.ActualizarAsync(existente);
            }
        }
    }

    /// Obtiene el historial completo de una actividad para exportarlo.
    /// Incluye alumnos inscritos actualmente y alumnos con asistencias
    /// históricas, aunque posteriormente hayan cancelado su inscripción.
    public async Task<HistorialAsistenciaDto> ObtenerHistorialAsync(
        UsuarioActual coach,
        int actividadId)
    {
        var actividad = await ValidarPropiedadActividadAsync(
            coach,
            actividadId);

        var registros = await _asistencias.BuscarAsync(
            a => a.ActividadId == actividadId);

        var inscripcionesActivas = await _inscripciones.BuscarAsync(
            i => i.ActividadId == actividadId && !i.Cancelada);

        var idsAlumnos = registros
            .Select(r => r.AlumnoId)
            .Concat(inscripcionesActivas.Select(i => i.AlumnoId))
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        var usuarios = new Dictionary<int, (string Nombre, string Correo)>();

        foreach (var alumnoId in idsAlumnos)
        {
            var alumno = await _usuarios.ObtenerAsync(alumnoId);

            if (alumno is not null)
            {
                usuarios[alumnoId] = (
                    alumno.NombreCompleto,
                    alumno.Correo
                );
            }
        }

        var registrosDto = registros
            .Where(r => usuarios.ContainsKey(r.AlumnoId))
            .Select(r =>
            {
                var alumno = usuarios[r.AlumnoId];

                return new HistorialRegistroDto(
                    r.AlumnoId,
                    alumno.Nombre,
                    alumno.Correo,
                    r.Fecha,
                    r.Presente
                );
            })
            .OrderBy(r => r.Fecha)
            .ThenBy(r => r.Nombre)
            .ToList();

        var alumnosDto = usuarios
            .Select(par =>
            {
                var registrosAlumno = registros
                    .Where(r => r.AlumnoId == par.Key)
                    .ToList();

                var presentes = registrosAlumno.Count(r => r.Presente);
                var ausencias = registrosAlumno.Count(r => !r.Presente);
                var total = presentes + ausencias;

                var porcentaje = total == 0
                    ? 0
                    : Math.Round(presentes * 100.0 / total, 2);

                return new HistorialAlumnoDto(
                    par.Key,
                    par.Value.Nombre,
                    par.Value.Correo,
                    presentes,
                    ausencias,
                    porcentaje
                );
            })
            .OrderBy(a => a.Nombre)
            .ToList();

        var fechas = registros
            .Select(r => r.Fecha)
            .Distinct()
            .OrderBy(f => f)
            .ToList();

        return new HistorialAsistenciaDto(
            actividad.Nombre,
            fechas,
            alumnosDto,
            registrosDto
        );
    }

    private async Task ValidarActividadDelCoachAsync(
        UsuarioActual coach,
        int actividadId)
    {
        var actividad = await ValidarPropiedadActividadAsync(
            coach,
            actividadId);

        if (!actividad.Activa)
        {
            throw new NoEncontradoException(
                "La actividad no existe.");
        }
    }

    /// Valida propiedad sin exigir que la actividad siga activa.
    /// Esto permite consultar historiales de actividades desactivadas.
    private async Task<ServiciosEstudiantiles.Dominio.Actividades.Actividad>
        ValidarPropiedadActividadAsync(
            UsuarioActual coach,
            int actividadId)
    {
        if (coach.Rol != Rol.Coach)
        {
            throw new AccesoDenegadoException(
                "Solo el coach puede consultar este historial.");
        }

        var actividad = await _actividades.ObtenerAsync(actividadId);

        if (actividad is null)
        {
            throw new NoEncontradoException(
                "La actividad no existe.");
        }

        if (actividad.CoachId != coach.Id)
        {
            throw new AccesoDenegadoException(
                "Esta actividad pertenece a otro coach.");
        }

        return actividad;
    }
}
