import type { CompanyState, GameState } from '../types/game';
import type { GameStore } from './gameStore';

/** "이어하기" 가능 여부. 새 게임/이어하기 화면 분기에 사용한다. */
export const selectHasSave = (s: GameStore): boolean => s.game !== null;

export const selectGame = (s: GameStore): GameState | null => s.game;

export const selectCompany = (s: GameStore): CompanyState | null =>
  s.game?.company ?? null;

// 직원 공개 목록은 매 호출마다 새 배열이 되어 zustand 의 참조 비교를 깨뜨린다.
// 따라서 selector 가 아니라 `hooks/usePublicEmployees` 에서 useMemo 로 제공한다.

/** 총 인건비 (연봉 합계, 부대비용 제외 — 부대비용 포함 계산은 M4). */
export const selectTotalSalary = (s: GameStore): number =>
  s.game
    ? s.game.employees
        .filter((e) => e.status === 'active')
        .reduce((sum, e) => sum + e.salary, 0)
    : 0;

export const selectActiveHeadcount = (s: GameStore): number =>
  s.game ? s.game.employees.filter((e) => e.status === 'active').length : 0;
