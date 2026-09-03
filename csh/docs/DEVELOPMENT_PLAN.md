# CSH (Cury's SSH) — SSH 접속 관리 프로그램 개발 계획

> 각 세션 시작 시 이 문서의 체크 상태를 확인하고, 완료한 항목을 갱신할 것.

## Context

업로드하신 `CLAUDE.md`는 Xshell/MobaXterm 계열의 **Windows용 SSH 접속 관리 프로그램**을 만들겠다는 기획서입니다. 핵심 가치는 두 가지 — **가벼울 것**(메모리/CPU/실행파일 크기/구동 속도)과 **여러 세션에 동시 접속해 동시에 쓸 수 있을 것**입니다.

현재 이 저장소(`cury11/claudecode`)에는 코드가 전혀 없고, 다른 프로젝트(인사 시뮬레이션 게임)의 `CLAUDE.md`와 `docs/`만 있습니다. 즉 이번 작업은 **0에서 시작하는 스캐폴딩 + 로드맵 확정**입니다.

계획 수립 중 업로드 문서의 기술 결정 4건이 현재(2026-09) 기준으로 유효하지 않음을 확인했고, 아래 "정정된 결정 사항"에 반영했습니다. 목표 산출물은 **설치 없이 실행되는 포터블 `CSH.exe` 하나로 다수의 SSH 세션을 탭으로 동시에 다루는 것**입니다.

### 이번 세션에서 확정한 사항

| 항목 | 결정 |
|---|---|
| 저장소 위치 | 이 저장소의 `csh/` 하위 폴더 (기존 게임 문서는 그대로 유지) |
| .NET 버전 | **.NET 10 LTS** |
| 터미널 엔진 | **자체 VT 파서 + 자체 WPF 렌더러** (외부 의존성 0) |
| 앱 이름 | **CSH** (Cury's SSH) → 네임스페이스 `Csh.*`, 산출물 `CSH.exe` |

### 정정된 결정 사항 (업로드 문서 대비)

| 업로드 문서 | 실제 확인 결과 | 조치 |
|---|---|---|
| .NET 8 (LTS) | **.NET 8/9는 2026-11-10 지원 종료** | .NET 10 LTS(2028-11까지)로 변경 |
| `-p:PublishTrimmed=true` 로 슬림화 | **WPF는 트리밍 미지원** — SDK가 WPF에 대해 아예 비활성화(반사 의존) | 트리밍 제거, `ReadyToRun` + 단일파일 압축으로 대체. NativeAOT도 WPF 미지원 |
| SSH.NET (버전 미지정) | **2025.1.0 이하에 high-severity 취약점 4건**(GHSA-vhpg-4g9v-rppq 외). 최신 2026.0.0(2026-08)은 net10.0 정식 타깃 + `ShellStream.ChangeWindowSize` 제공 | **SSH.NET 2026.0.0 이상**으로 중앙 고정 |
| 터미널: VtNetCore 후보 | **2018년 이후 사실상 방치**, WPF 렌더러도 없음 | 자체 파서 채택 (아래 근거) |

**자체 파서를 택한 근거**: VtNetCore/XtermSharp 어느 쪽을 써도 **WPF 렌더러는 결국 직접 만들어야 합니다**(둘 다 UWP/Cocoa/Terminal.Gui 렌더러만 제공). 즉 외부 라이브러리로 아끼는 것은 파서 부분뿐인데, 그 대가로 2018~2020년에 멈춘 코드의 정확도·트리밍·유지보수 리스크를 떠안게 됩니다. 대신 `ITerminalEmulator` 인터페이스로 추상화해 최악의 경우 엔진만 교체할 수 있게 설계합니다.

---

## 1. 저장소 배치

```
Claudecode/                        (기존 저장소)
├─ CLAUDE.md                       ← 멀티 프로젝트 안내 한 단락만 추가
├─ docs/DEVELOPMENT_PLAN.md        ← 기존 게임 문서, 그대로 유지
└─ csh/                            ← ★ 신규
   ├─ CLAUDE.md                    CSH 전용 프로젝트 규칙 (업로드 문서 기반 + 정정 반영)
   ├─ CSH.sln
   ├─ CSH.NoWpf.slnf               Linux에서 빌드 가능한 프로젝트만 묶은 솔루션 필터
   ├─ Directory.Build.props        net10.0 / Nullable enable / TreatWarningsAsErrors
   ├─ Directory.Packages.props     중앙 패키지 버전 관리 (SSH.NET 2026.0.0 고정)
   ├─ .editorconfig
   ├─ src/
   │  ├─ Csh.Core/                 net10.0        SSH 연결·세션 관리 도메인 (UI/플랫폼 비의존)
   │  ├─ Csh.Terminal/             net10.0        VT 파서 + 화면 버퍼 + 키 인코더 (렌더링 비의존)
   │  ├─ Csh.Data/                 net10.0        프로필/자격증명/known_hosts 저장
   │  └─ Csh.App/                  net10.0-windows  WPF — Views/ViewModels/TerminalControl
   ├─ tests/
   │  ├─ Csh.Core.Tests/
   │  ├─ Csh.Terminal.Tests/
   │  └─ Csh.Data.Tests/
   ├─ tools/
   │  └─ Csh.ShellProbe/           net10.0  콘솔 하네스: 실서버 접속 → 바이트 덤프 (테스트 픽스처 생성기)
   └─ docs/
      ├─ DEVELOPMENT_PLAN.md       이 계획서
      ├─ architecture.md
      └─ vt-support-matrix.md      지원 이스케이프 시퀀스 목록 + 구현 진척
```

`Csh.Data`는 일부러 `net10.0-windows`가 아닌 **`net10.0`**으로 둡니다 — `System.Security.Cryptography.ProtectedData` 패키지를 쓰고 DPAPI 호출부만 `OperatingSystem.IsWindows()`로 가드하면, Linux 작업공간에서도 컴파일·테스트가 됩니다.

---

## 2. 개발 환경 제약 ★ 중요

이 클라우드 작업공간은 **Ubuntu 24.04 (Linux)** 입니다. 확인한 사실:

- ✅ `apt-get install -y dotnet-sdk-10.0` 설치 가능 (noble-updates)
- ✅ `api.nuget.org` 접근 가능 (패키지 복원 가능)
- ✅ **`EnableWindowsTargeting=true` 를 주면 WPF 프로젝트도 XAML 까지 컴파일된다** (M0 에서 실증).
  `Csh.App.csproj` 에 넣어 두었으므로 `dotnet build csh/CSH.sln` 이 Linux 에서도 성공한다.
- ❌ **실행은 불가.** 렌더링 결과·성능·한글 IME 같은 실동작은 Windows 에서만 확인된다.
- ❌ `builds.dotnet.microsoft.com` 등 SDK 직접 다운로드 호스트는 프록시 차단 (apt 경로만 사용할 것)

**따라서 개발 방식은 2단 구조로 갑니다:**

| 대상 | 어디서 개발/검증 |
|---|---|
| `Csh.Core`, `Csh.Terminal`, `Csh.Data`, 테스트, `Csh.ShellProbe` | **이 작업공간에서 직접 빌드 + `dotnet test`** — VT 파서 같은 어려운 로직을 여기서 빠르게 반복 |
| `Csh.App` (WPF) | **컴파일 검증까지는 여기서** (`EnableWindowsTargeting`). **실동작 검증은 Windows CI artifact 또는 사용자 로컬 PC** |

이 제약 때문에 **GitHub Actions를 M0에서 먼저 세웁니다.** 매 푸시마다 `windows-latest`에서 전체 빌드 + 테스트 + 포터블 exe를 만들어 artifact로 올리면, 사용자는 개발 환경 설치 없이 Actions에서 `CSH.exe`를 내려받아 실기 테스트할 수 있습니다.

또한 UI 검증이 어려운 만큼 **로직을 최대한 ViewModel과 Core로 내려** 테스트 가능하게 만들고, `Csh.App`의 코드비하인드는 렌더링·입력 처리 등 순수 View 책임만 남깁니다.

---

## 3. 아키텍처

### 3.1 핵심 인터페이스

`Csh.Core` (SSH.NET을 감싸 교체 가능하게):

```csharp
public sealed record SessionProfile(Guid Id, string Name, string Host, int Port,
                                    string Username, AuthMethod Auth,
                                    string? GroupPath, TerminalOptions Terminal);

public interface ISshConnection : IAsyncDisposable
{
    ConnectionState State { get; }
    event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;
    ChannelReader<ReadOnlyMemory<byte>> Output { get; }        // 수신 바이트 스트림
    Task ConnectAsync(CancellationToken ct);
    ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct);
    ValueTask ResizeAsync(int cols, int rows, CancellationToken ct);
    Task DisconnectAsync();
}

public interface ISshConnectionFactory { ISshConnection Create(SessionProfile p, ICredentialProvider creds); }
public interface IHostKeyVerifier { ValueTask<bool> VerifyAsync(HostKeyInfo key, CancellationToken ct); }
```

구현 `SshNetConnection`: `SshClient` → `CreateShellStream(...)` → 읽기 루프, 리사이즈는 `ShellStream.ChangeWindowSize`.

`Csh.Terminal`:

```csharp
public interface ITerminalEmulator
{
    TerminalScreen Screen { get; }              // 그리드 + 커서 + 스크롤백
    void Feed(ReadOnlySpan<byte> data);         // 바이트 → 상태 변화 (순수 로직, 테스트 가능)
    DamageRegion TakeDamage();                  // 렌더러가 가져가는 dirty 영역
    void Resize(int cols, int rows);
    event EventHandler<ReadOnlyMemory<byte>>? ResponseRequested;  // DA/DSR/CPR 역방향 응답
}
```

구성: `Utf8Decoder` → `VtParser`(Paul Williams DEC ANSI 상태머신) → `VtDispatcher` → `TerminalScreen`(`Cell[]` 그리드 + `ScrollbackBuffer` 링버퍼). 입력 방향은 `KeyEncoder`(키/마우스 → VT 시퀀스).

메모리 설계: `Cell`은 `{ Rune, Attr, Width }`를 8바이트로 팩킹. 스크롤백 라인은 **오른쪽 공백을 잘라 가변 길이로 저장**(대부분의 줄이 짧으므로 고정 폭 대비 수 배 절약). 기본 스크롤백 5,000줄/세션.

### 3.2 스레딩 모델 (동시 접속의 핵심)

```
[SSH 읽기 루프]  ──> Channel<ReadOnlyMemory<byte>> (bounded) ──> [파서 루프] ──> TerminalScreen
   Task 1개/세션            백프레셔 지점                        Task 1개/세션      (damage 기록)
                                                                                        │
                                                          [UI: CompositionTarget.Rendering] ◄─┘
                                                           활성 탭만 · damage 있을 때만 · 최대 60fps
```

- 네트워크 I/O 전부 `async`, UI 스레드 블로킹 절대 금지 (`.Result`/`.Wait()` 금지)
- **비활성 탭**: 파싱은 계속(출력 유실 방지), **렌더링은 안 함**. 탭 전환 시 전체 재그리기 → 세션 수가 늘어도 CPU가 선형으로 늘지 않음
- **출력 폭주 방어**(`cat` 대용량 파일): 파서 루프가 한 번에 최대 N바이트 배치 처리하고 프레임당 1회만 렌더 → 중간 프레임이 자연스럽게 스킵됨. 채널이 가득 차면 SSH 읽기 루프가 대기 → 원격에 자연 백프레셔

### 3.3 WPF 터미널 렌더러

`TerminalControl : FrameworkElement`, `OnRender(DrawingContext)` 기반:

1. `GlyphTypeface` + 글리프 인덱스 캐시 (등폭 폰트, 셀 폭 1회 측정 후 고정)
2. 행마다 ① 같은 배경색 연속 구간을 `DrawRectangle` ② 같은 속성 연속 구간을 하나의 `GlyphRun`으로 `DrawGlyphRun`
3. `FormattedText`는 쓰지 않음 (터미널 그리드에는 GlyphRun이 압도적으로 빠름)
4. `TextOptions.TextFormattingMode=Display`, `UseLayoutRounding`, DPI 스냅으로 픽셀 정렬
5. **CJK 전각 폭 처리**(`wcwidth` 테이블) — 한글/한자 정렬에 필수
6. **한글 IME 입력** — `TextComposition` 처리, 조합 중 문자는 커서 위치에 임시 렌더
7. 마우스 드래그 선택, 선택 즉시 복사 옵션, **우클릭 붙여넣기**(Xshell 습관), Shift+PgUp/PgDn 및 휠 스크롤백

---

## 4. 마일스톤

> 규칙: 마일스톤을 건너뛰지 않는다. 특히 **M2(터미널 엔진)는 UI 없이 로직 + 테스트를 먼저 완성**한 뒤 M3에서 화면을 붙인다. Phase 3+ 항목은 MVP(M4) 완료 전 착수 금지.

### M0 — 환경 구축 & 기술 스파이크 (3~5일)
- [x] `csh/` 스캐폴딩: 솔루션, 4개 프로젝트, 테스트 3개, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`
- [x] `CSH.NoWpf.slnf` 작성 → Linux에서 `dotnet build csh/CSH.NoWpf.slnf` 성공 확인
- [x] GitHub Actions 워크플로: `ubuntu-latest`(Core/Terminal/Data 테스트) + `windows-latest`(전체 빌드·테스트·포터블 exe artifact 업로드)
  - 두 잡 모두 green. 테스트 43개 통과, 포터블 exe(약 70MB)와 경량 배포본(3.4MB) artifact 생성 확인.
- [x] **스파이크 A**: `Csh.ShellProbe`로 SSH.NET 2026.0.0 실접속 → ShellStream 읽기/쓰기/`ChangeWindowSize` 실동작 확인 (Linux에서 실행 가능)
  - 코드/API 확인 완료 (`ChangeWindowSize` 가 2026.0.0 에 실재함을 SSH.NET XML 문서로 검증). **실서버 접속 확인은 사용자 환경에서 1회 필요.**
- [x] **스파이크 B**: 최소 VT 서브셋(문자·개행·SGR 색·커서 이동)만 구현한 뒤 GlyphRun 렌더러 프로토타입 → 스크롤 성능 측정
- [x] **게이트 판정**: 200×50 그리드 전체 갱신이 프레임당 5ms 이내인가? → **통과 (2026-09-03 사용자 확인)** 미달 시 `WriteableBitmap` 글리프 아틀라스 → `D3DImage` 순으로 대안 검토 후 진행
  - 측정은 Windows 에서만 가능하다. CI artifact 의 `CSH.exe` 를 실행해 **[렌더 벤치마크 (200x50)]** 버튼을 누르면 평균/p95 가 상태바에 나온다.
  - 참고로 VT 파싱 처리량은 Linux 에서 이미 측정했다: **11.7 MB/s** (6.2MB 로그, Release, 스크롤백 포함).

### M1 — 도메인 & 저장소 (약 1주)
- [x] `Csh.Core`: `SessionProfile`, `ConnectionState`, `ISshConnection`/`Factory`, `SshNetConnection`, 재연결 정책
  - 앞의 넷은 M0 스파이크 A 에서 완료. M1 에서 `ReconnectPolicy`/`ConnectionOptions` 추가 (실제 재시도 루프 배선은 M5).
- [x] `Csh.Core`: `IHostKeyVerifier` + known_hosts 기반 TOFU 판정 로직
  - 로컬 OpenSSH 서버로 실검증: 최초 접속 저장 → 재접속 무프롬프트 → **호스트키 교체 시 차단** 확인.
- [x] `Csh.Data`: 프로필 JSON 저장소, `ISecretProtector`(DPAPI / AES-GCM), known_hosts 파일 저장소
  - `ssh-keygen -F` 가 CSH 가 쓴 known_hosts 를 읽는 것을 확인 (그 과정에서 BOM 버그를 잡음).
- [x] DI 부트스트랩(`Microsoft.Extensions.DependencyInjection`), Serilog 파일 로깅 + **비밀정보 마스킹 정책**
  - 마스킹은 `SshCredentials.ToString()` 과 Serilog destructuring 정책 두 겹. 컨테이너 해석도 테스트로 검증.
- [x] 테스트: 연결 상태 전이, 프로필 직렬화 라운드트립, 암호화 저장 왕복(Linux에서는 AES 구현으로 검증), known_hosts 매칭/변경 감지
  - 총 131개 (Terminal 34 / Core 31 / Data 66). Data 의 1개는 DPAPI 테스트라 Linux 에서는 건너뛴다. CI 의 Csh.Data 스텝도 되살렸다.

### M2 — 터미널 엔진 ★핵심 (1.5~2주)
- [x] `Utf8Decoder` — 청크 경계에 걸친 부분 시퀀스 처리 (M0 에서 완료)
- [x] `VtParser` — DEC ANSI 상태머신 (M0 에서 완료). M2 에서 미처리 시퀀스 진단을 추가
- [x] `TerminalScreen` — 위 항목 전부 (M0). M2 에서 **REP(직전 문자 반복)**, **IRM(삽입 모드)** 추가
- [x] `ScrollbackBuffer` — 링버퍼, 가변 길이 라인 (M0 에서 완료)
- [x] `wcwidth` 전각 폭 테이블 — 유니코드 14.0 데이터에서 생성(`tools/generate-charwidth.py`).
  추정 범위를 쓰던 것을 교체했고, 미할당 코드포인트 83만 개가 전각으로 잡히던 문제를 테스트가 잡았다.
- [x] `KeyEncoder` — 방향키/기능키/Ctrl/Alt, DECCKM, 괄호 붙여넣기(끝 표시 제거 포함). 테스트 55개
- [x] 역방향 응답: Primary DA, DSR/CPR + **Secondary DA**, **OSC 10/11 색 질의**
- [x] `docs/vt-support-matrix.md` — 추측이 아니라 실제 앱이 보낸 것을 근거로 갱신. 입력 인코딩 절 추가
- [x] **골든 테스트** — 로컬 OpenSSH 서버에서 vim/htop/less/tmux/ls 출력을 덤프해 픽스처로 고정.
  화면 스냅샷 + 의미 단위 검증 + 미처리 시퀀스 목록까지 함께 고정한다.

> **M2 에서 의도적으로 남긴 것**: 결합 문자(0폭)의 화면 반영 — `Cell` 에 붙일 자리가 없어
> 사이드 테이블과 지우기·스크롤 경로의 동반 관리가 필요하다. 한글은 완성형으로 오므로 이 사용자층에서
> 마주칠 일이 드물고 M2 승인 범위에도 없어 미뤘다 (근거는 vt-support-matrix.md).
> 마우스 보고 인코딩과 커서 모양(DECSCUSR)은 원래 M3 다.

### M3 — 터미널 컨트롤 (WPF) (1~1.5주)
- [ ] `TerminalControl` GlyphRun 렌더링 + damage 기반 부분 갱신
- [ ] 리사이즈 → cols/rows 재계산 → `ShellStream.ChangeWindowSize` 연동
- [ ] 마우스 선택/복사/붙여넣기, 스크롤백 UI
- [ ] **한글 IME 입력 및 전각 문자 정렬 검증** (별도 항목으로 관리)
- [ ] 폰트/폰트크기/색상 테마(기본 다크) 바인딩
- [ ] 성능 목표치 측정 및 튜닝

### M4 — 세션 관리 UI → **MVP 완료** (약 1주)
- [ ] `MainWindow`: 좌측 세션 트리 + 우측 탭 호스트 (CommunityToolkit.Mvvm)
- [ ] 세션 추가/편집/삭제 다이얼로그(호스트/포트/계정/인증방식/설명)
- [ ] 더블클릭 → 새 탭 연결, 탭 닫기/재연결, 연결 상태 표시
- [ ] 호스트키 최초 접속 확인 다이얼로그 / 변경 시 경고
- [ ] 상태바(접속 수, 연결 상태), **다중 동시 접속 실사용 테스트**

> **M1 에서 의도적으로 남긴 것**: 자동 재연결 루프 배선(M5), 호스트키·자격증명 프롬프트의 WPF 구현(M4),
> 마스터 패스워드 모드의 UI 노출(M5~M6). 구현체는 있으나 화면에 연결하지 않았다.

### M5 — Phase 2 기능 (약 1주)
- [ ] SSH 키 인증(개인키 파일 + 패스프레이즈), OpenSSH/Pageant agent 연동 검토
- [ ] 세션 그룹/폴더 구조, 즐겨찾기, 검색
- [ ] keepalive, 자동 재연결(지수 백오프), 끊김 안내 UI

### M6 — 배포 & 폴리싱
- [ ] publish 프로파일 2종 확정, 아이콘/버전 정보, 코드 서명 여부 결정
- [ ] 설정 화면(터미널/외관/일반), 첫 실행 온보딩
- [ ] 릴리스 워크플로: 태그 푸시 → GitHub Release에 exe 자동 첨부

### Phase 3+ (MVP 이후에만)
SFTP 패널(드래그앤드롭) · 로컬/원격 포트포워딩 · 세션 로그 저장 · 테마/폰트 커스터마이징 · 명령 스니펫 · 다중 세션 브로드캐스트 입력

---

## 5. 배포 방식 (트리밍 불가에 대한 대응)

```bash
# 배포본 A — 포터블 (기본): 설치 불필요, 단일 exe
dotnet publish csh/src/Csh.App -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:PublishReadyToRun=true

# 배포본 B — 경량: 수 MB, .NET 10 Desktop Runtime 필요
dotnet publish csh/src/Csh.App -c Release -r win-x64 --self-contained false \
  -p:PublishSingleFile=true
```

`PublishTrimmed` / NativeAOT는 **WPF에서 지원되지 않으므로 쓰지 않습니다.** 대신 `ReadyToRun`으로 콜드 스타트를 줄이고, 단일파일 압축으로 크기를 잡습니다. "가볍다"의 실질은 실행파일 크기보다 **런타임 메모리/CPU**이며, 그쪽은 아래 수용 기준으로 관리합니다.

---

## 6. 성능 수용 기준 (M3·M4 종료 시 측정·기록)

| 항목 | 목표 |
|---|---|
| 콜드 스타트 | < 1.5초 (ReadyToRun 기준) |
| 10세션 유휴 시 메모리 | < 200MB |
| 10세션 유휴 시 CPU | < 2% |
| 키 입력 → 화면 반영 (로컬망) | < 30ms |
| 10MB `cat` 출력 중 | UI 프리즈 없음, 다른 탭 응답 유지 |
| 포터블 exe 크기 (압축) | < 100MB |

---

## 7. 보안 설계

- **호스트키 검증 필수**: `HostKeyReceived`에서 known_hosts 대조 → 미등록이면 지문 확인 다이얼로그(TOFU), **키 변경 시 기본 차단** + 강한 경고
- **자격증명**: 기본은 DPAPI(`DataProtectionScope.CurrentUser`)로 필드 단위 암호화한 JSON. 평문 저장 절대 금지
- ⚠️ **DPAPI는 Windows 사용자 계정에 묶입니다** — 포터블 exe를 다른 PC로 옮기면 저장된 비밀번호는 복호화 불가. 이식성이 필요하면 M5~M6에서 마스터 패스워드 모드(PBKDF2 → AES-GCM)를 활성화. `ISecretProtector` 추상화로 이 전환이 가능하도록 M1부터 설계
- **로그에 비밀번호/개인키/세션 바이트 스트림 기록 금지** — Serilog destructuring 정책으로 차단
- SSH.NET은 **2026.0.0 이상**으로 중앙 고정, Dependabot으로 취약점 추적

---

## 8. 리스크 & 대응

| 리스크 | 대응 |
|---|---|
| VT 에뮬레이션 정확도 부족 (vim/tmux 화면 깨짐) | `vt-support-matrix.md`로 지원 범위를 명시적으로 관리, 실제 출력 덤프 기반 골든 테스트, `ITerminalEmulator` 추상화로 최악의 경우 엔진만 교체 |
| WPF 렌더링 성능 미달 | **M0 게이트에서 조기 측정**. 실패 시 WriteableBitmap 글리프 아틀라스 → D3DImage 순으로 대안 |
| Linux 작업공간에서 WPF 검증 불가 | Windows CI artifact를 매 푸시 생성, 로직을 ViewModel/Core로 내려 테스트 가능하게 유지 |
| SSH.NET API 제약 (리사이즈, 알고리즘 지원) | M0 스파이크 A에서 실동작 확인 후 진행 |
| 한글 IME / 전각 폭 문제 | M3의 독립 항목으로 관리, 한글 입출력 시나리오를 실기 테스트 체크리스트에 포함 |
| 스코프 크리프 (SFTP·포트포워딩 조기 착수) | Phase 3+ 목록에 격리, MVP(M4) 완료 전 착수 금지 |

---

## 9. 검증 방법 (Verification)

1. **로직 회귀 (이 작업공간에서)**
   ```bash
   sudo apt-get install -y dotnet-sdk-10.0
   dotnet build csh/CSH.NoWpf.slnf
   dotnet test  csh/tests/Csh.Terminal.Tests
   dotnet test  csh/tests/Csh.Core.Tests
   ```
2. **SSH 실연결** — `dotnet run --project csh/tools/Csh.ShellProbe -- <host> <user>` 로 실서버 접속, 바이트 덤프 저장. 이 덤프를 그대로 M2 파서 테스트 픽스처로 재사용
3. **Windows 실기 테스트** — GitHub Actions artifact의 `CSH.exe` 다운로드 → 실서버 다중 탭 접속, `vim` / `htop` / `tmux` / `ls --color` / 한글 입출력 / 창 리사이즈 확인
4. **성능 측정** — §6 표의 항목을 작업관리자 + `dotnet-counters`로 측정해 `docs/architecture.md`에 기록
5. **문서 동기화** — 각 마일스톤 종료 시 `csh/CLAUDE.md`와 이 계획서의 체크박스 갱신

---

## 10. 첫 작업(M0) 산출물

- `csh/CLAUDE.md` — 업로드하신 문서를 기반으로, 이번에 정정된 사항(.NET 10 / 트리밍 불가 / SSH.NET 2026.0.0 / CSH 명명 / Linux 빌드 제약)을 반영해 재작성
- `csh/docs/DEVELOPMENT_PLAN.md` — 이 계획서
- 루트 `CLAUDE.md`에 "이 저장소는 복수 프로젝트를 담는다" 안내 한 단락 추가 (기존 게임 내용은 유지)
- 솔루션/프로젝트 스캐폴딩 + GitHub Actions 워크플로 2종
- 커밋 단위: 작업 항목 하나 = 커밋 하나. 브랜치 `claude/ssh-access-manager-plan-muqs0v`

## 11. 아직 미결정 (진행 중 확인 필요)

1. **라이선스** — 오픈소스로 공개할지, 공개한다면 종류 (MIT 권장). SSH.NET(MIT)과 호환됨
2. **코드 서명** — 서명 없으면 Windows SmartScreen 경고가 뜹니다. 배포 범위가 본인/사내면 무시 가능, 외부 배포면 M6에서 결정
3. **SSH agent 연동** — Pageant / OpenSSH agent 지원 여부 (M5에서 판단)
4. **최소 지원 Windows 버전** — Windows 10 1809+ 를 기본 가정
