namespace ConstruApp.Core.Entities;

public class TerminosCondiciones
{
    public int      Id            { get; set; }
    public string   Version       { get; set; } = string.Empty;  // e.g. "1.0", "2.1"
    public string   Contenido     { get; set; } = string.Empty;
    public DateTime FechaVigencia { get; set; } = DateTime.UtcNow;
    public bool     Activo        { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public int?     CreadoPorId   { get; set; }
    public string   CreadoPorNombre { get; set; } = string.Empty;
}
