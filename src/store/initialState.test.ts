import { describe, expect, it } from 'vitest';

import { SAVE_VERSION, START_YEAR, FINANCE } from '../data/constants';
import { calcRevenue } from '../engine/finance';
import { createInitialGameState } from './initialState';

describe('createInitialGameState', () => {
  it('1년차 인사평가 페이즈에서 시작한다', () => {
    const s = createInitialGameState(1);
    expect(s.company.year).toBe(START_YEAR);
    expect(s.phase).toBe('evaluation');
    expect(s.gameOver).toBeNull();
    expect(s.saveVersion).toBe(SAVE_VERSION);
    expect(s.company.cash).toBe(FINANCE.INITIAL_CASH);
    expect(s.employees).toHaveLength(10);
  });

  it('같은 시드는 같은 초기 상태를 만든다', () => {
    expect(createInitialGameState(99)).toEqual(createInitialGameState(99));
  });

  it('서로 다른 게임이 직원 객체를 공유하지 않는다', () => {
    const a = createInitialGameState(1);
    const b = createInitialGameState(1);
    expect(a.employees[0]).not.toBe(b.employees[0]);
  });

  it('INITIAL_REVENUE 는 프리셋 직원의 실제 calcRevenue 값과 반올림 오차 내로 일치한다', () => {
    const s = createInitialGameState(1);
    const actual = calcRevenue(s.employees);
    expect(Math.abs(FINANCE.INITIAL_REVENUE - actual)).toBeLessThan(1);
  });
});
