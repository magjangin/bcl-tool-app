using BclToolApp.Services;
using BclToolApp.ViewModels;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace BclToolApp.Tests;

public sealed partial class BugReproTests
{
    // ---------- Transplant / restore / inspection ----------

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

    [Theory]
    [InlineData("CON.dll")]
    [InlineData("NUL.dll")]
    [InlineData("AUX .dll")]
    [InlineData("CONIN$.dll")]
    [InlineData("CONOUT$.dll")]
    [InlineData("COM1.dll")]
    [InlineData("LPT9.dll")]
    [InlineData("mscorlib.dll.")]
    [InlineData("mscorlib.dll ")]
    public void ReservedDeviceAndTrailingDotNamesAreRejected(string unsafeName)
    {
        var game = Path.Combine(root, "UnsafeNameGame");
        var donor = Path.Combine(root, "UnsafeNameDonor");
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(donor);

        var result = new BclTransplantService().ExecuteTransplant(donor, game, new[] { unsafeName }, createBackupFirst: false);
        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("잘못된 DLL 파일명"));
    }

    [Theory]
    [InlineData("CON.dll")]
    [InlineData("NUL")]
    [InlineData("foo.")]
    [InlineData("foo ")]
    [InlineData(".BCL-BACKUP.JSON")]
    public void RestoreBackupRejectsUnsafeManifestKeys(string unsafeKey)
    {
        var game = Path.Combine(root, "UnsafeRestoreGame");
        var backup = Path.Combine(root, "UnsafeRestoreBackup");
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(backup);

        var manifest = new BclTransplantService.BackupManifest
        {
            TargetPath = game,
            Files = new Dictionary<string, string> { [unsafeKey] = "00" },
            ReplacedFiles = new List<string> { unsafeKey }
        };
        File.WriteAllText(Path.Combine(backup, ".bcl-backup.json"), System.Text.Json.JsonSerializer.Serialize(manifest));

        var ok = new BclTransplantService().RestoreBackup(backup, game, out var error);
        Assert.False(ok);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void RefreshBackupsClearsStaleSelectedBackup()
    {
        var gameA = Path.Combine(root, "RefreshGameA", "Managed");
        var gameB = Path.Combine(root, "RefreshGameB", "Managed");
        var donor = Path.Combine(root, "RefreshDonor");
        Directory.CreateDirectory(gameA);
        Directory.CreateDirectory(gameB);
        Directory.CreateDirectory(donor);
        Dll(gameA, "mscorlib.dll");
        Dll(gameB, "mscorlib.dll");
        Dll(donor, "System.Core.dll");

        var service = new BclTransplantService();
        var res = service.ExecuteTransplant(donor, gameA, new[] { "System.Core.dll" }, createBackupFirst: true);
        Assert.True(res.Success);

        var diff = new AssemblyDiffViewModel { GameManagedPath = gameA, DonorBclPath = donor };
        var vm = new TransplantViewModel(diff);
        vm.RefreshBackups();
        Assert.NotNull(vm.SelectedBackup);

        // Switching to a game with no backups must clear SelectedBackup.
        diff.GameManagedPath = gameB;
        vm.RefreshBackups();
        Assert.Null(vm.SelectedBackup);
        Assert.False(vm.HasSelectedBackup);

        // Blank path must also clear SelectedBackup.
        diff.GameManagedPath = gameA;
        vm.RefreshBackups();
        Assert.NotNull(vm.SelectedBackup);
        diff.GameManagedPath = string.Empty;
        vm.RefreshBackups();
        Assert.Null(vm.SelectedBackup);
    }
}
