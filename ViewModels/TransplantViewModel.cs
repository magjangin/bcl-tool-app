using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BclToolApp.Services;

namespace BclToolApp.ViewModels;

public partial class TransplantViewModel : ObservableObject
{
    private const int MaxLogLength = 100_000;
    private readonly BclTransplantService _transplantService = new();
    private readonly AssemblyDiffViewModel _diffVm;
    private string _lastBackupGamePath = string.Empty;

    private void AppendLog(string text)
    {
        var combined = ExecutionLog + text;
        ExecutionLog = combined.Length > MaxLogLength ? combined[^MaxLogLength..] : combined;
    }

    public TransplantViewModel(AssemblyDiffViewModel diffVm)
    {
        _diffVm = diffVm;
    }

    [ObservableProperty]
    private bool _autoBackup = true;

    [ObservableProperty]
    private string _executionLog = "이식할 어셈블리를 어셈블리 비교 탭에서 선택한 뒤 [안전 이식 실행]을 누르세요.";

    [ObservableProperty]
    private string _lastBackupPath = string.Empty;

    [ObservableProperty]
    private bool _hasBackup;

    [ObservableProperty]
    private ObservableCollection<BclTransplantService.BackupEntry> _availableBackups = new();

    [ObservableProperty]
    private BclTransplantService.BackupEntry? _selectedBackup;

    public bool HasSelectedBackup => SelectedBackup != null;
    partial void OnSelectedBackupChanged(BclTransplantService.BackupEntry? value) => OnPropertyChanged(nameof(HasSelectedBackup));

    [ObservableProperty]
    private bool _isTransplanting;

    public bool IsNotTransplanting => !IsTransplanting;
    partial void OnIsTransplantingChanged(bool value) => OnPropertyChanged(nameof(IsNotTransplanting));

    // 백업·복사·검증은 파일 수백 개를 읽고 쓴다. 화면 스레드에서 돌리면 끝날 때까지 창이 멈춘다.
    [RelayCommand]
    public async Task ExecuteTransplantAsync()
    {
        if (IsTransplanting) return;
        IsTransplanting = true;
        try
        {
            string donorPath = _diffVm.DonorBclPath;
            string gamePath = _diffVm.GameManagedPath;

            if (string.IsNullOrWhiteSpace(donorPath) || string.IsNullOrWhiteSpace(gamePath))
            {
                ExecutionLog = "[오류] 게임 Managed 경로와 Donor BCL 경로가 지정되지 않았습니다.";
                return;
            }

            var targets = _diffVm.AllDiffItems.Where(x => x.IsSelectedForTransplant && x.CanTransplant).Select(x => x.FileName).ToList();
            if (targets.Count == 0)
            {
                ExecutionLog = "[안내] 선택된 이식 대상 어셈블리가 없습니다. 비교 탭에서 체크박스를 선택하세요.";
                return;
            }

            ExecutionLog = $"[진행] {targets.Count}개 어셈블리 이식 작업을 시작합니다...\n";

            var autoBackup = AutoBackup;
            var res = await Task.Run(() => _transplantService.ExecuteTransplant(donorPath, gamePath, targets, autoBackup));
            var log = new StringBuilder(ExecutionLog);

            if (!string.IsNullOrEmpty(res.BackupPath))
            {
                LastBackupPath = res.BackupPath;
                _lastBackupGamePath = Path.GetFullPath(gamePath);
                HasBackup = true;
                log.Append($"[백업 완료] 안전 백업 생성됨 -> {res.BackupPath}\n");
            }
            else if (res.Success)
            {
                LastBackupPath = string.Empty;
                _lastBackupGamePath = string.Empty;
                HasBackup = false;
                log.Append("[경고] 백업 없이 이식이 실행되어 이전 백업 복원 링크가 무효화되었습니다.\n");
            }

            foreach (var w in res.Warnings)
            {
                log.Append($"[경고] {w}\n");
            }

            foreach (var f in res.CopiedFiles)
            {
                log.Append($"[성공] 복사됨: {f}\n");
            }

            foreach (var e in res.Errors)
            {
                log.Append($"[실패] {e}\n");
            }

            ExecutionLog = log.Append($"\n[완료 요약] {res.LogSummary}").ToString();
            if (ExecutionLog.Length > MaxLogLength)
                ExecutionLog = ExecutionLog[^MaxLogLength..];

            // 작업 후 Diff 갱신 및 백업 목록 새로고침
            await _diffVm.ScanAsync();
            await RefreshBackupsAsync();
        }
        finally
        {
            IsTransplanting = false;
        }
    }

    private int _backupRefreshVersion;

    [RelayCommand]
    public void RefreshBackups()
    {
        string gamePath = _diffVm.GameManagedPath;
        if (string.IsNullOrWhiteSpace(gamePath))
        {
            AvailableBackups.Clear();
            SelectedBackup = null;
            return;
        }

        var list = _transplantService.FindBackups(gamePath);
        ApplyBackups(list);
    }

    private async Task RefreshBackupsAsync()
    {
        var version = ++_backupRefreshVersion;
        string gamePath = _diffVm.GameManagedPath;
        if (string.IsNullOrWhiteSpace(gamePath))
        {
            AvailableBackups.Clear();
            SelectedBackup = null;
            return;
        }

        var list = await Task.Run(() => _transplantService.FindBackups(gamePath));
        if (version != _backupRefreshVersion) return;
        ApplyBackups(list);
    }

    private void ApplyBackups(System.Collections.Generic.IReadOnlyList<BclTransplantService.BackupEntry> list)
    {
        AvailableBackups = new ObservableCollection<BclTransplantService.BackupEntry>(list);
        if (AvailableBackups.Count == 0)
            SelectedBackup = null;
        else if (SelectedBackup == null || !AvailableBackups.Any(b => string.Equals(b.BackupPath, SelectedBackup.BackupPath, StringComparison.OrdinalIgnoreCase)))
            SelectedBackup = AvailableBackups[0];
    }

    [RelayCommand]
    public async Task RestoreSelectedBackupAsync()
    {
        // 이식이 도는 동안 같은 파일을 되돌리지 않는다. 예전에는 창이 멈춰 있어 누를 수 없었다.
        if (IsTransplanting) return;
        var backup = SelectedBackup;
        if (backup == null || !Directory.Exists(backup.BackupPath))
        {
            AppendLog("\n[오류] 복원할 백업 항목을 목록에서 선택하세요.");
            return;
        }

        IsTransplanting = true;
        try
        {
            string target = !string.IsNullOrWhiteSpace(backup.TargetPath)
                ? backup.TargetPath
                : _diffVm.GameManagedPath;

            var (success, err) = await RestoreAsync(backup.BackupPath, target);
            if (success)
            {
                AppendLog($"\n[선택 복원 완료] {backup.FolderName} 에서 원래 파일로 성공적으로 복원되었습니다.");
                await _diffVm.ScanAsync();
                await RefreshBackupsAsync();
            }
            else
            {
                AppendLog($"\n[선택 복원 실패] {err}");
            }
        }
        finally
        {
            IsTransplanting = false;
        }
    }

    private Task<(bool Success, string Error)> RestoreAsync(string backupPath, string target) => Task.Run(() =>
        (_transplantService.RestoreBackup(backupPath, target, out string err), err));

    [RelayCommand]
    public async Task RestoreLastBackupAsync()
    {
        if (IsTransplanting) return;
        IsTransplanting = true;
        try
        {
            if (string.IsNullOrEmpty(LastBackupPath) || !Directory.Exists(LastBackupPath))
            {
                AppendLog("\n[오류] 복원할 백업 폴더를 찾을 수 없습니다.");
                return;
            }

            var (success, err) = await RestoreAsync(LastBackupPath, _lastBackupGamePath);
            if (success)
            {
                AppendLog($"\n[복원 완료] {LastBackupPath} 에서 원래 파일로 성공적으로 복원되었습니다.");
                await _diffVm.ScanAsync();
            }
            else
            {
                AppendLog($"\n[복원 실패] {err}");
            }
        }
        finally
        {
            IsTransplanting = false;
        }
    }
}

