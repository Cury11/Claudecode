/**
 * 연봉협상 대사 테이블.
 *
 * 1) 라운드 반응 대사: 성격(Personality) × 반응(NegotiationReaction) 조합.
 * 2) 오프닝 대사: 성격 × 타사 오퍼 주장이 진짜인지(real/fake) 조합.
 *
 * 숫자(counterRaise 등)는 대사에 절대 박아넣지 않는다. UI 가 대사와 숫자를
 * 따로 보여줘야 "말과 숫자가 어긋나는" 심리전이 성립한다.
 */
import type { NegotiationReaction } from '../../types/negotiation';
import type { Personality } from '../../types/employee';
import type { Rng } from '../../utils/rng';

export interface NegotiationDialogueEntry {
  id: string;
  line: string;
  hint?: string;
}

type ReactionTable = Record<Personality, Record<NegotiationReaction, NegotiationDialogueEntry[]>>;

export const NEGOTIATION_REACTION_DIALOGUES: ReactionTable = {
  aggressive: {
    accept: [
      { id: 'neg-aggressive-accept-0', line: '좋습니다. 이 정도면 인정하죠.' },
      { id: 'neg-aggressive-accept-1', line: '됐네요. 이걸로 합의합시다.' },
    ],
    counter: [
      {
        id: 'neg-aggressive-counter-0',
        line: '부족합니다. 이 정도로는 어림도 없어요.',
        hint: '팔짱을 낀 채 숫자를 되받아친다.',
      },
      { id: 'neg-aggressive-counter-1', line: '다시 생각해보시죠. 저는 더 받아야겠습니다.' },
    ],
    reject: [
      {
        id: 'neg-aggressive-reject-0',
        line: '이건 대화가 안 되네요. 나중에 다시 얘기하시죠.',
        hint: '자리를 정리하는 손짓이 단호하다.',
      },
      { id: 'neg-aggressive-reject-1', line: '여기까지 하시죠. 이 얘기는 더 못 하겠습니다.' },
    ],
  },

  accommodating: {
    accept: [
      { id: 'neg-accommodating-accept-0', line: '네! 감사합니다, 정말로.' },
      { id: 'neg-accommodating-accept-1', line: '이 정도면 충분해요. 감사합니다.' },
    ],
    counter: [
      {
        id: 'neg-accommodating-counter-0',
        line: '음... 조금만 더 부탁드려도 될까요?',
        hint: '미안한 듯 조심스럽게 말을 꺼낸다.',
      },
      { id: 'neg-accommodating-counter-1', line: '이 정도면 거의 다 왔는데, 살짝만 더요.' },
    ],
    reject: [
      {
        id: 'neg-accommodating-reject-0',
        line: '...알겠습니다. 오늘은 여기까지 할게요.',
        hint: '평소와 달리 표정에서 웃음기가 사라졌다.',
      },
      { id: 'neg-accommodating-reject-1', line: '네, 오늘은 그만 얘기하는 게 좋겠어요.' },
    ],
  },

  observer: {
    accept: [
      { id: 'neg-observer-accept-0', line: '음, 이 정도면 다른 사람들이랑 비교해도 나쁘지 않네요.' },
      { id: 'neg-observer-accept-1', line: '적당한 것 같아요. 받아들이겠습니다.' },
    ],
    counter: [
      {
        id: 'neg-observer-counter-0',
        line: '동료들 얘기 들어보면 이 정도로는 부족한 것 같은데요.',
        hint: '구체적인 이름은 대지 않고 "다들"이라고만 말한다.',
      },
      { id: 'neg-observer-counter-1', line: '다른 팀 인상률 보면 이건 좀 아쉽네요.' },
    ],
    reject: [
      {
        id: 'neg-observer-reject-0',
        line: '다들 이것보단 낫게 받았을 텐데요. 오늘은 여기까지 하죠.',
        hint: '더 이상 비교 대상을 언급하지 않는다.',
      },
      { id: 'neg-observer-reject-1', line: '이 조건으론 더 얘기할 필요를 못 느끼겠네요.' },
    ],
  },

  bluffer: {
    accept: [
      { id: 'neg-bluffer-accept-0', line: '뭐, 이 정도면 여기 더 있어볼 만하네요.' },
      {
        id: 'neg-bluffer-accept-1',
        line: '좋아요, 그 얘기는 없던 걸로 하죠.',
        hint: '방금까지 흘리던 다른 회사 얘기가 쏙 들어갔다.',
      },
    ],
    counter: [
      {
        id: 'neg-bluffer-counter-0',
        line: '음, 이 조건이면... 저 다른 데도 알아봐야 할 것 같은데요.',
        hint: '말하면서 반응을 살피듯 눈치를 본다.',
      },
      { id: 'neg-bluffer-counter-1', line: '이 정도로는 마음이 안 서네요.' },
    ],
    reject: [
      {
        id: 'neg-bluffer-reject-0',
        line: '알겠습니다. 저도 결정을 내려야겠네요.',
        hint: '더 구체적으로 캐물어도 말을 아낀다.',
      },
      { id: 'neg-bluffer-reject-1', line: '그럼 다른 제안을 진지하게 들어봐야겠어요.' },
    ],
  },
};

type OpeningTable = Record<Personality, { real: NegotiationDialogueEntry[]; fake: NegotiationDialogueEntry[] }>;

/**
 * 협상 시작과 동시에 나오는 "타사 오퍼" 오프닝 대사.
 * 설계상 bluffer 이외의 성격은 실제로 시장가치 격차가 클 때만 이 대사를 쓰므로
 * fake 쪽은 사실상 도달하지 않는다 (그래도 타입 완결성을 위해 채워둔다).
 */
export const OUTSIDE_OFFER_DIALOGUES: OpeningTable = {
  aggressive: {
    real: [
      {
        id: 'neg-open-aggressive-real-0',
        line: '말씀드리기 조심스럽지만, 다른 곳에서 꽤 괜찮은 제안을 받았습니다.',
        hint: '서류 봉투를 슬쩍 테이블에 올려둔다.',
      },
    ],
    fake: [
      { id: 'neg-open-aggressive-fake-0', line: '다른 데서도 저 데려가고 싶어 하던데요.' },
    ],
  },
  accommodating: {
    real: [
      {
        id: 'neg-open-accommodating-real-0',
        line: '저... 실은 얼마 전에 다른 회사에서 연락이 왔었어요.',
        hint: '말하면서도 눈을 잘 못 마주친다.',
      },
    ],
    fake: [
      { id: 'neg-open-accommodating-fake-0', line: '별건 아닌데, 다른 곳에서도 연락이 오긴 했어요.' },
    ],
  },
  observer: {
    real: [
      {
        id: 'neg-open-observer-real-0',
        line: '요즘 업계에서 저 정도 연차면 어느 정도 받는지 아시죠?',
        hint: '구체적인 회사명은 피한다.',
      },
    ],
    fake: [
      { id: 'neg-open-observer-fake-0', line: '동기들 얘기 들어보면 저도 이직 생각이 날 정도예요.' },
    ],
  },
  bluffer: {
    real: [
      {
        id: 'neg-open-bluffer-real-0',
        line: '이거 진짜인데, 다른 데서 오퍼가 왔어요.',
        hint: '평소와 달리 담담하게, 오히려 힘을 빼고 말한다.',
      },
    ],
    fake: [
      {
        id: 'neg-open-bluffer-fake-0',
        line: '저 사실 다른 데서 좋은 제안 받았거든요.',
        hint: '말할 때 유독 목소리가 커진다.',
      },
    ],
  },
};

export function pickNegotiationDialogue(
  personality: Personality,
  reaction: NegotiationReaction,
  rng: Rng,
): NegotiationDialogueEntry {
  const pool = NEGOTIATION_REACTION_DIALOGUES[personality][reaction];
  return rng.pick(pool) ?? pool[0]!;
}

export function pickOutsideOfferDialogue(
  personality: Personality,
  isReal: boolean,
  rng: Rng,
): NegotiationDialogueEntry {
  const pool = OUTSIDE_OFFER_DIALOGUES[personality][isReal ? 'real' : 'fake'];
  return rng.pick(pool) ?? pool[0]!;
}
