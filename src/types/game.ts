import type { Employee, EvaluationGrade } from './employee';

/** 1년 사이클의 페이즈. */
export type GamePhase =
  | 'evaluation'
  | 'negotiation'
  | 'salary'
  | 'retention'
  | 'yearEnd';

export const PHASE_ORDER: readonly GamePhase[] = [
  'evaluation',
  'negotiation',
  'salary',
  'retention',
  'yearEnd',
] as const;

export const PHASE_LABEL: Record<GamePhase, string> = {
  evaluation: '인사평가',
  negotiation: '연봉협상',
  salary: '연봉책정',
  retention: '퇴사방어',
  yearEnd: '연말정산',
};

export interface CompanyState {
  year: number;
  /** 회사 자금 (만원). */
  cash: number;
  /** 연 매출 (만원). 직원 성과 총합의 함수. */
  revenue: number;
  /** -100(블랙) ~ +100(화이트). 사장 평판. */
  reputation: number;
}

/**
 * 게임 종료 사유. 진행 중이면 null.
 * - bankrupt: 자금 고갈.
 * - understaffed: 재직 인원 부족.
 * - reputation: 평판이 바닥(-100)까지 떨어짐 — 악덕기업으로 낙인찍혀 더 이상
 *   사람을 구할 수도, 사업을 지속할 수도 없다 (M6 에서 추가된 세 번째 실패 엔딩).
 */
export type GameOverReason = 'bankrupt' | 'understaffed' | 'reputation' | null;

/** 올해 사이클 동안 누적되는 진행 데이터. 연말정산 후 초기화된다. */
export interface YearProgress {
  /** 직원 id → 올해 부여한 평가 등급. */
  grades: Record<string, EvaluationGrade>;
  /** 직원 id → 협상에서 합의된 인상률 (%). 연봉책정(M4)에서 실제 연봉에 반영된다. */
  settledRaises: Record<string, number>;
  /** 협상이 결렬(또는 시간 초과)된 직원 id 목록. */
  failedNegotiationIds: string[];
  /** 올해 퇴사한 직원 id 목록. */
  resignedIds: string[];
}

export interface GameState {
  /** 세이브 호환성 판별용. 구조가 바뀌면 올린다. */
  saveVersion: number;
  /** 시드 RNG 의 현재 상태. 저장/복원되어야 재현성이 유지된다. */
  rngSeed: number;
  company: CompanyState;
  employees: Employee[];
  phase: GamePhase;
  yearProgress: YearProgress;
  gameOver: GameOverReason;
}
