/**
 * 연봉협상 엔진.
 *
 * 규칙(기획): 최대 5라운드. 수락 판정 = f(제시 인상률 vs expectedRaise, trust,
 * personality, 라운드 수).
 *
 * 스텁 대비 변경 사항: `playRound` 는 원래 시그니처가 `{ session, result }` 만
 * 반환했지만, pressure/empathy 카드가 라운드 중 직원의 trust/satisfaction 을
 * 즉시 바꿔야 하고 그 변화가 바로 다음 문턱 계산(acceptanceThreshold 는 employee
 * 를 읽는다)에 반영돼야 하므로 `employee` 를 함께 반환하도록 확장했다.
 */
import { NEGOTIATION } from '../data/constants';
import {
  pickNegotiationDialogue,
  pickOutsideOfferDialogue,
} from '../data/dialogues/negotiationDialogues';
import type { Employee } from '../types/employee';
import type {
  NegotiationCard,
  NegotiationCardType,
  NegotiationOutcome,
  NegotiationReaction,
  NegotiationRoundResult,
  NegotiationSession,
} from '../types/negotiation';
import type { Rng } from '../utils/rng';
import { clampStat } from '../utils/math';

/** 시장가치 격차 (%). 양수면 시장가치가 현재 연봉보다 높다. */
function marketGapPercent(employee: Employee): number {
  return ((employee.marketValue - employee.salary) / employee.salary) * 100;
}

/**
 * 타사 오퍼 주장 여부와 진위를 굴린다.
 * bluffer 만 "없는 오퍼"를 지어낼 수 있다. 다른 성격은 시장가치 격차가
 * 실제로 클 때만 (그리고 그럴 때는 항상 진짜로) 이 얘기를 꺼낸다.
 */
function rollOutsideOffer(
  employee: Employee,
  rng: Rng,
): { claimedOutsideOffer: boolean; outsideOfferIsReal: boolean } {
  if (employee.personality === 'bluffer') {
    const claimed = rng.chance(NEGOTIATION.BLUFF_CLAIM_CHANCE);
    if (!claimed) return { claimedOutsideOffer: false, outsideOfferIsReal: false };
    return { claimedOutsideOffer: true, outsideOfferIsReal: rng.chance(NEGOTIATION.BLUFF_TRUTH_CHANCE) };
  }

  const hasRealLeverage = marketGapPercent(employee) >= NEGOTIATION.REAL_OUTSIDE_OFFER_GAP;
  return { claimedOutsideOffer: hasRealLeverage, outsideOfferIsReal: hasRealLeverage };
}

/** 협상 세션을 연다. 타사 오퍼 블러핑 여부도 여기서 미리 굴린다. */
export function startNegotiation(employee: Employee, rng: Rng): NegotiationSession {
  const { claimedOutsideOffer, outsideOfferIsReal } = rollOutsideOffer(employee, rng);

  const base: NegotiationSession = {
    employeeId: employee.id,
    round: 1,
    maxRounds: NEGOTIATION.MAX_ROUNDS,
    currentOffer: 0,
    modifierBonus: 0,
    thresholdRelief: 0,
    history: [],
    usedCards: [],
    claimedOutsideOffer,
    outsideOfferIsReal,
    personality: employee.personality,
    settled: false,
    outcome: null,
  };

  if (!claimedOutsideOffer) return base;

  const opening = pickOutsideOfferDialogue(employee.personality, outsideOfferIsReal, rng);
  return {
    ...base,
    openingLine: opening.line,
    ...(opening.hint !== undefined ? { openingHint: opening.hint } : {}),
  };
}

/**
 * 이 라운드에 직원이 수락할 최소 인상률 문턱 (%).
 * 성격 성향과 신뢰(높을수록 문턱이 낮아짐), 라운드 경과(성격별 양보 속도)만 반영한
 * "기본" 문턱이다. 타사 오퍼 프리미엄과 압박 카드 보정은 `playRound` 에서 더한다.
 */
export function acceptanceThreshold(employee: Employee, round: number): number {
  const raw =
    employee.expectedRaise +
    NEGOTIATION.PERSONALITY_THRESHOLD[employee.personality] -
    NEGOTIATION.TRUST_THRESHOLD_RELIEF * (employee.trust / 100) -
    NEGOTIATION.PERSONALITY_CONCESSION_PER_ROUND[employee.personality] * (round - 1);
  return Math.max(raw, NEGOTIATION.MIN_THRESHOLD);
}

/** 진짜 타사 오퍼가 있을 때 문턱에 더해지는 프리미엄 (%p). */
function outsideOfferPremium(employee: Employee, session: NegotiationSession): number {
  if (!session.claimedOutsideOffer || !session.outsideOfferIsReal) return 0;
  return Math.max(0, marketGapPercent(employee)) * NEGOTIATION.OUTSIDE_OFFER_THRESHOLD_WEIGHT;
}

/** 한 라운드를 진행한다. 인자로 받은 session/employee 는 변형하지 않는다. */
export function playRound(
  session: NegotiationSession,
  employee: Employee,
  card: NegotiationCard,
  rng: Rng,
): { session: NegotiationSession; employee: Employee; result: NegotiationRoundResult } {
  if (session.settled) {
    throw new Error('이미 종료된 협상 세션에는 카드를 낼 수 없습니다.');
  }

  let currentOffer = session.currentOffer;
  let modifierBonus = session.modifierBonus;
  let thresholdRelief = session.thresholdRelief;
  let usedCards = session.usedCards;
  let workingEmployee = employee;

  const alreadyUsed = (type: NegotiationCardType): boolean => usedCards.includes(type);

  switch (card.type) {
    case 'offerRaise': {
      currentOffer = card.value ?? session.currentOffer;
      break;
    }
    case 'bonus': {
      if (!alreadyUsed('bonus')) {
        modifierBonus += NEGOTIATION.BONUS_RAISE_EQUIVALENT;
        usedCards = [...usedCards, 'bonus'];
      }
      break;
    }
    case 'promotion': {
      if (!alreadyUsed('promotion')) {
        modifierBonus += NEGOTIATION.PROMOTION_RAISE_EQUIVALENT;
        usedCards = [...usedCards, 'promotion'];
      }
      break;
    }
    case 'pressure': {
      if (!alreadyUsed('pressure')) {
        thresholdRelief += NEGOTIATION.PRESSURE_THRESHOLD_REDUCTION;
        usedCards = [...usedCards, 'pressure'];
        // 신뢰가 즉시 깎인다. TRUST_THRESHOLD_RELIEF 항을 통해 문턱을 아주 살짝
        // 올리는 역효과도 있지만, PRESSURE_THRESHOLD_REDUCTION 의 직접 효과가
        // 훨씬 커서 전체적으로는 문턱이 내려간다 — "대가는 있지만 효과는 확실하다."
        workingEmployee = {
          ...workingEmployee,
          trust: clampStat(workingEmployee.trust - NEGOTIATION.PRESSURE_TRUST_COST),
        };
      }
      break;
    }
    case 'empathy': {
      workingEmployee = {
        ...workingEmployee,
        satisfaction: clampStat(workingEmployee.satisfaction + NEGOTIATION.EMPATHY_SATISFACTION_BONUS),
      };
      break;
    }
    case 'delay': {
      // 조건을 바꾸지 않는다. 라운드가 지나며 생기는 성격별 자연 양보에 기댄다.
      break;
    }
  }

  const workingSession: NegotiationSession = {
    ...session,
    currentOffer,
    modifierBonus,
    thresholdRelief,
    usedCards,
  };

  const threshold = Math.max(
    acceptanceThreshold(workingEmployee, session.round) +
      outsideOfferPremium(workingEmployee, workingSession) -
      thresholdRelief,
    NEGOTIATION.MIN_THRESHOLD,
  );
  const effectiveOffer = currentOffer + modifierBonus;
  const gap = threshold - effectiveOffer;

  let reaction: NegotiationReaction;
  let counterRaise: number | undefined;
  let outcome: NegotiationOutcome = null;
  let agreedRaise: number | undefined;

  if (gap <= 0) {
    reaction = 'accept';
    outcome = 'accepted';
    // 실제 연봉에 반영되는 건 순수 인상률뿐이다. bonus/promotion 환산치는
    // "설득 수단"일 뿐 기본급을 올리지 않는다.
    agreedRaise = currentOffer;
  } else {
    const isFinalRound = session.round >= session.maxRounds;
    const tolerance =
      NEGOTIATION.REJECT_GAP_BASE * NEGOTIATION.PERSONALITY_REJECT_TOLERANCE[session.personality];
    // 실제 금액(offerRaise)이 걸려있을 때만 "너무 낮다"는 이유로 결렬될 수 있다.
    // pressure/bonus/empathy/delay 처럼 숫자를 안 던진 카드만으로는, 라운드가
    // 남아있는 한 아무리 격차가 커도 결렬되지 않는다 — 아직 아무 것도 거절당한
    // 적이 없기 때문이다. (라운드 소진에 의한 결렬은 카드 종류와 무관하게 적용.)
    const gapTooLarge = card.type === 'offerRaise' && gap > tolerance;

    if (isFinalRound || gapTooLarge) {
      reaction = 'reject';
      outcome = 'failed';
    } else {
      reaction = 'counter';
      counterRaise = Math.max(
        0,
        Math.max(0, threshold - modifierBonus) + NEGOTIATION.PERSONALITY_COUNTER_MARKUP[session.personality],
      );
    }
  }

  const dialogue = pickNegotiationDialogue(session.personality, reaction, rng);
  const result: NegotiationRoundResult = {
    card: card.type,
    reaction,
    line: dialogue.line,
    ...(counterRaise !== undefined ? { counterRaise } : {}),
    ...(dialogue.hint !== undefined ? { hint: dialogue.hint } : {}),
  };

  const nextSession: NegotiationSession = {
    ...workingSession,
    round: session.round + 1,
    history: [...session.history, result],
    settled: reaction !== 'counter',
    outcome,
    ...(agreedRaise !== undefined ? { agreedRaise } : {}),
  };

  return { session: nextSession, employee: workingEmployee, result };
}

/** 협상 종료 결과를 직원 스탯에 반영한다. 세션이 끝나지 않았으면 원본을 그대로 돌려준다. */
export function settleNegotiation(session: NegotiationSession, employee: Employee): Employee {
  if (!session.settled || session.outcome === null) return employee;

  if (session.outcome === 'accepted') {
    return {
      ...employee,
      trust: clampStat(employee.trust + NEGOTIATION.SUCCESS_TRUST_BONUS),
      satisfaction: clampStat(employee.satisfaction + NEGOTIATION.SUCCESS_SATISFACTION_BONUS),
    };
  }

  return {
    ...employee,
    trust: clampStat(employee.trust - NEGOTIATION.FAILURE_TRUST_PENALTY),
    satisfaction: clampStat(employee.satisfaction - NEGOTIATION.FAILURE_SATISFACTION_PENALTY),
  };
}
