import { describe, expect, it } from 'vitest';

import { NEGOTIATION } from '../data/constants';
import { createInitialEmployees } from '../data/employees';
import type { Employee } from '../types/employee';
import type { NegotiationSession } from '../types/negotiation';
import { createRng } from '../utils/rng';
import {
  acceptanceThreshold,
  playRound,
  settleNegotiation,
  startNegotiation,
} from './negotiation';

const findEmployee = (id: string): Employee => {
  const e = createInitialEmployees().find((x) => x.id === id);
  if (!e) throw new Error(`fixture missing: ${id}`);
  return e;
};

// 시장가치 격차가 없어서 진짜 타사 오퍼를 절대 주장하지 않는 표준 실험체.
const neutralEmployee = (overrides: Partial<Employee> = {}): Employee => ({
  ...findEmployee('emp-nam'), // 남기훈: observer, 시장가치(3900) < 연봉(5400) → 격차 없음
  expectedRaise: 8,
  trust: 60,
  satisfaction: 60,
  ...overrides,
});

describe('acceptanceThreshold', () => {
  it('신뢰가 높을수록 문턱이 낮아진다', () => {
    const low = acceptanceThreshold(neutralEmployee({ trust: 0 }), 1);
    const high = acceptanceThreshold(neutralEmployee({ trust: 100 }), 1);
    expect(high).toBeLessThan(low);
  });

  it('라운드가 지날수록 문턱이 낮아진다 (성격별 양보)', () => {
    const e = neutralEmployee({ personality: 'accommodating' });
    const r1 = acceptanceThreshold(e, 1);
    const r3 = acceptanceThreshold(e, 3);
    expect(r3).toBeLessThan(r1);
  });

  it('aggressive 는 accommodating 보다 문턱이 높다 (동일 기대인상률 기준)', () => {
    const aggro = acceptanceThreshold(neutralEmployee({ personality: 'aggressive' }), 1);
    const soft = acceptanceThreshold(neutralEmployee({ personality: 'accommodating' }), 1);
    expect(aggro).toBeGreaterThan(soft);
  });

  it('음수로 내려가지 않는다 (MIN_THRESHOLD)', () => {
    const e = neutralEmployee({ personality: 'accommodating', trust: 100, expectedRaise: 0 });
    expect(acceptanceThreshold(e, 5)).toBeGreaterThanOrEqual(NEGOTIATION.MIN_THRESHOLD);
  });
});

describe('startNegotiation', () => {
  it('시장가치 격차가 없는 직원은 진짜 오퍼를 주장하지 않는다 (bluffer 제외)', () => {
    const e = neutralEmployee({ personality: 'observer' });
    for (let seed = 0; seed < 20; seed += 1) {
      const session = startNegotiation(e, createRng(seed));
      expect(session.claimedOutsideOffer).toBe(false);
    }
  });

  it('시장가치 격차가 큰 non-bluffer 는 항상 진짜 오퍼를 주장한다', () => {
    const e = neutralEmployee({ personality: 'observer', salary: 3000, marketValue: 4000 }); // 격차 33%
    const session = startNegotiation(e, createRng(1));
    expect(session.claimedOutsideOffer).toBe(true);
    expect(session.outsideOfferIsReal).toBe(true);
    expect(session.openingLine).toBeDefined();
  });

  it('bluffer 는 격차가 없어도 가끔 (거짓) 오퍼를 주장할 수 있다', () => {
    const e = neutralEmployee({ personality: 'bluffer', salary: 4000, marketValue: 4000 });
    let claimedAny = false;
    let sawFake = false;
    for (let seed = 0; seed < 50; seed += 1) {
      const session = startNegotiation(e, createRng(seed));
      if (session.claimedOutsideOffer) {
        claimedAny = true;
        if (!session.outsideOfferIsReal) sawFake = true;
      }
    }
    expect(claimedAny).toBe(true);
    expect(sawFake).toBe(true);
  });

  it('기본 세션 상태가 올바르게 초기화된다', () => {
    const e = neutralEmployee();
    const session = startNegotiation(e, createRng(1));
    expect(session.round).toBe(1);
    expect(session.maxRounds).toBe(NEGOTIATION.MAX_ROUNDS);
    expect(session.currentOffer).toBe(0);
    expect(session.settled).toBe(false);
    expect(session.outcome).toBeNull();
    expect(session.history).toEqual([]);
  });
});

describe('playRound — offerRaise', () => {
  it('문턱을 넘는 제시는 즉시 수락되고 agreedRaise 가 기록된다', () => {
    const e = neutralEmployee({ personality: 'accommodating', expectedRaise: 5, trust: 80 });
    const session = startNegotiation(e, createRng(1));
    const { session: next, result } = playRound(
      session,
      e,
      { type: 'offerRaise', value: 20 },
      createRng(2),
    );
    expect(result.reaction).toBe('accept');
    expect(next.settled).toBe(true);
    expect(next.outcome).toBe('accepted');
    expect(next.agreedRaise).toBe(20);
  });

  it('약간 부족한 제시는 역제안(counter)으로 이어진다', () => {
    const e = neutralEmployee({ personality: 'accommodating', expectedRaise: 8, trust: 60 });
    const session = startNegotiation(e, createRng(1));
    const { session: next, result } = playRound(
      session,
      e,
      { type: 'offerRaise', value: 1 },
      createRng(2),
    );
    expect(result.reaction).toBe('counter');
    expect(result.counterRaise).toBeGreaterThan(1);
    expect(next.settled).toBe(false);
    expect(next.round).toBe(2);
  });

  it('터무니없이 낮은 제시는 결렬(reject)로 이어진다', () => {
    const e = neutralEmployee({ personality: 'aggressive', expectedRaise: 15, trust: 30 });
    const session = startNegotiation(e, createRng(1));
    const { session: next, result } = playRound(
      session,
      e,
      { type: 'offerRaise', value: 0 },
      createRng(2),
    );
    expect(result.reaction).toBe('reject');
    expect(next.settled).toBe(true);
    expect(next.outcome).toBe('failed');
  });

  it('마지막 라운드에서 합의하지 못하면 무조건 결렬된다', () => {
    // aggressive 는 라운드당 0.4%p 씩만 양보하므로(threshold: 8.7 → 7.1),
    // 3.5% 제시는 5라운드 내내 문턱을 못 넘으면서도 결렬 허용치(5.6%p) 안에 머문다.
    const e = neutralEmployee({ personality: 'aggressive', expectedRaise: 8, trust: 60 });
    let session: NegotiationSession = startNegotiation(e, createRng(1));
    for (let round = 1; round <= NEGOTIATION.MAX_ROUNDS; round += 1) {
      const out = playRound(session, e, { type: 'offerRaise', value: 3.5 }, createRng(round));
      session = out.session;
      if (session.settled) {
        expect(round).toBe(NEGOTIATION.MAX_ROUNDS);
        expect(session.outcome).toBe('failed');
        return;
      }
    }
    throw new Error('5라운드 내에 settled 되지 않음 — 라운드 상한 로직 확인 필요');
  });

  it('settled 된 세션에 playRound 를 호출하면 에러를 던진다', () => {
    const e = neutralEmployee({ personality: 'accommodating', trust: 90 });
    const session = startNegotiation(e, createRng(1));
    const { session: settled } = playRound(session, e, { type: 'offerRaise', value: 30 }, createRng(2));
    expect(settled.settled).toBe(true);
    expect(() => playRound(settled, e, { type: 'offerRaise', value: 30 }, createRng(3))).toThrow();
  });
});

describe('playRound — 카드별 효과', () => {
  it('bonus 카드는 1회성으로 modifierBonus 를 올리고, 실제 연봉엔 반영되지 않는다', () => {
    const e = neutralEmployee({ personality: 'accommodating', expectedRaise: 6, trust: 60 });
    const session = startNegotiation(e, createRng(1));
    const { session: afterBonus } = playRound(session, e, { type: 'bonus' }, createRng(2));
    expect(afterBonus.modifierBonus).toBe(NEGOTIATION.BONUS_RAISE_EQUIVALENT);
    expect(afterBonus.usedCards).toContain('bonus');

    // 같은 세션에 bonus 를 다시 내도 중복 적용되지 않는다.
    const { session: afterBonusTwice } = playRound(afterBonus, e, { type: 'bonus' }, createRng(3));
    expect(afterBonusTwice.modifierBonus).toBe(NEGOTIATION.BONUS_RAISE_EQUIVALENT);
  });

  it('bonus 만으로도 문턱을 넘기면 수락되지만, agreedRaise 는 순수 인상률만 반영한다', () => {
    // expectedRaise 를 bonus 환산치보다 살짝 낮게 잡아, currentOffer=0 이어도
    // bonus 만으로 문턱을 넘을 수 있는 상황을 만든다.
    const e = neutralEmployee({
      personality: 'accommodating',
      expectedRaise: NEGOTIATION.BONUS_RAISE_EQUIVALENT - 0.1,
      trust: 100,
    });
    const session = startNegotiation(e, createRng(1));
    const { result, session: next } = playRound(session, e, { type: 'bonus' }, createRng(2));
    expect(result.reaction).toBe('accept');
    expect(next.agreedRaise).toBe(0); // currentOffer 는 그대로 0
  });

  it('promotion 카드는 bonus 보다 더 큰 환산 가치를 더한다', () => {
    const e = neutralEmployee({ personality: 'observer' });
    const session = startNegotiation(e, createRng(1));
    const { session: next } = playRound(session, e, { type: 'promotion' }, createRng(2));
    expect(next.modifierBonus).toBe(NEGOTIATION.PROMOTION_RAISE_EQUIVALENT);
    expect(next.modifierBonus).toBeGreaterThan(NEGOTIATION.BONUS_RAISE_EQUIVALENT);
  });

  it('pressure 카드는 신뢰를 즉시 깎고 문턱을 낮춘다', () => {
    const e = neutralEmployee({ personality: 'observer', trust: 70, expectedRaise: 10 });
    const session = startNegotiation(e, createRng(1));
    const before = acceptanceThreshold(e, session.round);

    const { session: next, employee: afterPressure } = playRound(
      session,
      e,
      { type: 'pressure' },
      createRng(2),
    );

    expect(afterPressure.trust).toBe(e.trust - NEGOTIATION.PRESSURE_TRUST_COST);
    expect(next.thresholdRelief).toBe(NEGOTIATION.PRESSURE_THRESHOLD_REDUCTION);

    // 압박 이후 실질 문턱(신뢰 하락 반영 + relief 적용)이 압박 전보다 낮아야 한다.
    const afterThreshold =
      acceptanceThreshold(afterPressure, session.round) - next.thresholdRelief;
    expect(afterThreshold).toBeLessThan(before);
  });

  it('숫자 없는 카드(pressure)만으로는, 격차가 커도 라운드가 남아있으면 결렬되지 않는다', () => {
    // 회귀 테스트: aggressive + 격차가 큰 상황에서 pressure 를 첫 수로 내면
    // 예전 로직은 즉시 reject 를 던졌다 (실제 숫자를 하나도 안 던졌는데 결렬).
    const e = neutralEmployee({ personality: 'aggressive', expectedRaise: 8, trust: 60 });
    const session = startNegotiation(e, createRng(1));
    const { session: next, result } = playRound(session, e, { type: 'pressure' }, createRng(2));
    expect(result.reaction).not.toBe('reject');
    expect(next.settled).toBe(false);
  });

  it('숫자 없는 카드라도 마지막 라운드까지 합의 못하면 결렬된다', () => {
    const e = neutralEmployee({ personality: 'aggressive', expectedRaise: 8, trust: 60 });
    let session: NegotiationSession = startNegotiation(e, createRng(1));
    for (let round = 1; round <= NEGOTIATION.MAX_ROUNDS; round += 1) {
      const out = playRound(session, e, { type: 'delay' }, createRng(round));
      session = out.session;
    }
    expect(session.settled).toBe(true);
    expect(session.outcome).toBe('failed');
  });

  it('empathy 카드는 만족도만 올리고 협상 숫자에는 영향을 주지 않는다', () => {
    const e = neutralEmployee({ personality: 'observer', satisfaction: 50 });
    const session = startNegotiation(e, createRng(1));
    const { session: next, employee: afterEmpathy } = playRound(
      session,
      e,
      { type: 'empathy' },
      createRng(2),
    );
    expect(afterEmpathy.satisfaction).toBe(50 + NEGOTIATION.EMPATHY_SATISFACTION_BONUS);
    expect(next.modifierBonus).toBe(0);
    expect(next.currentOffer).toBe(0);
  });

  it('delay 카드는 아무 조건도 바꾸지 않고 라운드만 소모한다', () => {
    const e = neutralEmployee({ personality: 'observer' });
    const session = startNegotiation(e, createRng(1));
    const { session: next, employee: sameEmployee } = playRound(
      session,
      e,
      { type: 'delay' },
      createRng(2),
    );
    expect(next.currentOffer).toBe(0);
    expect(next.modifierBonus).toBe(0);
    expect(next.thresholdRelief).toBe(0);
    expect(sameEmployee).toEqual(e);
    expect(next.round).toBe(2);
  });
});

describe('outsideOfferPremium (playRound 를 통한 관찰)', () => {
  it('진짜 타사 오퍼가 있으면 같은 제시안이라도 더 잘 안 통한다', () => {
    const withOffer = neutralEmployee({
      personality: 'observer',
      expectedRaise: 5,
      trust: 60,
      salary: 3000,
      marketValue: 4200, // 격차 40% → REAL_OUTSIDE_OFFER_GAP(15%) 초과
    });
    const withoutOffer = neutralEmployee({
      personality: 'observer',
      expectedRaise: 5,
      trust: 60,
      salary: 3000,
      marketValue: 3000, // 격차 없음
    });

    const sessionWith = startNegotiation(withOffer, createRng(1));
    const sessionWithout = startNegotiation(withoutOffer, createRng(1));
    expect(sessionWith.claimedOutsideOffer).toBe(true);
    expect(sessionWithout.claimedOutsideOffer).toBe(false);

    const offerValue = 6; // expectedRaise(5) 는 넘지만 시장가치 프리미엄까지는 못 넘는 값
    const resultWith = playRound(sessionWith, withOffer, { type: 'offerRaise', value: offerValue }, createRng(9));
    const resultWithout = playRound(
      sessionWithout,
      withoutOffer,
      { type: 'offerRaise', value: offerValue },
      createRng(9),
    );

    expect(resultWithout.result.reaction).toBe('accept');
    expect(resultWith.result.reaction).not.toBe('accept');
  });
});

describe('settleNegotiation', () => {
  it('타결되면 신뢰·만족도가 소폭 오른다', () => {
    const e = neutralEmployee({ trust: 50, satisfaction: 50, personality: 'accommodating' });
    const session = startNegotiation(e, createRng(1));
    const { session: settled } = playRound(session, e, { type: 'offerRaise', value: 30 }, createRng(2));
    const finalEmployee = settleNegotiation(settled, e);
    expect(finalEmployee.trust).toBe(50 + NEGOTIATION.SUCCESS_TRUST_BONUS);
    expect(finalEmployee.satisfaction).toBe(50 + NEGOTIATION.SUCCESS_SATISFACTION_BONUS);
  });

  it('결렬되면 신뢰·만족도가 깎인다', () => {
    const e = neutralEmployee({ trust: 50, satisfaction: 50, personality: 'aggressive', expectedRaise: 20 });
    const session = startNegotiation(e, createRng(1));
    const { session: settled } = playRound(session, e, { type: 'offerRaise', value: 0 }, createRng(2));
    expect(settled.outcome).toBe('failed');
    const finalEmployee = settleNegotiation(settled, e);
    expect(finalEmployee.trust).toBe(50 - NEGOTIATION.FAILURE_TRUST_PENALTY);
    expect(finalEmployee.satisfaction).toBe(50 - NEGOTIATION.FAILURE_SATISFACTION_PENALTY);
  });

  it('아직 진행 중인 세션에는 아무 변화도 주지 않는다', () => {
    const e = neutralEmployee();
    const session = startNegotiation(e, createRng(1));
    expect(settleNegotiation(session, e)).toEqual(e);
  });

  it('0~100 범위를 벗어나지 않는다 (clamp)', () => {
    const e = neutralEmployee({ trust: 2, satisfaction: 2, personality: 'aggressive', expectedRaise: 20 });
    const session = startNegotiation(e, createRng(1));
    const { session: settled } = playRound(session, e, { type: 'offerRaise', value: 0 }, createRng(2));
    const finalEmployee = settleNegotiation(settled, e);
    expect(finalEmployee.trust).toBeGreaterThanOrEqual(0);
    expect(finalEmployee.satisfaction).toBeGreaterThanOrEqual(0);
  });
});
