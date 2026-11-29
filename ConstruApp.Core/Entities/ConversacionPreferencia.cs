namespace ConstruApp.Core.Entities;

public class ConversacionPreferencia
{
    public int  Id          { get; set; }
    public int  UsuarioId   { get; set; }
    public int  ProyectoId  { get; set; }
    public bool Archivada   { get; set; } = false;
    public bool Prioritaria { get; set; } = false;

    public Usuario  Usuario  { get; set; } = null!;
    public Proyecto Proyecto { get; set; } = null!;
}
