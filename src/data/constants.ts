/**
 * 게임 수치 상수 모음.
 *
 * 규칙: 로직에 매직 넘버를 하드코딩하지 않는다. 전부 여기에 모은다.
 * 아래 값은 전부 **가안**이며 M6 밸런싱 시뮬레이션(`scripts/simulate.ts`)으로
 * 조정할 대상이다. TODO(balance) 주석이 붙은 항목이 특히 그렇다.
 */

/** 세이브 구조 버전. 저장 포맷이 깨지는 변경 시 올린다. */
export const SAVE_VERSION = 2; // M3: YearProgress.failedNegotiationIds 추가
export const SAVE_KEY = 'insa-ga-mansa/save';

/** 게임 시작 연도. */
export const START_YEAR = 1;

// ─────────────────────────────────────────────────────────
// 재무
// ─────────────────────────────────────────────────────────
export const FINANCE = {
  /**
   * 초기 회사 자금 (만원).
   * M6 시뮬레이션(scripts/simulate.ts, 정책 3종 × 300시드 × 5년)으로 검증됨:
   * REVENUE_PER_POINT 가 0.9일 땐 "0% 인상만 반복하는 최고로 짠 정책"조차
   * 5년 완주율 0% — 관리 실력과 무관하게 항상 파산했다. 이는 "실력을 보상하는
   * 경영 시뮬레이션"이라는 목표에 맞지 않아 REVENUE_PER_POINT 를 1.2 로 올렸다
   * (효과는 그 상수 쪽에 기록). 이 자금은 그 이후에도 남는 "균형 잡힌 사장"과
   * "극단적 사장"의 격차를 벌리는 초기 완충 역할이다.
   */
  INITIAL_CASH: 30_000,

  /**
   * 매출 계수. 매출 = Σ(skill × performance × REVENUE_PER_POINT) + BASE_REVENUE.
   *
   * 결정됨(M6, 시뮬레이션 데이터 기반): 0.9 → 1.2.
   * 0.9 였을 때는 등급을 박하게 주고 인상률 0%로 버티는 "최고로 짠 정책"도
   * 5년 완주율 0%(300/300 파산, 평균 2.9년차 파산)였다 — 인건비를 아무리
   * 아껴도 이길 수 없는 구조였다. 1.2 는 등급을 자기 인식대로 주고 5~15%
   * 인상하는 "균형 정책"만 5년 완주율 81%(짠돌이/퍼주기 정책은 여전히 0%)가
   * 되도록 맞춘 값이며, 인건비 대비 매출 비율도 이 상수가 원래 목표하던
   * 1.3~1.6배 구간의 하단(1.32배)에 정확히 들어온다.
   * TODO(balance): "균형 정책" 19% 실패율이 세 정책 표본만으로 낸 근사치다.
   *   더 다양한(카드 활용, 선택적 카운터오퍼 등) 정책을 시뮬레이터에 추가하면
   *   더 정교하게 맞출 수 있다.
   */
  REVENUE_PER_POINT: 1.2,
  /** 인력과 무관한 고정 매출 (만원). */
  BASE_REVENUE: 12_000,
  /**
   * 게임 시작 시 표시할 작년 매출 (만원).
   * `calcRevenue(createInitialEmployees())` 실계산값(69,381.6)을 반올림한 것 —
   * 프리셋 스탯이나 REVENUE_PER_POINT 를 바꾸면 이 값도 다시 계산해서 맞출 것.
   */
  INITIAL_REVENUE: 69_382,

  /** 연봉 외 고정 운영비 (만원/년). 임대료·서버비 등. */
  FIXED_COST_PER_YEAR: 9_000,
  /** 4대보험·퇴직금 등 연봉 대비 부대 인건비 배율. */
  LABOR_COST_MULTIPLIER: 1.2,

  /** 게임오버: 자금이 이 값 미만이면 파산. */
  BANKRUPT_CASH: 0,
  /** 게임오버: 재직 인원이 이 값 미만이면 업무 마비. */
  MIN_HEADCOUNT: 4,
} as const;

// ─────────────────────────────────────────────────────────
// 인사평가
// ─────────────────────────────────────────────────────────
export const EVALUATION = {
  /** 등급별 "직원이 스스로 납득하는" 성과 점수 하한. */
  GRADE_PERFORMANCE_FLOOR: { S: 88, A: 75, B: 58, C: 42, D: 0 },
  /** 등급별 기본 인상 기대 보정 (%p). 좋은 등급을 받으면 기대치도 함께 오른다. */
  GRADE_EXPECTATION_BONUS: { S: 4, A: 2, B: 0, C: -1, D: -2 },

  /**
   * 자기 인식보다 낮은 등급을 받았을 때의 신뢰 하락.
   * 하락폭 = (자기인식 성과 − 등급 하한) × TRUST_DROP_PER_GAP.
   * TODO(balance): 한 번의 저평가로 신뢰가 반토막 나면 너무 가혹하다.
   */
  TRUST_DROP_PER_GAP: 0.45,
  SATISFACTION_DROP_PER_GAP: 0.3,
  /** 후한 등급을 줬을 때의 신뢰/만족도 상승 (격차 1점당). 하락보다 완만하게. */
  TRUST_GAIN_PER_GAP: 0.2,
  SATISFACTION_GAIN_PER_GAP: 0.25,
} as const;

// ─────────────────────────────────────────────────────────
// 연봉협상
// ─────────────────────────────────────────────────────────
export const NEGOTIATION = {
  MAX_ROUNDS: 5,

  /** 성격별 수락 문턱 보정 (%p). 양수면 더 높은 인상률을 요구한다. */
  PERSONALITY_THRESHOLD: {
    aggressive: 2.5,
    accommodating: -2.0,
    observer: 0,
    bluffer: 1.5,
  },
  /** 성격별 라운드가 지날수록 물러서는 정도 (%p/라운드). */
  PERSONALITY_CONCESSION_PER_ROUND: {
    aggressive: 0.4,
    accommodating: 1.4,
    observer: 0.8,
    bluffer: 1.0,
  },

  /** 신뢰 100 기준으로 수락 문턱을 최대 몇 %p 낮춰주는가. */
  TRUST_THRESHOLD_RELIEF: 3.0,
  /** 수락 문턱의 하한. 마이너스 인상률(연봉 삭감)을 기대하진 않는다. */
  MIN_THRESHOLD: 0,

  /** bluffer 가 타사 오퍼를 주장할 확률. */
  BLUFF_CLAIM_CHANCE: 0.6,
  /** 그 주장이 실제일 확률 (bluffer 기준). 다른 성격은 시장가치로 판정. */
  BLUFF_TRUTH_CHANCE: 0.25,
  /**
   * bluffer 가 아닌 직원이 "진짜" 타사 오퍼를 주장하려면 필요한 최소 시장가치 격차 (%).
   * 이 기준을 못 넘으면 애초에 꺼내지 않는다 — 즉, bluffer 외 성격은 절대 거짓말하지 않는다.
   */
  REAL_OUTSIDE_OFFER_GAP: 15,
  /** 진짜 타사 오퍼가 있을 때, 시장가치 격차(%) 가 수락 문턱에 더해지는 비율. */
  OUTSIDE_OFFER_THRESHOLD_WEIGHT: 0.3,

  /** 성과급 1회 지급이 인상률 몇 %p 만큼의 만족을 대체하는가. */
  BONUS_RAISE_EQUIVALENT: 0.6,
  /** 승진 카드의 인상률 환산 가치 (%p). */
  PROMOTION_RAISE_EQUIVALENT: 3.0,
  /** 압박 카드: 신뢰 하락량. 성공하면 기대치를 낮추지만 대가가 있다. */
  PRESSURE_TRUST_COST: 6,
  /** 압박 카드 성공 시 수락 문턱이 낮아지는 정도 (%p, 1회성이지만 세션 내내 유지). */
  PRESSURE_THRESHOLD_REDUCTION: 3,
  /** 공감 카드: 협상 숫자와 무관하게 즉시 오르는 만족도. */
  EMPATHY_SATISFACTION_BONUS: 3,

  /**
   * 결렬 판정 기준. gap(문턱 − 제시안) 이 이 값(성격 배율 적용)을 넘으면
   * 라운드가 남아있어도 역제안 없이 바로 결렬된다. offerRaise 로 실제 숫자를
   * 던졌을 때만 적용된다 — pressure/bonus/empathy/delay 처럼 숫자 없는
   * 카드만으로는 결렬되지 않는다 (engine/negotiation.ts 의 playRound 참고).
   * TODO(balance): aggressive 배율 0.7 이 실제 플레이에서 너무 조급하게
   *   느껴지는지는 플레이테스트로 확인할 것.
   */
  REJECT_GAP_BASE: 8,
  PERSONALITY_REJECT_TOLERANCE: {
    aggressive: 0.7,
    accommodating: 1.5,
    observer: 1.0,
    bluffer: 1.0,
  },
  /** 역제안 시, 문턱 대비 얼마나 더(또는 덜) 부르는가 (%p). 성격별 협상 스타일. */
  PERSONALITY_COUNTER_MARKUP: {
    aggressive: 2.0,
    accommodating: -0.5,
    observer: 0.5,
    bluffer: 1.5,
  },

  /** 협상 타결/결렬 후 즉시 반영되는 신뢰·만족도 변동. */
  SUCCESS_TRUST_BONUS: 2,
  SUCCESS_SATISFACTION_BONUS: 2,
  FAILURE_TRUST_PENALTY: 5,
  FAILURE_SATISFACTION_PENALTY: 5,
} as const;

// ─────────────────────────────────────────────────────────
// 형평성 / 소문
// ─────────────────────────────────────────────────────────
export const EQUITY = {
  /** 인상률 확정 후 소문이 퍼질 확률. */
  RUMOR_CHANCE: 0.45,
  /** 동료 평균 대비 인상률 격차 1%p 당 만족도 변동. */
  SATISFACTION_PER_GAP: 2.0,
  /** observer 유형의 소문 민감도 배율. */
  OBSERVER_SENSITIVITY: 2.2,
} as const;

// ─────────────────────────────────────────────────────────
// 퇴사위험
// ─────────────────────────────────────────────────────────
export const RETENTION = {
  /**
   * quitRisk 가중치. 파생식:
   *   quitRisk = clamp(
   *     BASE
   *     + (100 - satisfaction) * SATISFACTION_W
   *     + (100 - trust)        * TRUST_W
   *     + marketGapPercent     * MARKET_GAP_W
   *     - reputation           * REPUTATION_W
   *   , 0, 100)
   * marketGapPercent = (marketValue - salary) / salary * 100
   * TODO(balance): 각 가중치 합이 위험도를 지나치게 빨리 100 으로 밀지 않는지 확인.
   */
  BASE: 5,
  SATISFACTION_W: 0.35,
  TRUST_W: 0.2,
  MARKET_GAP_W: 0.9,
  REPUTATION_W: 0.15,

  /** 이 값을 넘으면 면담 요청(재고의 여지 있음) 이벤트가 발생한다. */
  RESIGN_EVENT_THRESHOLD: 60,
  /**
   * 이 값을 넘으면 면담 없이 곧장 사직서 이벤트가 뜬다 — 이미 마음을 굳힌 상태라
   * 카운터오퍼/설득으로 되돌릴 수 없다. TODO(balance): 85 가 "너무 늦기 전에
   * 손쓸 시간"을 충분히 주는지 플레이테스트 필요.
   */
  RESIGN_INSTANT_THRESHOLD: 85,
  /** 면담에서 아무 조치도 안 했을 때(방치) 실제 퇴사로 이어질 확률의 기울기 (초과 1점당). */
  RESIGN_CHANCE_PER_POINT: 0.015,

  /** 설득: 기본 완화율(퇴사 확률을 얼마나 낮추는가) + 신뢰가 높을수록 추가로 낮아지는 비율. */
  PERSUADE_MITIGATION_BASE: 0.3,
  PERSUADE_MITIGATION_TRUST_BONUS: 0.4,
  /** 설득 성공 시 즉시 오르는 신뢰/만족도. */
  PERSUADE_SUCCESS_TRUST_BONUS: 4,
  PERSUADE_SUCCESS_SATISFACTION_BONUS: 5,

  /**
   * 카운터오퍼: 필요 인상률 = 기대인상률 + (quitRisk − 임계치) × 이 값.
   * 위기가 심할수록 웬만한 인상률로는 안 통한다.
   */
  COUNTER_OFFER_SEVERITY_WEIGHT: 0.3,
  /** 카운터오퍼 성공(잔류) 시 즉시 오르는 신뢰/만족도. 설득보다 화끈하다. */
  COUNTER_OFFER_SUCCESS_TRUST_BONUS: 8,
  COUNTER_OFFER_SUCCESS_SATISFACTION_BONUS: 10,

  /** 퇴사자 1명당 남은 직원의 업무 부하 증가 → performance/만족도 하락. */
  OVERLOAD_PERFORMANCE_PENALTY: 4,
  OVERLOAD_SATISFACTION_PENALTY: 6,
} as const;

// ─────────────────────────────────────────────────────────
// 성과 재산출 (해가 바뀔 때)
// ─────────────────────────────────────────────────────────
export const PERFORMANCE = {
  /**
   * 다음 해 성과 = skill × SKILL_WEIGHT + satisfaction × SATISFACTION_WEIGHT + 노이즈.
   * 역량이 기본기지만, 사기(만족도)가 실제로 낸 성과를 좌우한다는 의도.
   * TODO(balance): 두 가중치 합이 1 이 아니라 0.9 인 이유는 노이즈에 여유를 주기
   *   위함인데, 그 결과 장기적으로 성과가 서서히 깎이는 경향은 없는지 M6 에서 검증.
   */
  SKILL_WEIGHT: 0.6,
  SATISFACTION_WEIGHT: 0.3,
  /** 노이즈 폭 (±). */
  NOISE: 10,
} as const;

// ─────────────────────────────────────────────────────────
// 신규 채용
// ─────────────────────────────────────────────────────────
export const HIRING = {
  NEWCOMER: {
    SALARY: 2_800,
    SKILL_RANGE: [35, 50] as const,
    PERFORMANCE_RANGE: [30, 50] as const,
    EXPECTED_RAISE: 6,
  },
  EXPERIENCED: {
    SALARY: 5_200,
    SKILL_RANGE: [65, 85] as const,
    PERFORMANCE_RANGE: [55, 75] as const,
    EXPECTED_RAISE: 8,
  },
  /** 새로 합류한 직원의 초기 만족도/신뢰 — 앙금 없는 백지 상태로 시작한다. */
  INITIAL_SATISFACTION: 65,
  INITIAL_TRUST: 60,
  /** 시장가치 = 합의된 연봉 × 이 배율 (막 이직해온 만큼 살짝 웃도는 정도). */
  MARKET_VALUE_MULTIPLIER: 1.05,
} as const;

// ─────────────────────────────────────────────────────────
// 평판
// ─────────────────────────────────────────────────────────
export const REPUTATION = {
  MIN: -100,
  MAX: 100,
  /** 퇴사자 1명당 평판 하락. */
  PER_RESIGNATION: -4,
  /** 평균 인상률이 물가상승률을 밑돌 때의 평판 하락 (1%p 당). */
  PER_UNDER_INFLATION_POINT: -1.5,
  /** 기준 물가상승률 (%). TODO(balance): 연차별로 변동시킬지 결정 필요. */
  INFLATION_RATE: 2.5,
  /** 연말 리포트에서 "퇴사율이 높았다"로 분류하는 기준 (%). */
  HIGH_TURNOVER_THRESHOLD: 20,
} as const;

// ─────────────────────────────────────────────────────────
// 기분 표시 (숨김 만족도 → 공개 mood)
// ─────────────────────────────────────────────────────────
export const MOOD = {
  /** 만족도에 섞이는 노이즈 폭 (±). 이 때문에 mood 는 만족도의 부정확한 신호다. */
  NOISE: 12,
  /** mood 등급 경계 (노이즈 적용 후 값 기준). */
  THRESHOLDS: { great: 80, good: 62, neutral: 42, bad: 25 },
} as const;
