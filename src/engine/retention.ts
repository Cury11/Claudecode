/**
 * 퇴사위험 / 퇴사방어 / 신규 채용.
 *
 * 규칙(기획): quitRisk 는 파생값이다. 만족도↓, 신뢰↓,
 * (시장가치 − 현재연봉) 격차↑, 평판(블랙)↓ 일수록 상승한다.
 *
 * 임계치를 넘으면 "면담 요청"(재고 여지 있음) 이벤트가 뜬다. 카운터오퍼로
 * 실제 돈을 걸거나, 설득으로 감정에 호소하거나, 방치할 수 있다 — 저성과자는
 * 방치가 전략적으로 이득일 수 있다는 게 기획 의도다. 아주 높으면(임계치+25) 이미
 * 마음을 굳힌 상태라 면담 없이 곧장 사직서가 온다 — 이땐 되돌릴 수 없다.
 */
import { HIRING, RETENTION } from '../data/constants';
import {
  pickRetentionOpeningDialogue,
  pickRetentionOutcomeDialogue,
} from '../data/dialogues/retentionDialogues';
import type {
  Employee,
  EmployeeRole,
  Personality,
  ResignationEventKind,
} from '../types/employee';
import type { CompanyState } from '../types/game';
import type { Rng } from '../utils/rng';
import { applyRaise, clamp, clampStat } from '../utils/math';

export interface ResignationEvent {
  employeeId: string;
  kind: ResignationEventKind;
  /** 이벤트 발생 시점의 quitRisk (디버그/리포트용). */
  quitRisk: number;
  dialogueId: string;
  line: string;
  hint?: string;
}

/** 면담 요청에 대한 플레이어의 대응. */
export type RetentionActionType = 'counterOffer' | 'persuade' | 'ignore';

export interface RetentionOutcome {
  /** 결과가 반영된 새 직원 상태 (잔류 시 스탯 보정, 퇴사 시 status: 'resigned'). */
  employee: Employee;
  stayed: boolean;
  dialogueId: string;
  line: string;
  hint?: string;
}

/** quitRisk 파생 계산. 상수는 `RETENTION` 참조. */
export function deriveQuitRisk(employee: Employee, company: CompanyState): number {
  const marketGapPercent = ((employee.marketValue - employee.salary) / employee.salary) * 100;
  const raw =
    RETENTION.BASE +
    (100 - employee.satisfaction) * RETENTION.SATISFACTION_W +
    (100 - employee.trust) * RETENTION.TRUST_W +
    marketGapPercent * RETENTION.MARKET_GAP_W -
    company.reputation * RETENTION.REPUTATION_W;
  return clampStat(raw);
}

/** 이번 페이즈에 발생할 사직/면담 이벤트 목록. quitRisk 는 여기서 한 번만 계산해 재사용한다. */
export function rollResignationEvents(
  employees: readonly Employee[],
  company: CompanyState,
  rng: Rng,
): ResignationEvent[] {
  const events: ResignationEvent[] = [];

  for (const employee of employees) {
    if (employee.status !== 'active') continue;

    const quitRisk = deriveQuitRisk(employee, company);
    if (quitRisk < RETENTION.RESIGN_EVENT_THRESHOLD) continue;

    const kind: ResignationEventKind =
      quitRisk >= RETENTION.RESIGN_INSTANT_THRESHOLD ? 'resignation' : 'meetingRequest';
    const dialogue = pickRetentionOpeningDialogue(employee.personality, kind, rng);

    events.push({
      employeeId: employee.id,
      kind,
      quitRisk,
      dialogueId: dialogue.id,
      line: dialogue.line,
      ...(dialogue.hint !== undefined ? { hint: dialogue.hint } : {}),
    });
  }

  return events;
}

/** "방치" 를 포함한 모든 경로가 공유하는 기본 퇴사 확률 — 위기의 심각도에 비례한다. */
function baseResignChance(quitRisk: number): number {
  return clamp(RETENTION.RESIGN_CHANCE_PER_POINT * (quitRisk - RETENTION.RESIGN_EVENT_THRESHOLD), 0, 1);
}

/** 면담 요청(meetingRequest)에 대한 플레이어의 대응을 판정한다. */
export function resolveRetentionAction(
  employee: Employee,
  quitRisk: number,
  action: RetentionActionType,
  raisePercent: number,
  rng: Rng,
): RetentionOutcome {
  const baseChance = baseResignChance(quitRisk);
  let stayed: boolean;
  let updated = employee;

  if (action === 'counterOffer') {
    const requiredRaise =
      employee.expectedRaise + (quitRisk - RETENTION.RESIGN_EVENT_THRESHOLD) * RETENTION.COUNTER_OFFER_SEVERITY_WEIGHT;

    if (raisePercent >= requiredRaise) {
      stayed = true;
    } else {
      const relief = requiredRaise > 0 ? clamp(raisePercent / requiredRaise, 0, 1) : 1;
      stayed = !rng.chance(baseChance * (1 - relief));
    }

    if (stayed && raisePercent > 0) {
      updated = {
        ...updated,
        salary: applyRaise(updated.salary, raisePercent),
        trust: clampStat(updated.trust + RETENTION.COUNTER_OFFER_SUCCESS_TRUST_BONUS),
        satisfaction: clampStat(updated.satisfaction + RETENTION.COUNTER_OFFER_SUCCESS_SATISFACTION_BONUS),
      };
    }
  } else if (action === 'persuade') {
    const mitigation = clamp(
      RETENTION.PERSUADE_MITIGATION_BASE + (employee.trust / 100) * RETENTION.PERSUADE_MITIGATION_TRUST_BONUS,
      0,
      1,
    );
    stayed = !rng.chance(baseChance * (1 - mitigation));

    if (stayed) {
      updated = {
        ...updated,
        trust: clampStat(updated.trust + RETENTION.PERSUADE_SUCCESS_TRUST_BONUS),
        satisfaction: clampStat(updated.satisfaction + RETENTION.PERSUADE_SUCCESS_SATISFACTION_BONUS),
      };
    }
  } else {
    // ignore — 전략적 방치. 저성과자라면 이게 오히려 이득일 수 있다.
    stayed = !rng.chance(baseChance);
  }

  if (!stayed) {
    updated = { ...updated, status: 'resigned' };
  }

  const dialogue = pickRetentionOutcomeDialogue(employee.personality, stayed, rng);

  return {
    employee: updated,
    stayed,
    dialogueId: dialogue.id,
    line: dialogue.line,
    ...(dialogue.hint !== undefined ? { hint: dialogue.hint } : {}),
  };
}

/** 사직서(resignation) 이벤트는 되돌릴 여지가 없다 — 그대로 퇴사 처리한다. */
export function resolveInstantResignation(employee: Employee): Employee {
  return { ...employee, status: 'resigned' };
}

/** 퇴사 확정 시 남은 직원의 업무 부하 증가를 반영한다 (연쇄 퇴사 메커니즘). */
export function applyOverload(employees: readonly Employee[], resignedCount: number): Employee[] {
  if (resignedCount <= 0) return employees.map((e) => ({ ...e }));

  return employees.map((e) => {
    if (e.status !== 'active') return { ...e };
    return {
      ...e,
      performance: clampStat(e.performance - RETENTION.OVERLOAD_PERFORMANCE_PENALTY * resignedCount),
      satisfaction: clampStat(e.satisfaction - RETENTION.OVERLOAD_SATISFACTION_PENALTY * resignedCount),
    };
  });
}

// ─────────────────────────────────────────────────────────
// 신규 채용
// ─────────────────────────────────────────────────────────

export type HiringCandidateType = 'newcomer' | 'experienced';

export interface HiringCandidate {
  employee: Employee;
  type: HiringCandidateType;
}

const CANDIDATE_NAMES: readonly string[] = [
  '이서준',
  '박지후',
  '최유나',
  '정민재',
  '강하은',
  '조은우',
  '윤태희',
  '신소율',
];

const CANDIDATE_PERSONALITIES: readonly Personality[] = [
  'aggressive',
  'accommodating',
  'observer',
  'bluffer',
];

const CANDIDATE_INTRO: Record<HiringCandidateType, string> = {
  newcomer: '이번에 새로 합류한 신입. 아직 서투르지만 배우려는 의지는 확실하다.',
  experienced: '경력직으로 합류했다. 적응은 빠르겠지만 몸값도 그만큼 한다.',
};

function randomInRange(rng: Rng, range: readonly [number, number]): number {
  return rng.int(range[0], range[1]);
}

function generateCandidate(role: EmployeeRole, type: HiringCandidateType, rng: Rng): Employee {
  const profile = type === 'newcomer' ? HIRING.NEWCOMER : HIRING.EXPERIENCED;
  const name = rng.pick(CANDIDATE_NAMES) ?? CANDIDATE_NAMES[0]!;
  const personality = rng.pick(CANDIDATE_PERSONALITIES) ?? 'observer';
  const skill = randomInRange(rng, profile.SKILL_RANGE);
  const performance = randomInRange(rng, profile.PERFORMANCE_RANGE);

  return {
    id: `hire-${rng.int(100_000, 999_999)}`,
    name,
    role,
    intro: CANDIDATE_INTRO[type],
    tenure: 0,
    salary: profile.SALARY,
    status: 'active',
    performance,
    skill,
    visibleMood: 'neutral',
    lastGrade: null,
    lastRaiseRate: null,
    satisfaction: HIRING.INITIAL_SATISFACTION,
    trust: HIRING.INITIAL_TRUST,
    expectedRaise: profile.EXPECTED_RAISE,
    marketValue: Math.round(profile.SALARY * HIRING.MARKET_VALUE_MULTIPLIER),
    quitRisk: 0,
    personality,
  };
}

/** 빈 자리(role) 에 지원한 신입/경력직 후보 두 명을 만든다. 채용 여부는 플레이어 선택. */
export function generateCandidates(
  role: EmployeeRole,
  rng: Rng,
): { newcomer: HiringCandidate; experienced: HiringCandidate } {
  return {
    newcomer: { employee: generateCandidate(role, 'newcomer', rng), type: 'newcomer' },
    experienced: { employee: generateCandidate(role, 'experienced', rng), type: 'experienced' },
  };
}
