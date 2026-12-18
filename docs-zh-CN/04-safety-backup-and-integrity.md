[한국어](../docs/04-safety-backup-and-integrity.md) · [English](../docs-en/04-safety-backup-and-integrity.md) · [日本語](../docs-ja/04-safety-backup-and-integrity.md) · [简体中文](../docs-zh-CN/04-safety-backup-and-integrity.md)

> 本文档为韩语原版的翻译。

# 04. 安全备份与完整性校验 (Safety, Backup & Integrity)

## 1. 安全性优先的设计原则
游戏的 `Managed` 目录是直接存放二进制文件的敏感区域。为防止文件损坏或不完整复制导致游戏无法启动，内置了以下 5 重安全保护机制：

```mermaid
flowchart TD
    A[接收移植指令] --> B[1. 严格校验输入与路径]
    B -->|拒绝 Junction/路径穿越/非托管文件| C[2. 自动备份目标目录]
    C -->|生成 SHA-256 哈希清单| D[3. 预加载至内存缓冲区]
    D --> E[4. 顺序复制文件并逐字节校验]
    E -->|复制过程中出错?| F[5. 基于内存日志立即自动回滚]
    E -->|正常完成| G[成功并确认清单]
```

---

## 2. 备份清单 (`.bcl-backup.json`) 结构

备份会在 `Managed` 目录的父目录（`<游戏>_Data`）中创建，名称包含唯一 GUID。仅复制 `Managed` 直接下层的文件，不备份子目录。
* 目录名示例：`Managed_Backup_20260923_102500_a1b2c3d4e5f6...`

### 清单模式 (Schema)
```json
{
  "TargetPath": "H:\\steam\\steamapps\\common\\MyGame\\MyGame_Data\\Managed",
  "Files": {
    "Assembly-CSharp.dll": "E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855",
    "mscorlib.dll": "8A51D14F4F3B90B26...A055",
    "System.Core.dll": "1B2C3D..."
  },
  "AddedFiles": [
    "System.Xml.dll"
  ],
  "ReplacedFiles": [
    "mscorlib.dll",
    "System.Core.dll"
  ]
}
```

* **`TargetPath`**：记录备份时的绝对路径，从源头杜绝误恢复到其他游戏的情况。
* **`Files`**：备份时 `Managed` 直接下层所有原版文件的 **SHA-256 哈希**，用于在恢复时校验备份是否损坏。
* **`AddedFiles`**：本次移植操作中**新增的程序集列表**。恢复时仅精准删除原版中不存在的额外文件。
* **`ReplacedFiles`**：本次移植中**覆盖了原有文件的列表**。恢复时仅将这些文件还原为备份版本，不会触碰移植后因 Steam 更新而改变的 `Assembly-CSharp.dll` 等其他文件。

> **已知问题**：若 `ReplacedFiles` 为空（仅添加文件的移植），恢复操作会将 `Files` 中记录的**所有顶层文件**回退到备份时刻，此时会覆盖移植后发生变化的文件。参见 [05. 已知问题](05-known-issues-and-improvements.md)。

---

## 3. 自动回滚机制（仅限应用运行期间错误）

在文件复制过程中若发生磁盘已满（Disk Full）、权限不足、写入校验不一致等意外错误，`BclTransplantService` 会立即执行回滚例程：

1. **事前内存日志化**：提前将所有待复制的源字节与原文件的字节保存在内存中。
2. **逆序还原 (Reverse Unwind)**：按复制的逆序遍历已覆盖到磁盘的文件，重写回原有字节。
3. **移除新建文件**：立即从磁盘删除原版中不存在的新增副本，避免残留部分完成状态（Partial State）。

该回滚仅针对应用进程存活期间发生的异常进行恢复。若复制中途发生强杀进程或断电，可能只改写了部分文件，此时需从备份目录手动恢复。若回滚本身失败，执行记录中会显示“自动回滚失败”。

---

## 4. 文件系统安全与防护规则

* **ReparsePoint (Junction / Symlink) 校验**：
  - 若目录或文件为符号链接或 Junction，为防止路径绕过写入而严格拒绝。
* **防止路径穿越 (Path Traversal)**：
  - 立即拦截包含 `../`、`..\`、`C:\`、`:` 等异常字符的文件名。
* **拦截非托管二进制文件**：
  - 只要存在哪怕一个无法通过 `Mono.Cecil` 的 `AssemblyDefinition.ReadAssembly` 的原生 C/C++ DLL 或损坏文件，就会在写入任何文件前中止整个移植。
* **拦截引用程序集**：
  - 带有 `ReferenceAssemblyAttribute` 的纯编译期程序集也会以同样方式中止整个移植。
* **不限制文件种类**：
  - 仅检查文件名与是否为托管程序集。若勾选了供体游戏的 `Assembly-CSharp.dll` 或 `UnityEngine.*.dll` 且未被界面阻止也会被复制，因此用户需确认仅选择了 BCL。
