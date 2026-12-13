using Avalonia;
using Avalonia.Themes.Fluent;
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
public sealed partial class BugReproTests : IDisposable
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
    public void InnerExceptionInOneLineCrashLogIsExtractedAndDiagnosed()
    {
        var line = "[MelonLoader] System.TypeInitializationException: The type initializer for 'MyClass' threw an exception. ---> System.MissingMethodException: Method not found: System.Void System.Span`1.Clear()\n" +
                   "  at MyClass..cctor () [0x00000] in <00000000000000000000000000000000>:0";

        var diag = analyzer.Analyze(line);
        Assert.Equal(CrashCategory.BclStrippedApi, diag.Category);
        Assert.Contains("System.Span`1.Clear", diag.Summary);
        Assert.True(diag.IsBclTransplantCandidate);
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
