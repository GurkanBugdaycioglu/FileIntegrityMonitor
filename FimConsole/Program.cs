using FimCore.Interfaces;
using FimCore.Models;
using FimCore.Services;
using Microsoft.Extensions.Configuration;
using System.Text;

namespace FimConsole
{
    public class Program
    {
        private static readonly object _consoleLock = new object();
        public static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            string baseDir = AppContext.BaseDirectory;
            FimSettings settings = LoadSettings(baseDir);
            string monitoredDir = ResolvePath(baseDir, settings.MonitoredDirectory);
            string baselineFilePath = ResolvePath(baseDir, settings.BaselineFilePath);
            string auditLogPath = ResolvePath(baseDir, settings.AuditLogFilePath);
            EnsureSampleEnvironment(monitoredDir);

            IHashCalculator calculator = new Sha256HashCalculator();
            IBaselineSigner signer = new HmacBaselineSigner(settings.SigningSecretKey);
            IBaselineRepository repository = new CsvBaselineRepository(baselineFilePath, signer);
            IAuditLogger auditLogger = new FileAuditLogger(auditLogPath);
            var exclusionMatcher = new ExclusionRuleMatcher(settings.ExcludedExtensions, settings.ExcludedFolders);
            FimEngine engine = new FimEngine(calculator, repository, auditLogger, exclusionMatcher);
            string simpleLogPath = ResolvePath(baseDir, settings.SimpleAuditLogFilePath);
            auditLogger = new FileAuditLogger(auditLogPath, simpleLogPath, monitoredDir);

            while (true)
            {
                Console.Clear();
                Console.WriteLine("  == FILE INTEGRITY MONITOR - CORE ==  ");
                Console.WriteLine($"İzlenen Klasör : {monitoredDir}");
                Console.WriteLine($"Baseline Yolu  : {baselineFilePath}");
                Console.WriteLine($"Audit Log Yolu : {auditLogPath}");
                Console.WriteLine($"Alt Klasörler  : {(settings.IncludeSubdirectories ? "Dahil" : "Hariç")} ({settings.DebounceMilliseconds} ms)");
                Console.WriteLine("------------------------------------------");
                Console.WriteLine("1. Baseline Oluştur");
                Console.WriteLine("2. Bütünlük Doğrulaması Yap");
                Console.WriteLine("3. Tek Dosya Ekle / Güncelle");
                Console.WriteLine("4. Gerçek Zamanlı İzlemeyi Başlat (Live)");
                Console.WriteLine("0. Çıkış");
                Console.Write("\nSeçiminiz: ");

                string choice = Console.ReadLine()?.Trim() ?? "";

                try
                {
                    switch (choice)
                    {
                        case "1":
                            int count = engine.CreateBaseline(monitoredDir);
                            Console.ForegroundColor = ConsoleColor.Green;
                            Console.WriteLine($"\n[BAŞARILI] Toplam {count} dosya tarandı ve baseline oluşturuldu.");
                            Console.ResetColor();
                            break;

                        case "2":
                            var events = engine.VerifyIntegrity(monitoredDir);
                            Console.WriteLine("\n--- DOĞRULAMA SONUÇLARI ---");
                            if (events.Count == 0)
                            {
                                Console.ForegroundColor = ConsoleColor.Yellow;
                                Console.WriteLine("Kayıtlı baseline bulunamadı. Önce 1. seçenek ile baseline oluşturun.");
                            }
                            foreach (var ev in events)
                            {
                                PrintAlert(ev);
                            }
                            Console.ResetColor();
                            break;

                        case "3":
                            Console.Write("\nEklenecek/Güncellenecek dosya yolunu girin: ");
                            string targetFile = Console.ReadLine()?.Trim('"').Trim() ?? "";
                            string fullTargetPath = Path.GetFullPath(targetFile);

                            engine.AddOrUpdateFile(fullTargetPath);

                            Console.ForegroundColor = ConsoleColor.Green;
                            Console.WriteLine("[BAŞARILI] Dosya baseline kaydına işlendi.");

                            if (!fullTargetPath.StartsWith(monitoredDir, StringComparison.OrdinalIgnoreCase))
                            {
                                Console.ForegroundColor = ConsoleColor.Yellow;
                                Console.WriteLine("[UYARI] Bu dosya izlenen klasörün dışında. Canlı izleme modunda takip edilmeyecektir.");
                            }
                            Console.ResetColor();
                            break;

                        case "4":
                            RunRealtimeMonitor(calculator, repository, auditLogger, monitoredDir, settings, exclusionMatcher);
                            continue;

                        case "0":
                            return;

                        default:
                            Console.ForegroundColor = ConsoleColor.Yellow;
                            Console.WriteLine("\nGeçersiz seçim yaptınız.");
                            Console.ResetColor();
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"\n[HATA] {ex.Message}");
                    Console.ResetColor();
                }

                Console.WriteLine("\nDevam etmek için bir tuşa basın...");
                Console.ReadKey();
            }
        }

        private static FimSettings LoadSettings(string baseDir)
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(baseDir)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                .Build();

            var settings = new FimSettings();
            configuration.GetSection("FimSettings").Bind(settings);
            return settings;
        }

        private static string ResolvePath(string baseDir, string configuredPath)
        {
            return Path.IsPathRooted(configuredPath)
                ? Path.GetFullPath(configuredPath)
                : Path.GetFullPath(Path.Combine(baseDir, configuredPath));
        }

        private static void RunRealtimeMonitor(
            IHashCalculator calculator,
            IBaselineRepository repository,
            IAuditLogger auditLogger,
            string monitoredDir,
            FimSettings settings,
            ExclusionRuleMatcher exclusionMatcher)
        {
            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=== GERÇEK ZAMANLI İZLEME AKTİF ===");
            Console.WriteLine($"İzlenen Dizin: {monitoredDir}");
            Console.WriteLine("Durdurmak ve ana menüye dönmek için 'Q' tuşuna basın...\n");
            Console.ResetColor();

            using var watcherService = new RealtimeWatcherService(
                calculator,
                repository,
                auditLogger,
                settings.DebounceMilliseconds,
                settings.IncludeSubdirectories);

            watcherService.OnIntegrityAlert += PrintAlert;
            watcherService.StartWatching(monitoredDir);

            while (Console.ReadKey(true).Key != ConsoleKey.Q) { }

            watcherService.StopWatching();
        }

        private static void PrintAlert(IntegrityEvent ev)
        {
            lock (_consoleLock)
            {
                    switch (ev.EventType)
                {
                    case "Unchanged":
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.WriteLine($"[{ev.Timestamp:HH:mm:ss}] [UNCHANGED] {ev.FilePath}");
                        break;
                    case "Modified":
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"[{ev.Timestamp:HH:mm:ss}] [MODIFIED!] {ev.FilePath}");
                        break;
                    case "Deleted":
                        Console.ForegroundColor = ConsoleColor.DarkRed;
                        Console.WriteLine($"[{ev.Timestamp:HH:mm:ss}] [DELETED!]  {ev.FilePath}");
                        break;
                    case "Created":
                    case "Renamed":
                        Console.ForegroundColor = ConsoleColor.Magenta;
                        Console.WriteLine($"[{ev.Timestamp:HH:mm:ss}] [{ev.EventType.ToUpperInvariant()}!] {ev.FilePath}");
                        break;
                }
                Console.ResetColor();
            }
        }

        private static void EnsureSampleEnvironment(string directoryPath)
        {
            if (!Directory.Exists(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
                File.WriteAllText(Path.Combine(directoryPath, "config.txt"), "123");
                File.WriteAllText(Path.Combine(directoryPath, "secret.txt"), "Secret");
            }
        }
    }
}