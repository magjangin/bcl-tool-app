using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Threading;
using BclToolApp.Services;
using BclToolApp.ViewModels;

namespace BclToolApp.Tests;

public sealed partial class BugReproTests
{
    // ---------- Discovery & UI ----------

    [Fact]
    public void JunctionedGameFolderIsNotSilentlyDropped()
    {
        if (!OperatingSystem.IsWindows()) return;
        var real = Path.Combine(root, "OtherDrive", "Moved Game");
        Directory.CreateDirectory(Path.Combine(real, "MovedGame_Data", "Managed"));
        var common = Path.Combine(root, "steamapps", "common");
        Directory.CreateDirectory(common);
        var link = Path.Combine(common, "Moved Game");
        using (var mklink = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{real}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!)
            mklink.WaitForExit();
        Assert.True(Directory.Exists(link), "junction was not created");
        var result = new GameDiscoveryService().Discover(new[] { root });
        Assert.True(result.Games.Count == 1 || result.Warnings.Count > 0,
            $"games={result.Games.Count}, warnings={result.Warnings.Count}: the junctioned game vanished without a warning");
    }

    [Fact]
    public void PlayerLogIsFoundInLocalLow()
    {
        // Unity writes Player.log to %USERPROFILE%\AppData\LocalLow\<company>\<product>; app.info holds both names.
        var game = Path.Combine(root, "steamapps", "common", "Logless");
        var data = Path.Combine(game, "Logless_Data");
        Directory.CreateDirectory(Path.Combine(data, "Managed"));
        var company = "BclToolAppTest_" + Guid.NewGuid().ToString("N");
        File.WriteAllText(Path.Combine(data, "app.info"), company + "\nLogless");
        var localLow = Path.Combine(Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))!, "LocalLow");
        var logDirectory = Path.Combine(localLow, company, "Logless");
        Directory.CreateDirectory(logDirectory);
        try
        {
            var log = Path.Combine(logDirectory, "Player.log");
            File.WriteAllText(log, "SIGSEGV");
            Assert.Equal(log, new GameDiscoveryService().InspectGame(game)!.LogPath);
        }
        finally
        {
            Directory.Delete(Path.Combine(localLow, company), true);
        }
    }

    [Fact]
    public async Task SelectedGameSurvivesListRefreshInRealListBox()
    {
        foreach (var name in new[] { "Alpha", "Beta" }) // empty Managed -> MissingFiles -> shown by default
            Directory.CreateDirectory(Path.Combine(root, "steamapps", "common", name, name + "_Data", "Managed"));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApp));
        var (before, afterRecheck, afterSearch) = await session.Dispatch(async () =>
        {
            var vm = new MainWindowViewModel().GameDiscovery;
            vm.SearchRoot = root;
            await vm.DiscoverCommand.ExecuteAsync(null);
            var list = new ListBox { DataContext = vm };
            list.Bind(ItemsControl.ItemsSourceProperty, new Binding(nameof(vm.FilteredGames)));
            list.Bind(SelectingItemsControl.SelectedItemProperty, new Binding(nameof(vm.SelectedGame)) { Mode = BindingMode.TwoWay });
            var window = new Window { Content = list };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            list.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            var selected = vm.SelectedGame?.Name;
            await vm.RecheckSelectedCommand.ExecuteAsync(null); // replaces FilteredGames
            Dispatcher.UIThread.RunJobs();
            var rechecked = vm.SelectedGame?.Name;
            vm.SearchQuery = "a"; // both names still match; replaces FilteredGames again
            Dispatcher.UIThread.RunJobs();
            var searched = vm.SelectedGame?.Name;
            window.Close();
            return (selected, rechecked, searched);
        }, CancellationToken.None);
        Assert.Equal("Alpha", before);
        Assert.Equal("Alpha", afterRecheck);
        Assert.Equal("Alpha", afterSearch);
    }

    [Fact]
    public void LeftoverDataDirectoryWithoutExecutableOrManagedIsIgnored()
    {
        var leftover = Path.Combine(root, "steamapps", "common", "UninstalledDemo");
        Directory.CreateDirectory(Path.Combine(leftover, "UninstalledDemo_Data"));
        Assert.Null(new GameDiscoveryService().InspectGame(leftover));
    }

    [Fact]
    public void ReadLogTailHandlesLargeUtf8LogWithSeek()
    {
        var logPath = Path.Combine(root, "large.log");
        var padding = new string('가', 10_000) + "\n";
        var marker = "FINAL_CRASH_LINE_한글_END";
        File.WriteAllText(logPath, padding + padding + marker, System.Text.Encoding.UTF8);

        var tail = new GameDiscoveryService().ReadLogTail(logPath, 50);
        Assert.Equal(50, tail.Length);
        Assert.EndsWith(marker, tail);
    }

    [Theory]
    [InlineData(@"..\..\evil", "Product")]
    [InlineData("CON", "Product")]
    [InlineData("Company", "trailing.")]
    public void MaliciousAppInfoDoesNotEscapeLocalLowOrThrow(string company, string product)
    {
        var game = Path.Combine(root, "steamapps", "common", "BadAppInfo");
        var data = Path.Combine(game, "BadAppInfo_Data");
        Directory.CreateDirectory(Path.Combine(data, "Managed"));
        File.WriteAllText(Path.Combine(data, "app.info"), $"{company}\n{product}");

        var inspected = new GameDiscoveryService().InspectGame(game);
        Assert.NotNull(inspected);
        Assert.Equal(string.Empty, inspected!.LogPath);
    }

    [Fact]
    public async Task MainWindowClosesCleanlyWhileCancellingPendingWork()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApp));
        await session.Dispatch(() =>
        {
            var vm = new MainWindowViewModel();
            vm.GameDiscovery.SearchRoot = root;
            vm.GameDiscovery.SearchQuery = "test";
            var window = new BclToolApp.Views.MainWindow { DataContext = vm };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }, CancellationToken.None);
    }
}
