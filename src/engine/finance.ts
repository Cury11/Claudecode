/**
 * 재무 계산.
 *
 * 규칙(기획): 매출 = Σ(skill × performance 계수). 퇴사자가 생기면 남은 직원의
 * 부하가 늘어 performance 가 떨어지고, 그것이 다시 매출을 깎는다 (연쇄 퇴사
 * 메커니즘 — RETENTION.OVERLOAD_* 적용은 M5).
 *
 * 인상률 적용 시점: "다음 해부터 반영"이 확정된 설계다(DEVELOPMENT_PLAN M4).
 * 즉 이 파일의 계산은 두 가지 다른 용도로 쓰인다.
 *  - `calcFinanceReport(company, employees)` 를 **현재** employees 로 부르면
 *    "이번 해" 결산(연말정산, M5)이 된다 — salary 가 아직 안 올랐으니까.
 *  - 연봉책정(M4)의 "예산 검증"은 실제 salary 를 건드리지 않고, `projectedSalary`
 *    로 계산한 가상의 다음 해 연봉을 가진 employees 사본을 만들어 같은 함수에
 *    통과시킨 결과를 미리보기로 보여준다. 진짜 salary 반영은 M5 의 연도 전환에서.
 */
import { EQUITY, FINANCE } from '../data/constants';
import { deriveVisibleMood } from './evaluation';
import type { Employee } from '../types/employee';
import type { CompanyState } from '../types/game';
import type { Rng } from '../utils/rng';
import { clampStat } from '../utils/math';

export interface FinanceReport {
  revenue: number;
  /** 부대비용 포함 총 인건비. */
  laborCost: number;
  fixedCost: number;
  netProfit: number;
  /** 결산 후 자금. */
  endingCash: number;
}

const active = (employees: readonly Employee[]): Employee[] =>
  employees.filter((e) => e.status === 'active');

/** 재직 직원 기준 연 매출. */
export function calcRevenue(employees: readonly Employee[]): number {
  const contribution = active(employees).reduce(
    (sum, e) => sum + e.skill * e.performance * FINANCE.REVENUE_PER_POINT,
    0,
  );
  return contribution + FINANCE.BASE_REVENUE;
}

/** 부대비용을 포함한 총 인건비. 전달받은 employees 의 salary 를 그대로 합산한다. */
export function calcLaborCost(employees: readonly Employee[]): number {
  const totalSalary = active(employees).reduce((sum, e) => sum + e.salary, 0);
  return totalSalary * FINANCE.LABOR_COST_MULTIPLIER;
}

/** 한 해 결산. employees 에 들어있는 salary 기준으로 인건비를 계산한다. */
export function calcFinanceReport(
  company: CompanyState,
  employees: readonly Employee[],
): FinanceReport {
  const revenue = calcRevenue(employees);
  const laborCost = calcLaborCost(employees);
  const fixedCost = FINANCE.FIXED_COST_PER_YEAR;
  const netProfit = revenue - laborCost - fixedCost;
  return { revenue, laborCost, fixedCost, netProfit, endingCash: company.cash + netProfit };
}

/** 인상률(%) 을 적용했을 때의 연봉. 만원 단위 정수로 반올림한다. */
export function projectedSalary(employee: Employee, raisePercent: number): number {
  return Math.round(employee.salary * (1 + raisePercent / 100));
}

/**
 * 형평성 소문 이벤트.
 *
 * 확정된 인상률이 재직 전체 평균(협상 결렬로 0% 인 직원 포함) 대비 얼마나
 * 높거나 낮은지가 매년 확률적으로("소문") 퍼진다. 이 소문을 들은 직원은
 * 격차만큼 만족도가 변하고, observer 유형은 그 반응이 더 크다.
 *
 * 개별 직원마다 독립적으로 "이번에 소문을 들었는가"를 굴린다 — 회사 전체가
 * 한 번에 알거나 모르거나 하는 스위치가 아니라, 누구는 듣고 누구는 못 듣는
 * 쪽이 더 자연스럽고 매년 다른 사람이 반응하게 만든다.
 */
export function applyEquityRumor(
  employees: readonly Employee[],
  raises: Record<string, number>,
  rng: Rng,
): Employee[] {
  const activeIds = new Set(active(employees).map((e) => e.id));
  const raiseValues = [...activeIds].map((id) => raises[id] ?? 0);
  const averageRaise =
    raiseValues.length > 0 ? raiseValues.reduce((sum, r) => sum + r, 0) / raiseValues.length : 0;

  return employees.map((employee) => {
    if (!activeIds.has(employee.id)) return employee;
    if (!rng.chance(EQUITY.RUMOR_CHANCE)) return employee;

    const gap = (raises[employee.id] ?? 0) - averageRaise;
    const sensitivity = employee.personality === 'observer' ? EQUITY.OBSERVER_SENSITIVITY : 1;
    const satisfaction = clampStat(employee.satisfaction + gap * EQUITY.SATISFACTION_PER_GAP * sensitivity);
    const visibleMood = deriveVisibleMood(satisfaction, rng);

    return { ...employee, satisfaction, visibleMood };
  });
}
