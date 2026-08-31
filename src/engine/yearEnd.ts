/**
 * 연말 정산 및 다음 해 이월. 구현 예정: M5.
 */
import type { GameState, GameOverReason } from '../types/game';
import type { FinanceReport } from './finance';
import type { Rng } from '../utils/rng';
import { notImplemented } from './notImplemented';

export interface YearEndReport {
  year: number;
  finance: FinanceReport;
  /** 퇴사율 (%). */
  turnoverRate: number;
  averageSatisfaction: number;
  reputationDelta: number;
  resignedNames: string[];
}

/** 한 해를 마감하고 리포트를 만든다. */
export function closeYear(_state: GameState, _rng: Rng): YearEndReport {
  return notImplemented('closeYear', 'M5');
}

/** 리포트를 반영해 다음 해 상태로 넘긴다 (연차 +1, 성과 재산출 등). */
export function advanceToNextYear(_state: GameState, _rng: Rng): GameState {
  return notImplemented('advanceToNextYear', 'M5');
}

/** 게임오버 판정: 자금 고갈 또는 인원 부족. */
export function checkGameOver(_state: GameState): GameOverReason {
  return notImplemented('checkGameOver', 'M5');
}
