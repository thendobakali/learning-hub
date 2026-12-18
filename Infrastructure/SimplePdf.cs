using System.Text;
namespace Lms.Infrastructure;

/// <summary>
/// Tiny dependency-free PDF writer used to generate the demo learner guides, assessments and answer scripts.
/// Lines starting with "# " become headings; long lines wrap; pages break automatically.
/// </summary>
public static class SimplePdf
{
    const int PageW = 595, PageH = 842, Margin = 56;

    public static byte[] Create(string title, string? subtitle, IEnumerable<string> body)
    {
        var lines = new List<(string Text, int Size, bool Bold)> { (title, 18, true) };
        if (subtitle != null) lines.Add((subtitle, 10, false));
        lines.Add(("", 8, false));
        foreach (var raw in body)
        {
            if (raw.StartsWith("# ")) { lines.Add(("", 6, false)); lines.Add((raw[2..], 13, true)); continue; }
            if (raw.Length == 0) { lines.Add(("", 6, false)); continue; }
            foreach (var w in Wrap(raw, 92)) lines.Add((w, 10, false));
        }

        var pages = new List<StringBuilder>();
        StringBuilder? cur = null; double y = 0;
        foreach (var (text, size, bold) in lines)
        {
            var lh = size * 1.5;
            if (cur == null || y - lh < Margin)
            {
                cur = new StringBuilder(); pages.Add(cur); y = PageH - Margin;
                cur.Append("0.23 0.36 0.85 rg 0 ").Append(PageH - 8).Append(' ').Append(PageW).Append(" 8 re f 0 0 0 rg\n");
            }
            y -= lh;
            if (text.Length > 0)
                cur.Append("BT /").Append(bold ? "F2" : "F1").Append(' ').Append(size).Append(" Tf ")
                   .Append(Margin).Append(' ').Append(((int)y).ToString()).Append(" Td (").Append(Escape(text)).Append(") Tj ET\n");
        }
        for (var i = 0; i < pages.Count; i++)
            pages[i].Append("BT /F1 8 Tf ").Append(Margin).Append(" 30 Td (Learning Hub - demo document - page ")
                    .Append(i + 1).Append(" of ").Append(pages.Count).Append(") Tj ET\n");

        // Objects: 1 catalog, 2 pages, 3 F1, 4 F2, then page + content pairs.
        var objs = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [" + string.Join(" ", pages.Select((_, i) => $"{5 + i * 2} 0 R")) + $"] /Count {pages.Count} >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
        };
        foreach (var (p, i) in pages.Select((p, i) => (p, i)))
        {
            objs.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageW} {PageH}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6 + i * 2} 0 R >>");
            var content = p.ToString();
            objs.Add($"<< /Length {Latin1.GetByteCount(content)} >>\nstream\n{content}endstream");
        }

        using var ms = new MemoryStream();
        void W(string s) { var b = Latin1.GetBytes(s); ms.Write(b); }
        W("%PDF-1.4\n");
        var offsets = new List<long>();
        for (var i = 0; i < objs.Count; i++) { offsets.Add(ms.Position); W($"{i + 1} 0 obj\n{objs[i]}\nendobj\n"); }
        var xref = ms.Position;
        W($"xref\n0 {objs.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) W($"{o:D10} 00000 n \n");
        W($"trailer\n<< /Size {objs.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return ms.ToArray();
    }

    static readonly Encoding Latin1 = Encoding.Latin1;

    static string Escape(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s)
        {
            var c = ch switch { '–' or '—' => '-', '‘' or '’' => '\'', '“' or '”' => '"', '•' => '-', _ => ch };
            if (c is '(' or ')' or '\\') sb.Append('\\');
            sb.Append(c > 255 ? '?' : c);
        }
        return sb.ToString();
    }

    static IEnumerable<string> Wrap(string text, int width)
    {
        var line = new StringBuilder();
        foreach (var word in text.Split(' '))
        {
            if (line.Length + word.Length + 1 > width && line.Length > 0) { yield return line.ToString(); line.Clear(); }
            if (line.Length > 0) line.Append(' ');
            line.Append(word);
        }
        if (line.Length > 0) yield return line.ToString();
    }
}
