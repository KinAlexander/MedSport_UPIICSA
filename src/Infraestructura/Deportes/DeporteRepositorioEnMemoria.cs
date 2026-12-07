using ServiciosEstudiantiles.Aplicacion.Deportes;
using ServiciosEstudiantiles.Dominio.Deportes;
using ServiciosEstudiantiles.Infraestructura.Comun;

namespace ServiciosEstudiantiles.Infraestructura.Deportes;

public class DeporteRepositorioEnMemoria : RepositorioEnMemoria<Deporte>, IDeporteRepositorio
{
    public DeporteRepositorioEnMemoria() : base(Semilla()) { }

    private static IEnumerable<Deporte> Semilla() => new[]
    {
        "Básquetbol",
        "Fútbol Soccer",
        "Football Americano",
        "Voleibol",
        "Taekwondo",
        "Natación",
        "Karate Do",
        "Lucha Olímpica",
        "Remo bajo techo",
        "Fisicoconstructivismo",
        "Tenis",
        "Atletismo",
        "Acondicionamiento físico",
        "Cardio",
        "E-Sports",
        "Animación (Cheerleading)",
        "Escolta",
        "Tocho Flag",
        "Boxeo",
        "Ajedrez"
    }
    .Select(nombre => new Deporte
    {
        Nombre = nombre,
        Activo = true
    });
}
