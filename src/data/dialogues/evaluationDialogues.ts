/**
 * 인사평가 면담 대사 테이블.
 *
 * 성격 유형(Personality) × 평가 반응(EvaluationReactionType) 조합별로
 * 직원이 내뱉는 대사와, 플레이어가 숨김 스탯 변화를 추론할 힌트를 정의한다.
 *
 * 규칙: 대사는 코드가 아니라 데이터다. 새 대사를 추가하거나 톤을 바꿀 때
 * engine/evaluation.ts 를 건드릴 필요가 없어야 한다.
 */
import type { EvaluationReactionType, Personality } from '../../types/employee';
import type { Rng } from '../../utils/rng';

export interface EvaluationDialogueEntry {
  id: string;
  /** 면담 화면에 표시되는 직원 대사. */
  line: string;
  /** 대사만으로는 부족할 때 곁들이는 관찰 힌트. 없을 수도 있다. */
  hint?: string;
}

type DialogueTable = Record<Personality, Record<EvaluationReactionType, EvaluationDialogueEntry[]>>;

export const EVALUATION_DIALOGUES: DialogueTable = {
  aggressive: {
    underrated: [
      {
        id: 'eval-aggressive-underrated-0',
        line: '이 등급, 다시 한 번 생각해보시죠. 제가 올해 한 일이 이 정도밖에 안 됩니까?',
        hint: '눈을 피하지 않고 정면으로 따진다.',
      },
      {
        id: 'eval-aggressive-underrated-1',
        line: '알겠습니다. 근데 이번엔 그냥 넘어갈 생각 없습니다.',
        hint: '말투는 짧아졌지만 목소리 톤이 오히려 올라갔다.',
      },
    ],
    fair: [
      {
        id: 'eval-aggressive-fair-0',
        line: '뭐, 이 정도면 인정합니다. 다음엔 더 확실하게 보여드리죠.',
      },
      {
        id: 'eval-aggressive-fair-1',
        line: '납득은 합니다. 다만 인상률 얘기는 따로 좀 하시죠.',
      },
    ],
    generous: [
      {
        id: 'eval-aggressive-generous-0',
        line: '오, 이번엔 후하게 주셨네요. 계속 이렇게 가면 저도 좋습니다.',
        hint: '평소보다 말이 부드럽다.',
      },
      {
        id: 'eval-aggressive-generous-1',
        line: '이 정도면 만족합니다. 인상률도 기대해도 되겠죠?',
      },
    ],
  },

  accommodating: {
    underrated: [
      {
        id: 'eval-accommodating-underrated-0',
        line: '아... 네, 알겠습니다. 제가 더 노력해야겠네요.',
        hint: '웃으며 답하지만 자리로 돌아가는 걸음이 유독 무겁다.',
      },
      {
        id: 'eval-accommodating-underrated-1',
        line: '네네, 괜찮습니다. 다음엔 더 잘하겠습니다.',
        hint: '괜찮다는 말과 달리 그날 이후로 야근이 부쩍 줄었다.',
      },
    ],
    fair: [
      {
        id: 'eval-accommodating-fair-0',
        line: '네, 이 정도면 저도 수긍이 갑니다. 감사합니다.',
      },
      {
        id: 'eval-accommodating-fair-1',
        line: '적당한 것 같아요. 열심히 하겠습니다.',
      },
    ],
    generous: [
      {
        id: 'eval-accommodating-generous-0',
        line: '어, 이렇게까지 주셔도 되나요? 감사합니다, 정말로.',
        hint: '진심으로 놀란 표정.',
      },
      {
        id: 'eval-accommodating-generous-1',
        line: '감사합니다. 믿어주신 만큼 더 하겠습니다.',
      },
    ],
  },

  observer: {
    underrated: [
      {
        id: 'eval-observer-underrated-0',
        line: '흠… 그런데 저랑 비슷한 일 한 사람들은 다들 어떤 등급 받았나요?',
        hint: '동료들 등급을 은근히 캐묻는다.',
      },
      {
        id: 'eval-observer-underrated-1',
        line: '알겠습니다. 그런데 이게 팀 내에서 상대적으로 낮은 편인가요?',
        hint: '숫자 자체보다 "다른 사람과 비교해서"를 반복해서 묻는다.',
      },
    ],
    fair: [
      {
        id: 'eval-observer-fair-0',
        line: '음, 평균적인 수준이면 이 정도가 맞겠네요.',
      },
      {
        id: 'eval-observer-fair-1',
        line: '다들 비슷하게 받았으면 저도 불만 없습니다.',
      },
    ],
    generous: [
      {
        id: 'eval-observer-generous-0',
        line: '오 좋네요. 근데 저만 이렇게 받은 건 아니죠?',
        hint: '기뻐하면서도 곧바로 형평성부터 확인한다.',
      },
      {
        id: 'eval-observer-generous-1',
        line: '감사합니다. 다른 팀도 이 정도 받았으면 좋겠네요.',
      },
    ],
  },

  bluffer: {
    underrated: [
      {
        id: 'eval-bluffer-underrated-0',
        line: '이 등급이면… 저 요즘 다른 데서도 연락 오는 거 아시죠?',
        hint: '평가와 무관한 "다른 제안" 얘기를 슬쩍 꺼낸다.',
      },
      {
        id: 'eval-bluffer-underrated-1',
        line: '알겠습니다. 근데 저 진지하게 고민 중인 게 있어서요.',
        hint: '표정은 담담한데 말은 의미심장하게 흘린다.',
      },
    ],
    fair: [
      {
        id: 'eval-bluffer-fair-0',
        line: '뭐 이 정도면 나쁘지 않네요. 일단은요.',
      },
      {
        id: 'eval-bluffer-fair-1',
        line: '수긍합니다. 다음 평가 때 더 얘기하죠.',
      },
    ],
    generous: [
      {
        id: 'eval-bluffer-generous-0',
        line: '오, 잘 챙겨주시네요. 그럼 그 얘기는 없던 걸로 하죠.',
        hint: '방금까지 흘리던 "다른 제안" 언급이 쏙 들어갔다.',
      },
      {
        id: 'eval-bluffer-generous-1',
        line: '이 정도면 여기 더 있어볼 만하네요.',
      },
    ],
  },
};

/** 성격×반응 조합에서 대사 하나를 시드 RNG 로 뽑는다. */
export function pickEvaluationDialogue(
  personality: Personality,
  reaction: EvaluationReactionType,
  rng: Rng,
): EvaluationDialogueEntry {
  const pool = EVALUATION_DIALOGUES[personality][reaction];
  const picked = rng.pick(pool);
  // pool 은 위 테이블에서 항상 비어있지 않게 정의되어 있다.
  return picked ?? pool[0]!;
}
