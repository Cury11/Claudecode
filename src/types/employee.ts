/**
 * 직원 데이터 모델.
 *
 * 이 게임의 핵심은 정보 비대칭이다. 따라서 직원 스탯을
 * "공개(플레이어가 볼 수 있음)" 와 "숨김(engine 내부 전용)" 으로
 * **타입 수준에서** 분리한다.
 *
 * - UI 컴포넌트에는 `PublicEmployeeView` 만 전달한다.
 * - `Employee`(숨김 포함) 는 engine/store 내부와 디버그 패널에서만 사용한다.
 */

/** 직무. 신입은 직무 미배정 상태의 별도 트랙으로 취급한다. */
export type EmployeeRole = '개발' | '영업' | '디자인' | '경영지원' | '신입';

/** 겉으로 보이는 기분. 숨김 만족도에 노이즈를 섞은 신호다. */
export type MoodLevel = 'terrible' | 'bad' | 'neutral' | 'good' | 'great';

/**
 * 협상 성향.
 * - aggressive: 강경 요구형. 높게 부르고 잘 안 물러선다.
 * - accommodating: 수용형. 낮은 제시도 받아들이지만 불만이 조용히 쌓인다.
 * - observer: 눈치형. 동료 인상률 소문에 민감하다.
 * - bluffer: 블러핑형. 없는 타사 오퍼를 들먹인다.
 */
export type Personality = 'aggressive' | 'accommodating' | 'observer' | 'bluffer';

/** 재직 상태. */
export type EmploymentStatus = 'active' | 'resigned';

/** 인사평가 등급. */
export type EvaluationGrade = 'S' | 'A' | 'B' | 'C' | 'D';

/**
 * 부여된 등급이 직원의 자기 인식(성과 점수) 대비 어땠는가.
 * - underrated: 자기 인식보다 낮은 등급 (부당하다고 느낌)
 * - fair: 자기 인식과 일치
 * - generous: 자기 인식보다 높은 등급 (후하다고 느낌)
 */
export type EvaluationReactionType = 'underrated' | 'fair' | 'generous';

/** 면담 요청(재고 여지 있음)인지, 이미 마음을 굳힌 사직서인지. */
export type ResignationEventKind = 'meetingRequest' | 'resignation';

/** 플레이어에게 공개되는 스탯. UI 는 이 형태만 받는다. */
export interface EmployeePublicStats {
  id: string;
  name: string;
  role: EmployeeRole;
  /** 카드에 노출되는 한 줄 소개. */
  intro: string;
  /** 근속 연차 (년). */
  tenure: number;
  /** 현재 연봉 (만원 단위). */
  salary: number;
  status: EmploymentStatus;

  /** 0~100. 올해 성과. */
  performance: number;
  /** 0~100. 역량 (매출 기여 계수). */
  skill: number;
  /** 겉으로 보이는 기분 = 숨김 만족도 + 노이즈. */
  visibleMood: MoodLevel;

  /** 작년에 부여한 평가 등급. 첫 해는 null. */
  lastGrade: EvaluationGrade | null;
  /** 작년 인상률 (%). 첫 해는 null. */
  lastRaiseRate: number | null;
}

/** 플레이어에게 숨겨지는 스탯. engine 내부와 디버그 패널만 접근한다. */
export interface EmployeeHiddenStats {
  /** 0~100. 진짜 만족도. */
  satisfaction: number;
  /** 0~100. 사장에 대한 신뢰. */
  trust: number;
  /** 기대 인상률 (%). */
  expectedRaise: number;
  /** 시장가치 = 이직 시 받을 수 있는 연봉 (만원). */
  marketValue: number;
  /** 0~100. 퇴사위험. 다른 값들로부터 파생 계산된다. */
  quitRisk: number;
  personality: Personality;
}

/** 숨김 스탯을 포함한 완전한 직원 데이터. engine/store 전용. */
export interface Employee extends EmployeePublicStats, EmployeeHiddenStats {}

/**
 * UI 로 넘기는 읽기 전용 공개 뷰.
 * 숨김 필드가 절대 섞이지 않도록 `never` 로 봉인한다.
 */
export type PublicEmployeeView = Readonly<EmployeePublicStats> & {
  readonly [K in keyof EmployeeHiddenStats]?: never;
};
