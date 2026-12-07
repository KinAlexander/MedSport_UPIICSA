using ServiciosEstudiantiles.Dominio.Comun;

namespace ServiciosEstudiantiles.Dominio.Deportes;

public class CoachDeporte : Entidad
{
    public int CoachId { get; set; }
    public int DeporteId { get; set; }
    public bool Activa { get; set; } = true;
}
