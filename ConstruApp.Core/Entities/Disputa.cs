namespace ConstruApp.Core.Entities;

public class Disputa
{
    public int      Id                   { get; set; }
    public int      FacturaId            { get; set; }
    public int      AperturaId           { get; set; }   // ID del usuario que abre la disputa (Cliente)
    public string   Motivo               { get; set; } = string.Empty;
    public string   Estado               { get; set; } = "Abierta"; // Abierta | EnRevision | Resuelta | Cerrada
    public string?  RespuestaProveedor   { get; set; }
    public string?  EvidenciaUrl         { get; set; }
    public string?  Resolucion           { get; set; }
    public string?  TipoResolucion       { get; set; }  // Reembolso | LiberacionParcial | LiberacionTotal
    public decimal? MontoResolucion      { get; set; }
    public int?     ResueltoPorId        { get; set; }  // Admin
    public DateTime FechaApertura        { get; set; } = DateTime.UtcNow;
    public DateTime? FechaResolucion     { get; set; }
}
