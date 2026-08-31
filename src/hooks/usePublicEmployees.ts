import { useMemo } from 'react';

import { useGameStore } from '../store/gameStore';
import type { PublicEmployeeView } from '../types/employee';
import { toPublicViews } from '../utils/employeeView';

/**
 * UI 가 쓰는 직원 목록. 숨김 스탯이 제거된 공개 뷰만 돌려준다.
 * 컴포넌트에서 `game.employees` 를 직접 읽지 말고 항상 이 훅을 쓸 것.
 */
export function usePublicEmployees(): PublicEmployeeView[] {
  const employees = useGameStore((s) => s.game?.employees);
  return useMemo(() => (employees ? toPublicViews(employees) : []), [employees]);
}
