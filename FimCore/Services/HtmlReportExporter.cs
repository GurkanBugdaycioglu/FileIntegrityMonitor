using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using FimCore.Interfaces;
using FimCore.Models;

namespace FimCore.Services
{
    public class HtmlReportExporter : IReportExporter
    {
        public void Export(IEnumerable<IntegrityEvent> events, string outputPath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"tr\"><head><meta charset=\"UTF-8\">");
            sb.AppendLine("<title>FIM Bütünlük Raporu</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body { font-family: Segoe UI, sans-serif; margin: 24px; color: #1f2937; }");
            sb.AppendLine("h2 { margin-bottom: 4px; } p { color: #6b7280; margin-top: 0; }");
            sb.AppendLine("table { border-collapse: collapse; width: 100%; font-size: 13px; margin-top: 16px; }");
            sb.AppendLine("th, td { border: 1px solid #d1d5db; padding: 8px 10px; text-align: left; }");
            sb.AppendLine("th { background-color: #f3f4f6; }");
            sb.AppendLine(".modified, .deleted { background-color: #fee2e2; color: #991b1b; font-weight: 600; }");
            sb.AppendLine(".created, .renamed { background-color: #fef3c7; color: #92400e; }");
            sb.AppendLine(".unchanged { background-color: #dcfce7; color: #166534; }");
            sb.AppendLine(".hash { font-family: Consolas, monospace; font-size: 11px; word-break: break-all; }");
            sb.AppendLine("</style></head><body>");
            sb.AppendLine("<h2>File Integrity Monitor (FIM) - Denetim Raporu</h2>");
            sb.AppendLine($"<p>Oluşturulma Tarihi: {DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>");
            sb.AppendLine("<table><thead><tr><th>Zaman</th><th>Durum</th><th>Dosya Yolu</th><th>Eski Hash</th><th>Yeni Hash</th></tr></thead><tbody>");

            foreach (var ev in events)
            {
                string cssClass = ev.EventType.ToLowerInvariant();
                string safePath = WebUtility.HtmlEncode(ev.FilePath);
                string oldHash = WebUtility.HtmlEncode(string.IsNullOrEmpty(ev.OldHash) ? "N/A" : ev.OldHash);
                string newHash = WebUtility.HtmlEncode(string.IsNullOrEmpty(ev.NewHash) ? "N/A" : ev.NewHash);

                sb.AppendLine($"<tr class=\"{cssClass}\">");
                sb.AppendLine($"<td>{ev.Timestamp:yyyy-MM-dd HH:mm:ss}</td>");
                sb.AppendLine($"<td>{WebUtility.HtmlEncode(ev.EventType)}</td>");
                sb.AppendLine($"<td>{safePath}</td>");
                sb.AppendLine($"<td class=\"hash\">{oldHash}</td>");
                sb.AppendLine($"<td class=\"hash\">{newHash}</td>");
                sb.AppendLine("</tr>");
            }

            sb.AppendLine("</tbody></table></body></html>");
            File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
        }
    }
}