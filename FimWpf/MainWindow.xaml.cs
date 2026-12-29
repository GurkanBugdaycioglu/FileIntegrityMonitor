using FimCore.Interfaces;
using FimCore.Models;
using FimCore.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace FimWpf
{
    public partial class MainWindow : Window
    {
        private readonly FimSettings _settings;
        private readonly IHashCalculator _calculator;
        private readonly IBaselineRepository _repository;
        private readonly IAuditLogger _auditLogger;
        private readonly ExclusionRuleMatcher _exclusionMatcher;
        private readonly FimEngine _engine;
        private readonly ICollectionView _eventsView;
        private RealtimeWatcherService? _watcherService;
        private bool _isWatching;
        private string _monitoredDir;

        public ObservableCollection<IntegrityEvent> Events { get; } = new();

        public MainWindow()
        {
            InitializeComponent();
            DgEvents.ItemsSource = Events;
            _eventsView = CollectionViewSource.GetDefaultView(Events);
            _eventsView.Filter = FilterEvents;

            string baseDir = AppContext.BaseDirectory;
            _settings = LoadSettings(baseDir);

            _monitoredDir = ResolvePath(baseDir, _settings.MonitoredDirectory);
            string baselineFilePath = ResolvePath(baseDir, _settings.BaselineFilePath);
            string auditLogPath = ResolvePath(baseDir, _settings.AuditLogFilePath);

            Directory.CreateDirectory(_monitoredDir);
            TxtMonitoredDir.Text = _monitoredDir;

            _calculator = new Sha256HashCalculator();
            IBaselineSigner signer = new HmacBaselineSigner(_settings.SigningSecretKey);
            _repository = new CsvBaselineRepository(baselineFilePath, signer);
            _auditLogger = new FileAuditLogger(auditLogPath);
            _exclusionMatcher = new ExclusionRuleMatcher(_settings.ExcludedExtensions, _settings.ExcludedFolders);
            _engine = new FimEngine(_calculator, _repository, _auditLogger, _exclusionMatcher);
            string simpleLogPath = ResolvePath(baseDir, _settings.SimpleAuditLogFilePath);
            _auditLogger = new FileAuditLogger(auditLogPath, simpleLogPath, _monitoredDir);
        }

        private void BtnSelectFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_isWatching)
            {
                MessageBox.Show("Klasör değiştirmeden önce canlı izlemeyi durdurun.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dialog = new OpenFolderDialog
            {
                Title = "İzlenecek Klasörü Seçin",
                InitialDirectory = _monitoredDir
            };

            if (dialog.ShowDialog() == true)
            {
                _monitoredDir = dialog.FolderName;
                TxtMonitoredDir.Text = _monitoredDir;
                SetStatus($"İzlenen klasör güncellendi: {_monitoredDir}", Brushes.DarkSlateBlue);
            }
        }

        private void BtnCreateBaseline_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int count = _engine.CreateBaseline(_monitoredDir);
                SetStatus($"Başarılı: Toplam {count} dosya tarandı ve imzalı baseline oluşturuldu.", Brushes.DarkGreen);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void BtnVerify_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var results = _engine.VerifyIntegrity(_monitoredDir);
                Events.Clear();

                foreach (var ev in results)
                {
                    PopulateShortPath(ev);
                    Events.Add(ev);
                }

                SetStatus($"Doğrulama tamamlandı: {results.Count} kayıt kontrol edildi.", Brushes.DarkGreen);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void BtnToggleLive_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_isWatching)
                {
                    _watcherService = new RealtimeWatcherService(
                        _calculator,
                        _repository,
                        _auditLogger,
                        _settings.DebounceMilliseconds,
                        _settings.IncludeSubdirectories,
                        _exclusionMatcher);

                    _watcherService.OnIntegrityAlert += OnRealtimeAlertReceived;
                    _watcherService.StartWatching(_monitoredDir);

                    _isWatching = true;
                    BtnToggleLive.Content = "3. Canlı İzlemeyi Durdur";
                    BtnToggleLive.Background = new SolidColorBrush(Color.FromRgb(220, 38, 38));
                    SetStatus($"Canlı izleme aktif: {_monitoredDir}", Brushes.DarkOrange);
                }
                else
                {
                    StopLiveWatcher();
                    SetStatus("Canlı izleme durduruldu.", Brushes.DimGray);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void BtnUpdateSingleFile_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Baseline'a Eklenecek veya Güncellenecek Dosyayı Seçin",
                InitialDirectory = _monitoredDir
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    string selectedPath = Path.GetFullPath(dialog.FileName);
                    _engine.AddOrUpdateFile(selectedPath);

                    if (!selectedPath.StartsWith(Path.GetFullPath(_monitoredDir), StringComparison.OrdinalIgnoreCase))
                    {
                        SetStatus($"Dosya baseline'a eklendi (Uyarı: Seçilen dosya izlenen klasör dışında).", Brushes.DarkOrange);
                    }
                    else
                    {
                        SetStatus($"Başarılı: '{Path.GetFileName(selectedPath)}' baseline kaydına işlendi.", Brushes.DarkGreen);
                    }
                }
                catch (Exception ex)
                {
                    ShowError(ex.Message);
                }
            }
        }

        private void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            if (Events.Count == 0)
            {
                MessageBox.Show("Dışa aktarılacak olay kaydı bulunmuyor. Önce doğrulama yapın veya canlı izleme çalıştırın.",
                    "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Bütünlük Raporunu Kaydet",
                Filter = "HTML Raporu (*.html)|*.html|CSV Dosyası (*.csv)|*.csv",
                FileName = $"FIM_Report_{DateTime.Now:yyyyMMdd_HHmmss}"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    string ext = Path.GetExtension(dialog.FileName).ToLowerInvariant();
                    IReportExporter exporter = ext == ".csv"
                        ? new CsvReportExporter()
                        : new HtmlReportExporter();

                    exporter.Export(Events, dialog.FileName);
                    SetStatus($"Rapor başarıyla kaydedildi: {dialog.FileName}", Brushes.DarkGreen);
                }
                catch (Exception ex)
                {
                    ShowError(ex.Message);
                }
            }
        }

        private void OnRealtimeAlertReceived(IntegrityEvent ev)
        {
            Dispatcher.Invoke(() =>
            {
                PopulateShortPath(ev);
                Events.Insert(0, ev);
                SetStatus($"Son Olay: [{ev.EventType.ToUpperInvariant()}] {Path.GetFileName(ev.FilePath)}", Brushes.DarkRed);
            });
        }

        private void PopulateShortPath(IntegrityEvent ev)
        {
            string basePath = Path.GetFullPath(_monitoredDir);

            if (ev.FilePath.Contains(" -> "))
            {
                string[] parts = ev.FilePath.Split(" -> ", 2, StringSplitOptions.None);
                ev.ShortFilePath = $"{ShortenSinglePath(parts[0], basePath)} -> {ShortenSinglePath(parts[1], basePath)}";
            }
            else
            {
                ev.ShortFilePath = ShortenSinglePath(ev.FilePath, basePath);
            }
        }

        private static string ShortenSinglePath(string path, string basePath)
        {
            string trimmed = path.Trim();
            if (string.IsNullOrEmpty(trimmed))
                return trimmed;

            string normalizedTarget = Path.GetFullPath(trimmed);
            return normalizedTarget.StartsWith(basePath, StringComparison.OrdinalIgnoreCase)
                ? Path.GetRelativePath(basePath, normalizedTarget)
                : trimmed;
        }

        private void ViewMode_Changed(object sender, RoutedEventArgs e)
        {
            if (ColShortPath == null || ColFullPath == null || ColOldHash == null || ColNewHash == null)
                return;

            bool isDetailed = RbDetailedView.IsChecked == true;

            ColShortPath.Visibility = isDetailed ? Visibility.Collapsed : Visibility.Visible;
            ColFullPath.Visibility = isDetailed ? Visibility.Visible : Visibility.Collapsed;
            ColOldHash.Visibility = isDetailed ? Visibility.Visible : Visibility.Collapsed;
            ColNewHash.Visibility = isDetailed ? Visibility.Visible : Visibility.Collapsed;
            _eventsView?.Refresh();
        }

        private void BtnClearGrid_Click(object sender, RoutedEventArgs e)
        {
            Events.Clear();
            SetStatus("Tablo temizlendi.", Brushes.DimGray);
        }

        private void StopLiveWatcher()
        {
            if (_watcherService != null)
            {
                _watcherService.OnIntegrityAlert -= OnRealtimeAlertReceived;
                _watcherService.StopWatching();
                _watcherService.Dispose();
                _watcherService = null;
            }

            _isWatching = false;
            BtnToggleLive.Content = "3. Canlı İzlemeyi Başlat";
            BtnToggleLive.Background = new SolidColorBrush(Color.FromRgb(217, 119, 6));
        }

        protected override void OnClosed(EventArgs e)
        {
            StopLiveWatcher();
            base.OnClosed(e);
        }

        private void SetStatus(string message, Brush color)
        {
            TxtStatus.Text = message;
            TxtStatus.Foreground = color;
        }

        private void ShowError(string message)
        {
            SetStatus($"Hata: {message}", Brushes.Red);
            MessageBox.Show(message, "FIM Güvenlik / İşlem Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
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

        private bool FilterEvents(object obj)
        {
            if (obj is not IntegrityEvent ev)
                return false;

            string selectedStatus = (CmbStatusFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tümü";
            if (!string.Equals(selectedStatus, "Tümü", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ev.EventType, selectedStatus, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string searchText = TxtSearch.Text.Trim();
            if (!string.IsNullOrEmpty(searchText))
            {
                bool matchesFullPath = ev.FilePath?.Contains(searchText, StringComparison.OrdinalIgnoreCase) == true;
                bool matchesShortPath = ev.ShortFilePath?.Contains(searchText, StringComparison.OrdinalIgnoreCase) == true;

                bool matchesHash = false;
                if (RbDetailedView?.IsChecked == true)
                {
                    bool matchesOldHash = ev.OldHash?.Contains(searchText, StringComparison.OrdinalIgnoreCase) == true;
                    bool matchesNewHash = ev.NewHash?.Contains(searchText, StringComparison.OrdinalIgnoreCase) == true;
                    matchesHash = matchesOldHash || matchesNewHash;
                }

                if (!matchesFullPath && !matchesShortPath && !matchesHash)
                    return false;
            }

            return true;
        }

        private void FilterControl_Changed(object sender, EventArgs e)
        {
            _eventsView?.Refresh();
        }

        private void BtnClearFilter_Click(object sender, RoutedEventArgs e)
        {
            TxtSearch.Clear();
            CmbStatusFilter.SelectedIndex = 0;
        }
    }
}