
using ServiciosEstudiantiles.Aplicacion.Comun;

namespace ServiciosEstudiantiles.Infraestructura.Persistencia;

public sealed class TransaccionEnMemoria : ITransaccionAplicacion
{
    public Task<T> EjecutarAsync<T>(Func<Task<T>> operacion)
    {
        return operacion();
    }
}
