using ServiciosEstudiantiles.Dominio.Comun;

namespace ServiciosEstudiantiles.Dominio.Deportes;

public class Deporte : Entidad
{
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
}
