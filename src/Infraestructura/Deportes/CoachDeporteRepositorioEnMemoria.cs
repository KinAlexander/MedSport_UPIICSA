using ServiciosEstudiantiles.Aplicacion.Deportes;
using ServiciosEstudiantiles.Dominio.Deportes;
using ServiciosEstudiantiles.Infraestructura.Comun;

namespace ServiciosEstudiantiles.Infraestructura.Deportes;

public class CoachDeporteRepositorioEnMemoria : RepositorioEnMemoria<CoachDeporte>, ICoachDeporteRepositorio
{
    public CoachDeporteRepositorioEnMemoria() : base(Semilla()) { }

    private static IEnumerable<CoachDeporte> Semilla() => new[]
    {
        new CoachDeporte
        {
            CoachId = 2,
            DeporteId = 1,
            Activa = true
        },
        new CoachDeporte
        {
            CoachId = 2,
            DeporteId = 5,
            Activa = true
        }
    };
}
