/**
 * 연봉협상 관련 타입.
 *
 * 협상은 라운드제(최대 5라운드)로 진행된다. 매 라운드 플레이어가 카드를 하나
 * 내면 직원이 accept(수락)/counter(역제안)/reject(결렬) 중 하나로 반응한다.
 */
import type { Personality } from './employee';

/** 플레이어가 협상 라운드에서 낼 수 있는 카드. */
export type NegotiationCardType =
  | 'offerRaise' // 인상률 제시
  | 'bonus' // 성과급/복지 대체 제안 (1회성, 인상률 환산 가치만큼 효과를 보탠다)
  | 'promotion' // 승진 카드 (1회성, bonus 보다 큰 환산 가치)
  | 'pressure' // 압박("회사가 어렵다") — 기대치를 낮추지만 신뢰를 깎는다
  | 'empathy' // 공감 — 협상 숫자엔 영향 없지만 만족도를 소폭 올린다
  | 'delay'; // 지연 — 조건 변경 없이 라운드만 소모한다 (라운드 경과에 따른 자연 양보를 노림)

export interface NegotiationCard {
  type: NegotiationCardType;
  /** offerRaise 에서 제시할 인상률 (%). 다른 카드 타입에는 쓰이지 않는다. */
  value?: number;
}

/** 직원의 라운드 응답. */
export type NegotiationReaction = 'accept' | 'reject' | 'counter';

export interface NegotiationRoundResult {
  /** 이 결과를 만든 카드. 히스토리 표시에 쓰인다. */
  card: NegotiationCardType;
  reaction: NegotiationReaction;
  /** 역제안 인상률 (%). reaction === 'counter' 일 때만 존재. */
  counterRaise?: number;
  /** 화면에 출력할 직원 대사. */
  line: string;
  /** 플레이어가 추론에 쓸 힌트 문구. 없을 수도 있다. */
  hint?: string;
}

/** 협상 최종 결과. 진행 중이면 null. */
export type NegotiationOutcome = 'accepted' | 'failed' | null;

/** 협상 1건의 진행 상태. */
export interface NegotiationSession {
  employeeId: string;
  /** 다음에 진행할 라운드 번호 (1부터 시작). */
  round: number;
  maxRounds: number;
  /** 현재 테이블에 올라와 있는 인상률 제시안 (%). 아직 제시하지 않았으면 0. */
  currentOffer: number;
  /** bonus/promotion 카드로 누적된 1회성 보정치 (%p 환산). 합의 시 실제 연봉엔 반영되지 않는다. */
  modifierBonus: number;
  /** pressure 카드로 낮아진 기대치 보정 (%p). 한 번 쓰면 세션 내내 유지된다. */
  thresholdRelief: number;
  history: NegotiationRoundResult[];
  /** 이미 사용한 1회성 카드 (bonus/promotion/pressure 중복 사용 방지). */
  usedCards: NegotiationCardType[];
  /** 직원이 타사 오퍼를 주장했는가. */
  claimedOutsideOffer: boolean;
  /** 그 주장이 실제인가 (숨김). 플레이어는 대사·힌트로만 추론할 수 있다. */
  outsideOfferIsReal: boolean;
  /** claimedOutsideOffer 일 때 세션 시작과 동시에 나오는 대사. */
  openingLine?: string;
  openingHint?: string;
  personality: Personality;
  settled: boolean;
  outcome: NegotiationOutcome;
  /** outcome === 'accepted' 일 때 합의된 인상률 (%). 보너스/승진 환산치는 제외한 순수 연봉 인상분. */
  agreedRaise?: number;
}
