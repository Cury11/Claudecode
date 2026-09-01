/**
 * 연말정산 화면에 붙는 "올해 한마디" 플레이버 텍스트.
 *
 * 특정 직원이 아니라 회사 전체의 한 해를 요약하는 코멘트라 personality 축이
 * 없다 — 그 해 순이익/퇴사율 성격에 따라 카테고리만 나눈다.
 */
import type { Rng } from '../../utils/rng';

export type YearEndMood = 'profit' | 'loss' | 'highTurnover' | 'stable';

export interface YearEndComment {
  id: string;
  line: string;
}

const YEAR_END_COMMENTS: Record<YearEndMood, YearEndComment[]> = {
  profit: [
    { id: 'yearend-profit-0', line: '숫자만 보면 나쁘지 않은 한 해였다.' },
    { id: 'yearend-profit-1', line: '흑자다. 다만 다음 해도 그럴 거라는 보장은 없다.' },
  ],
  loss: [
    { id: 'yearend-loss-0', line: '적자다. 인건비를 다시 들여다볼 시간이다.' },
    { id: 'yearend-loss-1', line: '이대로면 오래 못 간다는 계산이 나온다.' },
  ],
  highTurnover: [
    { id: 'yearend-turnover-0', line: '올해는 유독 사람이 많이 나갔다. 남은 사람들도 지쳐 보인다.' },
    { id: 'yearend-turnover-1', line: '퇴사율이 높았다. 회사 안에서 무슨 얘기가 도는지 신경 쓸 때다.' },
  ],
  stable: [
    { id: 'yearend-stable-0', line: '큰 사건 없이 한 해가 지나갔다.' },
    { id: 'yearend-stable-1', line: '조용한 한 해였다. 다음 해도 이럴 거라 기대하진 말자.' },
  ],
};

export function pickYearEndComment(mood: YearEndMood, rng: Rng): YearEndComment {
  const pool = YEAR_END_COMMENTS[mood];
  return rng.pick(pool) ?? pool[0]!;
}
