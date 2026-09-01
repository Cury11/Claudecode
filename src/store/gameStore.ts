import { create } from 'zustand';
import { createJSONStorage, persist } from 'zustand/middleware';

import { SAVE_KEY, SAVE_VERSION } from '../data/constants';
import { applyEvaluation, type EvaluationOutcome } from '../engine/evaluation';
import { applyEquityRumor } from '../engine/finance';
import { playRound, settleNegotiation, startNegotiation } from '../engine/negotiation';
import type { EvaluationGrade } from '../types/employee';
import type { GamePhase, GameState } from '../types/game';
import { PHASE_ORDER } from '../types/game';
import type { NegotiationCard, NegotiationRoundResult, NegotiationSession } from '../types/negotiation';
import { createRng } from '../utils/rng';
import { createInitialGameState, generateSeed } from './initialState';

export interface GameStore {
  /** null 이면 저장된 게임이 없다 = "새 게임"만 가능. */
  game: GameState | null;
  /** localStorage 복원이 끝났는지. UI 가 깜빡이지 않도록 이 값을 기다린다. */
  hydrated: boolean;
  /**
   * 진행 중인 협상 세션. 새로고침 시 저장되지 않는다 (partialize 가 game 만 저장) —
   * 협상 중 새로고침하면 해당 직원과의 협상은 처음부터 다시 시작해야 한다.
   */
  activeNegotiation: NegotiationSession | null;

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

  /**
   * 직원과의 협상을 시작해 activeNegotiation 에 세션을 올린다.
   * 이미 이번 해에 협상을 마친 직원이면 아무 것도 하지 않는다.
   */
  beginNegotiation: (employeeId: string) => void;
  /** 협상 카드를 낸다. activeNegotiation 이 없거나 이미 settled 면 null. */
  playNegotiationCard: (card: NegotiationCard) => NegotiationRoundResult | null;
  /** 협상 결과 확인 후 activeNegotiation 을 비운다 (다음 직원으로 넘어가기 위함). */
  endNegotiationSession: () => void;

  /**
   * 연봉책정 확정. 형평성 소문 이벤트를 굴리고 퇴사방어 페이즈로 넘어간다.
   * 실제 salary 필드는 여기서 바뀌지 않는다 — 인상률은 "다음 해부터" 반영되므로
   * 진짜 적용은 M5 의 연도 전환에서 처리한다.
   */
  confirmSalaries: () => void;
}

export const useGameStore = create<GameStore>()(
  persist(
    (set, get) => ({
      game: null,
      hydrated: false,
      activeNegotiation: null,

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

      beginNegotiation: (employeeId) => {
        const { game } = get();
        if (!game) return;
        // 이미 이번 해에 합의했거나 결렬된 직원은 다시 협상할 수 없다.
        if (game.yearProgress.settledRaises[employeeId] !== undefined) return;
        if (game.yearProgress.failedNegotiationIds.includes(employeeId)) return;

        const employee = game.employees.find((e) => e.id === employeeId);
        if (!employee) return;

        const rng = createRng(game.rngSeed);
        const session = startNegotiation(employee, rng);

        set({
          game: { ...game, rngSeed: rng.getState() },
          activeNegotiation: session,
        });
      },

      playNegotiationCard: (card) => {
        const { game, activeNegotiation } = get();
        if (!game || !activeNegotiation || activeNegotiation.settled) return null;

        const employee = game.employees.find((e) => e.id === activeNegotiation.employeeId);
        if (!employee) return null;

        const rng = createRng(game.rngSeed);
        const { session, employee: updatedEmployee, result } = playRound(
          activeNegotiation,
          employee,
          card,
          rng,
        );

        // 이번 라운드로 세션이 끝났다면(합의/결렬) 최종 스탯 보정까지 한 번에 반영한다.
        const finalEmployee = session.settled ? settleNegotiation(session, updatedEmployee) : updatedEmployee;

        const employees = game.employees.map((e) => (e.id === employee.id ? finalEmployee : e));
        const yearProgress = session.settled
          ? {
              ...game.yearProgress,
              ...(session.outcome === 'accepted' && session.agreedRaise !== undefined
                ? {
                    settledRaises: {
                      ...game.yearProgress.settledRaises,
                      [employee.id]: session.agreedRaise,
                    },
                  }
                : {
                    failedNegotiationIds: [...game.yearProgress.failedNegotiationIds, employee.id],
                  }),
            }
          : game.yearProgress;

        set({
          game: { ...game, rngSeed: rng.getState(), employees, yearProgress },
          activeNegotiation: session,
        });

        return result;
      },

      endNegotiationSession: () => {
        set({ activeNegotiation: null });
      },

      confirmSalaries: () => {
        const { game } = get();
        if (!game) return;

        // 결렬(또는 아직 협상하지 않은) 직원은 0% 로 취급해 평균 계산에 포함한다.
        const raises: Record<string, number> = {};
        for (const e of game.employees) {
          if (e.status !== 'active') continue;
          raises[e.id] = game.yearProgress.settledRaises[e.id] ?? 0;
        }

        const rng = createRng(game.rngSeed);
        const employees = applyEquityRumor(game.employees, raises, rng);

        set({ game: { ...game, rngSeed: rng.getState(), employees } });
        get().advancePhase();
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
