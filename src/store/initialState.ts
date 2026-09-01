import { createInitialEmployees } from '../data/employees';
import { FINANCE, SAVE_VERSION, START_YEAR } from '../data/constants';
import type { GameState } from '../types/game';

/**
 * 새 게임의 초기 상태를 만든다.
 * 순수 함수 — 같은 seed 면 항상 같은 상태가 나온다.
 */
export function createInitialGameState(seed: number): GameState {
  return {
    saveVersion: SAVE_VERSION,
    rngSeed: seed >>> 0,
    company: {
      year: START_YEAR,
      cash: FINANCE.INITIAL_CASH,
      revenue: FINANCE.INITIAL_REVENUE,
      reputation: 0,
    },
    employees: createInitialEmployees(),
    phase: 'evaluation',
    yearProgress: {
      grades: {},
      settledRaises: {},
      failedNegotiationIds: [],
      resignedIds: [],
    },
    gameOver: null,
  };
}

/** 새 게임용 시드 생성. 게임 로직이 아니라 시드 자체를 뽑는 자리라 Date 사용이 허용된다. */
export function generateSeed(): number {
  return (Date.now() ^ (Math.random() * 0xffffffff)) >>> 0;
}
