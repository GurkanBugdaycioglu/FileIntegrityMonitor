namespace FimCore.Models
{
    public class BaselineEntry
    {
        public string FilePath { get; set; }
        public string Sha256Hash { get; set; }
        public DateTime LastUpdated { get; internal set; }
    }
}