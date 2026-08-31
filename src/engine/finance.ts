/**
 * 재무 계산. 구현 예정: M4.
 *
 * 규칙(기획): 매출 = Σ(skill × performance 계수). 퇴사자가 생기면 남은 직원의
 * 부하가 늘어 performance 가 떨어지고, 그것이 다시 매출을 깎는다.
 */
import type { Employee } from '../types/employee';
import type { CompanyState } from '../types/game';
import { notImplemented } from './notImplemented';

export interface FinanceReport {
  revenue: number;
  /** 부대비용 포함 총 인건비. */
  laborCost: number;
  fixedCost: number;
  netProfit: number;
  /** 결산 후 자금. */
  endingCash: number;
}

/** 재직 직원 기준 연 매출. */
export function calcRevenue(_employees: readonly Employee[]): number {
  return notImplemented('calcRevenue', 'M4');
}

/** 부대비용을 포함한 총 인건비. */
export function calcLaborCost(_employees: readonly Employee[]): number {
  return notImplemented('calcLaborCost', 'M4');
}

/** 한 해 결산. */
export function calcFinanceReport(
  _company: CompanyState,
  _employees: readonly Employee[],
): FinanceReport {
  return notImplemented('calcFinanceReport', 'M4');
}

/** 형평성 소문 이벤트: 동료 대비 인상률 격차를 만족도에 반영한다. */
export function applyEquityRumor(
  _employees: readonly Employee[],
  _raises: Record<string, number>,
  _rng: import('../utils/rng').Rng,
): Employee[] {
  return notImplemented('applyEquityRumor', 'M4');
}
