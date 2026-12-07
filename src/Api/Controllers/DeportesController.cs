
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiciosEstudiantiles.Aplicacion.Deportes;

namespace ServiciosEstudiantiles.Api.Controllers;

public record AutorizarDeporteSolicitud(int DeporteId);

[Route("api/deportes")]
[Authorize]
public class DeportesController : ApiControladorBase
{
    private readonly CoachDeporteServicio _servicio;

    public DeportesController(CoachDeporteServicio servicio)
    {
        _servicio = servicio;
    }

    /// <summary>
    /// Consulta el catálogo de deportes activos.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<IReadOnlyList<DeporteDto>>> ListarDeportes()
    {
        return Ok(await _servicio.ListarDeportesAsync());
    }

    /// <summary>
    /// Consulta los deportes que tiene autorizados el coach autenticado.
    /// </summary>
    [HttpGet("mios")]
    [Authorize(Roles = "Coach")]
    public async Task<ActionResult<IReadOnlyList<DeporteDto>>> MisDeportes()
    {
        return Ok(await _servicio.ListarMisDeportesAsync(Actual));
    }

    /// <summary>
    /// Consulta todos los coaches activos y sus deportes autorizados.
    /// Solo el administrador puede hacerlo.
    /// </summary>
    [HttpGet("coaches")]
    [Authorize(Roles = "Administrador")]
    public async Task<ActionResult<IReadOnlyList<CoachDeporteDto>>> ListarCoaches()
    {
        return Ok(await _servicio.ListarCoachesAsync());
    }

    /// <summary>
    /// Autoriza a un coach para impartir un deporte.
    /// </summary>
    [HttpPost("coaches/{coachId:int}/autorizaciones")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Autorizar(
        int coachId,
        AutorizarDeporteSolicitud solicitud)
    {
        await _servicio.AutorizarAsync(
            coachId,
            solicitud.DeporteId);

        return NoContent();
    }

    /// <summary>
    /// Retira la autorización de un coach para impartir un deporte.
    /// No permite retirarla si tiene actividades activas asignadas.
    /// </summary>
    [HttpDelete("coaches/{coachId:int}/autorizaciones/{deporteId:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Retirar(
        int coachId,
        int deporteId)
    {
        await _servicio.RetirarAsync(coachId, deporteId);

        return NoContent();
    }
}
