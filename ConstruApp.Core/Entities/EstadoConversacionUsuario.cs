namespace ConstruApp.Core.Entities;

public sealed class EstadoConversacionUsuario
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public int ProyectoId { get; set; }
    public bool Archivada { get; set; }
    public bool Prioritaria { get; set; }
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;

    public Usuario Usuario { get; set; } = null!;
    public Proyecto Proyecto { get; set; } = null!;
}
