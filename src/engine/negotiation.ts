/**
 * 연봉협상 엔진. 구현 예정: M3 (★ 핵심).
 *
 * 규칙(기획): 최대 5라운드. 수락 판정 = f(제시 인상률 vs expectedRaise, trust,
 * personality, 라운드 수). UI 를 붙이기 전에 이 파일과 테스트를 먼저 완성할 것.
 */
import type { Employee } from '../types/employee';
import type {
  NegotiationCard,
  NegotiationRoundResult,
  NegotiationSession,
} from '../types/negotiation';
import type { Rng } from '../utils/rng';
import { notImplemented } from './notImplemented';

/** 협상 세션을 연다. 타사 오퍼 블러핑 여부도 여기서 미리 굴린다. */
export function startNegotiation(
  _employee: Employee,
  _rng: Rng,
): NegotiationSession {
  return notImplemented('startNegotiation', 'M3');
}

/** 이 인상률을 직원이 수락할 최소 문턱 (%). */
export function acceptanceThreshold(
  _employee: Employee,
  _round: number,
): number {
  return notImplemented('acceptanceThreshold', 'M3');
}

/** 한 라운드를 진행한다. 세션은 변형하지 않고 새 세션을 반환한다. */
export function playRound(
  _session: NegotiationSession,
  _employee: Employee,
  _card: NegotiationCard,
  _rng: Rng,
): { session: NegotiationSession; result: NegotiationRoundResult } {
  return notImplemented('playRound', 'M3');
}

/** 협상 종료 결과를 직원 스탯에 반영한다. */
export function settleNegotiation(
  _session: NegotiationSession,
  _employee: Employee,
): Employee {
  return notImplemented('settleNegotiation', 'M3');
}
