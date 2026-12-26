using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    internal static class PdfReportBuilder
    {
        public sealed record PdfColumn(string Header, float Width);

        public sealed record PdfCell(string Text, (double R, double G, double B)? Color = null, bool Bold = false);

        private const float PageWidth = 842f;  // A4 Landscape
        private const float PageHeight = 595f;
        private const float Margin = 36f;

        public static byte[] BuildTableReport(
            string reportTitle,
            string subtitle,
            List<string> summaryPills,
            List<PdfColumn> columns,
            List<List<PdfCell>> rows)
        {
            var pagesContent = new List<string>();
            float tableWidth = PageWidth - (Margin * 2);

            // Normalize column widths so they fit tableWidth exactly
            float rawTotal = columns.Sum(c => c.Width);
            var colWidths = columns.Select(c => c.Width * (tableWidth / rawTotal)).ToArray();

            int rowIndex = 0;
            int totalRows = rows.Count;

            // Calculate pages first so we know total page count for footers
            var pageChunks = new List<List<List<PdfCell>>>();
            if (totalRows == 0)
            {
                pageChunks.Add(new List<List<PdfCell>>());
            }
            else
            {
                while (rowIndex < totalRows)
                {
                    bool isFirstPage = pageChunks.Count == 0;
                    float startY = isFirstPage ? 436f : 476f;
                    float minBottomY = 50f;
                    float rowHeight = 20f;
                    int maxRowsHere = Math.Max(1, (int)((startY - minBottomY) / rowHeight));
                    var chunk = rows.Skip(rowIndex).Take(maxRowsHere).ToList();
                    pageChunks.Add(chunk);
                    rowIndex += chunk.Count;
                }
            }

            int totalPages = pageChunks.Count;

            for (int p = 0; p < totalPages; p++)
            {
                var sb = new StringBuilder();
                bool isFirstPage = p == 0;

                // Top Header Banner (#0B132B) + Blue Accent Stripe (#2563EB)
                DrawRect(sb, 0, PageHeight - 72f, PageWidth, 72f, 0.043, 0.075, 0.169);
                DrawRect(sb, 0, PageHeight - 75f, PageWidth, 3f, 0.145, 0.388, 0.922);

                DrawText(sb, Margin, PageHeight - 31f, "SOCdesk  |  Security Operations Center", 14f, true, 1.0, 1.0, 1.0);
                DrawText(sb, Margin, PageHeight - 51f, reportTitle, 11f, false, 0.58, 0.77, 0.99);

                var generatedText = $"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC";
                DrawText(sb, PageWidth - Margin - 195f, PageHeight - 31f, generatedText, 9f, false, 0.80, 0.86, 0.94);
                DrawText(sb, PageWidth - Margin - 195f, PageHeight - 51f, TruncateText(subtitle, 36), 8.5f, false, 0.58, 0.64, 0.72);

                float cursorY = PageHeight - 95f;

                if (isFirstPage && summaryPills.Any())
                {
                    DrawRect(sb, Margin, cursorY - 26f, tableWidth, 28f, 0.945, 0.961, 0.976);
                    DrawRectStroke(sb, Margin, cursorY - 26f, tableWidth, 28f, 0.886, 0.910, 0.941);
                    var summaryLine = string.Join("    |    ", summaryPills);
                    DrawText(sb, Margin + 12f, cursorY - 16f, TruncateText(summaryLine, 130), 8.5f, true, 0.059, 0.090, 0.165);
                    cursorY -= 40f;
                }

                // Table Header Row
                float headerHeight = 24f;
                DrawRect(sb, Margin, cursorY - headerHeight, tableWidth, headerHeight, 0.090, 0.145, 0.329);
                float x = Margin;
                for (int c = 0; c < columns.Count; c++)
                {
                    int maxChars = Math.Max(4, (int)(colWidths[c] / 5.2f));
                    DrawText(sb, x + 6f, cursorY - 16f, TruncateText(columns[c].Header.ToUpperInvariant(), maxChars), 7.5f, true, 1.0, 1.0, 1.0);
                    x += colWidths[c];
                }

                cursorY -= headerHeight;

                var chunk = pageChunks[p];
                if (chunk.Count == 0)
                {
                    DrawRect(sb, Margin, cursorY - 36f, tableWidth, 36f, 0.985, 0.988, 0.992);
                    DrawRectStroke(sb, Margin, cursorY - 36f, tableWidth, 36f, 0.886, 0.910, 0.941);
                    DrawText(sb, Margin + 12f, cursorY - 22f, "No records match the currently selected filter criteria.", 9f, false, 0.39, 0.45, 0.55);
                }
                else
                {
                    float rowHeight = 20f;
                    for (int r = 0; r < chunk.Count; r++)
                    {
                        var row = chunk[r];
                        float rowBottom = cursorY - rowHeight;

                        // Alternating row background
                        if (r % 2 == 1)
                        {
                            DrawRect(sb, Margin, rowBottom, tableWidth, rowHeight, 0.973, 0.980, 0.988);
                        }
                        else
                        {
                            DrawRect(sb, Margin, rowBottom, tableWidth, rowHeight, 1.0, 1.0, 1.0);
                        }

                        // Subtle row bottom border
                        DrawLine(sb, Margin, rowBottom, Margin + tableWidth, rowBottom, 0.886, 0.910, 0.941, 0.5f);

                        float cellX = Margin;
                        for (int c = 0; c < Math.Min(columns.Count, row.Count); c++)
                        {
                            var cell = row[c];
                            int maxChars = Math.Max(4, (int)((colWidths[c] - 10f) / 4.6f));
                            var color = cell.Color ?? (0.118, 0.161, 0.231);
                            DrawText(sb, cellX + 6f, rowBottom + 6.5f, TruncateText(cell.Text, maxChars), 8f, cell.Bold, color.R, color.G, color.B);
                            cellX += colWidths[c];
                        }

                        cursorY = rowBottom;
                    }

                    // Outer border around table rows
                    float tableHeight = chunk.Count * rowHeight;
                    DrawRectStroke(sb, Margin, cursorY, tableWidth, tableHeight, 0.886, 0.910, 0.941);
                }

                // Footer
                DrawLine(sb, Margin, 34f, PageWidth - Margin, 34f, 0.886, 0.910, 0.941, 0.6f);
                DrawText(sb, Margin, 20f, "SOCdesk Confidential  |  Incident Response & Compliance Audit Report", 8f, false, 0.39, 0.45, 0.55);
                DrawText(sb, PageWidth - Margin - 65f, 20f, $"Page {p + 1} of {totalPages}", 8f, true, 0.20, 0.25, 0.33);

                pagesContent.Add(sb.ToString());
            }

            return AssemblePdfDocument(pagesContent);
        }

        private static byte[] AssemblePdfDocument(List<string> pageStreams)
        {
            // Object numbering:
            // 1: Catalog
            // 2: Pages
            // 3: Font Helvetica (/F1)
            // 4: Font Helvetica-Bold (/F2)
            // For each page i (0..N-1):
            //   PageObj = 5 + i*2
            //   ContentObj = 6 + i*2
            var objects = new List<(int Id, byte[] Body)>();

            int pageCount = pageStreams.Count;
            var kidRefs = string.Join(" ", Enumerable.Range(0, pageCount).Select(i => $"{5 + i * 2} 0 R"));

            objects.Add((1, Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>")));
            objects.Add((2, Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [ {kidRefs} ] /Count {pageCount} >>")));
            objects.Add((3, Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>")));
            objects.Add((4, Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>")));

            for (int i = 0; i < pageCount; i++)
            {
                int pageId = 5 + i * 2;
                int contentId = 6 + i * 2;

                var pageDict = $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth.ToString(CultureInfo.InvariantCulture)} {PageHeight.ToString(CultureInfo.InvariantCulture)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentId} 0 R >>";
                objects.Add((pageId, Encoding.ASCII.GetBytes(pageDict)));

                var streamBytes = Encoding.Latin1.GetBytes(pageStreams[i]);
                var contentHeader = Encoding.ASCII.GetBytes($"<< /Length {streamBytes.Length} >>\nstream\n");
                var contentFooter = Encoding.ASCII.GetBytes("\nendstream");

                using var combined = new MemoryStream();
                combined.Write(contentHeader);
                combined.Write(streamBytes);
                combined.Write(contentFooter);
                objects.Add((contentId, combined.ToArray()));
            }

            using var ms = new MemoryStream();
            void WriteAscii(string text) => ms.Write(Encoding.ASCII.GetBytes(text));

            WriteAscii("%PDF-1.4\n");
            ms.Write(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' });

            var offsets = new SortedDictionary<int, long>();
            foreach (var obj in objects.OrderBy(o => o.Id))
            {
                offsets[obj.Id] = ms.Position;
                WriteAscii($"{obj.Id} 0 obj\n");
                ms.Write(obj.Body);
                WriteAscii("\nendobj\n");
            }

            long xrefPosition = ms.Position;
            int totalEntries = objects.Count + 1;
            WriteAscii($"xref\n0 {totalEntries}\n");
            WriteAscii("0000000000 65535 f \n");
            for (int id = 1; id <= objects.Count; id++)
            {
                WriteAscii($"{offsets[id]:D10} 00000 n \n");
            }

            WriteAscii($"trailer\n<< /Size {totalEntries} /Root 1 0 R >>\nstartxref\n{xrefPosition}\n%%EOF");
            return ms.ToArray();
        }

        private static void DrawRect(StringBuilder sb, float x, float y, float w, float h, double r, double g, double b)
        {
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} rg\n{3:0.##} {4:0.##} {5:0.##} {6:0.##} re f\n", r, g, b, x, y, w, h);
        }

        private static void DrawRectStroke(StringBuilder sb, float x, float y, float w, float h, double r, double g, double b)
        {
            sb.AppendFormat(CultureInfo.InvariantCulture, "0.6 w {0:0.###} {1:0.###} {2:0.###} RG\n{3:0.##} {4:0.##} {5:0.##} {6:0.##} re S\n", r, g, b, x, y, w, h);
        }

        private static void DrawLine(StringBuilder sb, float x1, float y1, float x2, float y2, double r, double g, double b, float width)
        {
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.##} w {1:0.###} {2:0.###} {3:0.###} RG\n{4:0.##} {5:0.##} m {6:0.##} {7:0.##} l S\n", width, r, g, b, x1, y1, x2, y2);
        }

        private static void DrawText(StringBuilder sb, float x, float y, string text, float fontSize, bool bold, double r, double g, double b)
        {
            var fontKey = bold ? "/F2" : "/F1";
            var escaped = EscapePdfString(text);
            sb.AppendFormat(CultureInfo.InvariantCulture, "BT\n{0} {1:0.##} Tf\n{2:0.###} {3:0.###} {4:0.###} rg\n1 0 0 1 {5:0.##} {6:0.##} Tm\n({7}) Tj\nET\n",
                fontKey, fontSize, r, g, b, x, y, escaped);
        }

        private static string EscapePdfString(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            var sb = new StringBuilder(input.Length);
            foreach (char ch in input)
            {
                char safe = ch <= 255 ? ch : '?';
                if (safe == '\\' || safe == '(' || safe == ')')
                {
                    sb.Append('\\');
                }
                else if (safe < 32)
                {
                    safe = ' ';
                }
                sb.Append(safe);
            }
            return sb.ToString();
        }

        private static string TruncateText(string? value, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            var clean = value.Replace("\r", " ").Replace("\n", " ").Trim();
            if (clean.Length <= maxLen) return clean;
            return maxLen > 3 ? clean[..(maxLen - 3)] + "..." : clean[..maxLen];
        }
    }
}
