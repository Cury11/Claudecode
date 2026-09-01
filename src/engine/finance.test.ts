import { describe, expect, it } from 'vitest';

import { EQUITY, FINANCE } from '../data/constants';
import { createInitialEmployees } from '../data/employees';
import type { Employee } from '../types/employee';
import type { CompanyState } from '../types/game';
import { createRng } from '../utils/rng';
import { applyEquityRumor, calcFinanceReport, calcLaborCost, calcRevenue, projectedSalary } from './finance';

const employees = (): Employee[] => createInitialEmployees();

const company = (overrides: Partial<CompanyState> = {}): CompanyState => ({
  year: 1,
  cash: 30_000,
  revenue: 55_000,
  reputation: 0,
  ...overrides,
});

describe('calcRevenue', () => {
  it('BASE_REVENUE 만 있으면 직원이 없어도 0 이 아니다', () => {
    expect(calcRevenue([])).toBe(FINANCE.BASE_REVENUE);
  });

  it('퇴사자는 매출 계산에서 제외된다', () => {
    const all = employees();
    const withResigned = all.map((e, i) => (i === 0 ? { ...e, status: 'resigned' as const } : e));
    expect(calcRevenue(withResigned)).toBeLessThan(calcRevenue(all));
  });

  it('skill × performance 에 비례한다', () => {
    const e = employees()[0]!;
    const low = calcRevenue([{ ...e, performance: 10 }]);
    const high = calcRevenue([{ ...e, performance: 90 }]);
    expect(high).toBeGreaterThan(low);
  });
});

describe('calcLaborCost', () => {
  it('부대비용 배율이 곱해진다', () => {
    const e = employees()[0]!;
    const cost = calcLaborCost([{ ...e, salary: 1000 }]);
    expect(cost).toBe(1000 * FINANCE.LABOR_COST_MULTIPLIER);
  });

  it('퇴사자는 인건비 계산에서 제외된다', () => {
    const e = employees()[0]!;
    const active = calcLaborCost([e]);
    const resigned = calcLaborCost([{ ...e, status: 'resigned' }]);
    expect(resigned).toBe(0);
    expect(active).toBeGreaterThan(0);
  });
});

describe('calcFinanceReport', () => {
  it('순이익 = 매출 − 인건비 − 고정비, 결산 후 자금 = 기존 자금 + 순이익', () => {
    const c = company({ cash: 10_000 });
    const emps = employees();
    const report = calcFinanceReport(c, emps);
    expect(report.revenue).toBe(calcRevenue(emps));
    expect(report.laborCost).toBe(calcLaborCost(emps));
    expect(report.fixedCost).toBe(FINANCE.FIXED_COST_PER_YEAR);
    expect(report.netProfit).toBeCloseTo(report.revenue - report.laborCost - report.fixedCost);
    expect(report.endingCash).toBeCloseTo(c.cash + report.netProfit);
  });
});

describe('projectedSalary', () => {
  it('인상률만큼 연봉을 올리고 정수로 반올림한다', () => {
    const e = { ...employees()[0]!, salary: 5000 };
    expect(projectedSalary(e, 10)).toBe(5500);
    expect(projectedSalary(e, 0)).toBe(5000);
  });

  it('반올림 결과가 정수다', () => {
    const e = { ...employees()[0]!, salary: 3333 };
    const result = projectedSalary(e, 7.7);
    expect(Number.isInteger(result)).toBe(true);
  });
});

describe('applyEquityRumor', () => {
  it('평균보다 많이 받은 직원은 소문을 들으면 만족도가 오른다', () => {
    const e = { ...employees().find((x) => x.personality !== 'observer')!, satisfaction: 50 };
    const others = employees()
      .filter((x) => x.id !== e.id)
      .map((x) => ({ ...x, satisfaction: 50 }));
    const all = [e, ...others];
    const raises: Record<string, number> = Object.fromEntries(all.map((x) => [x.id, x.id === e.id ? 20 : 0]));

    // RUMOR_CHANCE(0.45) 이 항상 성공하도록 seed 를 여러 개 훑는다.
    let sawIncrease = false;
    for (let seed = 0; seed < 30; seed += 1) {
      const result = applyEquityRumor(all, raises, createRng(seed));
      const updated = result.find((x) => x.id === e.id)!;
      if (updated.satisfaction > 50) {
        sawIncrease = true;
        break;
      }
    }
    expect(sawIncrease).toBe(true);
  });

  it('평균보다 적게 받은 직원은 소문을 들으면 만족도가 내려간다', () => {
    const e = { ...employees().find((x) => x.personality !== 'observer')!, satisfaction: 50 };
    const others = employees()
      .filter((x) => x.id !== e.id)
      .map((x) => ({ ...x, satisfaction: 50 }));
    const all = [e, ...others];
    const raises: Record<string, number> = Object.fromEntries(all.map((x) => [x.id, x.id === e.id ? 0 : 20]));

    let sawDecrease = false;
    for (let seed = 0; seed < 30; seed += 1) {
      const result = applyEquityRumor(all, raises, createRng(seed));
      const updated = result.find((x) => x.id === e.id)!;
      if (updated.satisfaction < 50) {
        sawDecrease = true;
        break;
      }
    }
    expect(sawDecrease).toBe(true);
  });

  it('결렬(raises 에 없음)은 0% 로 취급되어 평균 계산에 포함된다', () => {
    const emps = employees().slice(0, 2).map((e) => ({ ...e, satisfaction: 50 }));
    const [a, b] = emps as [Employee, Employee];
    // a 만 20% 인상, b 는 결렬(raises 에 아예 없음) → 평균은 10%, b 는 평균보다 낮다.
    const raises = { [a.id]: 20 };

    let sawBDecrease = false;
    for (let seed = 0; seed < 30; seed += 1) {
      const result = applyEquityRumor(emps, raises, createRng(seed));
      const updatedB = result.find((x) => x.id === b.id)!;
      if (updatedB.satisfaction < 50) {
        sawBDecrease = true;
        break;
      }
    }
    expect(sawBDecrease).toBe(true);
  });

  it('observer 는 같은 격차에도 더 크게 반응한다', () => {
    const base = employees()[0]!;
    const observerEmp = { ...base, id: 'obs', personality: 'observer' as const, satisfaction: 50 };
    const otherEmp = { ...base, id: 'other', personality: 'aggressive' as const, satisfaction: 50 };
    // 서로 다른 동료 집합(평균만 다르게)으로 각각 20%p 씩 뒤처지게 만든다.
    const observerGroup = [observerEmp, { ...base, id: 'peer1', satisfaction: 50 }];
    const otherGroup = [otherEmp, { ...base, id: 'peer2', satisfaction: 50 }];
    const raisesObs = { obs: 0, peer1: 20 };
    const raisesOther = { other: 0, peer2: 20 };

    // 두 그룹 모두 소문을 반드시 듣는 시드를 찾아 델타 크기를 비교한다.
    let observerDelta = 0;
    let otherDelta = 0;
    for (let seed = 0; seed < 50; seed += 1) {
      const rObs = applyEquityRumor(observerGroup, raisesObs, createRng(seed)).find((x) => x.id === 'obs')!;
      if (rObs.satisfaction !== 50) {
        observerDelta = Math.abs(rObs.satisfaction - 50);
        break;
      }
    }
    for (let seed = 0; seed < 50; seed += 1) {
      const rOther = applyEquityRumor(otherGroup, raisesOther, createRng(seed)).find((x) => x.id === 'other')!;
      if (rOther.satisfaction !== 50) {
        otherDelta = Math.abs(rOther.satisfaction - 50);
        break;
      }
    }
    expect(observerDelta).toBeGreaterThan(otherDelta);
    expect(observerDelta).toBeCloseTo(otherDelta * EQUITY.OBSERVER_SENSITIVITY, 0);
  });

  it('퇴사자는 소문의 영향을 받지 않는다', () => {
    const e = { ...employees()[0]!, status: 'resigned' as const, satisfaction: 50 };
    const raises = { [e.id]: 0 };
    for (let seed = 0; seed < 10; seed += 1) {
      const result = applyEquityRumor([e], raises, createRng(seed));
      expect(result[0]!.satisfaction).toBe(50);
    }
  });

  it('0~100 범위를 벗어나지 않는다 (clamp)', () => {
    const base = employees()[0]!;
    // e 는 만족도가 이미 최상단인데 동료보다 훨씬 많이 받아 격차가 크게 벌어진다.
    const e = { ...base, id: 'high', satisfaction: 98 };
    const peer = { ...base, id: 'low-peer', satisfaction: 2 };
    const raises = { high: 40, 'low-peer': 0 };
    let checkedAny = false;
    for (let seed = 0; seed < 20; seed += 1) {
      const result = applyEquityRumor([e, peer], raises, createRng(seed));
      const updatedE = result.find((x) => x.id === 'high')!;
      const updatedPeer = result.find((x) => x.id === 'low-peer')!;
      expect(updatedE.satisfaction).toBeLessThanOrEqual(100);
      expect(updatedPeer.satisfaction).toBeGreaterThanOrEqual(0);
      checkedAny = true;
    }
    expect(checkedAny).toBe(true);
  });
});
