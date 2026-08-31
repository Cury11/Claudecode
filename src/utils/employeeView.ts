import type { Employee, PublicEmployeeView } from '../types/employee';

/**
 * 숨김 스탯을 제거하고 UI 로 넘길 공개 뷰를 만든다.
 * UI 컴포넌트에는 항상 이 함수를 통과한 값만 전달할 것 (디버그 패널 제외).
 */
export function toPublicView(employee: Employee): PublicEmployeeView {
  const {
    id,
    name,
    role,
    intro,
    tenure,
    salary,
    status,
    performance,
    skill,
    visibleMood,
    lastGrade,
    lastRaiseRate,
  } = employee;

  return {
    id,
    name,
    role,
    intro,
    tenure,
    salary,
    status,
    performance,
    skill,
    visibleMood,
    lastGrade,
    lastRaiseRate,
  };
}

export function toPublicViews(employees: readonly Employee[]): PublicEmployeeView[] {
  return employees.map(toPublicView);
}
