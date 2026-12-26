using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Wpf.Ui.Controls;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public record ImportRow(string Title, string Description);

    public record ImportNotice(InfoBarSeverity Severity, string Title, string Message = "", string? File = null);

    /// <summary>
    /// Behind the import view, which the settings page and the installer share.
    /// </summary>
    public class ImportViewModel : NotifyPropertyChangedViewModel
    {
        // tests swap this so they never look at this PC's real installs
        internal static Func<List<ImportSource>> FindSources = SettingsImporter.FindSources;

        internal Func<string, bool> Ask = question =>
            Frontend.ShowMessageBox(question, MessageBoxImage.Warning, MessageBoxButton.YesNo) == MessageBoxResult.Yes;

        /// <summary>Set by the settings page, which has to ask and drop unsaved changes first. False stops the import.</summary>
        public Func<ImportSource, bool>? BeforeImport;

        /// <summary>Runs after the settings were replaced</summary>
        public Action? SettingsReplaced;

        public List<ImportSource>? Sources { get; private set; }

        private ImportSource? _selectedSource;

        public ImportSource? SelectedSource
        {
            get => _selectedSource;
            set
            {
                _selectedSource = value;
                OnPropertyChanged(nameof(SelectedSource));
                OnPropertyChanged(nameof(SourceTitle));
                OnPropertyChanged(nameof(ContentsText));
            }
        }

        public string SourceTitle => $"{SelectedSource?.Name} {SelectedSource?.Version}";
        public string ContentsText => String.Format(Strings.Menu_Import_Contents_Description, SelectedSource?.Name);

        public bool HasSources => Sources?.Count > 0;
        public bool HasChoice => Sources?.Count > 1;
        public bool NothingFound => Sources?.Count == 0;

        public bool IsBusy { get; private set; }
        public bool IsIdle => !IsBusy;
        public bool IsImporting { get; private set; }
        public string Step { get; private set; } = "";
        public double Fraction { get; private set; }

        public bool HasImported { get; private set; }
        public List<ImportRow> Problems { get; private set; } = new();
        public List<ImportRow> Imported { get; private set; } = new();
        public string ImportedTitle => String.Format(Strings.Menu_Import_Imported, Imported.Count);

        public ImportNotice? Notice { get; private set; }
        public ImportNotice? OwnNotice { get; private set; }

        public ICommand ImportCommand => new AsyncRelayCommand(Import);
        public ICommand BackupSourceCommand => new AsyncRelayCommand(BackupSource);
        public ICommand BackupOwnCommand => new AsyncRelayCommand(BackupOwn);
        public ICommand ResetCommand => new RelayCommand(Reset);
        public ICommand OpenFolderCommand => new RelayCommand<string>(file => Process.Start("explorer.exe", $"/select,\"{file}\""));

        public void Refresh()
        {
            if (IsBusy)
                return;

            string? selected = SelectedSource?.Name;

            Sources = FindSources();

            OnPropertyChanged(nameof(Sources));
            OnPropertyChanged(nameof(HasSources));
            OnPropertyChanged(nameof(HasChoice));
            OnPropertyChanged(nameof(NothingFound));

            SelectedSource = Sources.FirstOrDefault(x => x.Name == selected) ?? Sources.FirstOrDefault();
        }

        /// <summary>
        /// Goes back to what's on disk, so nothing unsaved gets saved or half applied along with an import or reset.
        /// </summary>
        public static void DropUnsavedChanges()
        {
            App.PendingSettingTasks.Clear();

            // loading a missing file would write the unsaved values
            if (File.Exists(App.Settings.FileLocation))
                App.Settings.Load(false);
            else
                App.Settings.Prop = new();

            if (File.Exists(App.FastFlags.FileLocation))
            {
                App.FastFlags.Load(false);
            }
            else
            {
                App.FastFlags.Prop = new();
                App.FastFlags.OriginalProp = new();
            }
        }

        private void SetBusy(bool busy, bool importing = false)
        {
            IsBusy = busy;
            IsImporting = busy && importing;

            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(IsIdle));
            OnPropertyChanged(nameof(IsImporting));
        }

        private void SetProgress(ImportProgress progress)
        {
            (Step, Fraction) = progress;

            OnPropertyChanged(nameof(Step));
            OnPropertyChanged(nameof(Fraction));
        }

        private void Show(ImportNotice? notice)
        {
            Notice = notice;
            OnPropertyChanged(nameof(Notice));
        }

        private void ShowOwn(ImportNotice? notice)
        {
            OwnNotice = notice;
            OnPropertyChanged(nameof(OwnNotice));
        }

        private async Task Import()
        {
            const string LOG_IDENT = "ImportViewModel::Import";

            if (IsBusy || SelectedSource is not ImportSource source || BeforeImport?.Invoke(source) == false)
                return;

            Show(null);
            ShowOwn(null);
            ShowResults(new());
            SetProgress(new("", 0));
            SetBusy(true, true);

            try
            {
                var progress = new Progress<ImportProgress>(SetProgress);
                var results = await Task.Run(() => SettingsImporter.Import(source, progress));

                ShowResults(results);
                Show(Summarize(results, SettingsImporter.LastBackup));

                HasImported = true;
                OnPropertyChanged(nameof(HasImported));
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                Show(new(InfoBarSeverity.Error, Strings.Menu_Import_Failed, ex.Message));

                // whatever got half applied is thrown away
                DropUnsavedChanges();
            }
            finally
            {
                SetBusy(false);
                SettingsReplaced?.Invoke();
            }
        }

        private static ImportNotice Summarize(List<ImportResult> results, string? backup)
        {
            int Count(ImportOutcome outcome) => results.Count(x => x.Outcome == outcome);

            return new(
                Count(ImportOutcome.Failed) > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success,
                String.Format(Strings.Menu_Import_Summary, Count(ImportOutcome.Imported), Count(ImportOutcome.Converted), Count(ImportOutcome.Skipped), Count(ImportOutcome.Failed)),
                backup is null ? "" : String.Format(Strings.Menu_Import_PreviousSaved, backup),
                backup
            );
        }

        private void ShowResults(List<ImportResult> results)
        {
            Problems = results
                .Where(x => x.Outcome != ImportOutcome.Imported)
                .OrderByDescending(x => x.Outcome) // failures first
                // a converted value's detail already says what changed
                .Select(x => new ImportRow(Words(x), x.Outcome == ImportOutcome.Converted ? x.Detail! : $"{(x.Outcome == ImportOutcome.Failed ? Strings.Menu_Import_Outcome_Failed : Strings.Menu_Import_Outcome_Skipped)}. {x.Detail}"))
                .ToList();

            Imported = results
                .Where(x => x.Outcome == ImportOutcome.Imported)
                .Select(x => new ImportRow(Words(x), x.Detail is null ? x.Group : $"{x.Group}, {x.Detail}"))
                .ToList();

            OnPropertyChanged(nameof(Problems));
            OnPropertyChanged(nameof(Imported));
            OnPropertyChanged(nameof(ImportedTitle));
        }

        // setting keys read as words, file and theme names stay as they are
        private static string Words(ImportResult result) =>
            result.Group == Strings.Import_Group_Settings && !result.Name.Contains('.')
                ? Regex.Replace(result.Name, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ")
                : result.Name;

        private async Task BackupSource()
        {
            if (SelectedSource is ImportSource source && PickZip(source.Name) is string path)
                await SaveBackup(source, path, Show);
        }

        private async Task BackupOwn()
        {
            if (PickZip(App.ProjectName) is string path)
                await SaveBackup(new(App.ProjectName, Paths.Base, new Version()), path, ShowOwn);
        }

        private static string? PickZip(string name)
        {
            var dialog = new SaveFileDialog
            {
                FileName = $"{name}-backup-{DateTime.Now:yyyyMMdd}.zip",
                Filter = $"{Strings.FileTypes_ZipArchive}|*.zip"
            };

            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        internal async Task SaveBackup(ImportSource source, string path, Action<ImportNotice?>? show = null)
        {
            const string LOG_IDENT = "ImportViewModel::SaveBackup";

            show ??= Show;

            if (IsBusy)
                return;

            show(null);
            SetBusy(true);

            try
            {
                await Task.Run(() => SettingsImporter.Backup(source, path));
                show(new(InfoBarSeverity.Success, Strings.Menu_Import_BackupSaved, path, path));
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                show(new(InfoBarSeverity.Error, Strings.Menu_Import_BackupFailed, ex.Message));
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void Reset()
        {
            const string LOG_IDENT = "ImportViewModel::Reset";

            if (IsBusy || !Ask(Strings.Menu_Import_Reset_Question))
                return;

            ShowOwn(null);
            DropUnsavedChanges();

            try
            {
                string? backup = SettingsImporter.BackupCurrent("reset");

                App.Settings.Prop = new();
                App.Settings.Save();

                if (!SettingsImporter.SettingsSaved())
                    throw new IOException(Strings.Import_SaveFailed);

                ShowOwn(new(InfoBarSeverity.Success, Strings.Menu_Import_Reset_Done,
                    backup is null ? "" : String.Format(Strings.Menu_Import_PreviousSaved, backup), backup));
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                ShowOwn(new(InfoBarSeverity.Error, Strings.Menu_Import_Reset_Failed, ex.Message));
                DropUnsavedChanges();
            }

            SettingsReplaced?.Invoke();
        }
    }
}
