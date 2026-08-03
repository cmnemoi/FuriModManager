using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using FuriModManager.Core;

namespace FuriModManager.Desktop;

public sealed class MainWindowViewModel(
    LoadApplication loadApplication,
    InstallMod installMod,
    UninstallMod uninstallMod) : NotifyBase
{
    private bool _isLoading;
    private string _gameMessage = Localization.Text("SearchingGame");
    private string? _error;
    private AsyncCommand? _refreshCommand;

    public ObservableCollection<ModViewModel> Mods { get; } = [];
    public string RefreshLabel => Localization.Text("RefreshMods");
    // @spec refresh::prevents-concurrent-refreshes
    public ICommand RefreshCommand => _refreshCommand ??= new AsyncCommand(LoadAsync, () => !IsLoading);
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (Set(ref _isLoading, value))
                _refreshCommand?.NotifyCanExecuteChanged();
        }
    }
    public string GameMessage { get => _gameMessage; private set => Set(ref _gameMessage, value); }
    public string? Error
    {
        get => _error;
        private set
        {
            if (Set(ref _error, value))
                OnPropertyChanged(nameof(HasError));
        }
    }
    public bool HasError => !string.IsNullOrWhiteSpace(Error);

    // Startup and manual refresh deliberately share the same published catalog and mod-state loading path.
    // @spec refresh::reloads-the-mod-list
    // @spec refresh::recalculates-update-availability
    // @spec catalog::keeps-current-list-on-refresh-failure
    public async Task LoadAsync()
    {
        IsLoading = true;
        Error = null;
        try
        {
            var state = await loadApplication.ExecuteAsync();
            if (!state.IsGameFound)
            {
                GameMessage = Localization.Describe(state.Failure!);
                Error = GameMessage;
                return;
            }

            GameMessage = Localization.Format("GameFound", state.Game!.RootDirectory);
            if (state.Failure is not null)
            {
                Error = Localization.Describe(state.Failure);
                return;
            }

            Mods.Clear();
            foreach (var loaded in state.Mods)
                Mods.Add(new ModViewModel(state.Game, loaded, installMod, uninstallMod));
        }
        // @spec i18n::wraps-unexpected-failures
        catch (Exception exception)
        {
            Error = Localization.Describe(Failure.From(exception));
        }
        finally
        {
            IsLoading = false;
        }
    }
}

public sealed class ModViewModel : NotifyBase
{
    private readonly GameInstallation _game;
    private readonly Mod _mod;
    private readonly InstallMod _installMod;
    private readonly UninstallMod _uninstallMod;
    private readonly bool _canAct;
    private readonly AsyncCommand _installCommand;
    private readonly AsyncCommand _uninstallCommand;
    private string _status;

    public ModViewModel(GameInstallation game, LoadedMod loaded, InstallMod installMod, UninstallMod uninstallMod)
    {
        _game = game;
        _mod = loaded.Mod;
        _installMod = installMod;
        _uninstallMod = uninstallMod;
        _canAct = loaded.Failure is null;
        _status = loaded.Failure is null
            ? Describe(_mod)
            : Localization.Format("ErrorFormat", Localization.Describe(loaded.Failure));
        // @spec mod::reinstalls-over-an-existing-file
        // @spec update::offers-no-action-when-up-to-date
        _installCommand = new AsyncCommand(InstallAsync, () => _canAct && IsInstallVisible);
        InstallCommand = _installCommand;
        _uninstallCommand = new AsyncCommand(UninstallAsync, () => IsUninstallVisible);
        UninstallCommand = _uninstallCommand;
    }

    // @spec i18n::keeps-catalog-text-as-published
    public string Name => _mod.Name;
    // @spec i18n::keeps-catalog-text-as-published
    public string Description => _mod.Description;
    public string Version => _mod.LatestRelease?.Tag is { } tag
        ? Localization.Format("LatestVersion", tag)
        : Localization.Text("VersionUnavailable");
    // @spec install-state::action-is-named-after-the-state
    public string InstallLabel => Localization.Text(_mod.Installation is null ? "Install" : "Update");
    /// Installing the version already on disk would rewrite an identical file for nothing.
    // @spec update::offers-no-action-when-up-to-date
    public bool IsInstallVisible => !_mod.IsUpToDate;
    // @spec uninstall::offers-action-for-dedicated-copy
    public bool IsUninstallVisible => _mod.Installation?.HasDedicatedCopy == true;
    public string UninstallLabel => Localization.Text("Uninstall");
    public string Status { get => _status; private set => Set(ref _status, value); }
    public ICommand InstallCommand { get; }
    public ICommand UninstallCommand { get; }

    // @spec install-state::version-comes-from-the-recorded-tag
    // @spec update::shows-the-out-of-date-state
    private static string Describe(Mod mod) => mod switch
    {
        { Installation: null } => Localization.Text("StatusNotInstalled"),
        { IsUpToDate: true } => Localization.Text("StatusUpToDate"),
        { IsOutOfDate: true } => Localization.Format(
            "StatusUpdateAvailable", mod.Installation!.InstalledTag, mod.LatestRelease!.Tag),
        { Installation.InstalledTag: { } tag } => Localization.Format("StatusInstalledVersion", tag),
        _ => Localization.Text("StatusInstalledUnknownVersion")
    };

    private async Task InstallAsync()
    {
        Status = Localization.Text("StatusInstalling");
        try
        {
            await _installMod.ExecuteAsync(_game, _mod);
            Status = Describe(_mod);
            OnPropertyChanged(nameof(Version));
            // @spec install-state::action-is-named-after-the-state
            OnPropertyChanged(nameof(InstallLabel));
            // @spec update::refreshes-state-after-updating
            OnPropertyChanged(nameof(IsInstallVisible));
            OnPropertyChanged(nameof(IsUninstallVisible));
            _installCommand.NotifyCanExecuteChanged();
            _uninstallCommand.NotifyCanExecuteChanged();
        }
        // @spec i18n::wraps-unexpected-failures
        catch (Exception exception)
        {
            Status = Localization.Format("ErrorFormat", Localization.Describe(Failure.From(exception)));
        }
    }

    // @spec uninstall::refreshes-state-from-remaining-files
    // @spec uninstall::reports-failure
    private async Task UninstallAsync()
    {
        Status = Localization.Text("StatusUninstalling");
        try
        {
            await _uninstallMod.ExecuteAsync(_game, _mod);
            Status = Describe(_mod);
            OnPropertyChanged(nameof(InstallLabel));
            // @spec update::offers-no-action-when-up-to-date
            OnPropertyChanged(nameof(IsInstallVisible));
            OnPropertyChanged(nameof(IsUninstallVisible));
            _installCommand.NotifyCanExecuteChanged();
            _uninstallCommand.NotifyCanExecuteChanged();
        }
        // @spec i18n::wraps-unexpected-failures
        catch (Exception exception)
        {
            Status = Localization.Format("ErrorFormat", Localization.Describe(Failure.From(exception)));
        }
    }
}

public abstract class NotifyBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class AsyncCommand(Func<Task> execute, Func<bool> canExecute) : ICommand
{
    private bool _isExecuting;
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => !_isExecuting && canExecute();

    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
            return;
        _isExecuting = true;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        try
        {
            await execute();
        }
        finally
        {
            _isExecuting = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
