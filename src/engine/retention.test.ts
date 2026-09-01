import { describe, expect, it } from 'vitest';

import { RETENTION } from '../data/constants';
import { createInitialEmployees } from '../data/employees';
import type { Employee } from '../types/employee';
import type { CompanyState } from '../types/game';
import { createRng } from '../utils/rng';
import {
  applyOverload,
  deriveQuitRisk,
  generateCandidates,
  resolveInstantResignation,
  resolveRetentionAction,
  rollResignationEvents,
} from './retention';

const employees = (): Employee[] => createInitialEmployees();

const company = (overrides: Partial<CompanyState> = {}): CompanyState => ({
  year: 1,
  cash: 30_000,
  revenue: 55_000,
  reputation: 0,
  ...overrides,
});

describe('deriveQuitRisk', () => {
  it('만족도·신뢰가 낮을수록 퇴사위험이 높다', () => {
    const e = employees()[0]!;
    const happy = deriveQuitRisk({ ...e, satisfaction: 90, trust: 90 }, company());
    const miserable = deriveQuitRisk({ ...e, satisfaction: 10, trust: 10 }, company());
    expect(miserable).toBeGreaterThan(happy);
  });

  it('시장가치가 연봉보다 훨씬 높으면 퇴사위험이 오른다', () => {
    const e = employees()[0]!;
    const underpaid = deriveQuitRisk({ ...e, salary: 3000, marketValue: 6000 }, company());
    const fair = deriveQuitRisk({ ...e, salary: 3000, marketValue: 3000 }, company());
    expect(underpaid).toBeGreaterThan(fair);
  });

  it('평판이 좋을수록(화이트) 퇴사위험이 낮다', () => {
    const e = employees()[0]!;
    const whiteCompany = deriveQuitRisk(e, company({ reputation: 80 }));
    const blackCompany = deriveQuitRisk(e, company({ reputation: -80 }));
    expect(whiteCompany).toBeLessThan(blackCompany);
  });

  it('0~100 범위를 벗어나지 않는다', () => {
    const e = employees()[0]!;
    const extreme = deriveQuitRisk(
      { ...e, satisfaction: 0, trust: 0, salary: 1000, marketValue: 100_000 },
      company({ reputation: -100 }),
    );
    expect(extreme).toBeLessThanOrEqual(100);
    expect(extreme).toBeGreaterThanOrEqual(0);
  });
});

describe('rollResignationEvents', () => {
  it('퇴사위험이 임계치 미만이면 이벤트가 없다', () => {
    const e = { ...employees()[0]!, satisfaction: 95, trust: 95, salary: 6000, marketValue: 6000 };
    expect(deriveQuitRisk(e, company())).toBeLessThan(RETENTION.RESIGN_EVENT_THRESHOLD);
    expect(rollResignationEvents([e], company(), createRng(1))).toEqual([]);
  });

  it('임계치를 넘으면 meetingRequest, 즉시결렬 임계치를 넘으면 resignation', () => {
    const base = employees()[0]!;
    const moderate = { ...base, id: 'e-moderate', satisfaction: 30, trust: 30, salary: 3000, marketValue: 4200 };
    const severe = { ...base, id: 'e-severe', satisfaction: 5, trust: 5, salary: 2000, marketValue: 10_000 };

    const moderateRisk = deriveQuitRisk(moderate, company());
    const severeRisk = deriveQuitRisk(severe, company());
    expect(moderateRisk).toBeGreaterThanOrEqual(RETENTION.RESIGN_EVENT_THRESHOLD);
    expect(moderateRisk).toBeLessThan(RETENTION.RESIGN_INSTANT_THRESHOLD);
    expect(severeRisk).toBeGreaterThanOrEqual(RETENTION.RESIGN_INSTANT_THRESHOLD);

    const events = rollResignationEvents([moderate, severe], company(), createRng(1));
    const moderateEvent = events.find((ev) => ev.employeeId === moderate.id)!;
    const severeEvent = events.find((ev) => ev.employeeId === severe.id)!;
    expect(moderateEvent.kind).toBe('meetingRequest');
    expect(severeEvent.kind).toBe('resignation');
  });

  it('퇴사자(resigned)는 이벤트 대상에서 제외된다', () => {
    const e = { ...employees()[0]!, status: 'resigned' as const, satisfaction: 0, trust: 0 };
    expect(rollResignationEvents([e], company(), createRng(1))).toEqual([]);
  });
});

describe('resolveRetentionAction', () => {
  it('counterOffer: 필요 인상률 이상을 제시하면 확정적으로 잔류한다', () => {
    const e = { ...employees()[0]!, expectedRaise: 8, satisfaction: 40, trust: 40 };
    const quitRisk = 90; // 임계치(60) + 30 만큼 초과
    const outcome = resolveRetentionAction(e, quitRisk, 'counterOffer', 50, createRng(1));
    expect(outcome.stayed).toBe(true);
    expect(outcome.employee.status).toBe('active');
    expect(outcome.employee.salary).toBeGreaterThan(e.salary);
  });

  it('counterOffer: 0% 제시는 방치와 동일한 효과만 낸다 (급여 변화 없음)', () => {
    const e = { ...employees()[0]!, expectedRaise: 8 };
    const quitRisk = 70;
    const outcome = resolveRetentionAction(e, quitRisk, 'counterOffer', 0, createRng(1));
    expect(outcome.employee.salary).toBe(e.salary);
  });

  it('persuade: 신뢰가 높을수록 잔류 확률이 오른다', () => {
    const lowTrust = { ...employees()[0]!, trust: 10 };
    const highTrust = { ...employees()[0]!, trust: 90 };
    const quitRisk = 90;

    let lowStays = 0;
    let highStays = 0;
    const trials = 60;
    for (let seed = 0; seed < trials; seed += 1) {
      if (resolveRetentionAction(lowTrust, quitRisk, 'persuade', 0, createRng(seed)).stayed) lowStays += 1;
      if (resolveRetentionAction(highTrust, quitRisk, 'persuade', 0, createRng(seed)).stayed) highStays += 1;
    }
    expect(highStays).toBeGreaterThan(lowStays);
  });

  it('ignore: quitRisk 가 임계치에 딱 걸리면 항상 잔류한다 (baseChance 0)', () => {
    const e = employees()[0]!;
    const outcome = resolveRetentionAction(e, RETENTION.RESIGN_EVENT_THRESHOLD, 'ignore', 0, createRng(1));
    expect(outcome.stayed).toBe(true);
  });

  it('퇴사가 확정되면 status 가 resigned 로 바뀐다', () => {
    const e = employees()[0]!;
    let sawResignation = false;
    for (let seed = 0; seed < 50; seed += 1) {
      const outcome = resolveRetentionAction(e, 100, 'ignore', 0, createRng(seed));
      if (!outcome.stayed) {
        expect(outcome.employee.status).toBe('resigned');
        sawResignation = true;
        break;
      }
    }
    expect(sawResignation).toBe(true);
  });
});

describe('resolveInstantResignation', () => {
  it('무조건 퇴사 처리한다', () => {
    const e = employees()[0]!;
    expect(resolveInstantResignation(e).status).toBe('resigned');
  });
});

describe('applyOverload', () => {
  it('재직 중인 직원에게만 부하 페널티를 준다', () => {
    const active = { ...employees()[0]!, performance: 80, satisfaction: 80 };
    const resigned = { ...employees()[1]!, status: 'resigned' as const, performance: 80, satisfaction: 80 };
    const [updatedActive, updatedResigned] = applyOverload([active, resigned], 1);
    expect(updatedActive!.performance).toBeLessThan(80);
    expect(updatedResigned!.performance).toBe(80);
  });

  it('퇴사자 수만큼 페널티가 누적된다', () => {
    const e = { ...employees()[0]!, performance: 80, satisfaction: 80 };
    const oneResignation = applyOverload([e], 1)[0]!;
    const twoResignations = applyOverload([e], 2)[0]!;
    expect(80 - twoResignations.performance).toBeGreaterThan(80 - oneResignation.performance);
  });

  it('퇴사자가 0명이면 변화가 없다', () => {
    const e = { ...employees()[0]!, performance: 80 };
    expect(applyOverload([e], 0)[0]!.performance).toBe(80);
  });

  it('0~100 범위를 벗어나지 않는다', () => {
    const e = { ...employees()[0]!, performance: 5, satisfaction: 5 };
    const updated = applyOverload([e], 10)[0]!;
    expect(updated.performance).toBeGreaterThanOrEqual(0);
    expect(updated.satisfaction).toBeGreaterThanOrEqual(0);
  });
});

describe('generateCandidates', () => {
  it('신입은 경력직보다 싸고 스탯이 낮다', () => {
    const { newcomer, experienced } = generateCandidates('개발', createRng(1));
    expect(newcomer.employee.salary).toBeLessThan(experienced.employee.salary);
    expect(newcomer.employee.skill).toBeLessThan(experienced.employee.skill);
  });

  it('요청한 직무로 생성된다', () => {
    const { newcomer, experienced } = generateCandidates('디자인', createRng(1));
    expect(newcomer.employee.role).toBe('디자인');
    expect(experienced.employee.role).toBe('디자인');
  });

  it('두 후보의 id 가 서로 다르고, 신규 직원은 0년차로 시작한다', () => {
    const { newcomer, experienced } = generateCandidates('영업', createRng(1));
    expect(newcomer.employee.id).not.toBe(experienced.employee.id);
    expect(newcomer.employee.tenure).toBe(0);
    expect(experienced.employee.tenure).toBe(0);
    expect(newcomer.employee.lastGrade).toBeNull();
  });
});
