namespace ConstruApp.Core.Entities;

public class SolicitudRetiro
{
    public int      Id             { get; set; }
    public int      ProveedorId    { get; set; }
    public decimal  Monto          { get; set; }
    public string   Estado         { get; set; } = "Pendiente"; // Pendiente | Procesada | Rechazada
    public string   CuentaBancaria { get; set; } = string.Empty;
    public string?  NombreBanco    { get; set; }
    public string?  Notas          { get; set; }
    public string?  Comprobante    { get; set; }
    public DateTime FechaSolicitud { get; set; } = DateTime.UtcNow;
    public DateTime? FechaEjecutada { get; set; }
}
