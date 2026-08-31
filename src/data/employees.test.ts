import { describe, expect, it } from 'vitest';

import { INITIAL_EMPLOYEES, createInitialEmployees } from './employees';
import type { EmployeeRole, Personality } from '../types/employee';

const count = <T extends string>(pick: (e: (typeof INITIAL_EMPLOYEES)[number]) => T) =>
  INITIAL_EMPLOYEES.reduce<Record<string, number>>((acc, e) => {
    const k = pick(e);
    acc[k] = (acc[k] ?? 0) + 1;
    return acc;
  }, {});

describe('INITIAL_EMPLOYEES', () => {
  it('직원은 10명이고 id 가 중복되지 않는다', () => {
    expect(INITIAL_EMPLOYEES).toHaveLength(10);
    expect(new Set(INITIAL_EMPLOYEES.map((e) => e.id)).size).toBe(10);
  });

  it('직무 분포가 기획대로다 (개발4/영업2/디자인1/경영지원2/신입1)', () => {
    expect(count<EmployeeRole>((e) => e.role)).toEqual({
      개발: 4,
      영업: 2,
      디자인: 1,
      경영지원: 2,
      신입: 1,
    });
  });

  it('성격 유형 4종이 모두 등장한다', () => {
    const byPersonality = count<Personality>((e) => e.personality);
    expect(Object.keys(byPersonality).sort()).toEqual([
      'accommodating',
      'aggressive',
      'bluffer',
      'observer',
    ]);
    // 한 유형에 쏠리지 않도록 (최대 3명).
    expect(Math.max(...Object.values(byPersonality))).toBeLessThanOrEqual(3);
  });

  it('연봉 2,800~6,500만원 / 근속 1~10년차 범위를 지킨다', () => {
    for (const e of INITIAL_EMPLOYEES) {
      expect(e.salary).toBeGreaterThanOrEqual(2800);
      expect(e.salary).toBeLessThanOrEqual(6500);
      expect(e.tenure).toBeGreaterThanOrEqual(1);
      expect(e.tenure).toBeLessThanOrEqual(10);
    }
    expect(Math.min(...INITIAL_EMPLOYEES.map((e) => e.salary))).toBe(2800);
    expect(Math.max(...INITIAL_EMPLOYEES.map((e) => e.salary))).toBe(6500);
  });

  it('0~100 스탯이 범위를 벗어나지 않는다', () => {
    for (const e of INITIAL_EMPLOYEES) {
      for (const v of [e.performance, e.skill, e.satisfaction, e.trust, e.quitRisk]) {
        expect(v).toBeGreaterThanOrEqual(0);
        expect(v).toBeLessThanOrEqual(100);
      }
    }
  });

  it('전략적 딜레마가 프리셋에 존재한다 (고성과·저연봉 / 저성과·고연봉)', () => {
    const avgSalary =
      INITIAL_EMPLOYEES.reduce((s, e) => s + e.salary, 0) / INITIAL_EMPLOYEES.length;

    // 고성과인데 시장가치보다 한참 낮게 받는 직원 = 잠재 퇴사위험
    const underpaidStar = INITIAL_EMPLOYEES.filter(
      (e) => e.performance >= 80 && e.marketValue / e.salary >= 1.15,
    );
    expect(underpaidStar.length).toBeGreaterThan(0);

    // 저성과인데 평균 이상 연봉 = 비용 부담
    const overpaid = INITIAL_EMPLOYEES.filter(
      (e) => e.performance <= 60 && e.salary > avgSalary,
    );
    expect(overpaid.length).toBeGreaterThan(0);
  });

  it('createInitialEmployees 는 상수 원본을 공유하지 않는다', () => {
    const a = createInitialEmployees();
    const first = a[0];
    expect(first).toBeDefined();
    if (!first) return;
    first.salary = 1;
    expect(INITIAL_EMPLOYEES[0]?.salary).not.toBe(1);
  });
});
