import { describe, expect, it } from 'vitest';

import { FINANCE, REPUTATION } from '../data/constants';
import { createInitialGameState } from '../store/initialState';
import type { GameState } from '../types/game';
import { createRng } from '../utils/rng';
import { advanceToNextYear, checkGameOver, closeYear } from './yearEnd';

const baseState = (): GameState => createInitialGameState(1);

describe('closeYear', () => {
  it('퇴사자가 없으면 퇴사율 0, 평판 변동은 인상률 부족분만 반영한다', () => {
    const state = baseState();
    const report = closeYear(state, createRng(1));
    expect(report.turnoverRate).toBe(0);
    expect(report.resignedNames).toEqual([]);
    // 아직 아무도 협상하지 않았으니 평균 인상률 0% < 물가상승률 → 평판 하락.
    expect(report.reputationDelta).toBeLessThan(0);
  });

  it('퇴사자가 있으면 퇴사율과 명단에 반영된다', () => {
    const state = baseState();
    const resignedId = state.employees[0]!.id;
    const withResignation: GameState = {
      ...state,
      employees: state.employees.map((e) => (e.id === resignedId ? { ...e, status: 'resigned' } : e)),
      yearProgress: { ...state.yearProgress, resignedIds: [resignedId] },
    };
    const report = closeYear(withResignation, createRng(1));
    expect(report.turnoverRate).toBeCloseTo(10, 0); // 1/10 명
    expect(report.resignedNames).toContain(state.employees[0]!.name);
  });

  it('평균 인상률이 물가상승률 이상이면 인플레이션 패널티가 없다', () => {
    const state = baseState();
    const raises = Object.fromEntries(state.employees.map((e) => [e.id, 10]));
    const generous: GameState = { ...state, yearProgress: { ...state.yearProgress, settledRaises: raises } };
    const report = closeYear(generous, createRng(1));
    expect(report.reputationDelta).toBe(0);
  });

  it('퇴사율이 임계치를 넘으면 flavor 코멘트가 존재한다 (mood 분기 확인용 간접 테스트)', () => {
    const state = baseState();
    const resignedIds = state.employees.slice(0, 5).map((e) => e.id);
    const withMassResignation: GameState = {
      ...state,
      employees: state.employees.map((e) => (resignedIds.includes(e.id) ? { ...e, status: 'resigned' } : e)),
      yearProgress: { ...state.yearProgress, resignedIds },
    };
    const report = closeYear(withMassResignation, createRng(1));
    expect(report.turnoverRate).toBeGreaterThanOrEqual(REPUTATION.HIGH_TURNOVER_THRESHOLD);
    expect(report.comment.length).toBeGreaterThan(0);
  });
});

describe('advanceToNextYear', () => {
  it('연차가 1 오르고 페이즈가 evaluation 으로, yearProgress 가 초기화된다', () => {
    const state = baseState();
    const next = advanceToNextYear(state, createRng(1));
    expect(next.company.year).toBe(state.company.year + 1);
    expect(next.phase).toBe('evaluation');
    expect(next.yearProgress).toEqual({
      grades: {},
      settledRaises: {},
      failedNegotiationIds: [],
      resignedIds: [],
    });
  });

  it('합의된 인상률만큼 다음 해 연봉이 오른다', () => {
    const state = baseState();
    const target = state.employees[0]!;
    const withRaise: GameState = {
      ...state,
      yearProgress: { ...state.yearProgress, settledRaises: { [target.id]: 10 } },
    };
    const next = advanceToNextYear(withRaise, createRng(1));
    const updated = next.employees.find((e) => e.id === target.id)!;
    expect(updated.salary).toBe(Math.round(target.salary * 1.1));
  });

  it('결렬(인상 없음) 직원은 연봉이 그대로다', () => {
    const state = baseState();
    const target = state.employees[0]!;
    const next = advanceToNextYear(state, createRng(1));
    const updated = next.employees.find((e) => e.id === target.id)!;
    expect(updated.salary).toBe(target.salary);
  });

  it('재직 직원은 근속연수가 1 늘고, lastRaiseRate/lastGrade 가 갱신된다', () => {
    const state = baseState();
    const target = state.employees[0]!;
    const withProgress: GameState = {
      ...state,
      yearProgress: {
        ...state.yearProgress,
        grades: { [target.id]: 'A' },
        settledRaises: { [target.id]: 5 },
      },
    };
    const next = advanceToNextYear(withProgress, createRng(1));
    const updated = next.employees.find((e) => e.id === target.id)!;
    expect(updated.tenure).toBe(target.tenure + 1);
    expect(updated.lastGrade).toBe('A');
    expect(updated.lastRaiseRate).toBe(5);
  });

  it('퇴사자는 근속연수/연봉이 바뀌지 않는다', () => {
    const state = baseState();
    const target = state.employees[0]!;
    const withResignation: GameState = {
      ...state,
      employees: state.employees.map((e) => (e.id === target.id ? { ...e, status: 'resigned' } : e)),
    };
    const next = advanceToNextYear(withResignation, createRng(1));
    const updated = next.employees.find((e) => e.id === target.id)!;
    expect(updated.tenure).toBe(target.tenure);
    expect(updated.salary).toBe(target.salary);
  });

  it('다음 해 성과는 0~100 범위 안에 있다', () => {
    const state = baseState();
    const next = advanceToNextYear(state, createRng(1));
    for (const e of next.employees) {
      expect(e.performance).toBeGreaterThanOrEqual(0);
      expect(e.performance).toBeLessThanOrEqual(100);
    }
  });

  it('회사 자금이 정확히 순이익만큼 갱신된다', () => {
    const state = baseState();
    const report = closeYear(state, createRng(1));
    const next = advanceToNextYear(state, createRng(1));
    // 방향(흑자/적자)은 밸런싱 값에 따라 바뀔 수 있으니, 정확히 순이익만큼
    // 반영되는지만 확인한다 (calcFinanceReport 와 동일한 계산이어야 함).
    expect(next.company.cash).toBe(state.company.cash + report.finance.netProfit);
  });

  it('평판은 REPUTATION.MIN/MAX 범위를 벗어나지 않는다', () => {
    const state = baseState();
    const extremelyBlack: GameState = { ...state, company: { ...state.company, reputation: REPUTATION.MIN + 1 } };
    const next = advanceToNextYear(extremelyBlack, createRng(1));
    expect(next.company.reputation).toBeGreaterThanOrEqual(REPUTATION.MIN);
  });
});

describe('checkGameOver', () => {
  it('자금이 음수면 bankrupt', () => {
    const state = baseState();
    const broke: GameState = { ...state, company: { ...state.company, cash: -1 } };
    expect(checkGameOver(broke)).toBe('bankrupt');
  });

  it('자금이 정확히 0이면 파산이 아니다 (BANKRUPT_CASH 는 미만 기준)', () => {
    const state = baseState();
    const exact: GameState = { ...state, company: { ...state.company, cash: FINANCE.BANKRUPT_CASH } };
    expect(checkGameOver(exact)).toBeNull();
  });

  it('재직 인원이 최소 인원 미만이면 understaffed', () => {
    const state = baseState();
    const understaffed: GameState = {
      ...state,
      employees: state.employees.map((e, i) => (i < 7 ? { ...e, status: 'resigned' } : e)),
    };
    expect(checkGameOver(understaffed)).toBe('understaffed');
  });

  it('평판이 바닥(MIN)까지 떨어지면 reputation', () => {
    const state = baseState();
    const disgraced: GameState = { ...state, company: { ...state.company, reputation: REPUTATION.MIN } };
    expect(checkGameOver(disgraced)).toBe('reputation');
  });

  it('평판이 MIN 보다 1 높으면 아직 게임오버가 아니다', () => {
    const state = baseState();
    const almost: GameState = { ...state, company: { ...state.company, reputation: REPUTATION.MIN + 1 } };
    expect(checkGameOver(almost)).toBeNull();
  });

  it('둘 다 정상이면 null', () => {
    expect(checkGameOver(baseState())).toBeNull();
  });
});
