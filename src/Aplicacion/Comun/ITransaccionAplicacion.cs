
namespace ServiciosEstudiantiles.Aplicacion.Comun;

/// <summary>
/// Permite ejecutar varias operaciones de persistencia
/// como una sola unidad de trabajo.
/// </summary>
public interface ITransaccionAplicacion
{
    Task<T> EjecutarAsync<T>(Func<Task<T>> operacion);
}
