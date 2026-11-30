using System.Text;

namespace ConstruApp.API.Services;

public static class PdfAceptacion
{
    public static byte[] Crear(string texto)
    {
        var lineas = new List<string>();
        foreach (var original in texto.Replace("\r", "").Split('\n'))
        {
            var linea = original;
            while (linea.Length > 85)
            {
                var corte = linea.LastIndexOf(' ', 85); if (corte < 1) corte = 85;
                lineas.Add(linea[..corte]); linea = linea[corte..].TrimStart();
            }
            lineas.Add(linea);
        }
        var paginas = lineas.Chunk(44).ToArray();
        var objetos = new List<string> { "<< /Type /Catalog /Pages 2 0 R >>", "" ,
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>" };
        var hijos = new List<int>();
        foreach (var pagina in paginas)
        {
            var id = objetos.Count + 1; hijos.Add(id);
            objetos.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {id+1} 0 R >>");
            var stream = "BT /F1 11 Tf 50 790 Td 16 TL\n" + string.Join("\n", pagina.Select(l =>
                "(" + Escapar(l) + ") Tj T*")) + "\nET";
            objetos.Add($"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}\nendstream");
        }
        objetos[1] = $"<< /Type /Pages /Count {paginas.Length} /Kids [{string.Join(" ", hijos.Select(n => $"{n} 0 R"))}] >>";
        using var output = new MemoryStream(); var offsets = new List<long> { 0 };
        void Write(string s) => output.Write(Encoding.ASCII.GetBytes(s));
        Write("%PDF-1.4\n");
        for (var i=0;i<objetos.Count;i++) { offsets.Add(output.Position); Write($"{i+1} 0 obj\n{objetos[i]}\nendobj\n"); }
        var xref = output.Position; Write($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) Write($"{offset:0000000000} 00000 n \n");
        Write($"trailer << /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return output.ToArray();
    }
    private static string Escapar(string texto) => string.Concat(Encoding.Latin1.GetBytes(texto.Replace('«','"').Replace('»','"'))
        .Select(b => b is < 32 or > 126 || b is 40 or 41 or 92 ? "\\" + Convert.ToString(b,8).PadLeft(3,'0') : ((char)b).ToString()));
}
