/**
 * 인사평가 판정.
 *
 * 규칙(기획): 평가 등급이 직원의 자기 인식(성과 점수)보다 낮으면 신뢰가 하락하고,
 * 격차가 클수록 하락 폭이 커진다. 반대로 후한 등급은 완만하게 신뢰를 올린다.
 */
import { EVALUATION, MOOD } from '../data/constants';
import { pickEvaluationDialogue } from '../data/dialogues/evaluationDialogues';
import type {
  Employee,
  EvaluationGrade,
  EvaluationReactionType,
  MoodLevel,
} from '../types/employee';
import type { Rng } from '../utils/rng';
import { clamp, clampStat } from '../utils/math';

export interface EvaluationOutcome {
  /** 평가가 반영된 새 직원 상태. */
  employee: Employee;
  /** 만족도/신뢰 변동량 (디버그·리포트용). */
  satisfactionDelta: number;
  trustDelta: number;
  /** 부여된 등급이 자기 인식 대비 어땠는가. */
  reaction: EvaluationReactionType;
  /** 면담에서 직원이 내뱉는 대사 id (data/dialogues 참조). */
  dialogueId: string;
  /** 위 대사 id 에 해당하는 실제 대사. UI 가 바로 표시할 수 있도록 함께 반환. */
  dialogueLine: string;
  /** 대사에 곁들여진 관찰 힌트. 없을 수도 있다. */
  dialogueHint?: string;
}

/** 등급 서열. 비교 연산에만 쓰고 저장하지 않는다. */
const GRADE_RANK: Record<EvaluationGrade, number> = { S: 4, A: 3, B: 2, C: 1, D: 0 };
const GRADE_ORDER: readonly EvaluationGrade[] = ['S', 'A', 'B', 'C', 'D'];

/** 직원이 스스로 납득할 만한 등급. 이보다 낮은 등급을 주면 반발한다. */
export function selfPerceivedGrade(employee: Employee): EvaluationGrade {
  for (const grade of GRADE_ORDER) {
    if (employee.performance >= EVALUATION.GRADE_PERFORMANCE_FLOOR[grade]) {
      return grade;
    }
  }
  // GRADE_PERFORMANCE_FLOOR.D 가 0 이므로 이 지점에 도달하지 않는다.
  return 'D';
}

/** 등급 부여 결과를 판정한다. */
export function applyEvaluation(
  employee: Employee,
  grade: EvaluationGrade,
  rng: Rng,
): EvaluationOutcome {
  const selfGrade = selfPerceivedGrade(employee);
  const selfRank = GRADE_RANK[selfGrade];
  const givenRank = GRADE_RANK[grade];
  const givenFloor = EVALUATION.GRADE_PERFORMANCE_FLOOR[grade];

  let satisfactionDelta = 0;
  let trustDelta = 0;
  let reaction: EvaluationReactionType;

  if (givenRank < selfRank) {
    // 자기 인식보다 낮은 등급: 성과가 그 등급 하한을 넘어선 만큼을 격차로 본다.
    reaction = 'underrated';
    const gap = employee.performance - givenFloor;
    trustDelta = -gap * EVALUATION.TRUST_DROP_PER_GAP;
    satisfactionDelta = -gap * EVALUATION.SATISFACTION_DROP_PER_GAP;
  } else if (givenRank > selfRank) {
    // 자기 인식보다 높은 등급: 그 등급 하한이 실제 성과를 넘어선 만큼이 후한 정도다.
    reaction = 'generous';
    const gap = givenFloor - employee.performance;
    trustDelta = gap * EVALUATION.TRUST_GAIN_PER_GAP;
    satisfactionDelta = gap * EVALUATION.SATISFACTION_GAIN_PER_GAP;
  } else {
    reaction = 'fair';
  }

  const satisfaction = clampStat(employee.satisfaction + satisfactionDelta);
  const trust = clampStat(employee.trust + trustDelta);
  const expectedRaise = clamp(
    employee.expectedRaise + EVALUATION.GRADE_EXPECTATION_BONUS[grade],
    0,
    50,
  );
  const visibleMood = deriveVisibleMood(satisfaction, rng);
  const dialogue = pickEvaluationDialogue(employee.personality, reaction, rng);

  return {
    employee: { ...employee, satisfaction, trust, expectedRaise, visibleMood },
    satisfactionDelta,
    trustDelta,
    reaction,
    dialogueId: dialogue.id,
    dialogueLine: dialogue.line,
    ...(dialogue.hint !== undefined ? { dialogueHint: dialogue.hint } : {}),
  };
}

/** 숨김 만족도에 노이즈를 섞어 공개 mood 를 만든다. */
export function deriveVisibleMood(satisfaction: number, rng: Rng): MoodLevel {
  const noisy = clampStat(satisfaction + rng.float(-MOOD.NOISE, MOOD.NOISE));
  const t = MOOD.THRESHOLDS;
  if (noisy >= t.great) return 'great';
  if (noisy >= t.good) return 'good';
  if (noisy >= t.neutral) return 'neutral';
  if (noisy >= t.bad) return 'bad';
  return 'terrible';
}
