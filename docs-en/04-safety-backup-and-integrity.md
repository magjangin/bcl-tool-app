[한국어](../docs/04-safety-backup-and-integrity.md) · [English](../docs-en/04-safety-backup-and-integrity.md) · [日本語](../docs-ja/04-safety-backup-and-integrity.md) · [简体中文](../docs-zh-CN/04-safety-backup-and-integrity.md)

> This is a translation of the Korean document.

# 04. Safety, Backup & Integrity

## 1. Safety-First Design Principles
The game's `Managed` directory is a sensitive location where core binaries reside directly. To prevent file corruption or partial copies from rendering the game unbootable, the following 5-layer safeguard is built in:

```mermaid
flowchart TD
    A[Receive Transplant Command] --> B[1. Strict Input & Path Validation]
    B -->|Reject Junction/Path Traversal/Unmanaged| C[2. Auto-Backup Target Directory]
    C -->|Generate SHA-256 Hash Manifest| D[3. Pre-load into Memory Buffer]
    D --> E[4. Sequential Copy & Byte Verification]
    E -->|Error during copy?| F[5. Instant Auto-Rollback via Memory Journal]
    E -->|Completed cleanly| G[Success & Finalize Manifest]
```

---

## 2. Backup Manifest (`.bcl-backup.json`) Structure

Backups are created in the parent directory of `Managed` (`<Game>_Data`) with a name containing a unique GUID. Only files directly inside `Managed` are copied; subfolders are not backed up.
* Example folder name: `Managed_Backup_20260923_102500_a1b2c3d4e5f6...`

### Manifest Schema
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

* **`TargetPath`**: Records the absolute path at backup time, completely preventing accidental restoration into a different game.
* **`Files`**: **SHA-256 hashes** of all original files directly inside `Managed` at backup time. Verified during restore to ensure backups have not been corrupted.
* **`AddedFiles`**: List of **newly added assemblies** from this transplant operation. On restore, only these added files that did not exist in the original are cleanly deleted.
* **`ReplacedFiles`**: List of **existing files overwritten** during this transplant. On restore, only these files are reverted from the backup, leaving other files untouched (such as `Assembly-CSharp.dll` updated later by Steam).

> **Known issue**: If `ReplacedFiles` is empty (a transplant that only added files), restoring reverts **all top-level files** listed in `Files` back to the backup snapshot, which overwrites files updated after the transplant. See [05. Known Issues](05-known-issues-and-improvements.md).

---

## 3. Automatic Rollback Mechanism (In-Process Errors Only)

If an unexpected error occurs during file copying (disk full, insufficient permissions, write-verification mismatch, etc.), `BclTransplantService` immediately runs its rollback routine:

1. **Pre-copy Memory Journaling**: Holds all source bytes to copy and all original file bytes in memory up front.
2. **Reverse Unwind**: Walks back over already-overwritten files in reverse copy order and rewrites their original bytes.
3. **Remove Newly Created Files**: Immediately deletes newly copied files that did not exist in the original so no partial state remains on disk.

This rollback recovers from exceptions occurring while the app process is alive. If the process is force-killed or power is lost mid-copy, a partial state may remain on disk and must be restored manually from the backup folder. If rollback itself fails, the execution log reports "Automatic rollback failed."

---

## 4. Filesystem Security & Protection Rules

* **ReparsePoint (Junction / Symlink) Verification**:
  - Strictly rejects directories or files that are symlinks or junctions to prevent path-bypass writes.
* **Path Traversal Prevention**:
  - Immediately blocks abnormal filenames containing `../`, `..\`, `C:\`, `:`, etc.
* **Unmanaged Binary Blocking**:
  - If even a single file is a native C/C++ DLL or corrupted file that fails `Mono.Cecil`'s `AssemblyDefinition.ReadAssembly`, the entire transplant aborts before writing any file.
* **Reference Assembly Blocking**:
  - Compile-only assemblies carrying `ReferenceAssemblyAttribute` also abort the entire transplant in the same way.
* **File Kind Is Not Restricted**:
  - Only filename validity and managed status are checked. Checking a donor game's `Assembly-CSharp.dll` or `UnityEngine.*.dll` would also copy it if allowed, so the user should verify that only BCLs are selected.
