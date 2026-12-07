
using ServiciosEstudiantiles.Aplicacion.Comun;

namespace ServiciosEstudiantiles.Infraestructura.Persistencia;

public sealed class TransaccionEf : ITransaccionAplicacion
{
    private readonly AppDbContext _contexto;

    public TransaccionEf(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    public async Task<T> EjecutarAsync<T>(Func<Task<T>> operacion)
    {
        await using var transaccion =
            await _contexto.Database.BeginTransactionAsync();

        try
        {
            var resultado = await operacion();

            await transaccion.CommitAsync();

            return resultado;
        }
        catch
        {
            await transaccion.RollbackAsync();
            throw;
        }
    }
}
