using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BclToolApp.Models;
using Mono.Cecil;

namespace BclToolApp.Services;

public class BclAssemblyInspectorService
{
    public List<AssemblyDiffItem> CompareDirectories(string gameManagedPath, string donorBclPath)
    {
        if (!Directory.Exists(gameManagedPath) || !Directory.Exists(donorBclPath))
            throw new DirectoryNotFoundException("게임 및 Donor 폴더가 모두 존재해야 합니다.");

        var gameDlls = Directory.GetFiles(gameManagedPath, "*.dll")
            .Select(Path.GetFileName).Where(f => f != null).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var donorDlls = Directory.GetFiles(donorBclPath, "*.dll")
            .Select(Path.GetFileName).Where(f => f != null).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allDllNames = gameDlls.Concat(donorDlls).Where(f => f != null).Select(f => f!)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToArray();

        var items = new AssemblyDiffItem[allDllNames.Length];
        System.Threading.Tasks.Parallel.For(0, allDllNames.Length,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 2, 8) },
            i =>
            {
                var dllName = allDllNames[i];
                bool inGame = gameDlls.Contains(dllName);
                bool inDonor = donorDlls.Contains(dllName);

                var item = new AssemblyDiffItem
                {
                    FileName = dllName,
                    GameExists = inGame,
                    DonorExists = inDonor,
                    IsCriticalBcl = BclAssemblyCatalog.IsCritical(dllName),
                    IsBcl = BclAssemblyCatalog.IsBcl(dllName),
                    IsGameOrEngineCode = BclAssemblyCatalog.IsGameOrEngineCode(dllName),
                    GameSize = inGame ? BclAssemblyCatalog.SizeOf(gameManagedPath, dllName) : 0,
                    DonorSize = inDonor ? BclAssemblyCatalog.SizeOf(donorBclPath, dllName) : 0
                };

                string gameFilePath = Path.Combine(gameManagedPath, dllName);
                string donorFilePath = Path.Combine(donorBclPath, dllName);

                if (inGame && File.Exists(gameFilePath))
                {
                    item.HasOrigBackup = File.Exists(gameFilePath + ".orig");
                    var (ver, tf) = ReadAssemblyInfo(gameFilePath);
                    item.GameVersion = ver;
                    item.GameTargetFramework = tf;
                }

                if (inDonor && File.Exists(donorFilePath))
                {
                    var (ver, tf) = ReadAssemblyInfo(donorFilePath);
                    item.DonorVersion = ver;
                    item.DonorTargetFramework = tf;
                }

                if ((inGame && item.GameVersion == "Unknown") || (inDonor && item.DonorVersion == "Unknown"))
                {
                    item.Status = AssemblyDiffStatus.InvalidAssembly;
                    item.Notes = "관리형 어셈블리가 아니거나 파일을 읽을 수 없습니다.";
                }
                else if (!inGame && inDonor)
                {
                    item.Status = AssemblyDiffStatus.MissingInGame;
                    item.IsSelectedForTransplant = false;
                    // Most donor-only DLLs are the donor game's own dependencies, not BCL the target is missing.
                    item.Notes = item.IsCriticalBcl ? "⚠️ 핵심 BCL이 게임에 없습니다. 모드가 필요로 하면 추가하세요."
                        : item.IsBcl ? "게임에 없는 BCL (프로파일 차이일 수 있음)"
                        : $"도너 전용 파일 · {item.Kind} · 이식 대상 아님";
                }
                else if (inGame && !inDonor)
                {
                    item.Status = AssemblyDiffStatus.ExtraInGame;
                    item.Notes = "게임 고유 어셈블리 또는 커스텀 모드";
                }
                else
                {
                    if (item.GameVersion != item.DonorVersion || item.GameTargetFramework != item.DonorTargetFramework)
                    {
                        item.Status = AssemblyDiffStatus.VersionMismatch;
                        if (string.Equals(dllName, "mscorlib.dll", StringComparison.OrdinalIgnoreCase))
                        {
                            item.Notes = "⛔ 주의: mscorlib 버전 교체는 System.Object ABI 충돌 위험이 큽니다.";
                        }
                        else
                        {
                            item.Notes = "버전 또는 런타임 프로파일 차이";
                        }
                    }
                    else
                    {
                        // Short-circuit: files of different sizes cannot have identical SHA-256 hashes.
                        bool identical = false;
                        if (item.GameSize == item.DonorSize)
                        {
                            using var gameStream = File.OpenRead(gameFilePath);
                            using var donorStream = File.OpenRead(donorFilePath);
                            identical = SHA256.HashData(gameStream).SequenceEqual(SHA256.HashData(donorStream));
                        }
                        item.Status = identical ? AssemblyDiffStatus.Identical : AssemblyDiffStatus.ContentMismatch;
                        item.Notes = identical ? "SHA-256 일치" : "버전은 같지만 바이너리가 다릅니다. API 및 런타임 호환성을 확인하세요.";
                    }
                }

                // A stripped BCL is smaller than the intact one; that is the signal the transplant reverses.
                item.IsRecommended = item.IsBcl && inGame && inDonor && item.DonorSize > item.GameSize &&
                    item.Status is AssemblyDiffStatus.ContentMismatch or AssemblyDiffStatus.VersionMismatch;
                if (item.IsRecommended)
                    item.Notes = $"✅ 이식 권장 · 게임 쪽이 {item.DonorSize - item.GameSize:N0}바이트 작습니다 · " + item.Notes;
                else if (item.IsGameOrEngineCode && item.Status is AssemblyDiffStatus.ContentMismatch or AssemblyDiffStatus.VersionMismatch)
                    item.Notes = "⛔ 게임/엔진 코드 · 이식하면 다른 게임의 코드로 덮어씁니다";

                if (item.HasOrigBackup)
                    item.Notes = "🔄 .orig 백업 존재 · " + item.Notes;

                items[i] = item;
            });

        // What the user has to act on first: the BCL the transplant exists for, not the donor's own DLLs.
        return items
            .OrderByDescending(x => x.IsRecommended)
            .ThenByDescending(x => x.IsCriticalBcl)
            .ThenByDescending(x => x.IsBcl)
            .ThenBy(x => x.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public (bool Found, string Details) CheckMemberExistsInAssembly(string assemblyPath, string searchTarget)
    {
        if (string.IsNullOrWhiteSpace(searchTarget))
            return (false, "검사할 타입 또는 멤버(메서드/프로퍼티/필드) 이름을 입력하세요.");
        searchTarget = searchTarget.Trim().Replace('+', '/').Replace("::", ".");
        if (!File.Exists(assemblyPath))
        {
            return (false, "어셈블리 파일이 존재하지 않습니다.");
        }

        try
        {
            var readerParams = new ReaderParameters { ReadSymbols = false };
            using var assembly = AssemblyDefinition.ReadAssembly(assemblyPath, readerParams);

            foreach (var module in assembly.Modules)
            {
                foreach (var type in module.GetTypes())
                {
                    string typeFullName = type.FullName.Replace('+', '/');
                    if (typeFullName.Equals(searchTarget, StringComparison.OrdinalIgnoreCase) ||
                        type.Name.Equals(searchTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        return (true, $"타입 발견: {type.FullName} (메서드: {type.Methods.Count}, 프로퍼티: {type.Properties.Count}, 필드: {type.Fields.Count})");
                    }

                    // 1. Methods
                    foreach (var method in type.Methods)
                    {
                        string methodFull = $"{typeFullName}.{method.Name}";
                        string methodCleanFull = method.FullName.Replace("::", ".").Replace('+', '/');
                        if (methodFull.Equals(searchTarget, StringComparison.OrdinalIgnoreCase) ||
                            methodCleanFull.Equals(searchTarget, StringComparison.OrdinalIgnoreCase) ||
                            method.Name.Equals(searchTarget, StringComparison.OrdinalIgnoreCase))
                        {
                            return (true, $"메서드 발견: {method.FullName}");
                        }
                    }

                    // 2. Properties
                    foreach (var prop in type.Properties)
                    {
                        string propFull = $"{typeFullName}.{prop.Name}";
                        if (propFull.Equals(searchTarget, StringComparison.OrdinalIgnoreCase) ||
                            prop.Name.Equals(searchTarget, StringComparison.OrdinalIgnoreCase))
                        {
                            return (true, $"프로퍼티 발견: {prop.PropertyType.FullName} {type.FullName}.{prop.Name}");
                        }
                    }

                    // 3. Fields
                    foreach (var field in type.Fields)
                    {
                        string fieldFull = $"{typeFullName}.{field.Name}";
                        if (fieldFull.Equals(searchTarget, StringComparison.OrdinalIgnoreCase) ||
                            field.Name.Equals(searchTarget, StringComparison.OrdinalIgnoreCase))
                        {
                            return (true, $"필드 발견: {field.FieldType.FullName} {type.FullName}.{field.Name}");
                        }
                    }

                    // 4. Events
                    foreach (var evt in type.Events)
                    {
                        string evtFull = $"{typeFullName}.{evt.Name}";
                        if (evtFull.Equals(searchTarget, StringComparison.OrdinalIgnoreCase) ||
                            evt.Name.Equals(searchTarget, StringComparison.OrdinalIgnoreCase))
                        {
                            return (true, $"이벤트 발견: {evt.EventType.FullName} {type.FullName}.{evt.Name}");
                        }
                    }
                }
            }

            return (false, $"어셈블리 내에 '{searchTarget}' 심볼을 찾을 수 없습니다 (스트리핑되었거나 미포함).");
        }
        catch (Exception ex)
        {
            return (false, $"어셈블리 분석 중 오류: {ex.Message}");
        }
    }

    public string CompareMemberBetweenAssemblies(string? gamePath, string? donorPath, string searchTarget)
    {
        bool hasGame = !string.IsNullOrWhiteSpace(gamePath) && File.Exists(gamePath);
        bool hasDonor = !string.IsNullOrWhiteSpace(donorPath) && File.Exists(donorPath);

        if (!hasGame && !hasDonor) return "검사할 어셈블리 파일이 양쪽 모두 존재하지 않습니다.";

        var (gameFound, gameDetails) = hasGame ? CheckMemberExistsInAssembly(gamePath!, searchTarget) : (false, "파일 없음");
        var (donorFound, donorDetails) = hasDonor ? CheckMemberExistsInAssembly(donorPath!, searchTarget) : (false, "파일 없음");

        if (hasGame && hasDonor)
        {
            if (!gameFound && donorFound)
            {
                return $"🔥 [스트리핑 확인] 게임: ❌ 미발견 | 도너: ✅ 발견됨! (이식 시 해결 가능)\n• {donorDetails}";
            }
            if (gameFound && donorFound)
            {
                return $"✅ [양쪽 모두 존재] 게임과 도너에 모두 정상 포함되어 있습니다.\n• 게임: {gameDetails}\n• 도너: {donorDetails}";
            }
            if (gameFound && !donorFound)
            {
                return $"⚠️ [도너에 없음] 게임에는 존재하지만 도너에는 심볼이 없습니다.\n• 게임: {gameDetails}";
            }
            return $"❌ [양쪽 모두 미발견] 대상 게임과 도너 모두 해당 심볼이 없습니다(타 어셈블리 또는 오타 확인 필요).";
        }

        return hasGame
            ? (gameFound ? $"[게임 파일] ✅ {gameDetails}" : $"[게임 파일] ❌ {gameDetails}")
            : (donorFound ? $"[도너 파일] ✅ {donorDetails}" : $"[도너 파일] ❌ {donorDetails}");
    }

    private static (string Version, string TargetFramework) ReadAssemblyInfo(string filePath)
    {
        try
        {
            var readerParams = new ReaderParameters { ReadSymbols = false, ReadingMode = ReadingMode.Deferred };
            using var asm = AssemblyDefinition.ReadAssembly(filePath, readerParams);
            string version = asm.Name.Version?.ToString() ?? "0.0.0.0";
            string tf = asm.CustomAttributes
                .FirstOrDefault(a => a.AttributeType.Name == "TargetFrameworkAttribute")
                ?.ConstructorArguments.FirstOrDefault().Value?.ToString() ?? "Mono/NET";

            return (version, tf);
        }
        catch
        {
            return ("Unknown", "Unknown");
        }
    }
}
