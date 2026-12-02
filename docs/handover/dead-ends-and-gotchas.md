# bcl tool app — 시도했다가 실패한 것들 및 주의사항 (Dead Ends)

코드 주석과 기존 문서에서 실패·크래시·금지 관련 문장을 그대로 옮겼다(파일:줄). 같은 방법을 다시 시도하기 전에 해당 위치를 읽을 것.

## 1. 문서에 기록된 제약 및 실패 패턴

- `README.md:5` — BCL Porting & Mod Crash Assistant (BCL Tool App)
- `README.md:11` — Unity 게임 모딩(MelonLoader, BepInEx 등) 시 Unity의 **관리 코드 스트리핑(Managed Code Stripping)**으로 인해 발생하는 BCL(Base Class Library: `mscorlib.dll`, `System.Core.dll` 등) 결손 및 모드로더 부트스트랩 실패/크래시를 오프라인에서 안전하게 탐지, 진단, 복구(이식)하는 크로스플랫폼 GUI 데
- `README.md:18` — SHA-256 무결성 및 자동 롤백**: 파일 이식 시 원본 파일 해시 기반 백업(`.bcl-backup.json`)을 자동 생성하며, 복사 중 오류나 검증 실패가 나면 바꾼 파일을 되돌립니다. 앱이 실행 중인 동안의 오류에 한하며, 강제 종료나 전원 차단까지 보장하는 트랜잭션은 아닙니다.
- `README.md:25` — 🔍 스트리핑 게임 자동 감지 (`Game Discovery & Stripping Detector`)
- `README.md:27` — `mscorlib.dll`과 `System.Core.dll`의 **17개 표본 API** 존재 여부를 Cecil로 정적 검사하여 스트리핑 의심 게임을 선별합니다. 모드로더가 실제로 실패하는 `Module.GetPEKind`·`TypeInfo` 가상 메서드와 일반 BCL API(Activator, Reflection, DynamicMethod, ILGenerator, LINQ, Expressi
- `README.md:30` — 🩺 크래시 로그 진단기 (`Crash Log Analyzer`)
- `README.md:32` — BCL 결손(`MissingMethodException`, `TypeLoadException`, MelonLoader의 `VTable setup of type ... failed`, `FileNotFoundException`), 엔진 내부 icall, 모드로더 부트스트랩 실패, 런타임 프로파일(.NET 2.0 vs .NET 4.6+) 불일치를 자동 분류하고 맞춤형 해결 가이드를 제공합니다.
- `README.md:44` — 이식 과정 중 오류 발생 시 즉시 이전 상태로 자동 롤백하며, 원클릭으로 원본 복원이 가능합니다.

## 2. 코드 및 테스트 주석의 주의사항 / 재현 케이스

- `Program.cs:8` — Initialization code. Don't use any Avalonia, third-party APIs or any
- `Program.cs:15` — Avalonia configuration, don't remove; also used by visual designer.
- `BclToolApp.Tests\BclStrippingDetectorTests.cs:81` — Shape of Neon Abyss's original mscorlib: every common API kept, GetPEKind and most of TypeInfo stripped.
- `BclToolApp.Tests\BclStrippingDetectorTests.cs:93` — mscorlib 2.0 never had TypeInfo (.NET 4.5); that is the profile, not stripping.
- `BclToolApp.Tests\BugReproTests.cs:22` — Each test asserts the correct behaviour, so a failure reproduces a known bug.
- `BclToolApp.Tests\BugReproTests.cs:51` — ---------- Crash log analyzer ----------
- `BclToolApp.Tests\BugReproTests.cs:77` — Real MelonLoader failure on a stripped mscorlib.
- `BclToolApp.Tests\BugReproTests.cs:93` — Shape of the In Falsus Demo case: a stripped third-party ZString.dll, not the BCL.
- `BclToolApp.Tests\DonorSearchTests.cs:275` — Stripped BCL in the game, intact in the donor, plus files that must never be transplanted.
- `Services\BclAssemblyInspectorService.cs:106` — A stripped BCL is smaller than the intact one; that is the signal the transplant reverses.
