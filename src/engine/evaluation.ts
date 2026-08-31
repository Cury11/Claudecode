/**
 * 인사평가 판정. 구현 예정: M2.
 *
 * 규칙(기획): 평가 등급이 직원의 자기 인식(성과 점수)보다 낮으면 신뢰가 하락하고,
 * 격차가 클수록 하락 폭이 커진다. 반대로 후한 등급은 완만하게 신뢰를 올린다.
 */
import type { Employee, EvaluationGrade, MoodLevel } from '../types/employee';
import type { Rng } from '../utils/rng';
import { notImplemented } from './notImplemented';

export interface EvaluationOutcome {
  /** 평가가 반영된 새 직원 상태. */
  employee: Employee;
  /** 만족도/신뢰 변동량 (디버그·리포트용). */
  satisfactionDelta: number;
  trustDelta: number;
  /** 면담에서 직원이 내뱉는 대사 id (data/dialogues 참조). */
  dialogueId: string;
}

/** 직원이 스스로 납득할 만한 등급. 이보다 낮은 등급을 주면 반발한다. */
export function selfPerceivedGrade(_employee: Employee): EvaluationGrade {
  return notImplemented('selfPerceivedGrade', 'M2');
}

/** 등급 부여 결과를 판정한다. */
export function applyEvaluation(
  _employee: Employee,
  _grade: EvaluationGrade,
  _rng: Rng,
): EvaluationOutcome {
  return notImplemented('applyEvaluation', 'M2');
}

/** 숨김 만족도에 노이즈를 섞어 공개 mood 를 만든다. */
export function deriveVisibleMood(_satisfaction: number, _rng: Rng): MoodLevel {
  return notImplemented('deriveVisibleMood', 'M2');
}
