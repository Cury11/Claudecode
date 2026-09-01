/**
 * 연말 정산 및 다음 해 이월.
 *
 * 인상률 적용 시점은 "다음 해부터"로 확정된 설계다(M4). 즉:
 *  - `closeYear` 는 **현재** employees(아직 안 오른 salary) 기준으로 "이번 해"
 *    결산을 만든다 — 실제 표시되는 재무 리포트.
 *  - `advanceToNextYear` 가 그 순간 비로소 settledRaises 를 salary 에 반영하고,
 *    다음 해 성과(performance)를 재산출하고, 연차를 넘긴다.
 */
import { FINANCE, PERFORMANCE, REPUTATION } from '../data/constants';
import { pickYearEndComment, type YearEndMood } from '../data/dialogues/yearEndDialogues';
import { calcFinanceReport, type FinanceReport } from './finance';
import type { GameOverReason, GameState, YearProgress } from '../types/game';
import type { Rng } from '../utils/rng';
import { applyRaise, clamp, clampStat } from '../utils/math';

export interface YearEndReport {
  year: number;
  finance: FinanceReport;
  /** 퇴사율 (%). */
  turnoverRate: number;
  averageSatisfaction: number;
  reputationDelta: number;
  resignedNames: string[];
  /** "올해 한마디" 플레이버 텍스트. */
  comment: string;
}

/**
 * 평균 인상률(결렬 포함) 대비 물가상승률, 퇴사자 수를 반영한 평판 변동.
 * rng 가 필요 없는 순수 계산이라 closeYear/advanceToNextYear 가 공유한다.
 */
function computeReputationDelta(yearProgress: YearProgress): number {
  const resignedThisYear = yearProgress.resignedIds.length;
  const negotiatedIds = new Set([
    ...Object.keys(yearProgress.settledRaises),
    ...yearProgress.failedNegotiationIds,
  ]);
  const raiseValues = [...negotiatedIds].map((id) => yearProgress.settledRaises[id] ?? 0);
  const averageRaise =
    raiseValues.length > 0 ? raiseValues.reduce((sum, r) => sum + r, 0) / raiseValues.length : 0;

  const inflationPenalty =
    averageRaise < REPUTATION.INFLATION_RATE
      ? (REPUTATION.INFLATION_RATE - averageRaise) * REPUTATION.PER_UNDER_INFLATION_POINT
      : 0;

  return REPUTATION.PER_RESIGNATION * resignedThisYear + inflationPenalty;
}

/** 한 해를 마감하고 리포트를 만든다. employees 의 salary 는 아직 이번 해 것 그대로다. */
export function closeYear(state: GameState, rng: Rng): YearEndReport {
  const { company, employees, yearProgress } = state;
  const finance = calcFinanceReport(company, employees);

  const activeEmployees = employees.filter((e) => e.status === 'active');
  const resignedThisYear = yearProgress.resignedIds.length;
  const totalThisCycle = activeEmployees.length + resignedThisYear;
  const turnoverRate = totalThisCycle > 0 ? (resignedThisYear / totalThisCycle) * 100 : 0;

  const averageSatisfaction =
    activeEmployees.length > 0
      ? activeEmployees.reduce((sum, e) => sum + e.satisfaction, 0) / activeEmployees.length
      : 0;

  const reputationDelta = computeReputationDelta(yearProgress);

  const resignedNames = yearProgress.resignedIds
    .map((id) => employees.find((e) => e.id === id)?.name)
    .filter((name): name is string => name !== undefined);

  const mood: YearEndMood =
    turnoverRate >= REPUTATION.HIGH_TURNOVER_THRESHOLD
      ? 'highTurnover'
      : finance.netProfit < 0
        ? 'loss'
        : finance.netProfit > 0
          ? 'profit'
          : 'stable';

  return {
    year: company.year,
    finance,
    turnoverRate,
    averageSatisfaction,
    reputationDelta,
    resignedNames,
    comment: pickYearEndComment(mood, rng).line,
  };
}

/** 리포트를 반영해 다음 해 상태로 넘긴다 (연차 +1, 인상률 반영, 성과 재산출 등). */
export function advanceToNextYear(state: GameState, rng: Rng): GameState {
  const finance = calcFinanceReport(state.company, state.employees);
  const reputationDelta = computeReputationDelta(state.yearProgress);

  const employees = state.employees.map((e) => {
    if (e.status !== 'active') return e;

    const raise = state.yearProgress.settledRaises[e.id] ?? 0;
    const performance = clampStat(
      e.skill * PERFORMANCE.SKILL_WEIGHT +
        e.satisfaction * PERFORMANCE.SATISFACTION_WEIGHT +
        rng.float(-PERFORMANCE.NOISE, PERFORMANCE.NOISE),
    );

    return {
      ...e,
      tenure: e.tenure + 1,
      salary: applyRaise(e.salary, raise),
      performance,
      lastGrade: state.yearProgress.grades[e.id] ?? e.lastGrade,
      lastRaiseRate: raise,
    };
  });

  return {
    ...state,
    rngSeed: rng.getState(),
    company: {
      year: state.company.year + 1,
      cash: finance.endingCash,
      revenue: finance.revenue,
      reputation: clamp(state.company.reputation + reputationDelta, REPUTATION.MIN, REPUTATION.MAX),
    },
    employees,
    phase: 'evaluation',
    yearProgress: { grades: {}, settledRaises: {}, failedNegotiationIds: [], resignedIds: [] },
  };
}

/** 게임오버 판정: 자금 고갈, 인원 부족, 또는 평판 붕괴. */
export function checkGameOver(state: GameState): GameOverReason {
  if (state.company.cash < FINANCE.BANKRUPT_CASH) return 'bankrupt';
  const activeCount = state.employees.filter((e) => e.status === 'active').length;
  if (activeCount < FINANCE.MIN_HEADCOUNT) return 'understaffed';
  if (state.company.reputation <= REPUTATION.MIN) return 'reputation';
  return null;
}
