namespace FimCore.Models
{
    public class FimSettings
    {
        public string MonitoredDirectory { get; set; } = "MonitoredFiles";
        public string BaselineFilePath { get; set; } = "baselines.csv";
        public string AuditLogFilePath { get; set; } = "fim_audit.log";
        public string SimpleAuditLogFilePath { get; set; } = "fim_audit_simple.log";
        public string SigningSecretKey { get; set; } = "FIM-Secret-Signing-Key-2026!";
        public int DebounceMilliseconds { get; set; } = 300;
        public bool IncludeSubdirectories { get; set; } = true;
    }
}