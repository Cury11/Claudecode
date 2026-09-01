/**
 * 밸런싱 시뮬레이터 (M6).
 *
 * UI/스토어를 거치지 않고 engine 함수만으로 여러 해를 자동 플레이해,
 * 서로 다른 사장 성향(policy) 이 몇 년이나 버티는지, 자금/평판이 어떻게
 * 흘러가는지 분포를 뽑는다.
 *
 * 실행: npm run simulate  (내부적으로 `tsx scripts/simulate.ts`)
 *
 * 단순화한 부분 (의도적 스코프 축소):
 *  - 협상은 offerRaise 카드만 사용한다 (bonus/promotion/pressure/empathy/delay
 *    는 "카드 활용 스킬" 영역이라 제외 — 핵심 수치 루프만 검증).
 *  - 채용 후보 중 하나만 고른다는 전제로, 정책별로 항상 같은 유형을 뽑는다.
 */
import { applyEvaluation, selfPerceivedGrade } from '../src/engine/evaluation';
import { applyEquityRumor } from '../src/engine/finance';
import { playRound, settleNegotiation, startNegotiation } from '../src/engine/negotiation';
import {
  applyOverload,
  generateCandidates,
  resolveInstantResignation,
  resolveRetentionAction,
  rollResignationEvents,
  type HiringCandidateType,
  type RetentionActionType,
} from '../src/engine/retention';
import { advanceToNextYear, checkGameOver, closeYear } from '../src/engine/yearEnd';
import { createInitialGameState } from '../src/store/initialState';
import type { EvaluationGrade } from '../src/types/employee';
import type { GameOverReason, GameState } from '../src/types/game';
import { createRng, type Rng } from '../src/utils/rng';

const YEARS = 5;
const RUNS_PER_POLICY = 300;

// ─────────────────────────────────────────────────────────
// 정책 (사장 성향)
// ─────────────────────────────────────────────────────────

interface Policy {
  name: string;
  /** 등급 부여: 자기 인식 대비 몇 단계 낮게(-)/높게(+) 줄지. */
  gradeOffset: number;
  /** 협상 시작 제시율(%) 과, 라운드가 진행될 때 직전 역제안에 얼마나 맞춰줄지. */
  openingOffer: number;
  offerCeiling: number;
  retentionAction: RetentionActionType;
  retentionRaise: number;
  hiringChoice: HiringCandidateType | 'skip';
}

const POLICIES: readonly Policy[] = [
  {
    name: '짠돌이',
    gradeOffset: -1,
    openingOffer: 2,
    offerCeiling: 8,
    retentionAction: 'ignore',
    retentionRaise: 0,
    hiringChoice: 'newcomer',
  },
  {
    name: '무난이',
    gradeOffset: 0,
    openingOffer: 5,
    offerCeiling: 15,
    retentionAction: 'persuade',
    retentionRaise: 0,
    hiringChoice: 'newcomer',
  },
  {
    name: '통큰사장',
    gradeOffset: 1,
    openingOffer: 10,
    offerCeiling: 25,
    retentionAction: 'counterOffer',
    retentionRaise: 20,
    hiringChoice: 'experienced',
  },
];

const GRADE_ORDER: readonly EvaluationGrade[] = ['D', 'C', 'B', 'A', 'S'];

function offsetGrade(base: EvaluationGrade, offset: number): EvaluationGrade {
  const idx = GRADE_ORDER.indexOf(base);
  const clamped = Math.max(0, Math.min(GRADE_ORDER.length - 1, idx + offset));
  return GRADE_ORDER[clamped]!;
}

// ─────────────────────────────────────────────────────────
// 한 해 진행
// ─────────────────────────────────────────────────────────

function runEvaluationPhase(state: GameState, policy: Policy, rng: Rng): GameState {
  let employees = state.employees;
  const grades: Record<string, EvaluationGrade> = {};

  for (const employee of employees) {
    if (employee.status !== 'active') continue;
    const grade = offsetGrade(selfPerceivedGrade(employee), policy.gradeOffset);
    const outcome = applyEvaluation(employee, grade, rng);
    employees = employees.map((e) => (e.id === employee.id ? outcome.employee : e));
    grades[employee.id] = grade;
  }

  return { ...state, employees, yearProgress: { ...state.yearProgress, grades } };
}

function runNegotiationPhase(state: GameState, policy: Policy, rng: Rng): GameState {
  let employees = state.employees;
  const settledRaises: Record<string, number> = {};
  const failedNegotiationIds: string[] = [];

  for (const original of employees) {
    if (original.status !== 'active') continue;

    let employee = employees.find((e) => e.id === original.id)!;
    let session = startNegotiation(employee, rng);
    let lastCounter = policy.openingOffer;

    while (!session.settled) {
      const offer = Math.min(lastCounter, policy.offerCeiling);
      const { session: next, employee: updated, result } = playRound(
        session,
        employee,
        { type: 'offerRaise', value: offer },
        rng,
      );
      session = next;
      employee = updated;
      if (result.counterRaise !== undefined) lastCounter = result.counterRaise;
    }

    const finalEmployee = settleNegotiation(session, employee);
    employees = employees.map((e) => (e.id === finalEmployee.id ? finalEmployee : e));

    if (session.outcome === 'accepted' && session.agreedRaise !== undefined) {
      settledRaises[finalEmployee.id] = session.agreedRaise;
    } else {
      failedNegotiationIds.push(finalEmployee.id);
    }
  }

  return { ...state, employees, yearProgress: { ...state.yearProgress, settledRaises, failedNegotiationIds } };
}

function runSalaryPhase(state: GameState, rng: Rng): GameState {
  const raises: Record<string, number> = {};
  for (const e of state.employees) {
    if (e.status !== 'active') continue;
    raises[e.id] = state.yearProgress.settledRaises[e.id] ?? 0;
  }
  const employees = applyEquityRumor(state.employees, raises, rng);
  return { ...state, employees };
}

function runRetentionPhase(state: GameState, policy: Policy, rng: Rng): GameState {
  let employees = state.employees;
  let resignedIds: string[] = [];

  const events = rollResignationEvents(employees, state.company, rng);
  for (const event of events) {
    const employee = employees.find((e) => e.id === event.employeeId);
    if (!employee || employee.status !== 'active') continue;

    if (event.kind === 'resignation') {
      const resigned = resolveInstantResignation(employee);
      employees = applyOverload(
        employees.map((e) => (e.id === employee.id ? resigned : e)),
        1,
      );
      resignedIds.push(employee.id);
      continue;
    }

    const outcome = resolveRetentionAction(
      employee,
      event.quitRisk,
      policy.retentionAction,
      policy.retentionRaise,
      rng,
    );
    employees = employees.map((e) => (e.id === employee.id ? outcome.employee : e));
    if (!outcome.stayed) {
      employees = applyOverload(employees, 1);
      resignedIds.push(employee.id);
    }
  }

  // 결원만큼 채용
  for (const id of resignedIds) {
    if (policy.hiringChoice === 'skip') continue;
    const departed = employees.find((e) => e.id === id);
    const role = departed?.role ?? '신입';
    const candidates = generateCandidates(role, rng);
    const hired = policy.hiringChoice === 'newcomer' ? candidates.newcomer : candidates.experienced;
    employees = [...employees, hired.employee];
  }

  return {
    ...state,
    employees,
    yearProgress: { ...state.yearProgress, resignedIds },
  };
}

interface YearRecord {
  year: number;
  cash: number;
  reputation: number;
  headcount: number;
  netProfit: number;
  turnoverRate: number;
}

interface GameResult {
  policy: string;
  seed: number;
  endedReason: GameOverReason;
  survivedYears: number;
  yearly: YearRecord[];
}

function runOneGame(policy: Policy, seed: number): GameResult {
  let state = createInitialGameState(seed);
  const rng = createRng(state.rngSeed);
  const yearly: YearRecord[] = [];
  let endedReason: GameOverReason = null;

  for (let year = 1; year <= YEARS; year += 1) {
    state = runEvaluationPhase(state, policy, rng);
    state = runNegotiationPhase(state, policy, rng);
    state = runSalaryPhase(state, rng);
    state = runRetentionPhase(state, policy, rng);

    const report = closeYear(state, rng);
    state = advanceToNextYear(state, rng);

    yearly.push({
      year,
      cash: state.company.cash,
      reputation: state.company.reputation,
      headcount: state.employees.filter((e) => e.status === 'active').length,
      netProfit: report.finance.netProfit,
      turnoverRate: report.turnoverRate,
    });

    endedReason = checkGameOver(state);
    if (endedReason) break;
  }

  return { policy: policy.name, seed, endedReason, survivedYears: yearly.length, yearly };
}

// ─────────────────────────────────────────────────────────
// 통계
// ─────────────────────────────────────────────────────────

function mean(values: readonly number[]): number {
  return values.length > 0 ? values.reduce((s, v) => s + v, 0) / values.length : 0;
}

function median(values: readonly number[]): number {
  if (values.length === 0) return 0;
  const sorted = [...values].sort((a, b) => a - b);
  const mid = Math.floor(sorted.length / 2);
  return sorted.length % 2 === 0 ? (sorted[mid - 1]! + sorted[mid]!) / 2 : sorted[mid]!;
}

function fmt(n: number): string {
  return Math.round(n).toLocaleString('ko-KR');
}

function summarizePolicy(policy: Policy): void {
  const results: GameResult[] = [];
  for (let i = 0; i < RUNS_PER_POLICY; i += 1) {
    results.push(runOneGame(policy, i * 7919 + 1)); // 소수 간격으로 시드 분산
  }

  const survivedFull = results.filter((r) => r.endedReason === null);
  const survivalRate = (survivedFull.length / results.length) * 100;

  const reasonCounts = new Map<string, number>();
  for (const r of results) {
    if (r.endedReason) reasonCounts.set(r.endedReason, (reasonCounts.get(r.endedReason) ?? 0) + 1);
  }

  const survivedYearsList = results.map((r) => r.survivedYears);
  const finalCashList = results.map((r) => r.yearly.at(-1)?.cash ?? 0);
  const finalReputationList = results.map((r) => r.yearly.at(-1)?.reputation ?? 0);
  const finalHeadcountList = results.map((r) => r.yearly.at(-1)?.headcount ?? 0);

  console.log(`\n=== ${policy.name} (등급 ${policy.gradeOffset >= 0 ? '+' : ''}${policy.gradeOffset}, 시작제시 ${policy.openingOffer}%, 퇴사방어: ${policy.retentionAction}) ===`);
  console.log(`${YEARS}년 완주율: ${survivalRate.toFixed(1)}% (${survivedFull.length}/${results.length})`);
  console.log(`평균 생존 연차: ${mean(survivedYearsList).toFixed(2)}년`);
  console.log(
    `게임오버 사유: ${
      [...reasonCounts.entries()].map(([reason, count]) => `${reason} ${count}건`).join(', ') || '없음'
    }`,
  );
  console.log(
    `${YEARS}년차(또는 종료 시점) 자금 — 평균 ${fmt(mean(finalCashList))}만원 / 중앙값 ${fmt(median(finalCashList))}만원 / 최소 ${fmt(Math.min(...finalCashList))}만원 / 최대 ${fmt(Math.max(...finalCashList))}만원`,
  );
  console.log(`평판 — 평균 ${mean(finalReputationList).toFixed(1)} / 최소 ${Math.min(...finalReputationList).toFixed(1)} / 최대 ${Math.max(...finalReputationList).toFixed(1)}`);
  console.log(`재직 인원 — 평균 ${mean(finalHeadcountList).toFixed(1)}명 / 최소 ${Math.min(...finalHeadcountList)}명`);

  // 연차별 평균 자금 추이 (구조적 적자가 어느 시점에 위험해지는지 보기 위함)
  const byYear: string[] = [];
  for (let y = 1; y <= YEARS; y += 1) {
    const cashAtYear = results
      .filter((r) => r.yearly.length >= y)
      .map((r) => r.yearly[y - 1]!.cash);
    if (cashAtYear.length === 0) continue;
    byYear.push(`${y}년차 평균자금 ${fmt(mean(cashAtYear))}만원(생존 ${cashAtYear.length}건)`);
  }
  console.log(byYear.join(' | '));
}

console.log(`밸런싱 시뮬레이션 — 정책 ${POLICIES.length}종 × 시드 ${RUNS_PER_POLICY}개 × ${YEARS}년`);
for (const policy of POLICIES) {
  summarizePolicy(policy);
}
