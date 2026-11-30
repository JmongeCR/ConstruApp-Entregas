namespace ConstruApp.Core.Entities;

public class PortafolioItem : IVersionada
{
    public Guid Version { get; set; } = Guid.NewGuid();
    public int    Id            { get; set; }
    public string EstadoRevision { get; set; } = "Pendiente";
    public string? MotivoRevision { get; set; }
    public DateTime? RevisadoUtc { get; set; }
    public int? RevisorId { get; set; }
    public string HistorialJson { get; set; } = "[]";
    public int    ConstructorId { get; set; }
    public string ImagenUrl     { get; set; } = string.Empty;
    public string Titulo        { get; set; } = string.Empty;
    public string? Descripcion  { get; set; }
    public DateTime Fecha       { get; set; } = DateTime.UtcNow;

    // Navegación
    public PerfilConstructor Constructor { get; set; } = null!;
}
