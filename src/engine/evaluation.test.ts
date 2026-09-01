import { describe, expect, it } from 'vitest';

import { EVALUATION } from '../data/constants';
import { createInitialEmployees } from '../data/employees';
import { createRng } from '../utils/rng';
import { applyEvaluation, deriveVisibleMood, selfPerceivedGrade } from './evaluation';

const baseEmployee = () => createInitialEmployees()[0]!;

describe('selfPerceivedGrade', () => {
  it('성과 점수를 등급 하한 경계대로 매핑한다', () => {
    const floor = EVALUATION.GRADE_PERFORMANCE_FLOOR;
    const e = baseEmployee();
    expect(selfPerceivedGrade({ ...e, performance: floor.S })).toBe('S');
    expect(selfPerceivedGrade({ ...e, performance: floor.S - 1 })).toBe('A');
    expect(selfPerceivedGrade({ ...e, performance: floor.A })).toBe('A');
    expect(selfPerceivedGrade({ ...e, performance: floor.B })).toBe('B');
    expect(selfPerceivedGrade({ ...e, performance: floor.C })).toBe('C');
    expect(selfPerceivedGrade({ ...e, performance: 0 })).toBe('D');
  });
});

describe('applyEvaluation', () => {
  it('자기 인식보다 낮은 등급을 주면 신뢰·만족도가 하락한다 (underrated)', () => {
    const e = { ...baseEmployee(), performance: 90, satisfaction: 60, trust: 60 };
    const rng = createRng(1);
    const outcome = applyEvaluation(e, 'C', rng);

    expect(outcome.reaction).toBe('underrated');
    expect(outcome.trustDelta).toBeLessThan(0);
    expect(outcome.satisfactionDelta).toBeLessThan(0);
    expect(outcome.employee.trust).toBeLessThan(e.trust);
    expect(outcome.employee.satisfaction).toBeLessThan(e.satisfaction);
  });

  it('격차가 클수록 하락 폭이 커진다', () => {
    const e = { ...baseEmployee(), performance: 90, satisfaction: 80, trust: 80 };
    const smallGap = applyEvaluation(e, 'A', createRng(1));
    const bigGap = applyEvaluation(e, 'D', createRng(1));

    expect(Math.abs(bigGap.trustDelta)).toBeGreaterThan(Math.abs(smallGap.trustDelta));
    expect(Math.abs(bigGap.satisfactionDelta)).toBeGreaterThan(
      Math.abs(smallGap.satisfactionDelta),
    );
  });

  it('자기 인식과 일치하는 등급은 변동이 없다 (fair)', () => {
    const e = { ...baseEmployee(), performance: 90, satisfaction: 60, trust: 60 };
    const outcome = applyEvaluation(e, 'S', createRng(1));

    expect(outcome.reaction).toBe('fair');
    expect(outcome.trustDelta).toBe(0);
    expect(outcome.satisfactionDelta).toBe(0);
    expect(outcome.employee.trust).toBe(e.trust);
    expect(outcome.employee.satisfaction).toBe(e.satisfaction);
  });

  it('자기 인식보다 높은 등급을 주면 신뢰·만족도가 상승한다 (generous)', () => {
    const e = { ...baseEmployee(), performance: 30, satisfaction: 50, trust: 50 };
    const outcome = applyEvaluation(e, 'S', createRng(1));

    expect(outcome.reaction).toBe('generous');
    expect(outcome.trustDelta).toBeGreaterThan(0);
    expect(outcome.satisfactionDelta).toBeGreaterThan(0);
  });

  it('0~100 범위를 벗어나지 않는다 (clamp)', () => {
    const e = { ...baseEmployee(), performance: 95, satisfaction: 5, trust: 5 };
    const outcome = applyEvaluation(e, 'D', createRng(1));
    expect(outcome.employee.satisfaction).toBeGreaterThanOrEqual(0);
    expect(outcome.employee.trust).toBeGreaterThanOrEqual(0);
  });

  it('등급에 따라 기대 인상률이 보정된다', () => {
    const e = { ...baseEmployee(), performance: 90, expectedRaise: 10 };
    const s = applyEvaluation(e, 'S', createRng(1)).employee.expectedRaise;
    const d = applyEvaluation({ ...e, performance: 0 }, 'D', createRng(1)).employee.expectedRaise;
    expect(s).toBeGreaterThan(e.expectedRaise);
    expect(d).toBeLessThan(e.expectedRaise);
  });

  it('같은 시드는 같은 대사를 뽑는다 (재현성)', () => {
    const e = { ...baseEmployee(), performance: 90 };
    const a = applyEvaluation(e, 'D', createRng(42));
    const b = applyEvaluation(e, 'D', createRng(42));
    expect(a.dialogueId).toBe(b.dialogueId);
    expect(a.dialogueLine).toBe(b.dialogueLine);
  });

  it('반환된 dialogueId 는 비어있지 않다', () => {
    const e = baseEmployee();
    for (const grade of ['S', 'A', 'B', 'C', 'D'] as const) {
      const outcome = applyEvaluation(e, grade, createRng(7));
      expect(outcome.dialogueId.length).toBeGreaterThan(0);
      expect(outcome.dialogueLine.length).toBeGreaterThan(0);
    }
  });
});

describe('deriveVisibleMood', () => {
  it('만족도가 매우 높으면 great, 매우 낮으면 terrible 근처로 수렴한다', () => {
    const rng = createRng(1);
    // 노이즈가 있어도 극단값은 경계를 넘나들지 않을 만큼 여유를 둔다.
    expect(deriveVisibleMood(100, rng)).toBe('great');
    expect(deriveVisibleMood(0, rng)).toBe('terrible');
  });

  it('항상 정의된 5단계 중 하나를 반환한다', () => {
    const rng = createRng(5);
    const moods = new Set<string>();
    for (let i = 0; i < 200; i += 1) {
      moods.add(deriveVisibleMood(50, rng));
    }
    for (const m of moods) {
      expect(['terrible', 'bad', 'neutral', 'good', 'great']).toContain(m);
    }
  });
});
