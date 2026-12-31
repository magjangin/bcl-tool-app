# bcl tool app — 작업자 진입점 (AGENTS.md)

> 최종 갱신: 2026-12-26 (v1.3.3). Unity Mono 게임의 스트리핑된 BCL 탐지·이식 및 MelonLoader 크래시 진단용 오프라인 Avalonia 앱(독립 도구).
> **환경·상태:** .NET `net8.0` (`BclToolApp.sln`, `BclToolApp.csproj`, `BclToolApp.Tests\BclToolApp.Tests.csproj`) · 테스트 266개 통과(경고 0개, 고유 133개×2 실행) · git 원격 `origin`/`local` · 인게임·GUI 실기 검증 미실시.

## 핵심 불변 규칙 (Always-On Invariants)

1. **도너 탐색 우선순위:** `DonorSearchService`는 패치 거리보다 BCL 온전성(같은 줄 후보 중 메서드 수 최대치 99% 기준)을 우선하며, Unity Editor의 `gac`/`xbuild`/`monodoc` 등 비-런타임 폴더는 제외한다.
2. **이식 선택 & 제외 목록:** 권장 선택은 BCL 파일 중 도너 쪽 크기가 더 큰 항목만 선택(누락 핵심 BCL은 `IncludeMissingCriticalBcl`로 포함)하고, `BclAssemblyCatalog`의 NuGet/최신 .NET 제외 목록(`System.Threading.Channels.dll`, `System.Formats.Asn1.dll` 등)은 배제한다.
3. **무결성·백업·롤백:** `BclTransplantService`는 `EnsureWritable`/`SafeDelete`로 `ReadOnly`를 해제한 뒤 이식하며, `.bcl-backup.json` 다중 백업(`FindBackups`, `RestoreSelectedBackup`)과 수동 `.orig` 감지를 유지한다(롤백은 앱 실행 중 오류에 한정).
4. **탐지·크래시 진단:** 17개 표본 API(`Module.GetPEKind`, `TypeInfo` 등) 정적 검사로 `mscorlib 2.x` 오탐을 구분하고, 크래시 진단은 `--->` 이너 익셉션 추출 및 게임·도너 양방향 심볼 대조(`Properties`/`Fields`/`Events`)를 따른다.
5. **UI/스레드 안전:** `Program.cs`의 Avalonia 초기화 전 제3자 API 금지 및 디자이너 설정을 유지하며, ViewModel 장시간 작업은 `ScanAsync`/`ExecuteTransplantAsync`/`RestoreLastBackupAsync`를 사용한다.

## 빌드 · 테스트 · 배포

```powershell
dotnet build "BclToolApp.csproj" -c Release
dotnet build "BclToolApp.Tests\BclToolApp.Tests.csproj" -c Release
dotnet test "BclToolApp.Tests\BclToolApp.Tests.csproj" -c Release
```

- 배포 산출물: `bin/Publish/v1.3.0/`

## 문서 라우팅 테이블

| 작업 영역 | 문서 | 포함 내용 |
|---|---|---|
| 프로젝트 개요 | [README.md](README.md) | 4대 모듈, SHA-256 백업·롤백, 표본 API·크래시 분류 |
| 코드 리뷰·과제 | [REVIEW.md](REVIEW.md) | 런타임/프로파일 사전 검사 등 개선 과제 |
| 실측 데이터 | [STRIPPING_RESULTS.md](STRIPPING_RESULTS.md) | mscorlib 2.x 111개 표본, Neon Abyss·Zombie Rollerz 실측 |
| 문서 인덱스 | [docs/README.md](docs/README.md) | `docs/` 전체 가이드 목차 |
| 아키텍처 개요 | [docs/01-tool-overview-and-architecture.md](docs/01-tool-overview-and-architecture.md) | 모듈 구조, Services/ViewModels 역할 |
| 스트리핑 & 도너 | [docs/02-melonloader-bcl-stripping-guide.md](docs/02-melonloader-bcl-stripping-guide.md) | 도너 선택 요령, LTS 호환성, 671개 게임 실측 |
| 크래시 진단 패턴 | [docs/03-crash-diagnosis-and-patterns.md](docs/03-crash-diagnosis-and-patterns.md) | 예외 분류 규칙, MelonLoader/icall 패턴 |
| 백업 & 무결성 | [docs/04-safety-backup-and-integrity.md](docs/04-safety-backup-and-integrity.md) | 백업 메타데이터, 해시 검증, 롤백 정책 |
| 이슈 & 성능 기록 | [docs/05-known-issues-and-improvements.md](docs/05-known-issues-and-improvements.md) | 알려진 한계, 병렬화·성능 개선 기록 |
| 메타·설계 의도 | [docs/handover/architecture-and-rationale.md](docs/handover/architecture-and-rationale.md) | git 원격·커밋, 주요 소스 목록, Rationale 원문, 작업자 안내 |
| Dead Ends | [docs/handover/dead-ends-and-gotchas.md](docs/handover/dead-ends-and-gotchas.md) | 실패/금지 패턴, 테스트 재현 케이스(`BugReproTests` 등) |
| 감사·릴리즈 이력 | [docs/handover/audit-and-release-history.md](docs/handover/audit-and-release-history.md) | 2026-11-23 감사 요약, v1.1.0~v1.3.0 변경 상세 |

## 화면 모양 (2026-12-23)

- 탭 번호를 문서의 흐름(감지 → 로그 → 비교 → 이식)과 맞춰 1~4로 고쳤다. 탭 순서는 `SelectedTabIndex`로 화면을 옮기는 코드가 쓰므로 바꾸지 말 것.
- 비교 탭의 수동 단계(비교 스캔·권장 선택·전체 선택)는 "직접 하나씩 하기"에 접었다. "자동 준비"가 같은 일을 한 번에 한다.
- `Styles/Hwa.axaml`은 도구 31곳이 함께 쓰는 공통 모양이다(버튼·탭 크기, 카드, 순서 번호, 빈 목록 안내). **이 저장소에서만 고치지 말 것.** 이 도구에만 필요한 모양은 `App.axaml`이나 화면 파일에 둔다. 강조색과 바탕색은 `App.axaml`의 `FluentTheme.Palettes`에 있다.
- 빈 목록에는 다음에 할 일을 적는다(`StackPanel Classes="empty"`). 목록 항목 수 바인딩은 `IsVisible="{Binding !#목록이름.ItemCount}"`.
- 화면 확인은 Avalonia.Headless로 실제 앱을 창 없이 띄워 그림으로 뽑아서 했다(어두운 테마). 마우스로 직접 눌러 보는 실기는 하지 않았다.

## 성능 (2026-12-30)

- 이식·되돌리기·비교 스캔 명령은 모두 백그라운드에서 돈다(예전에는 창이 멈췄다). 화면 스레드에서 도는 동기 `Scan()`은 지웠으니 되살리지 말 것.
- **이식·되돌리기 중에는 창이 닫히지 않는다**(`MainWindow`의 `Closing`). 백그라운드로 옮기면서 파일을 바꾸는 도중에 앱을 닫을 수 있게 되기 때문이다.
- 확인한 것은 빌드와 단위 테스트까지다. 실제 창에서 눌러 보지는 않았다.
- **2026-12-31:** 도너 찾기·비교 스캔·이식/롤백/백업 버튼에 기존 `IsNotSearchingDonor`/`IsNotScanning`/`IsNotTransplanting` 바인딩을 연결해 작업 중 중복 클릭을 차단했고, `TransplantViewModel.ExecutionLog`에 100,000자 길이 상한(`AppendLog`)을 적용했다(Release 빌드 경고 0, 테스트 266/266 통과).
