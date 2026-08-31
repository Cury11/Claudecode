/**
 * 연봉협상 관련 타입. 실제 엔진 구현은 M3.
 * 여기서는 engine 시그니처가 참조할 최소 형태만 정의한다.
 */
import type { Personality } from './employee';

/** 플레이어가 협상 라운드에서 낼 수 있는 카드. */
export type NegotiationCardType =
  | 'offerRaise' // 인상률 제시
  | 'bonus' // 성과급/복지 대체 제안
  | 'promotion' // 승진 카드
  | 'pressure' // 압박 ("회사가 어렵다")
  | 'empathy' // 공감
  | 'delay'; // 지연

export interface NegotiationCard {
  type: NegotiationCardType;
  /** offerRaise/bonus 에서 사용하는 수치 (인상률 % 또는 금액 만원). */
  value?: number;
}

/** 직원의 라운드 응답. */
export type NegotiationReaction = 'accept' | 'reject' | 'counter';

export interface NegotiationRoundResult {
  reaction: NegotiationReaction;
  /** 역제안 인상률 (%). reaction === 'counter' 일 때만 존재. */
  counterRaise?: number;
  /** 화면에 출력할 직원 대사. */
  line: string;
  /** 플레이어가 추론에 쓸 힌트 문구. 없을 수도 있다. */
  hint?: string;
}

/** 협상 1건의 진행 상태. */
export interface NegotiationSession {
  employeeId: string;
  round: number;
  maxRounds: number;
  /** 현재 테이블에 올라와 있는 제시 인상률 (%). */
  currentOffer: number;
  history: NegotiationRoundResult[];
  /** 직원이 타사 오퍼를 주장했는가. */
  claimedOutsideOffer: boolean;
  /** 그 주장이 실제인가 (숨김). bluffer 판정용. */
  outsideOfferIsReal: boolean;
  personality: Personality;
  settled: boolean;
}
