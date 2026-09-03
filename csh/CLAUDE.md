# CSH (Cury's SSH) — CLAUDE.md

이 문서는 `csh/` 안에서 작업하는 모든 Claude Code 세션이 지켜야 할 규칙과 컨텍스트입니다.
코드를 쓰기 전에 반드시 읽고, 새로운 결정이 생기면 이 문서를 함께 갱신하세요.

상세 로드맵은 `docs/DEVELOPMENT_PLAN.md` 를 참조합니다. **마일스톤 순서를 지키고, Phase 3+ 항목은
MVP(M4) 완성 전에 절대 착수하지 않습니다.**

## 1. 프로젝트 개요

Xshell / MobaXterm 과 유사한 **Windows용 SSH 접속 관리 프로그램**. 여러 서버의 SSH 세션을
탭/트리로 관리하고, 가볍게 다수 세션에 동시 접속해 작업하는 것이 핵심 가치다.

- **핵심 요구사항**
  - 리소스(메모리/CPU/구동 속도)가 가벼울 것 — Electron 류의 무거운 런타임 지양
  - 다수의 SSH 세션에 동시 접속하고 동시에 사용할 수 있을 것 (탭)
  - 저장된 세션 목록 관리(호스트/포트/계정/인증정보), 재접속이 쉬울 것
- **타겟 플랫폼**: Windows 전용 (v1 기준. macOS/Linux 는 범위 밖)
- **산출물**: 설치 없이 실행되는 포터블 `CSH.exe`

## 2. 기술 스택 (확정)

| 영역 | 선택 | 비고 |
|---|---|---|
| 언어/런타임 | C# / **.NET 10 (LTS)** | 2028-11 까지 지원. .NET 8/9 는 2026-11-10 지원 종료라 쓰지 않는다 |
| UI | WPF + MVVM (CommunityToolkit.Mvvm) | 단일 exe 배포 용이, 생태계 성숙 |
| SSH | **SSH.NET 2026.0.0 이상** | 2025.1.0 이하에 high-severity 취약점 4건. 버전을 내리지 말 것 |
| 터미널 | **자체 VT 파서 + 자체 WPF GlyphRun 렌더러** | 외부 의존성 0. 근거는 아래 §3 |
| 자격증명 저장 | DPAPI 암호화 JSON (기본) / AES + 마스터 패스워드 (이식용) | 평문 저장 절대 금지 |
| DI | Microsoft.Extensions.DependencyInjection | |
| 로깅 | Serilog (파일 sink) | 비밀정보 마스킹 필수 |
| 테스트 | xunit.v3 (Microsoft.Testing.Platform) | `global.json` 에 러너 지정 |
| 배포 | ReadyToRun + 단일파일 압축 | **트리밍/NativeAOT 는 WPF 미지원** |

## 3. 왜 터미널 엔진을 직접 만드는가

VtNetCore / XtermSharp 중 무엇을 쓰더라도 **WPF 렌더러는 어차피 직접 만들어야 한다**
(두 라이브러리 모두 UWP/Cocoa/Terminal.Gui 렌더러만 제공). 외부 라이브러리로 아끼는 것은
파서뿐인데, 그 대가로 2018~2020년에 멈춘 코드의 정확도·유지보수 리스크를 떠안게 된다.

대신 `ITerminalEmulator` 인터페이스로 추상화해 두었으므로, 에뮬레이션 정확도가 발목을 잡으면
엔진만 갈아끼울 수 있다.

## 4. 프로젝트 구조

```
csh/
├─ CSH.sln              전체 (Windows 에서만 빌드 가능)
├─ CSH.NoWpf.slnf       Linux 에서 빌드 가능한 것만
├─ Directory.Build.props / Directory.Packages.props / global.json
├─ src/
│  ├─ Csh.Core/         net10.0  SSH 연결·세션 도메인 (UI/플랫폼 비의존)
│  ├─ Csh.Terminal/     net10.0  VT 파서 + 화면 버퍼 + 키 인코더 (렌더링 비의존)
│  ├─ Csh.Data/         net10.0  프로필/자격증명/known_hosts 저장
│  └─ Csh.App/          net10.0-windows  WPF (Views / ViewModels / TerminalControl)
├─ tests/               Csh.Core.Tests / Csh.Terminal.Tests / Csh.Data.Tests
├─ tools/Csh.ShellProbe/  실서버 접속 → 바이트 덤프 → 테스트 픽스처 생성
└─ docs/                DEVELOPMENT_PLAN.md / architecture.md / vt-support-matrix.md
```

`Csh.Data` 를 `net10.0-windows` 가 아닌 `net10.0` 으로 둔 것은 의도적이다 —
DPAPI 호출부만 `OperatingSystem.IsWindows()` 로 가드하면 Linux 에서도 빌드/테스트된다.

## 5. 개발 환경 제약 ★ 반드시 인지할 것

이 클라우드 작업공간은 **Ubuntu 24.04 (Linux)** 다. 컴파일은 전부 되지만 **실행은 WPF 앱만 안 된다.**

| 대상 | 빌드 | 테스트/실행 |
|---|---|---|
| `Csh.Core` / `Csh.Terminal` / `Csh.Data` / 테스트 / `Csh.ShellProbe` | ✅ | ✅ |
| `Csh.App` (WPF) | ✅ **컴파일 검증됨** (XAML 포함) | ❌ Windows 필요 |

`Csh.App.csproj` 에 `EnableWindowsTargeting=true` 를 넣어 두어 Linux 에서도 컴파일된다.
오타나 API 오류를 커밋 전에 잡을 수 있으니 **WPF 를 고쳤으면 여기서 먼저 빌드해 볼 것.**

```bash
# 최초 1회
apt-get update && apt-get install -y dotnet-sdk-10.0

# 아래는 전부 csh/ 안에서 실행한다 (global.json 탐색 때문)
cd csh

# 로직만 빠르게 (WPF 제외)
dotnet build CSH.NoWpf.slnf
dotnet test  --project tests/Csh.Terminal.Tests/Csh.Terminal.Tests.csproj

# WPF 포함 전체 컴파일 검증
dotnet build CSH.sln
```

다만 **실행 시 동작(렌더링 결과, 성능, 한글 IME)은 여기서 확인할 수 없다.**
WPF 를 건드렸으면 커밋/푸시 후 GitHub Actions(`.github/workflows/csh.yml`) artifact 에서
`CSH.exe` 를 내려받아 실기 테스트한다.

UI 검증이 어려운 만큼 **로직은 최대한 ViewModel 과 Core 로 내리고**, `Csh.App` 의 코드비하인드에는
렌더링·입력 처리 등 순수 View 책임만 남긴다.

## 6. 아키텍처 원칙

1. **동시 세션**: 세션마다 독립적인 비동기 I/O 루프. UI 스레드를 절대 블로킹하지 않는다.
   모든 네트워크 I/O 는 `async`/`await`, `.Result`/`.Wait()` 금지.
   (유일한 예외는 SSH.NET 의 동기 콜백인 `HostKeyReceived`. 근거를 주석으로 남길 것.)
2. **백프레셔**: SSH 읽기 루프 → bounded `Channel` → 파서 루프. 채널이 가득 차면 읽기가 멈추고
   그것이 곧 TCP 수신 윈도 축소로 이어진다. 대용량 출력에 메모리가 늘지 않는 이유다.
3. **비활성 탭은 파싱만 하고 렌더링하지 않는다.** 세션 수가 늘어도 CPU 가 선형으로 늘지 않게 하는 핵심.
4. **damage 기반 렌더링**: 행마다 `DrawingVisual` 하나. 바뀐 행만 다시 기록한다.
5. **느슨한 결합**: `ISshConnection`, `ITerminalEmulator` 뒤에 구현을 감춘다.
6. **보안**: 호스트키 검증은 생략 불가. 자격증명 평문 저장 금지. 로그에 비밀정보 금지.

## 7. 코딩 컨벤션

- Nullable 활성, `TreatWarningsAsErrors`, `any` 에 해당하는 회피(`object`, 캐스팅 남발) 지양
- 표준 C# 네이밍. `var` 는 타입이 명확할 때만
- **파일 하나에 주요 타입 하나** (작은 부속 타입은 같은 파일 허용)
- `Csh.Core` / `Csh.Terminal` 의 로직에는 xunit 테스트를 붙인다. 경계값 위주로, 과하게 만들지 말 것
- **문자열 리터럴에 raw ESC(0x1B) 바이트를 넣지 말 것.** 반드시 `\u001b` 로 쓴다 (보이지 않아 디버깅이 지옥이 된다)
- 로그 메시지는 `Csh.Core/Logging.cs`, `Csh.Data/DataLog.cs` 처럼 `[LoggerMessage]` 로 한 곳에 모은다 —
  "비밀정보가 로그에 새지 않는가"를 그 파일들만 보고 감사할 수 있어야 한다
- **비밀을 담는 타입에는 `ToString()` 을 재정의해 값을 가린다.** record 의 자동 ToString 은
  모든 속성을 찍으므로 로그 한 줄로 비밀번호가 샌다 (`SshCredentials` 참고)
- 커밋 단위: 작업 항목 하나 = 커밋 하나. 커밋 메시지는 한국어, **무엇을/왜** 위주
- UI 텍스트는 전부 한국어

## 8. 빌드 / 실행

> ⚠️ **`dotnet test` 는 반드시 `csh/` 안에서 실행할 것.** `global.json`(테스트 러너 지정)은
> *현재 작업 디렉터리*에서 위로 올라가며 찾기 때문에, 저장소 루트에서 돌리면 구식 VSTest 모드로
> 떨어져 `--project` 를 모르는 스위치라며 실패한다. CI 도 같은 이유로 `working-directory: csh` 를 쓴다.

```bash
# Linux 작업공간 (csh/ 안에서)
cd csh
dotnet build CSH.NoWpf.slnf
dotnet test  --project tests/Csh.Terminal.Tests/Csh.Terminal.Tests.csproj

# 실서버 접속 확인 + 테스트 픽스처 만들기
CSH_PROBE_PASSWORD=... dotnet run --project tools/Csh.ShellProbe -- \
  connect --host 서버 --user 계정 --out dump.bin --seconds 10 --accept-new
dotnet run --project tools/Csh.ShellProbe -- replay --in dump.bin

# Windows
dotnet build CSH.sln
dotnet run --project src/Csh.App

# 포터블 단일 exe (트리밍은 WPF 미지원이라 쓰지 않는다)
dotnet publish src/Csh.App -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:PublishReadyToRun=true
```

## 9. 성능 수용 기준 (M3·M4 종료 시 측정·기록)

| 항목 | 목표 | 현재 측정값 |
|---|---|---|
| 콜드 스타트 | < 1.5초 | 미측정 |
| 10세션 유휴 메모리 | < 200MB | 미측정 |
| 10세션 유휴 CPU | < 2% | 미측정 |
| 키 입력 → 화면 반영 (로컬망) | < 30ms | 미측정 |
| 200x50 전체 갱신 | < 5ms/프레임 | 미측정 (M0 게이트) |
| VT 파싱 처리량 | — | **11.7 MB/s** (6.2MB 로그, Release, 스크롤백 포함) |
| 포터블 exe (압축) | < 100MB | **약 70MB** (CI artifact zip 기준) ✅ |

## 10. 작업 방식

- 세션 시작 시 `docs/DEVELOPMENT_PLAN.md` 의 체크 상태를 확인하고, 완료 항목을 갱신한다
- **M2(터미널 엔진)는 UI 없이 로직 + 테스트를 먼저 완성**한 뒤 M3 에서 화면을 붙인다
- 지원하는 이스케이프 시퀀스를 늘렸으면 `docs/vt-support-matrix.md` 를 함께 갱신한다
- 불확실한 판단(수치, 기본값 등)은 임의로 확장하지 말고 상수로 빼고 `TODO(M?)` 주석을 남긴 뒤 사용자에게 질문한다

## 11. 저장 위치와 파일 (M1 확정)

| 파일 | 내용 |
|---|---|
| `sessions.json` | 세션 프로필. **비밀정보 없음** — 백업·공유 가능 |
| `credentials.json` | 보호된 비밀 토큰 (`csh1:dpapi:...` / `csh1:aesgcm:...`) |
| `known_hosts` | OpenSSH 형식. **BOM 없는 UTF-8 이어야 한다** (있으면 OpenSSH 가 첫 줄을 못 읽는다) |
| `logs/csh-*.log` | 일 단위 롤링, 14일 보관 |

폴더 위치: exe 옆에 `data/` 나 `csh.portable` 이 있으면 거기, 없으면 `%APPDATA%\CSH`.
사용자의 `~/.ssh/known_hosts` 는 **읽지도 쓰지도 않는다.**

## 12. 미결정 사항

1. **라이선스** — 오픈소스 공개 여부 및 종류 (MIT 권장, SSH.NET 과 호환)
2. **코드 서명** — 미서명 시 Windows SmartScreen 경고. 외부 배포하면 M6 에서 결정
3. **SSH agent 연동** — Pageant / OpenSSH agent 지원 여부 (M5)
4. **최소 지원 Windows** — Windows 10 1809+ 를 가정 중
