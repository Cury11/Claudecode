# CLAUDE.md — 저장소 안내

> **이 저장소는 서로 무관한 프로젝트 두 개를 담고 있습니다.** 작업 전에 어느 쪽인지 먼저 확인하세요.
>
> | 위치 | 프로젝트 | 규칙 문서 |
> |---|---|---|
> | 저장소 루트 (`src/`, `docs/`) | **인사(人事)가 만사** — 연봉 협상 심리전 웹 게임 | 이 문서 (아래) |
> | `csh/` | **CSH (Cury's SSH)** — Windows용 SSH 접속 관리 프로그램 (C#/.NET 10/WPF) | `csh/CLAUDE.md` |
>
> `csh/` 안에서 작업할 때는 **`csh/CLAUDE.md` 가 우선**이며, 아래의 게임 프로젝트 규칙(Vite/React/TypeScript 등)은
> 적용되지 않습니다.

---

# 인사(人事)가 만사 (가제)

연봉 협상 심리전 기반 인사 경영 시뮬레이션. 웹 브라우저 게임.
플레이어는 직원 10명 내외 중소기업의 사장으로, **인건비를 아끼면서도 퇴사를 막아야 한다.**

## 프로젝트 개요

- 핵심 루프 (1년 단위): **인사평가 → 연봉협상 → 연봉책정 → 퇴사방어 → 연말정산 → 다음 해**
- 핵심 재미: 정보 비대칭 심리전. 직원의 기대 연봉과 퇴사 의지는 **숨김 스탯**이며, 플레이어는 대사와 힌트로 추론한다.
- 상세 기획은 `docs/DEVELOPMENT_PLAN.md` 참조. 마일스톤 순서를 지키고, Post-MVP 항목은 MVP 완성 전 절대 착수하지 않는다.

## 기술 스택

- Vite + React 18 + TypeScript (strict) + Tailwind CSS
- 상태 관리: Zustand (`persist` 미들웨어로 localStorage 저장)
- 테스트: Vitest (게임 로직 함수만, UI 테스트는 MVP 범위 외)
- 외부 서버/백엔드 없음. 모든 로직은 클라이언트에서 동작.

## 폴더 구조 (준수할 것)

```
src/
  types/          # 모든 타입 정의 (game.ts, employee.ts, negotiation.ts)
  data/           # 정적 데이터 (직원 프리셋, 대사 테이블, 이벤트 정의) — JSON/TS 상수
  engine/         # 순수 게임 로직 (React 의존성 금지, 전부 순수 함수)
    evaluation.ts   # 인사평가 판정
    negotiation.ts  # 협상 엔진
    retention.ts    # 퇴사위험/퇴사방어 판정
    finance.ts      # 재무 계산
    yearEnd.ts      # 연말 정산
  store/          # Zustand 스토어 (engine 함수를 호출만 함)
  components/     # UI 컴포넌트 (페이즈별 하위 폴더)
    dashboard/  evaluation/  negotiation/  salary/  retention/  report/  common/
  hooks/
  utils/
docs/             # 기획 문서
```

## 핵심 아키텍처 원칙

1. **engine/ 은 순수 함수만.** `(state, action) => result` 형태. React, Zustand, 랜덤 시드 외부 주입. 이렇게 해야 밸런싱 시뮬레이션 스크립트로 자동 플레이 테스트가 가능하다.
2. **랜덤은 시드 기반.** `utils/rng.ts`의 시드 RNG만 사용. `Math.random()` 직접 호출 금지 (재현 가능한 테스트를 위해).
3. **숨김 스탯과 공개 스탯을 타입 수준에서 분리.** UI 컴포넌트에는 `PublicEmployeeView`만 전달하고, 숨김 스탯(`expectedSalary`, `quitWillpower` 등)은 engine 내부에서만 접근. 디버그 패널만 예외.
4. **대사/이벤트는 코드가 아니라 데이터.** `data/dialogues/`, `data/events/`에 테이블로 정의하고 engine이 조건에 따라 선택. 대사 추가가 코드 수정 없이 가능해야 한다.
5. **수치 상수는 전부 `data/constants.ts`에.** 매직 넘버를 로직에 하드코딩하지 않는다 (밸런싱 편의).

## 데이터 모델 (요약 — 구현 시 이 구조를 따를 것)

```ts
interface Employee {
  id: string;
  name: string;
  role: string;              // 직무 (개발/영업/디자인/경영지원 등)
  tenure: number;            // 근속 연차
  salary: number;            // 현재 연봉 (만원 단위)

  // 공개 스탯 (플레이어가 볼 수 있음)
  performance: number;       // 0~100, 올해 성과
  skill: number;             // 0~100, 역량 (매출 기여 계수)
  visibleMood: MoodLevel;    // 겉으로 보이는 기분 (숨김 만족도의 노이즈 낀 신호)

  // 숨김 스탯 (UI 비노출, 힌트로만 추론)
  satisfaction: number;      // 0~100, 진짜 만족도
  trust: number;             // 0~100, 사장에 대한 신뢰
  expectedRaise: number;     // 기대 인상률 (%)
  marketValue: number;       // 시장가치 (이직 시 받을 수 있는 연봉)
  quitRisk: number;          // 0~100, 퇴사위험 (파생 계산값)
  personality: 'aggressive' | 'accommodating' | 'observer' | 'bluffer';
  // aggressive: 강경 요구형 / accommodating: 수용형
  // observer: 눈치형 (동료 인상률에 민감) / bluffer: 블러핑형 (허풍 오퍼)
}

interface CompanyState {
  year: number;
  cash: number;              // 회사 자금
  revenue: number;           // 연 매출 (직원 성과 총합의 함수)
  reputation: number;        // -100(블랙) ~ +100(화이트), 사장 평판
}

type GamePhase = 'evaluation' | 'negotiation' | 'salary' | 'retention' | 'yearEnd';
```

## 핵심 로직 규칙 (밸런스 방향성)

- `quitRisk`는 파생값: 만족도↓, 신뢰↓, (시장가치−현재연봉) 격차↑, 평판(블랙)↓ 일수록 상승.
- 평가 등급이 직원 자기 인식(성과 점수)보다 낮으면 신뢰 하락. 격차가 클수록 하락 폭 증가.
- 협상은 라운드제(최대 5라운드). 직원의 수락 판정 = f(제시 인상률 vs expectedRaise, trust, personality, 라운드 수).
- 형평성: 인상률 확정 후 확률적으로 "소문" 이벤트 → observer 유형은 동료 대비 인상률에 강하게 반응.
- 매출 = Σ(직원 skill × performance 계수) — 퇴사자가 생기면 남은 직원 부하 증가 → performance/만족도 동반 하락 (연쇄 퇴사 메커니즘).
- 게임오버: cash < 0 또는 재직 인원 < 4.

## 코딩 컨벤션

- TypeScript strict 모드, `any` 금지.
- 컴포넌트는 함수형 + 훅. 파일 하나에 컴포넌트 하나.
- engine 함수에는 반드시 Vitest 단위 테스트 작성 (경계값 위주, 과하게 많이 만들지 말 것).
- 커밋 단위: 마일스톤 내 작업 항목 하나 = 커밋 하나. 커밋 메시지는 한국어 허용.
- UI 텍스트/대사는 전부 한국어.

## 작업 방식

- 각 세션 시작 시 `docs/DEVELOPMENT_PLAN.md`의 마일스톤 체크 상태를 확인하고, 완료 항목은 체크 표시로 갱신할 것.
- 마일스톤을 건너뛰지 말 것. 특히 M3(협상 엔진)은 UI보다 engine 로직 + 테스트를 먼저 완성한 뒤 UI를 붙일 것.
- 밸런싱 검증: `scripts/simulate.ts`(자동 플레이 시뮬레이터)를 M6에서 작성해 5년 플레이 결과 분포를 출력.
- 불확실한 기획 판단(수치, 대사 톤 등)이 필요하면 임의로 크게 확장하지 말고, 상수로 빼두고 TODO 주석을 남긴 뒤 사용자에게 질문할 것.
