import { create } from 'zustand';
import { createJSONStorage, persist } from 'zustand/middleware';

import { SAVE_KEY, SAVE_VERSION } from '../data/constants';
import { applyEvaluation, type EvaluationOutcome } from '../engine/evaluation';
import { applyEquityRumor } from '../engine/finance';
import { playRound, settleNegotiation, startNegotiation } from '../engine/negotiation';
import {
  applyOverload,
  generateCandidates,
  resolveInstantResignation,
  resolveRetentionAction,
  rollResignationEvents,
  type ResignationEvent,
  type RetentionActionType,
  type RetentionOutcome,
} from '../engine/retention';
import { advanceToNextYear, checkGameOver, closeYear, type YearEndReport } from '../engine/yearEnd';
import type { EvaluationGrade, EmployeeRole, Employee } from '../types/employee';
import type { GamePhase, GameState } from '../types/game';
import { PHASE_ORDER } from '../types/game';
import type { NegotiationCard, NegotiationRoundResult, NegotiationSession } from '../types/negotiation';
import { createRng } from '../utils/rng';
import { createInitialGameState, generateSeed } from './initialState';

/** 퇴사방어 큐 한 칸. resolution 이 null 이면 아직 대응 전. */
export interface RetentionQueueItem {
  event: ResignationEvent;
  resolution: RetentionOutcome | null;
}

export type HiringChoice = 'newcomer' | 'experienced' | 'skip';

/** 채용 큐 한 칸 — 결원 하나당 신입/경력직 후보 한 쌍. */
export interface HiringQueueItem {
  role: EmployeeRole;
  /** 이 자리를 비운 직원 이름 (플레이버용). */
  vacatedByName: string;
  newcomer: Employee;
  experienced: Employee;
  resolution: HiringChoice | null;
}

export interface GameStore {
  /** null 이면 저장된 게임이 없다 = "새 게임"만 가능. */
  game: GameState | null;
  /** localStorage 복원이 끝났는지. UI 가 깜빡이지 않도록 이 값을 기다린다. */
  hydrated: boolean;
  /**
   * 다음 세 필드는 전부 진행 중인 페이즈의 임시 상태다. 새로고침 시 저장되지
   * 않는다 (partialize 가 game 만 저장) — 협상/퇴사방어/채용 중 새로고침하면
   * 그 페이즈는 처음부터 다시 진행해야 한다.
   */
  activeNegotiation: NegotiationSession | null;
  retentionQueue: RetentionQueueItem[];
  /** null = 이번 사이클에 아직 채용을 굴리지 않음. [] = 굴렸는데 결원이 없었음. */
  hiringQueue: HiringQueueItem[] | null;
  yearEndReport: YearEndReport | null;

  startNewGame: (seed?: number) => void;
  /** 세이브를 지우고 타이틀 상태로 되돌린다. */
  abandonGame: () => void;

  setPhase: (phase: GamePhase) => void;
  /** 다음 페이즈로. */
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
   * 연봉책정 확정. 형평성 소문 이벤트를 굴리고 퇴사방어 페이즈로 넘어가면서
   * 퇴사위험 이벤트까지 한 번에 굴린다. 실제 salary 필드는 여기서 바뀌지
   * 않는다 — 인상률은 "다음 해부터" 반영되므로 진짜 적용은 연도 전환에서 처리한다.
   */
  confirmSalaries: () => void;

  /**
   * retentionQueue 맨 앞의 면담 요청(meetingRequest)에 대응한다.
   * 맨 앞이 없거나 이미 해결됐거나 사직서(resignation) 이벤트면 null.
   */
  resolveRetentionEvent: (
    action: RetentionActionType,
    raisePercent: number,
  ) => RetentionOutcome | null;
  /** retentionQueue 맨 앞의 사직서(resignation) 이벤트를 확인 처리한다 (되돌릴 수 없음). */
  acknowledgeInstantResignation: () => void;
  /** 결과를 확인한 뒤 큐에서 이번 칸을 치운다. 큐가 비면 채용을 굴린다. */
  dismissRetentionQueueHead: () => void;

  /** hiringQueue 맨 앞의 채용 제안에 대해 선택한다. */
  resolveHiringOffer: (choice: HiringChoice) => void;
  /** 채용 결과를 확인한 뒤 큐에서 이번 칸을 치운다. */
  dismissHiringQueueHead: () => void;

  /** 연말정산 페이즈로 넘어가며 리포트를 계산해둔다. */
  proceedToYearEnd: () => void;
  /** "다음 해로" — 실제 연도 전환을 수행한다. */
  startNextYear: () => void;
}

/** 남은 퇴사자 수 기준으로 다른 재직자에게 업무 부하를 준다 (연쇄 퇴사 메커니즘). */
function applySingleResignationOverload(employees: Employee[]): Employee[] {
  return applyOverload(employees, 1);
}

export const useGameStore = create<GameStore>()(
  persist(
    (set, get) => ({
      game: null,
      hydrated: false,
      activeNegotiation: null,
      retentionQueue: [],
      hiringQueue: null,
      yearEndReport: null,

      startNewGame: (seed) => {
        set({
          game: createInitialGameState(seed ?? generateSeed()),
          activeNegotiation: null,
          retentionQueue: [],
          hiringQueue: null,
          yearEndReport: null,
        });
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
        const events = rollResignationEvents(employees, game.company, rng);

        const nextPhase = PHASE_ORDER[PHASE_ORDER.indexOf(game.phase) + 1] ?? game.phase;

        set({
          game: { ...game, rngSeed: rng.getState(), employees, phase: nextPhase },
          retentionQueue: events.map((event) => ({ event, resolution: null })),
          hiringQueue: null,
        });

        // 애초에 위기 직원이 하나도 없었다면 곧바로 채용 단계로 넘어간다.
        if (events.length === 0) get().dismissRetentionQueueHead();
      },

      resolveRetentionEvent: (action, raisePercent) => {
        const { game, retentionQueue } = get();
        const head = retentionQueue[0];
        if (!game || !head || head.resolution !== null || head.event.kind !== 'meetingRequest') return null;

        const employee = game.employees.find((e) => e.id === head.event.employeeId);
        if (!employee) return null;

        const rng = createRng(game.rngSeed);
        const outcome = resolveRetentionAction(employee, head.event.quitRisk, action, raisePercent, rng);

        let employees = game.employees.map((e) => (e.id === employee.id ? outcome.employee : e));
        let yearProgress = game.yearProgress;
        if (!outcome.stayed) {
          employees = applySingleResignationOverload(employees);
          yearProgress = { ...yearProgress, resignedIds: [...yearProgress.resignedIds, employee.id] };
        }

        const nextGame: GameState = { ...game, rngSeed: rng.getState(), employees, yearProgress };

        set({
          game: { ...nextGame, gameOver: checkGameOver(nextGame) },
          retentionQueue: [{ ...head, resolution: outcome }, ...retentionQueue.slice(1)],
        });

        return outcome;
      },

      acknowledgeInstantResignation: () => {
        const { game, retentionQueue } = get();
        const head = retentionQueue[0];
        if (!game || !head || head.event.kind !== 'resignation') return;

        const employee = game.employees.find((e) => e.id === head.event.employeeId);
        if (!employee) return;

        const resigned = resolveInstantResignation(employee);
        const employees = applySingleResignationOverload(
          game.employees.map((e) => (e.id === employee.id ? resigned : e)),
        );
        const yearProgress = {
          ...game.yearProgress,
          resignedIds: [...game.yearProgress.resignedIds, employee.id],
        };

        const nextGame: GameState = { ...game, employees, yearProgress };
        set({ game: { ...nextGame, gameOver: checkGameOver(nextGame) } });

        get().dismissRetentionQueueHead();
      },

      dismissRetentionQueueHead: () => {
        const { game, retentionQueue } = get();
        if (!game) return;

        const rest = retentionQueue.slice(1);
        set({ retentionQueue: rest });

        if (rest.length > 0) return;

        // 큐가 비었다 — 이번 해에 생긴 결원만큼 채용 후보를 굴린다 (한 번만).
        if (get().hiringQueue !== null) return;

        const resignedIds = game.yearProgress.resignedIds;
        if (resignedIds.length === 0) {
          set({ hiringQueue: [] });
          return;
        }

        const rng = createRng(game.rngSeed);
        const hiringQueue: HiringQueueItem[] = resignedIds.map((id) => {
          const departed = game.employees.find((e) => e.id === id);
          const role = departed?.role ?? '신입';
          const { newcomer, experienced } = generateCandidates(role, rng);
          return {
            role,
            vacatedByName: departed?.name ?? '(알 수 없음)',
            newcomer: newcomer.employee,
            experienced: experienced.employee,
            resolution: null,
          };
        });

        set({ game: { ...game, rngSeed: rng.getState() }, hiringQueue });
      },

      resolveHiringOffer: (choice) => {
        const { game, hiringQueue } = get();
        const head = hiringQueue?.[0];
        if (!game || !head || head.resolution !== null) return;

        let employees = game.employees;
        if (choice !== 'skip') {
          const hired = choice === 'newcomer' ? head.newcomer : head.experienced;
          employees = [...employees, hired];
        }

        set({
          game: { ...game, employees },
          hiringQueue: [{ ...head, resolution: choice }, ...hiringQueue!.slice(1)],
        });
      },

      dismissHiringQueueHead: () => {
        set((s) => ({ hiringQueue: s.hiringQueue ? s.hiringQueue.slice(1) : s.hiringQueue }));
      },

      proceedToYearEnd: () => {
        const { game } = get();
        if (!game) return;

        const rng = createRng(game.rngSeed);
        const report = closeYear(game, rng);
        const nextPhase = PHASE_ORDER[PHASE_ORDER.indexOf(game.phase) + 1] ?? game.phase;

        set({
          game: { ...game, rngSeed: rng.getState(), phase: nextPhase },
          yearEndReport: report,
        });
      },

      startNextYear: () => {
        const { game } = get();
        if (!game) return;

        const rng = createRng(game.rngSeed);
        const nextGame = advanceToNextYear(game, rng);

        set({
          game: { ...nextGame, gameOver: checkGameOver(nextGame) },
          yearEndReport: null,
          retentionQueue: [],
          hiringQueue: null,
        });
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
