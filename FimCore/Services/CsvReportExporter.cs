using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FimCore.Interfaces;
using FimCore.Models;

namespace FimCore.Services
{
    public class CsvReportExporter : IReportExporter
    {
        public void Export(IEnumerable<IntegrityEvent> events, string outputPath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Timestamp,EventType,FilePath,OldHash,NewHash");

            foreach (var ev in events)
            {
                string oldHash = string.IsNullOrEmpty(ev.OldHash) ? "N/A" : ev.OldHash;
                string newHash = string.IsNullOrEmpty(ev.NewHash) ? "N/A" : ev.NewHash;
                string safePath = ev.FilePath.Replace("\"", "\"\"");

                sb.AppendLine($"{ev.Timestamp:yyyy-MM-dd HH:mm:ss},{ev.EventType},\"{safePath}\",{oldHash},{newHash}");
            }

            File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(true));
        }
    }
}