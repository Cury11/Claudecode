import { useMemo } from 'react';

import { FINANCE } from '../data/constants';
import { calcLaborCost, calcRevenue } from '../engine/finance';
import { useGameStore } from '../store/gameStore';
import type { EmployeeRole } from '../types/employee';
import { applyRaise } from '../utils/math';

export interface SalaryPreviewRow {
  id: string;
  name: string;
  role: EmployeeRole;
  currentSalary: number;
  raisePercent: number;
  nextSalary: number;
  failed: boolean;
}

export interface SalaryPreview {
  rows: SalaryPreviewRow[];
  currentLaborCost: number;
  projectedLaborCost: number;
  revenue: number;
  projectedDeficit: boolean;
}

const EMPTY: SalaryPreview = {
  rows: [],
  currentLaborCost: 0,
  projectedLaborCost: 0,
  revenue: 0,
  projectedDeficit: false,
};

/**
 * 연봉책정 페이즈용 예산 미리보기.
 *
 * `game.employees` (숨김 스탯 포함) 는 이 훅 안에서만 읽힌다 — 반환값에는
 * 공개 필드만 남는다. 실제 salary 갱신은 아직 하지 않는다(다음 해부터 반영).
 */
export function useSalaryPreview(): SalaryPreview {
  const game = useGameStore((s) => s.game);

  return useMemo(() => {
    if (!game) return EMPTY;
    const activeEmployees = game.employees.filter((e) => e.status === 'active');

    const rows: SalaryPreviewRow[] = activeEmployees.map((e) => {
      const raisePercent = game.yearProgress.settledRaises[e.id] ?? 0;
      return {
        id: e.id,
        name: e.name,
        role: e.role,
        currentSalary: e.salary,
        raisePercent,
        nextSalary: applyRaise(e.salary, raisePercent),
        failed: game.yearProgress.failedNegotiationIds.includes(e.id),
      };
    });

    const projectedEmployees = activeEmployees.map((e) => ({
      ...e,
      salary: applyRaise(e.salary, game.yearProgress.settledRaises[e.id] ?? 0),
    }));

    const currentLaborCost = calcLaborCost(activeEmployees);
    const projectedLaborCost = calcLaborCost(projectedEmployees);
    const revenue = calcRevenue(activeEmployees);
    const projectedDeficit = projectedLaborCost + FINANCE.FIXED_COST_PER_YEAR > revenue;

    return { rows, currentLaborCost, projectedLaborCost, revenue, projectedDeficit };
  }, [game]);
}
