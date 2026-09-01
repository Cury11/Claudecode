import { create } from 'zustand';
import { createJSONStorage, persist } from 'zustand/middleware';

import { SAVE_KEY, SAVE_VERSION } from '../data/constants';
import { applyEvaluation, type EvaluationOutcome } from '../engine/evaluation';
import type { EvaluationGrade } from '../types/employee';
import type { GamePhase, GameState } from '../types/game';
import { PHASE_ORDER } from '../types/game';
import { createRng } from '../utils/rng';
import { createInitialGameState, generateSeed } from './initialState';

export interface GameStore {
  /** null 이면 저장된 게임이 없다 = "새 게임"만 가능. */
  game: GameState | null;
  /** localStorage 복원이 끝났는지. UI 가 깜빡이지 않도록 이 값을 기다린다. */
  hydrated: boolean;

  startNewGame: (seed?: number) => void;
  /** 세이브를 지우고 타이틀 상태로 되돌린다. */
  abandonGame: () => void;

  setPhase: (phase: GamePhase) => void;
  /** 다음 페이즈로. 연말정산 다음 해 이월은 M5 에서 붙인다. */
  advancePhase: () => void;

  /**
   * 인사평가 등급을 부여하고 engine/evaluation 판정을 즉시 반영한다.
   * 이미 이번 해에 평가된 직원이면 아무 것도 하지 않고 null 을 반환한다
   * (등급 확정 후 재평가로 스탯을 반복 조작하는 것을 막기 위함).
   */
  evaluateEmployee: (employeeId: string, grade: EvaluationGrade) => EvaluationOutcome | null;
}

export const useGameStore = create<GameStore>()(
  persist(
    (set, get) => ({
      game: null,
      hydrated: false,

      startNewGame: (seed) => {
        set({ game: createInitialGameState(seed ?? generateSeed()) });
      },

      abandonGame: () => {
        set({ game: null });
      },

      setPhase: (phase) => {
        set((s) => (s.game ? { game: { ...s.game, phase } } : s));
      },

      advancePhase: () => {
        set((s) => {
          if (!s.game) return s;
          const next = PHASE_ORDER[PHASE_ORDER.indexOf(s.game.phase) + 1];
          if (next === undefined) return s;
          return { game: { ...s.game, phase: next } };
        });
      },

      evaluateEmployee: (employeeId, grade) => {
        const { game } = get();
        if (!game) return null;
        // 이번 해에 이미 등급을 받았다면 재평가로 스탯을 반복 조작할 수 없다.
        if (game.yearProgress.grades[employeeId] !== undefined) return null;

        const employee = game.employees.find((e) => e.id === employeeId);
        if (!employee) return null;

        const rng = createRng(game.rngSeed);
        const outcome = applyEvaluation(employee, grade, rng);

        set({
          game: {
            ...game,
            rngSeed: rng.getState(),
            employees: game.employees.map((e) => (e.id === employeeId ? outcome.employee : e)),
            yearProgress: {
              ...game.yearProgress,
              grades: { ...game.yearProgress.grades, [employeeId]: grade },
            },
          },
        });

        return outcome;
      },
    }),
    {
      name: SAVE_KEY,
      version: SAVE_VERSION,
      storage: createJSONStorage(() => localStorage),
      // 저장하는 건 게임 상태뿐. 액션과 hydrated 플래그는 저장하지 않는다.
      partialize: (s) => ({ game: s.game }),
      migrate: (persisted, version) => {
        // 구버전 세이브는 호환을 보장하지 않는다. 조용히 버리고 타이틀로 보낸다.
        if (version !== SAVE_VERSION) return { game: null };
        return persisted as { game: GameState | null };
      },
    },
  ),
);

// persist 복원 완료를 UI 에 알린다.
// 동기 스토리지(localStorage)면 이미 끝나 있으므로 즉시 반영하고,
// 아니면 완료 콜백을 기다린다.
const markHydrated = (): void => {
  useGameStore.setState({ hydrated: true });
};
if (useGameStore.persist.hasHydrated()) markHydrated();
useGameStore.persist.onFinishHydration(markHydrated);
