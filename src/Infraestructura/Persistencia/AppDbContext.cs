

using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ServiciosEstudiantiles.Dominio.Actividades;
using ServiciosEstudiantiles.Dominio.Asistencias;
using ServiciosEstudiantiles.Dominio.Auditoria;
using ServiciosEstudiantiles.Dominio.Deportes;
using ServiciosEstudiantiles.Dominio.Documentos;
using ServiciosEstudiantiles.Dominio.Inscripciones;
using ServiciosEstudiantiles.Dominio.Notificaciones;
using ServiciosEstudiantiles.Dominio.ServicioMedico;
using ServiciosEstudiantiles.Dominio.Usuarios;

namespace ServiciosEstudiantiles.Infraestructura.Persistencia;

/// <summary>
/// Puente entre las clases del Dominio y las tablas de PostgreSQL.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> opciones) : base(opciones) { }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        // Entidades que se guardan en la base de datos
        modelo.Entity<Usuario>();
        modelo.Entity<CodigoVerificacion>();
        modelo.Entity<Actividad>();
        modelo.Entity<Inscripcion>();
        modelo.Entity<TipoDocumento>();
        modelo.Entity<Documento>();
        modelo.Entity<Notificacion>();
        modelo.Entity<Asistencia>();
        modelo.Entity<TramiteNuevoIngreso>();
        modelo.Entity<Valoracion>();
        modelo.Entity<ExpedienteClinico>();
        modelo.Entity<Consulta>();
        modelo.Entity<AtencionPrimerosAuxilios>();
        modelo.Entity<Urgencia>();
        modelo.Entity<Campana>();
        modelo.Entity<RegistroAcceso>();

        // Entidades de deportes
        modelo.Entity<Deporte>();
        modelo.Entity<CoachDeporte>();

        // Los enums que siguen existiendo se guardan como texto
        modelo.Entity<Usuario>().Property(u => u.Rol).HasConversion<string>();
        modelo.Entity<TipoDocumento>().Property(t => t.Contexto).HasConversion<string>();
        modelo.Entity<Documento>().Property(d => d.Contexto).HasConversion<string>();
        modelo.Entity<Documento>().Property(d => d.Estado).HasConversion<string>();
        modelo.Entity<Urgencia>().Property(u => u.Triage).HasConversion<string>();

        // Relación entre actividad y deporte
        modelo.Entity<Actividad>()
            .HasOne<Deporte>()
            .WithMany()
            .HasForeignKey(a => a.DeporteId)
            .OnDelete(DeleteBehavior.Restrict);

        // Relación entre coach y usuario
        modelo.Entity<CoachDeporte>()
            .HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(cd => cd.CoachId)
            .OnDelete(DeleteBehavior.Restrict);

        // Relación entre autorización y deporte
        modelo.Entity<CoachDeporte>()
            .HasOne<Deporte>()
            .WithMany()
            .HasForeignKey(cd => cd.DeporteId)
            .OnDelete(DeleteBehavior.Restrict);

        // Un coach no puede tener duplicada la autorización de un deporte
        modelo.Entity<CoachDeporte>()
            .HasIndex(cd => new { cd.CoachId, cd.DeporteId })
            .IsUnique();

        // Las entregas de insumos viven en su propia tabla: entrega_insumo
        modelo.Entity<Consulta>().OwnsMany(c => c.Entregas, entrega =>
        {
            entrega.ToTable("entrega_insumo");
            entrega.WithOwner().HasForeignKey("ConsultaId");
            entrega.Property<int>("Id");
            entrega.HasKey("Id");
        });

        // Nombres en minúsculas con guiones bajos para tablas y columnas
        foreach (var entidad in modelo.Model.GetEntityTypes())
        {
            if (!entidad.IsOwned())
                entidad.SetTableName(ASnakeCase(entidad.ClrType.Name));

            foreach (var propiedad in entidad.GetProperties())
                propiedad.SetColumnName(ASnakeCase(propiedad.Name));
        }
    }

    private static string ASnakeCase(string nombre) =>
        Regex.Replace(nombre, "(?<!^)([A-Z])", "_$1").ToLowerInvariant();
}
