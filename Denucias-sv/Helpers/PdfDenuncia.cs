using System.Globalization;
using System.Text;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Helpers;

/// <summary>Generador de comprobantes PDF sin dependencias externas.</summary>
public static class PdfDenuncia
{
    private const int AnchoCaracteres = 92;
    private const int LineasPorPagina = 46;

    public static byte[] Generar(Denuncia denuncia)
    {
        var lineas = ConstruirLineas(denuncia);
        var paginas = lineas
            .Chunk(LineasPorPagina)
            .Select(x => x.ToArray())
            .ToArray();
        return ConstruirDocumento(paginas);
    }

    private static List<string> ConstruirLineas(Denuncia denuncia)
    {
        var lineas = new List<string>();

        void Campo(string etiqueta, string? valor)
        {
            if (!string.IsNullOrWhiteSpace(valor))
                lineas.AddRange(Envolver($"{etiqueta}: {valor.Trim()}"));
        }

        Campo("TICKET", denuncia.Ticket);
        Campo("Estado", denuncia.Estado);
        Campo("Prioridad", denuncia.Prioridad);
        Campo("Categoría", denuncia.Categoria);
        Campo(
            "Fecha de creación",
            denuncia.FechaCreacion.EnHoraElSalvador()
                .ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + " (hora de El Salvador)");

        if (denuncia.FechaActualizacion.HasValue)
        {
            Campo(
                "Última actualización",
                denuncia.FechaActualizacion.Value.EnHoraElSalvador()
                    .ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + " (hora de El Salvador)");
        }

        Campo("Departamento", denuncia.Departamento);
        Campo("Dirección manual", denuncia.Direccion);
        Campo("Dirección automática", denuncia.DireccionAutomatica);
        Campo("Referencia", denuncia.Referencia);

        if (denuncia.Latitud.HasValue && denuncia.Longitud.HasValue)
        {
            var tipo = denuncia.CoordenadaAproximada ? "aproximadas" : "exactas";
            Campo(
                "Coordenadas " + tipo,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{denuncia.Latitud.Value:0.000000}, {denuncia.Longitud.Value:0.000000}"));
        }

        if (denuncia.Ciudadano != null)
        {
            Campo("Ciudadano", denuncia.Ciudadano.NombreCompleto);
            Campo("DUI", denuncia.Ciudadano.Dui);
            Campo("Correo", denuncia.Ciudadano.Correo);
        }

        if (denuncia.EsDuplicado && denuncia.DenunciaPrincipal != null)
            Campo("Reporte vinculado", "Duplicado de " + denuncia.DenunciaPrincipal.Ticket);

        lineas.Add("");
        lineas.Add("Descripción:");
        lineas.AddRange(Envolver(denuncia.Descripcion));

        if (!string.IsNullOrWhiteSpace(denuncia.Resultado))
        {
            lineas.Add("");
            lineas.Add("Resultado de la atención:");
            lineas.AddRange(Envolver(denuncia.Resultado));
        }

        if (!string.IsNullOrWhiteSpace(denuncia.MotivoNegacion))
        {
            lineas.Add("");
            lineas.Add("Motivo de la negación:");
            lineas.AddRange(Envolver(denuncia.MotivoNegacion));
        }

        if (denuncia.Historial.Count > 0)
        {
            lineas.Add("");
            lineas.Add("Historial de atención:");
            foreach (var evento in denuncia.Historial.OrderBy(x => x.FechaCambio))
            {
                var fecha = evento.FechaCambio
                    .EnHoraElSalvador()
                    .ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
                var detalle = string.IsNullOrWhiteSpace(evento.Mensaje)
                    ? evento.EstadoNuevo
                    : $"{evento.EstadoNuevo}: {evento.Mensaje}";
                lineas.AddRange(Envolver($"{fecha} - {detalle}"));
            }
        }

        return lineas;
    }

    private static IEnumerable<string> Envolver(string texto)
    {
        foreach (var parrafo in (texto ?? string.Empty).Replace("\r", "").Split('\n'))
        {
            var palabras = parrafo.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (palabras.Length == 0)
            {
                yield return "";
                continue;
            }

            var actual = new StringBuilder();
            foreach (var palabra in palabras)
            {
                if (actual.Length > 0 && actual.Length + 1 + palabra.Length > AnchoCaracteres)
                {
                    yield return actual.ToString();
                    actual.Clear();
                }
                if (actual.Length > 0) actual.Append(' ');
                actual.Append(palabra);
            }
            if (actual.Length > 0) yield return actual.ToString();
        }
    }

    private static byte[] ConstruirDocumento(IReadOnlyList<string[]> paginas)
    {
        var objetos = new List<string>();
        var referenciasPaginas = Enumerable.Range(0, paginas.Count)
            .Select(i => $"{5 + i * 2} 0 R");

        objetos.Add("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        objetos.Add(
            $"2 0 obj\n<< /Type /Pages /Kids [{string.Join(" ", referenciasPaginas)}] /Count {paginas.Count} >>\nendobj\n");
        objetos.Add(
            "3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n");
        objetos.Add(
            "4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n");

        for (var i = 0; i < paginas.Count; i++)
        {
            var paginaNumero = 5 + i * 2;
            var contenidoNumero = paginaNumero + 1;
            var contenido = ConstruirContenido(paginas[i], i + 1, paginas.Count);
            var largo = Encoding.Latin1.GetByteCount(contenido);

            objetos.Add(
                $"{paginaNumero} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 842] " +
                $"/Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contenidoNumero} 0 R >>\nendobj\n");
            objetos.Add(
                $"{contenidoNumero} 0 obj\n<< /Length {largo} >>\nstream\n{contenido}\nendstream\nendobj\n");
        }

        using var ms = new MemoryStream();
        void Write(string texto)
        {
            var bytes = Encoding.Latin1.GetBytes(texto);
            ms.Write(bytes, 0, bytes.Length);
        }

        Write("%PDF-1.4\n");
        var offsets = new long[objetos.Count];
        for (var i = 0; i < objetos.Count; i++)
        {
            offsets[i] = ms.Position;
            Write(objetos[i]);
        }

        var xref = ms.Position;
        Write($"xref\n0 {objetos.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
            Write($"{offset:D10} 00000 n \n");
        Write(
            $"trailer\n<< /Size {objetos.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");

        return ms.ToArray();
    }

    private static string ConstruirContenido(string[] lineas, int pagina, int totalPaginas)
    {
        var sb = new StringBuilder();
        sb.Append("BT\n/F2 16 Tf\n50 800 Td\n");
        sb.Append($"({Escape("ALCALDÍA MUNICIPAL DE SOYAPANGO")}) Tj\n");
        sb.Append("/F1 10 Tf\n0 -20 Td\n");
        sb.Append($"({Escape("Sistema de Denuncias Ciudadanas")}) Tj\n");
        sb.Append("0 -18 Td\n");
        sb.Append($"({Escape($"Página {pagina} de {totalPaginas}")}) Tj\n");

        foreach (var linea in lineas)
        {
            sb.Append("0 -14 Td\n");
            sb.Append(linea.StartsWith("TICKET:", StringComparison.Ordinal)
                ? "/F2 12 Tf\n"
                : "/F1 10 Tf\n");
            sb.Append($"({Escape(linea)}) Tj\n");
        }

        sb.Append("ET");
        return sb.ToString();
    }

    private static string Escape(string valor)
    {
        var normalizado = (valor ?? string.Empty)
            .Replace('\u2014', '-')
            .Replace('\u2013', '-')
            .Replace('\u2018', '\'')
            .Replace('\u2019', '\'')
            .Replace('\u201C', '"')
            .Replace('\u201D', '"')
            .Replace('\u2026', '.');

        var sb = new StringBuilder(normalizado.Length);
        foreach (var ch in normalizado)
        {
            switch (ch)
            {
                case '\\': sb.Append("\\\\"); break;
                case '(': sb.Append("\\("); break;
                case ')': sb.Append("\\)"); break;
                default: sb.Append(ch <= 255 ? ch : '?'); break;
            }
        }
        return sb.ToString();
    }
}
