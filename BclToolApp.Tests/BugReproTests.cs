using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using BclToolApp.Models;
using BclToolApp.Services;
using BclToolApp.ViewModels;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace BclToolApp.Tests;

public class HeadlessTestApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
}

// Each test asserts the correct behaviour, so a failure reproduces a known bug.
// Log lines have the same shape as real MelonLoader/BepInEx logs found under H:\steam.
public sealed class BugReproTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "BclBugRepro", Guid.NewGuid().ToString("N"));
    private readonly CrashLogAnalyzerService analyzer = new();
    public BugReproTests() => Directory.CreateDirectory(root);

    private static void Dll(string folder, string name, int version = 4, bool referenceAssembly = false)
    {
        Directory.CreateDirectory(folder);
        var assemblyName = Path.GetFileNameWithoutExtension(name);
        // Cecil cannot build a module named mscorlib directly; rename it just before writing.
        using var asm = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("Fixture." + assemblyName, new Version(version, 0, 0, 0)), name, ModuleKind.Dll);
        var module = asm.MainModule;
        var type = new TypeDefinition("Example", "T", TypeAttributes.Public, module.TypeSystem.Object);
        module.Types.Add(type);
        var method = new MethodDefinition("M", MethodAttributes.Public | MethodAttributes.Static, module.TypeSystem.Void);
        method.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
        type.Methods.Add(method);
        if (referenceAssembly)
        {
            var attribute = new TypeReference("System.Runtime.CompilerServices", "ReferenceAssemblyAttribute", module, module.TypeSystem.CoreLibrary);
            asm.CustomAttributes.Add(new CustomAttribute(new MethodReference(".ctor", module.TypeSystem.Void, attribute) { HasThis = true }));
        }
        asm.Name.Name = assemblyName;
        asm.Write(Path.Combine(folder, name));
    }

    // ---------- Crash log analyzer ----------

    [Fact]
    public void MonoTypeLoadTokenFormatForStrippedBclTypeIsTransplantCandidate()
    {
        var result = analyzer.Analyze("[11:15:17.867] [ERROR] [Mod] System.TypeLoadException: Could not resolve type with token 01000015 from typeref (expected class 'System.Linq.Expressions.Expression' in assembly 'System.Core, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089')");
        Assert.True(result.IsBclTransplantCandidate, $"Category={result.Category}, Member='{result.TargetMember}', Assembly='{result.TargetAssembly}'");
        Assert.Contains("System.Core", result.TargetAssembly);
    }

    [Fact]
    public void QuotedTypeLoadFormatForStrippedBclTypeIsTransplantCandidate()
    {
        var result = analyzer.Analyze("TypeLoadException: Could not load type 'System.Linq.Expressions.Expression' from assembly 'System.Core, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089'.");
        Assert.True(result.IsBclTransplantCandidate);
    }

    [Fact]
    public void ModBuiltForNet6IsNotTransplantCandidate()
    {
        // Real line (Fun with Ragdolls Plus): the type only exists in .NET 6, not in any Mono BCL.
        var result = analyzer.Analyze("[11:15:17.867] [ERROR] [SkeletonLogger] System.TypeLoadException: Could not resolve type with token 01000015 from typeref (expected class 'System.Runtime.CompilerServices.DefaultInterpolatedStringHandler' in assembly 'System.Runtime, Version=6.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a')");
        Assert.False(result.IsBclTransplantCandidate);
    }

    [Theory]
    [InlineData("10.0.0.0")]
    [InlineData("12.0.0.0")]
    public void ModBuiltForNet10OrHigherIsNotTransplantCandidate(string version)
    {
        var result = analyzer.Analyze($"System.TypeLoadException: Could not load type 'System.Runtime.CompilerServices.Unsafe' from assembly 'System.Runtime, Version={version}, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a'.");
        Assert.False(result.IsBclTransplantCandidate);
    }

    [Fact]
    public void BenignEarlierExceptionDoesNotMaskLaterBclCrash()
    {
        var log =
            "[00:00:01.000] [WARN] System.IO.FileLoadException: Could not load file or assembly 'OptionalPlugin, Version=1.0.0.0'\n" +
            "[00:00:02.000] [ERROR] System.TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed\n";
        var result = analyzer.Analyze(log);
        Assert.True(result.IsBclTransplantCandidate, $"Category={result.Category}, Summary={result.Summary}");
        Assert.Equal("System.Reflection.DelegatingTypeInfo", result.TargetMember);
    }

    [Theory]
    // Real MelonLoader failure on a stripped mscorlib.
    [InlineData("[12:00:00.000] [ERROR] System.TypeLoadException: VTable setup of type System.Reflection.DelegatingTypeInfo failed")]
    // Mono also nests it inside a field load failure.
    [InlineData("System.TypeLoadException: Could not load type of field 'Mod.Patcher:info' (0) due to: VTable setup of type System.Reflection.DelegatingTypeInfo failed assembly:Mod.dll type:Patcher member:(null)")]
    public void VTableSetupFailureOfReflectionTypeIsTransplantCandidate(string log)
    {
        var result = analyzer.Analyze(log);
        Assert.True(result.IsBclTransplantCandidate, $"Category={result.Category}, Member='{result.TargetMember}'");
        Assert.Equal("System.Reflection.DelegatingTypeInfo", result.TargetMember);
        Assert.Contains("VTable", result.ExceptionType);
        Assert.Contains("GetPEKind", result.Recommendation);
    }

    [Fact]
    public void VTableSetupFailureOfThirdPartyTypeIsNotTransplantCandidate()
    {
        // Shape of the In Falsus Demo case: a stripped third-party ZString.dll, not the BCL.
        var result = analyzer.Analyze("System.TypeLoadException: VTable setup of type Cysharp.Text.Utf16ValueStringBuilder failed");
        Assert.False(result.IsBclTransplantCandidate, $"Category={result.Category}");
        Assert.Equal("Cysharp.Text.Utf16ValueStringBuilder", result.TargetMember);
    }

    [Fact]
    public async Task ApiMissingFromGameProfileIsNotTreatedAsStripping()
    {
        // Real case (Cuphead): mscorlib 2.0.0.0 never had Array.Empty (.NET 4.6+), so copying BCL cannot fix it.
        var game = Path.Combine(root, "steamapps", "common", "Cuphead");
        Dll(Path.Combine(game, "Cuphead_Data", "Managed"), "mscorlib.dll", version: 2);
        Directory.CreateDirectory(Path.Combine(game, "MelonLoader"));
        File.WriteAllText(Path.Combine(game, "MelonLoader", "Latest.log"),
            "[21:17:21.897] [Cuphead_Trainer] System.MissingMethodException: Method not found: 'System.Array.Empty'.\n" +
            "  at MelonLoader.MelonEvent+<>c.<Invoke>b__1_0 (MelonLoader.LemonAction x) [0x00000] in <filename unknown>:0");
        var main = new MainWindowViewModel();
        main.GameDiscovery.SelectedGame = new GameDiscoveryService().InspectGame(game);
        await main.GameDiscovery.LoadLogCommand.ExecuteAsync(null);
        var diagnosis = main.LogAnalyzer.Diagnosis!;
        Assert.False(diagnosis.IsBclTransplantCandidate, $"Category={diagnosis.Category}, Summary={diagnosis.Summary}");
    }

    [Fact]
    public void BepInEx5FatalLineIsLoaderBootstrap()
    {
        // BepInEx 5 prefixes lines as "[Level  :   Source]".
        Assert.Equal(CrashCategory.LoaderBootstrap, analyzer.Analyze("[Fatal  :   BepInEx] Unable to run chainloader").Category);
    }

    [Fact]
    public void MissingNuGetPackageShippedByModIsNotTransplantCandidate()
    {
        var result = analyzer.Analyze("System.IO.FileNotFoundException: Could not load file or assembly 'System.Runtime.CompilerServices.Unsafe, Version=4.0.4.1, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a' or one of its dependencies.");
        Assert.False(result.IsBclTransplantCandidate, $"Category={result.Category}");
    }

    [Fact]
    public void Il2cppEngineIcallIsNotLabelledGameCodeByNameGuess()
    {
        // Real line: "player" in VideoPlayer made the heuristic call Unity engine code "game code".
        var result = analyzer.Analyze("System.MissingMethodException: VideoPlayer::set_url not found in the il2cpp runtime.");
        Assert.NotEqual(CrashCategory.GameCodeStripping, result.Category);
        Assert.False(result.IsBclTransplantCandidate);
    }

    // ---------- Transplant / restore ----------

    [Fact]
    public void ReferenceAssemblyDonorIsRejected()
    {
        var game = Path.Combine(root, "Managed");
        var donor = Path.Combine(root, "4.7.1-api");
        Dll(game, "System.Core.dll");
        Dll(donor, "System.Core.dll", referenceAssembly: true);
        var original = File.ReadAllBytes(Path.Combine(game, "System.Core.dll"));
        var result = new BclTransplantService().ExecuteTransplant(donor, game, new[] { "System.Core.dll" }, true);
        Assert.False(result.Success, "a metadata-only reference assembly was copied into the game");
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(game, "System.Core.dll")));
    }

    [Fact]
    public void RestoreDoesNotRevertFilesChangedAfterTransplant()
    {
        var game = Path.Combine(root, "Managed");
        var donor = Path.Combine(root, "Donor");
        Dll(game, "System.Core.dll");
        Dll(game, "Assembly-CSharp.dll", version: 1);
        Dll(donor, "System.Core.dll", version: 5);
        var originalCore = File.ReadAllBytes(Path.Combine(game, "System.Core.dll"));
        var service = new BclTransplantService();
        var result = service.ExecuteTransplant(donor, game, new[] { "System.Core.dll" }, true);
        Assert.True(result.Success, result.LogSummary);
        Dll(game, "Assembly-CSharp.dll", version: 2); // e.g. a Steam update after the transplant
        var updated = File.ReadAllBytes(Path.Combine(game, "Assembly-CSharp.dll"));
        var restored = service.RestoreBackup(result.BackupPath, game, out var error);
        Assert.Equal(updated, File.ReadAllBytes(Path.Combine(game, "Assembly-CSharp.dll")));
        if (restored) Assert.Equal(originalCore, File.ReadAllBytes(Path.Combine(game, "System.Core.dll")));
        else Assert.NotEmpty(error);
    }

    [Fact]
    public void RestoreAfterAddOnlyTransplantDoesNotRevertFilesChangedLater()
    {
        var game = Path.Combine(root, "ManagedAddOnly");
        var donor = Path.Combine(root, "DonorAddOnly");
        Dll(game, "Assembly-CSharp.dll", version: 1);
        Dll(donor, "System.Data.dll", version: 4);
        var service = new BclTransplantService();
        var result = service.ExecuteTransplant(donor, game, new[] { "System.Data.dll" }, true);
        Assert.True(result.Success, result.LogSummary);
        Assert.True(File.Exists(Path.Combine(game, "System.Data.dll")));

        // Simulate a Steam update modifying game code after the add-only transplant.
        Dll(game, "Assembly-CSharp.dll", version: 2);
        var updated = File.ReadAllBytes(Path.Combine(game, "Assembly-CSharp.dll"));

        Assert.True(service.RestoreBackup(result.BackupPath, game, out var error), error);
        Assert.False(File.Exists(Path.Combine(game, "System.Data.dll")));
        Assert.Equal(updated, File.ReadAllBytes(Path.Combine(game, "Assembly-CSharp.dll")));
    }

    [Fact]
    public void RollbackAfterUnbackedSecondTransplantDoesNotLeaveMixedState()
    {
        var game = Path.Combine(root, "Managed");
        var donor = Path.Combine(root, "Donor");
        Dll(game, "System.Core.dll");
        Dll(donor, "System.Core.dll", version: 5);
        Dll(donor, "System.Data.dll");
        var originalCore = File.ReadAllBytes(Path.Combine(game, "System.Core.dll"));
        var diff = new AssemblyDiffViewModel { GameManagedPath = game, DonorBclPath = donor };
        var vm = new TransplantViewModel(diff);
        diff.ScanCommand.Execute(null);
        diff.AllDiffItems.Single(x => x.FileName == "System.Core.dll").IsSelectedForTransplant = true;
        vm.ExecuteTransplantCommand.Execute(null);
        vm.AutoBackup = false;
        diff.AllDiffItems.Single(x => x.FileName == "System.Data.dll").IsSelectedForTransplant = true;
        vm.ExecuteTransplantCommand.Execute(null);
        vm.RestoreLastBackupCommand.Execute(null);
        // Either everything is rolled back, or the rollback is refused and nothing moves.
        var coreRestored = File.ReadAllBytes(Path.Combine(game, "System.Core.dll")).SequenceEqual(originalCore);
        var dataPresent = File.Exists(Path.Combine(game, "System.Data.dll"));
        Assert.True(coreRestored != dataPresent, $"mixed state: System.Core restored={coreRestored}, System.Data.dll present={dataPresent}");
    }

    // ---------- Discovery ----------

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

    // ---------- UI ----------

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

    [Fact]
    public void ReadOnlyFileTransplantAndRestoreCanSucceed()
    {
        var game = Path.Combine(root, "ReadOnlyGame");
        var donor = Path.Combine(root, "Donor");
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(donor);

        Dll(game, "System.Core.dll");
        var targetFile = Path.Combine(game, "System.Core.dll");
        File.SetAttributes(targetFile, FileAttributes.ReadOnly);

        Dll(donor, "System.Core.dll");

        var service = new BclTransplantService();
        var result = service.ExecuteTransplant(donor, game, new[] { "System.Core.dll" }, createBackupFirst: true);

        Assert.True(result.Success);
        Assert.Empty(result.Errors);
        Assert.True(File.Exists(targetFile));

        // Restore onto readonly target
        File.SetAttributes(targetFile, FileAttributes.ReadOnly);
        bool restored = service.RestoreBackup(result.BackupPath, game, out string error);
        Assert.True(restored, error);
    }

    [Fact]
    public async Task AsyncViewModelScanningAndTransplantWork()
    {
        var game = Path.Combine(root, "AsyncGame");
        var donor = Path.Combine(root, "AsyncDonor");
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(donor);

        Dll(game, "mscorlib.dll");
        Dll(donor, "mscorlib.dll");
        Dll(donor, "System.Core.dll");

        var diff = new AssemblyDiffViewModel
        {
            GameManagedPath = game,
            DonorBclPath = donor
        };

        await diff.ScanAsync();
        Assert.NotEmpty(diff.AllDiffItems);
        Assert.False(diff.IsScanning);

        var vm = new TransplantViewModel(diff);
        diff.AllDiffItems.First(x => x.FileName == "System.Core.dll").IsSelectedForTransplant = true;

        await vm.ExecuteTransplantAsync();
        Assert.False(vm.IsTransplanting);
        Assert.True(File.Exists(Path.Combine(game, "System.Core.dll")));

        await vm.RestoreLastBackupAsync();
        Assert.False(vm.IsTransplanting);
        Assert.False(File.Exists(Path.Combine(game, "System.Core.dll")));
    }

    [Fact]
    public void InvalidFieldTypeExceptionIsDiagnosedCorrectly()
    {
        var bclLog = "[MelonLoader] System.TypeLoadException: Invalid type System.Collections.Generic.List`1 for instance field ModClass:items\n" +
                     "  at ModClass..ctor () [0x00000] in <00000000000000000000000000000000>:0";
        var bclDiag = analyzer.Analyze(bclLog);
        Assert.Equal(CrashCategory.BclStrippedApi, bclDiag.Category);
        Assert.Contains("System.Collections.Generic.List`1", bclDiag.Summary);

        var gameLog = "[MelonLoader] System.TypeLoadException: Invalid type GamePlayerController for instance field GameStage:player\n" +
                      "  at GameStage..ctor () [0x00000] in <00000000000000000000000000000000>:0";
        var gameDiag = analyzer.Analyze(gameLog);
        Assert.Equal(CrashCategory.GameCodeStripping, gameDiag.Category);
        Assert.False(gameDiag.IsBclTransplantCandidate);
    }

    [Fact]
    public void ManualOrigBackupIsDetected()
    {
        var game = Path.Combine(root, "OrigGame");
        Directory.CreateDirectory(game);
        Dll(game, "mscorlib.dll");
        File.WriteAllBytes(Path.Combine(game, "mscorlib.dll.orig"), new byte[] { 1, 2, 3 });

        var detector = new BclStrippingDetectorService();
        var report = detector.InspectManagedDirectory(game);
        Assert.Contains(report.Evidence, e => e.Contains("[수동 이식 감지]") && e.Contains("mscorlib.dll.orig"));

        var donor = Path.Combine(root, "OrigDonor");
        Directory.CreateDirectory(donor);
        Dll(donor, "mscorlib.dll");

        var inspector = new BclAssemblyInspectorService();
        var diff = inspector.CompareDirectories(game, donor);
        var item = diff.First(x => x.FileName == "mscorlib.dll");
        Assert.True(item.HasOrigBackup);
        Assert.Contains(".orig 백업 존재", item.Notes);
    }

    [Fact]
    public void FindBackupsReturnsValidEntries()
    {
        var game = Path.Combine(root, "HistoryGame", "Managed");
        var donor = Path.Combine(root, "HistoryDonor");
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(donor);

        Dll(game, "mscorlib.dll");
        Dll(donor, "mscorlib.dll");
        Dll(donor, "System.Core.dll");

        var service = new BclTransplantService();
        var result = service.ExecuteTransplant(donor, game, new[] { "System.Core.dll" }, createBackupFirst: true);
        Assert.True(result.Success);

        var backups = service.FindBackups(game);
        Assert.NotEmpty(backups);
        Assert.Equal(Path.GetFullPath(result.BackupPath), Path.GetFullPath(backups[0].BackupPath));
        Assert.True(backups[0].FileCount > 0);
    }

    [Fact]
    public void IncludeMissingCriticalBclSelectionWorks()
    {
        var game = Path.Combine(root, "CriticalGame");
        var donor = Path.Combine(root, "CriticalDonor");
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(donor);

        Dll(game, "mscorlib.dll");
        Dll(donor, "mscorlib.dll");
        Dll(donor, "System.Core.dll"); // Critical BCL missing in game

        var diff = new AssemblyDiffViewModel
        {
            GameManagedPath = game,
            DonorBclPath = donor
        };

        diff.Scan();

        // Default: does not auto-select missing critical
        diff.IncludeMissingCriticalBcl = false;
        diff.SelectRecommended();
        var item = diff.AllDiffItems.First(x => x.FileName == "System.Core.dll");
        Assert.False(item.IsSelectedForTransplant);

        // With option: selects missing critical
        diff.IncludeMissingCriticalBcl = true;
        diff.SelectRecommended();
        Assert.True(item.IsSelectedForTransplant);
    }

    [Fact]
    public void InnerExceptionInOneLineCrashLogIsExtractedAndDiagnosed()
    {
        var line = "[MelonLoader] System.TypeInitializationException: The type initializer for 'MyClass' threw an exception. ---> System.MissingMethodException: Method not found: System.Void System.Span`1.Clear()\n" +
                   "  at MyClass..cctor () [0x00000] in <00000000000000000000000000000000>:0";

        var diag = analyzer.Analyze(line);
        Assert.Equal(CrashCategory.BclStrippedApi, diag.Category);
        Assert.Contains("System.Span`1.Clear", diag.Summary);
        Assert.True(diag.IsBclTransplantCandidate);
    }

    [Fact]
    public void SideBySideSymbolComparisonDetectsStrippingDifference()
    {
        var game = Path.Combine(root, "SideGame");
        var donor = Path.Combine(root, "SideDonor");
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(donor);

        Dll(game, "System.Core.dll");
        Dll(donor, "System.Core.dll");

        var inspector = new BclAssemblyInspectorService();

        // Target: "Example.T.M" exists in both fixture DLLs
        var bothResult = inspector.CompareMemberBetweenAssemblies(
            Path.Combine(game, "System.Core.dll"),
            Path.Combine(donor, "System.Core.dll"),
            "Example.T.M");
        Assert.Contains("[양쪽 모두 존재]", bothResult);

        // Target: symbol not in game, but in donor
        // Create game assembly without the method
        var strippedGameDll = Path.Combine(game, "mscorlib.dll");
        using (var asm = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("Fixture.mscorlib", new Version(4, 0)), "mscorlib.dll", ModuleKind.Dll))
        {
            var t = new TypeDefinition("System", "EmptyType", TypeAttributes.Public, asm.MainModule.TypeSystem.Object);
            asm.MainModule.Types.Add(t);
            asm.Name.Name = "mscorlib";
            asm.Write(strippedGameDll);
        }

        var intactDonorDll = Path.Combine(donor, "mscorlib.dll");
        using (var asm = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("Fixture.mscorlib", new Version(4, 0)), "mscorlib.dll", ModuleKind.Dll))
        {
            var t = new TypeDefinition("System", "EmptyType", TypeAttributes.Public, asm.MainModule.TypeSystem.Object);
            asm.MainModule.Types.Add(t);
            var m = new MethodDefinition("GetPEKind", MethodAttributes.Public | MethodAttributes.Static, asm.MainModule.TypeSystem.Void);
            m.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
            t.Methods.Add(m);
            asm.Name.Name = "mscorlib";
            asm.Write(intactDonorDll);
        }

        var diffResult = inspector.CompareMemberBetweenAssemblies(strippedGameDll, intactDonorDll, "GetPEKind");
        Assert.Contains("[스트리핑 확인]", diffResult);
        Assert.Contains("이식 시 해결 가능", diffResult);
    }

    [Fact]
    public void SymbolSearchInspectsPropertiesAndFields()
    {
        var folder = Path.Combine(root, "PropTest");
        Directory.CreateDirectory(folder);
        var dllPath = Path.Combine(folder, "TestAsm.dll");

        using (var asm = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("TestAsm", new Version(1, 0)), "TestAsm.dll", ModuleKind.Dll))
        {
            var t = new TypeDefinition("MyLib", "Config", TypeAttributes.Public, asm.MainModule.TypeSystem.Object);
            asm.MainModule.Types.Add(t);

            // Add Field
            var f = new FieldDefinition("MaxCount", FieldAttributes.Public | FieldAttributes.Static, asm.MainModule.TypeSystem.Int32);
            t.Fields.Add(f);

            // Add Property
            var p = new PropertyDefinition("IsEnabled", PropertyAttributes.None, asm.MainModule.TypeSystem.Boolean);
            t.Properties.Add(p);

            asm.Write(dllPath);
        }

        var inspector = new BclAssemblyInspectorService();
        var (fFound, fDetails) = inspector.CheckMemberExistsInAssembly(dllPath, "MaxCount");
        Assert.True(fFound);
        Assert.Contains("필드 발견", fDetails);

        var (pFound, pDetails) = inspector.CheckMemberExistsInAssembly(dllPath, "IsEnabled");
        Assert.True(pFound);
        Assert.Contains("프로퍼티 발견", pDetails);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(root))
            {
                foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
                }
                Directory.Delete(root, true);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
