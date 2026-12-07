
using ServiciosEstudiantiles.Aplicacion.Auth;
using ServiciosEstudiantiles.Aplicacion.Comun;
using ServiciosEstudiantiles.Aplicacion.Deportes;
using ServiciosEstudiantiles.Aplicacion.Documentos;
using ServiciosEstudiantiles.Aplicacion.Inscripciones;
using ServiciosEstudiantiles.Dominio.Actividades;
using ServiciosEstudiantiles.Dominio.Comun;
using ServiciosEstudiantiles.Dominio.Deportes;
using ServiciosEstudiantiles.Dominio.Documentos;

namespace ServiciosEstudiantiles.Aplicacion.Actividades;

public class ActividadServicio
{
    private readonly IActividadRepositorio _actividades;
    private readonly IInscripcionRepositorio _inscripciones;
    private readonly IUsuarioRepositorio _usuarios;
    private readonly ITipoDocumentoRepositorio _tipos;
    private readonly IDeporteRepositorio _deportes;
    private readonly ICoachDeporteRepositorio _coachDeportes;
    private readonly ITransaccionAplicacion _transaccion;

    public ActividadServicio(
        IActividadRepositorio actividades,
        IInscripcionRepositorio inscripciones,
        IUsuarioRepositorio usuarios,
        ITipoDocumentoRepositorio tipos,
        IDeporteRepositorio deportes,
        ICoachDeporteRepositorio coachDeportes,
        ITransaccionAplicacion transaccion)
    {
        _actividades = actividades;
        _inscripciones = inscripciones;
        _usuarios = usuarios;
        _tipos = tipos;
        _deportes = deportes;
        _coachDeportes = coachDeportes;
        _transaccion = transaccion;
    }

    public async Task<IReadOnlyList<ActividadDto>> ListarAsync(
        UsuarioActual quien)
    {
        var actividades = await _actividades.BuscarAsync(a =>
            a.Activa &&
            (quien.Rol != Rol.Coach || a.CoachId == quien.Id));

        var inscripciones = await _inscripciones.BuscarAsync(
            i => !i.Cancelada);

        var coaches = await NombresDeCoachesAsync();
        var deportes = await NombresDeDeportesAsync();

        return actividades
            .OrderBy(a => a.Nombre)
            .Select(a => Mapear(
                a,
                inscripciones.Count(i => i.ActividadId == a.Id),
                coaches,
                deportes))
            .ToList();
    }

    public async Task<ActividadDto> CrearAsync(
        UsuarioActual quien,
        GuardarActividadSolicitud solicitud)
    {
        ValidarRolAdministrador(quien);

        await ValidarSolicitudAsync(solicitud, permitirDeporteNuevo: true);

        return await _transaccion.EjecutarAsync(async () =>
        {
            int deporteId;
            int? coachId;

            if (!string.IsNullOrWhiteSpace(solicitud.DeporteNuevo))
            {
                var nombreDeporte = solicitud.DeporteNuevo.Trim();

                await ValidarNombreDeporteNuevoAsync(nombreDeporte);

                var deporte = await _deportes.AgregarAsync(new Deporte
                {
                    Nombre = nombreDeporte,
                    Activo = true
                });

                deporteId = deporte.Id;

                coachId = await ResolverCoachParaDeporteNuevoAsync(
                    solicitud.CoachId,
                    deporteId);
            }
            else
            {
                deporteId = solicitud.DeporteId;

                coachId = await ResolverCoachAsync(
                    solicitud.CoachId,
                    deporteId);
            }

            var nueva = await _actividades.AgregarAsync(new Actividad
            {
                Nombre = solicitud.Nombre.Trim(),
                DeporteId = deporteId,
                Horario = solicitud.Horario.Trim(),
                CupoMaximo = solicitud.CupoMaximo,
                CoachId = coachId,
                TiposDocumentoRequeridos =
                    (solicitud.TiposDocumentoRequeridos ?? new List<int>())
                    .Distinct()
                    .ToList()
            });

            return await MapearAsync(nueva);
        });
    }

    public async Task<ActividadDto> EditarAsync(
        UsuarioActual quien,
        int id,
        GuardarActividadSolicitud solicitud)
    {
        ValidarRolAdministrador(quien);

        var actividad = await ObtenerActivaAsync(id);

        if (!string.IsNullOrWhiteSpace(solicitud.DeporteNuevo))
        {
            throw new ReglaNegocioException(
                "No se puede registrar un deporte nuevo al editar una actividad. " +
                "Selecciona un deporte del catálogo.");
        }

        await ValidarSolicitudAsync(solicitud);

        var inscritos = (await _inscripciones.BuscarAsync(
            i => i.ActividadId == id && !i.Cancelada)).Count;

        if (solicitud.CupoMaximo < inscritos)
        {
            throw new ReglaNegocioException(
                $"El cupo no puede ser menor a los {inscritos} alumnos ya inscritos.");
        }

        var coachId = await ResolverCoachAsync(
            solicitud.CoachId,
            solicitud.DeporteId);

        actividad.Nombre = solicitud.Nombre.Trim();
        actividad.DeporteId = solicitud.DeporteId;
        actividad.Horario = solicitud.Horario.Trim();
        actividad.CupoMaximo = solicitud.CupoMaximo;
        actividad.CoachId = coachId;

        actividad.TiposDocumentoRequeridos =
            (solicitud.TiposDocumentoRequeridos ?? new List<int>())
            .Distinct()
            .ToList();

        await _actividades.ActualizarAsync(actividad);

        return await MapearAsync(actividad);
    }

    public async Task EliminarAsync(
        UsuarioActual quien,
        int id)
    {
        ValidarRolAdministrador(quien);

        var actividad = await ObtenerActivaAsync(id);

        // Baja lógica: conserva inscripciones e historial.
        actividad.Activa = false;

        await _actividades.ActualizarAsync(actividad);
    }

    private static void ValidarRolAdministrador(UsuarioActual quien)
    {
        if (quien.Rol != Rol.Administrador)
        {
            throw new AccesoDenegadoException(
                "Solo el administrador puede crear, editar o eliminar actividades.");
        }
    }

    private async Task<Actividad> ObtenerActivaAsync(int id)
    {
        var actividad = await _actividades.ObtenerAsync(id);

        if (actividad is null || !actividad.Activa)
        {
            throw new NoEncontradoException(
                "La actividad no existe.");
        }

        return actividad;
    }

    /// <summary>
    /// Comprueba que el coach exista, esté activo y tenga autorización
    /// para impartir un deporte existente.
    /// </summary>
    private async Task<int?> ResolverCoachAsync(
        int? coachId,
        int deporteId)
    {
        if (coachId is null)
            return null;

        var coach = await _usuarios.ObtenerAsync(coachId.Value);

        if (coach is null ||
            coach.Rol != Rol.Coach ||
            !coach.Activo)
        {
            throw new ReglaNegocioException(
                "El coach indicado no existe o está inactivo.");
        }

        await ValidarAutorizacionAsync(coach.Id, deporteId);

        return coach.Id;
    }

    /// <summary>
    /// Para un deporte recién creado, valida al coach y genera
    /// su autorización antes de asignarlo a la actividad.
    /// </summary>
    private async Task<int?> ResolverCoachParaDeporteNuevoAsync(
        int? coachId,
        int deporteId)
    {
        if (coachId is null)
            return null;

        var coach = await _usuarios.ObtenerAsync(coachId.Value);

        if (coach is null ||
            coach.Rol != Rol.Coach ||
            !coach.Activo)
        {
            throw new ReglaNegocioException(
                "El coach indicado no existe o está inactivo.");
        }

        var autorizacion = (await _coachDeportes.BuscarAsync(cd =>
            cd.CoachId == coach.Id &&
            cd.DeporteId == deporteId))
            .FirstOrDefault();

        if (autorizacion is null)
        {
            await _coachDeportes.AgregarAsync(new CoachDeporte
            {
                CoachId = coach.Id,
                DeporteId = deporteId,
                Activa = true
            });
        }
        else if (!autorizacion.Activa)
        {
            autorizacion.Activa = true;
            await _coachDeportes.ActualizarAsync(autorizacion);
        }

        return coach.Id;
    }

    private async Task ValidarDeporteAsync(int deporteId)
    {
        if (deporteId <= 0)
        {
            throw new ReglaNegocioException(
                "Selecciona un deporte del catálogo.");
        }

        var deporte = await _deportes.ObtenerAsync(deporteId);

        if (deporte is null || !deporte.Activo)
        {
            throw new ReglaNegocioException(
                "El deporte seleccionado no existe o está inactivo.");
        }
    }

    private async Task ValidarNombreDeporteNuevoAsync(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre) ||
            nombre.Length is < 3 or > 100)
        {
            throw new ReglaNegocioException(
                "El nombre del deporte debe tener entre 3 y 100 caracteres.");
        }

        var deportes = await _deportes.ListarAsync();

        var duplicado = deportes.Any(d =>
            string.Equals(
                d.Nombre.Trim(),
                nombre,
                StringComparison.OrdinalIgnoreCase));

        if (duplicado)
        {
            throw new ReglaNegocioException(
                "Ese deporte ya está registrado en el catálogo. " +
                "Selecciona el deporte existente.");
        }
    }

    private async Task ValidarAutorizacionAsync(
        int coachId,
        int deporteId)
    {
        var autorizaciones = await _coachDeportes.BuscarAsync(cd =>
            cd.CoachId == coachId &&
            cd.DeporteId == deporteId &&
            cd.Activa);

        if (autorizaciones.Count == 0)
        {
            throw new AccesoDenegadoException(
                "El coach no tiene autorización para impartir este deporte. " +
                "Solicita al administrador que lo autorice.");
        }
    }

    private async Task ValidarSolicitudAsync(
        GuardarActividadSolicitud s,
        bool permitirDeporteNuevo = false)
    {
        if (string.IsNullOrWhiteSpace(s.Nombre) ||
            s.Nombre.Trim().Length is < 3 or > 80)
        {
            throw new ReglaNegocioException(
                "El nombre debe tener entre 3 y 80 caracteres.");
        }

        if (string.IsNullOrWhiteSpace(s.Horario) ||
            s.Horario.Length > 300)
        {
            throw new ReglaNegocioException(
                "El horario es obligatorio (máximo 300 caracteres).");
        }

        if (s.CupoMaximo is < 1 or > 500)
        {
            throw new ReglaNegocioException(
                "El cupo debe estar entre 1 y 500.");
        }

        var registraDeporteNuevo =
            !string.IsNullOrWhiteSpace(s.DeporteNuevo);

        if (registraDeporteNuevo)
        {
            if (!permitirDeporteNuevo)
            {
                throw new ReglaNegocioException(
                    "No se permite registrar un deporte nuevo en esta operación.");
            }

            if (s.DeporteId > 0)
            {
                throw new ReglaNegocioException(
                    "Selecciona un deporte existente o registra uno nuevo, no ambos.");
            }

            var nombre = s.DeporteNuevo!.Trim();

            if (nombre.Length is < 3 or > 100)
            {
                throw new ReglaNegocioException(
                    "El nombre del deporte debe tener entre 3 y 100 caracteres.");
            }
        }
        else
        {
            await ValidarDeporteAsync(s.DeporteId);
        }

        var ids = (s.TiposDocumentoRequeridos ?? new List<int>())
            .Distinct()
            .ToList();

        if (ids.Count > 0)
        {
            var validos = await _tipos.BuscarAsync(t =>
                ids.Contains(t.Id) &&
                t.Contexto == ContextoTramite.Actividad);

            if (validos.Count != ids.Count)
            {
                throw new ReglaNegocioException(
                    "Alguno de los documentos requeridos no existe.");
            }
        }
    }

    private async Task<ActividadDto> MapearAsync(
        Actividad actividad)
    {
        var inscritos = (await _inscripciones.BuscarAsync(
            i => i.ActividadId == actividad.Id && !i.Cancelada)).Count;

        var coaches = await NombresDeCoachesAsync();
        var deportes = await NombresDeDeportesAsync();

        return Mapear(
            actividad,
            inscritos,
            coaches,
            deportes);
    }

    private async Task<Dictionary<int, string>> NombresDeCoachesAsync()
    {
        var coaches = await _usuarios.BuscarAsync(
            u => u.Rol == Rol.Coach);

        return coaches.ToDictionary(
            c => c.Id,
            c => c.NombreCompleto);
    }

    private async Task<Dictionary<int, string>> NombresDeDeportesAsync()
    {
        var deportes = await _deportes.BuscarAsync(
            d => d.Activo);

        return deportes.ToDictionary(
            d => d.Id,
            d => d.Nombre);
    }

    private static ActividadDto Mapear(
        Actividad actividad,
        int inscritos,
        Dictionary<int, string> coaches,
        Dictionary<int, string> deportes)
    {
        var nombreDeporte = deportes.TryGetValue(
            actividad.DeporteId,
            out var deporte)
                ? deporte
                : "Deporte no disponible";

        return new ActividadDto(
            actividad.Id,
            actividad.Nombre,
            actividad.DeporteId,
            nombreDeporte,
            actividad.Horario,
            actividad.CoachId,
            NombreParaMostrar(actividad, coaches),
            actividad.InstructorNombre,
            actividad.CupoMaximo,
            Math.Max(0, actividad.CupoMaximo - inscritos),
            actividad.TiposDocumentoRequeridos);
    }

    private static string NombreParaMostrar(
        Actividad actividad,
        Dictionary<int, string> coaches)
    {
        if (actividad.CoachId.HasValue &&
            coaches.TryGetValue(
                actividad.CoachId.Value,
                out var nombre))
        {
            return nombre;
        }

        return string.IsNullOrWhiteSpace(actividad.InstructorNombre)
            ? "Sin asignar"
            : actividad.InstructorNombre;
    }
}
