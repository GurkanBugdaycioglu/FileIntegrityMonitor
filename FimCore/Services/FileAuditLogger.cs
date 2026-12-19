using System;
using System.IO;
using System.Text;
using FimCore.Interfaces;
using FimCore.Models;

namespace FimCore.Services
{
    public class FileAuditLogger : IAuditLogger
    {
        private readonly string _detailedLogPath;
        private readonly string? _simpleLogPath;
        private readonly string? _monitoredDirectory;
        private readonly object _lockObj = new object();

        public FileAuditLogger(
            string detailedLogPath,
            string? simpleLogFilePath = null,
            string? monitoredDirectory = null)
        {
            _detailedLogPath = detailedLogPath;
            _simpleLogPath = simpleLogFilePath;
            _monitoredDirectory = string.IsNullOrWhiteSpace(monitoredDirectory)
                ? null
                : Path.GetFullPath(monitoredDirectory);
        }

        public void LogEvent(IntegrityEvent integrityEvent)
        {
            string oldHashText = string.IsNullOrEmpty(integrityEvent.OldHash) ? "N/A" : integrityEvent.OldHash;
            string newHashText = string.IsNullOrEmpty(integrityEvent.NewHash) ? "N/A" : integrityEvent.NewHash;

            string detailedLine =
                $"[{integrityEvent.Timestamp:yyyy-MM-dd HH:mm:ss}] [{integrityEvent.EventType.ToUpperInvariant()}] {integrityEvent.FilePath} | OldHash: {oldHashText} | NewHash: {newHashText}{Environment.NewLine}";

            string? simpleLine = null;
            if (!string.IsNullOrWhiteSpace(_simpleLogPath))
            {
                string shortPath = GetShortPath(integrityEvent.FilePath);
                simpleLine =
                    $"[{integrityEvent.Timestamp:yyyy-MM-dd HH:mm:ss}] [{integrityEvent.EventType.ToUpperInvariant()}] {shortPath}{Environment.NewLine}";
            }

            lock (_lockObj)
            {
                var utf8NoBom = new UTF8Encoding(false);
                File.AppendAllText(_detailedLogPath, detailedLine, utf8NoBom);

                if (simpleLine != null && _simpleLogPath != null)
                {
                    File.AppendAllText(_simpleLogPath, simpleLine, utf8NoBom);
                }
            }
        }

        private string GetShortPath(string fullPath)
        {
            if (_monitoredDirectory == null)
                return fullPath;

            if (fullPath.Contains(" -> "))
            {
                string[] parts = fullPath.Split(" -> ", 2, StringSplitOptions.None);
                return $"{ShortenSinglePath(parts[0])} -> {ShortenSinglePath(parts[1])}";
            }

            return ShortenSinglePath(fullPath);
        }

        private string ShortenSinglePath(string path)
        {
            string trimmed = path.Trim();
            if (string.IsNullOrEmpty(trimmed))
                return trimmed;

            string normalizedTarget = Path.GetFullPath(trimmed);
            if (!normalizedTarget.StartsWith(_monitoredDirectory!, StringComparison.OrdinalIgnoreCase))
                return trimmed;

            return Path.GetRelativePath(_monitoredDirectory!, normalizedTarget);
        }
    }
}