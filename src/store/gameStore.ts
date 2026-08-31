import { create } from 'zustand';
import { createJSONStorage, persist } from 'zustand/middleware';

import { SAVE_KEY, SAVE_VERSION } from '../data/constants';
import type { EvaluationGrade } from '../types/employee';
import type { GamePhase, GameState } from '../types/game';
import { PHASE_ORDER } from '../types/game';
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

  /** 인사평가 등급 기록 (판정 로직은 M2 의 engine/evaluation). */
  setGrade: (employeeId: string, grade: EvaluationGrade) => void;

  /** 시드 RNG 소비 후 상태를 되돌려 저장한다. 재현성 유지용. */
  commitRngSeed: (seed: number) => void;
}

export const useGameStore = create<GameStore>()(
  persist(
    (set) => ({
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

      setGrade: (employeeId, grade) => {
        set((s) =>
          s.game
            ? {
                game: {
                  ...s.game,
                  yearProgress: {
                    ...s.game.yearProgress,
                    grades: { ...s.game.yearProgress.grades, [employeeId]: grade },
                  },
                },
              }
            : s,
        );
      },

      commitRngSeed: (seed) => {
        set((s) => (s.game ? { game: { ...s.game, rngSeed: seed >>> 0 } } : s));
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
