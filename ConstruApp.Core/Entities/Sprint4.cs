namespace ConstruApp.Core.Entities;

public interface IVersionada { Guid Version { get; set; } }

public class PreferenciasUsuario : IVersionada
{
    public int Id { get; set; } // UsuarioId
    public string NotificacionesJson { get; set; } = "{}";
    public bool OcultarDatosPersonales { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class CategoriaObra : IVersionada
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string NombreNormalizado { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string? TipoAnterior { get; set; }
    public bool Activa { get; set; } = true;
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class ContenidoInformativo : IVersionada
{
    public int Id { get; set; }
    public string Slug { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Texto { get; set; } = "";
    public bool Activo { get; set; } = true;
    public string HistorialJson { get; set; } = "[]";
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class Reclamo : IVersionada
{
    public int Id { get; set; }
    public int ProyectoId { get; set; }
    public int AutorId { get; set; }
    public int ContraparteId { get; set; }
    public string Tipo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Evidencia { get; set; } = "";
    public string Estado { get; set; } = "Pendiente";
    public string? Resolucion { get; set; }
    public string? AccionTomada { get; set; }
    public DateTime CreadoUtc { get; set; } = DateTime.UtcNow;
    public DateTime VenceUtc { get; set; }
    public DateTime? ResueltoUtc { get; set; }
    public string HistorialJson { get; set; } = "[]";
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class RevisionEntrega
{
    public int Id { get; set; }
    public int ProyectoId { get; set; }
    public int UsuarioId { get; set; }
    public string Accion { get; set; } = "";
    public string Comentario { get; set; } = "";
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}

public class CustodiaPago : IVersionada
{
    public int Id { get; set; }
    public int ProyectoId { get; set; }
    public int ClienteId { get; set; }
    public int ConstructorUsuarioId { get; set; }
    public string Referencia { get; set; } = "";
    public decimal Monto { get; set; }
    public decimal ComisionPorcentaje { get; set; }
    public string Moneda { get; set; } = "CRC";
    public string Estado { get; set; } = "Retenido";
    public bool Simulado { get; set; }
    public DateTime RecibidoUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LiberadoUtc { get; set; }
    public DateTime? AvisadoUtc { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class MovimientoCustodia
{
    public int Id { get; set; }
    public int CustodiaId { get; set; }
    public string Accion { get; set; } = "";
    public decimal Monto { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}

public class EspecialidadCategoria
{
    public int PerfilConstructorId { get; set; }
    public int CategoriaObraId { get; set; }
}
