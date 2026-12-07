
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiciosEstudiantiles.Aplicacion.Asistencias;
using System.Text.RegularExpressions;

namespace ServiciosEstudiantiles.Api.Controllers;

/// Pase de lista digital y exportación del historial del coach.
[Route("api/actividades/{actividadId:int}/asistencia")]
[Authorize(Roles = "Coach")]
public class AsistenciasController : ApiControladorBase
{
    private readonly AsistenciaServicio _servicio;

    public AsistenciasController(AsistenciaServicio servicio)
    {
        _servicio = servicio;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AsistenciaAlumnoDto>>> Lista(
        int actividadId,
        [FromQuery] DateOnly fecha)
    {
        return Ok(await _servicio.ListaAsync(Actual, actividadId, fecha));
    }

    [HttpPost]
    public async Task<IActionResult> Registrar(
        int actividadId,
        RegistrarAsistenciaSolicitud solicitud)
    {
        await _servicio.RegistrarAsync(Actual, actividadId, solicitud);
        return NoContent();
    }

    /// Descarga el historial completo de asistencia de una actividad.
    [HttpGet("exportar")]
    public async Task<IActionResult> Exportar(int actividadId)
    {
        var historial = await _servicio.ObtenerHistorialAsync(
            Actual,
            actividadId);

        using var libro = new XLWorkbook();

        CrearHojaResumen(libro, historial);
        CrearHojaDetalle(libro, historial);
        CrearHojaGeneral(libro, historial);

        using var memoria = new MemoryStream();

        libro.SaveAs(memoria);

        var nombreSeguro = Regex.Replace(
            historial.Actividad,
            @"[^a-zA-Z0-9_-]",
            "_");

        if (string.IsNullOrWhiteSpace(nombreSeguro))
            nombreSeguro = "actividad";

        var nombreArchivo =
            $"asistencia-{nombreSeguro}-{actividadId}.xlsx";

        return File(
            memoria.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            nombreArchivo);
    }

    private static void CrearHojaResumen(
        XLWorkbook libro,
        HistorialAsistenciaDto historial)
    {
        var hoja = libro.Worksheets.Add("Resumen");

        hoja.Cell(1, 1).Value = "Alumno";
        hoja.Cell(1, 2).Value = "Correo";

        for (var i = 0; i < historial.Fechas.Count; i++)
        {
            hoja.Cell(1, i + 3).Value = historial.Fechas[i].ToString("dd/MM/yyyy");
        }

        var registrosPorAlumnoYFecha = historial.Registros
            .GroupBy(r => (r.AlumnoId, r.Fecha))
            .ToDictionary(
                g => g.Key,
                g => g.Last().Presente);

        for (var i = 0; i < historial.Alumnos.Count; i++)
        {
            var alumno = historial.Alumnos[i];
            var fila = i + 2;

            hoja.Cell(fila, 1).Value = alumno.Nombre;
            hoja.Cell(fila, 2).Value = alumno.Correo;

            for (var j = 0; j < historial.Fechas.Count; j++)
            {
                var fecha = historial.Fechas[j];
                var celda = hoja.Cell(fila, j + 3);

                if (registrosPorAlumnoYFecha.TryGetValue(
                    (alumno.AlumnoId, fecha),
                    out var presente))
                {
                    celda.Value = presente ? "Presente" : "Ausente";
                }
                else
                {
                    celda.Value = "Sin registro";
                }
            }
        }

        FormatearEncabezado(hoja, 1, Math.Max(2, historial.Fechas.Count + 2));
        hoja.SheetView.FreezeRows(1);
        hoja.Columns().AdjustToContents();
    }

    private static void CrearHojaDetalle(
        XLWorkbook libro,
        HistorialAsistenciaDto historial)
    {
        var hoja = libro.Worksheets.Add("Detalle");

        string[] encabezados =
        {
            "Alumno",
            "Correo",
            "Actividad",
            "Fecha",
            "Estado"
        };

        for (var i = 0; i < encabezados.Length; i++)
        {
            hoja.Cell(1, i + 1).Value = encabezados[i];
        }

        for (var i = 0; i < historial.Registros.Count; i++)
        {
            var registro = historial.Registros[i];
            var fila = i + 2;

            hoja.Cell(fila, 1).Value = registro.Nombre;
            hoja.Cell(fila, 2).Value = registro.Correo;
            hoja.Cell(fila, 3).Value = historial.Actividad;
            hoja.Cell(fila, 4).Value = registro.Fecha.ToDateTime(TimeOnly.MinValue);
            hoja.Cell(fila, 4).Style.DateFormat.Format = "dd/MM/yyyy";
            hoja.Cell(fila, 5).Value = registro.Presente ? "Presente" : "Ausente";
        }

        FormatearEncabezado(hoja, 1, encabezados.Length);
        hoja.SheetView.FreezeRows(1);
        hoja.Columns().AdjustToContents();
    }

    private static void CrearHojaGeneral(
        XLWorkbook libro,
        HistorialAsistenciaDto historial)
    {
        var hoja = libro.Worksheets.Add("Resumen general");

        string[] encabezados =
        {
            "Alumno",
            "Correo",
            "Total presentes",
            "Total ausencias",
            "Total registros",
            "Porcentaje de asistencia"
        };

        for (var i = 0; i < encabezados.Length; i++)
        {
            hoja.Cell(1, i + 1).Value = encabezados[i];
        }

        for (var i = 0; i < historial.Alumnos.Count; i++)
        {
            var alumno = historial.Alumnos[i];
            var fila = i + 2;
            var total = alumno.TotalPresentes + alumno.TotalAusencias;

            hoja.Cell(fila, 1).Value = alumno.Nombre;
            hoja.Cell(fila, 2).Value = alumno.Correo;
            hoja.Cell(fila, 3).Value = alumno.TotalPresentes;
            hoja.Cell(fila, 4).Value = alumno.TotalAusencias;
            hoja.Cell(fila, 5).Value = total;

            hoja.Cell(fila, 6).Value =
                alumno.PorcentajeAsistencia / 100.0;

            hoja.Cell(fila, 6).Style.NumberFormat.Format = "0.00%";
        }

        FormatearEncabezado(hoja, 1, encabezados.Length);
        hoja.SheetView.FreezeRows(1);
        hoja.Columns().AdjustToContents();
    }

    private static void FormatearEncabezado(
        IXLWorksheet hoja,
        int fila,
        int ultimaColumna)
    {
        var encabezado = hoja.Range(fila, 1, fila, ultimaColumna);

        encabezado.Style.Font.Bold = true;
        encabezado.Style.Font.FontColor = XLColor.White;
        encabezado.Style.Fill.BackgroundColor = XLColor.FromHtml("#24476B");
        encabezado.Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Center;

        hoja.Row(fila).Height = 24;
    }
}
