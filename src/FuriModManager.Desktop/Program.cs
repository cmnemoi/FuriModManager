using System.Globalization;
using Avalonia;
using FuriModManager.Core;
using FuriModManager.Infrastructure;

namespace FuriModManager.Desktop;

internal static class Program
{
    private static readonly HttpClient Http = new();

    [STAThread]
    public static void Main(string[] args)
    {
        Localization.Apply(CultureInfo.CurrentUICulture);
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("FuriModManager/1.0");
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();

    // Composition root: no container is needed for this single graph.
    public static MainWindowViewModel CreateMainViewModel()
    {
        FindFuriGame findGame = SteamAdapters.FindFuriSteamGame;
        IsFuriRunning isRunning = ProcessAdapters.IsFuriProcessRunning;
        var catalog = new LoadCatalog(new GistModCatalog(Http), new EmbeddedModCatalog());
        ModReleaseSource releases = new GitHubModReleaseSource(Http);
        ModFramework framework = new BepInExModFramework(Http);
        InstalledMods installed = new FileSystemInstalledMods();
        var load = new LoadApplication(findGame, catalog, new LoadModList(releases, installed));
        var install = new InstallMod(new InstallModFramework(isRunning, framework), releases, installed);
        var uninstall = new UninstallMod(isRunning, installed);
        return new MainWindowViewModel(load, install, uninstall);
    }
}
