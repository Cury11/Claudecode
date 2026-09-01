/**
 * 퇴사방어 대사 테이블.
 *
 * 1) 오프닝 대사: 성격 × 이벤트 종류(면담 요청 / 사직서) 조합.
 * 2) 결과 대사: 성격 × 잔류 여부(stayed) 조합.
 */
import type { Personality, ResignationEventKind } from '../../types/employee';
import type { Rng } from '../../utils/rng';

export interface RetentionDialogueEntry {
  id: string;
  line: string;
  hint?: string;
}

type OpeningTable = Record<Personality, Record<ResignationEventKind, RetentionDialogueEntry[]>>;

export const RETENTION_OPENING_DIALOGUES: OpeningTable = {
  aggressive: {
    meetingRequest: [
      {
        id: 'ret-open-aggressive-meeting-0',
        line: '드릴 말씀이 있습니다. 이대로는 더 못 다니겠어요.',
        hint: '팔짱을 끼고 정면으로 마주 본다.',
      },
      { id: 'ret-open-aggressive-meeting-1', line: '솔직히 말씀드릴게요. 계속 이럴 거면 저도 생각이 있습니다.' },
    ],
    resignation: [
      {
        id: 'ret-open-aggressive-resign-0',
        line: '사직서 가져왔습니다. 이미 결정했어요.',
        hint: '망설임 없이 봉투를 내려놓는다.',
      },
      { id: 'ret-open-aggressive-resign-1', line: '더 드릴 말씀 없습니다. 정리하겠습니다.' },
    ],
  },
  accommodating: {
    meetingRequest: [
      {
        id: 'ret-open-accommodating-meeting-0',
        line: '저... 죄송한데, 드릴 말씀이 있어서요.',
        hint: '말을 꺼내기까지 한참 머뭇거렸다.',
      },
      { id: 'ret-open-accommodating-meeting-1', line: '계속 고민했는데, 이제는 말씀드려야 할 것 같아서요.' },
    ],
    resignation: [
      {
        id: 'ret-open-accommodating-resign-0',
        line: '죄송합니다. 사직서 준비했어요.',
        hint: '미안한 표정이지만 서류는 이미 다 준비돼 있다.',
      },
      { id: 'ret-open-accommodating-resign-1', line: '그동안 감사했습니다. 이번 달까지만 하겠습니다.' },
    ],
  },
  observer: {
    meetingRequest: [
      {
        id: 'ret-open-observer-meeting-0',
        line: '다른 사람들 얘기 들어보니, 저만 이런 대우받는 건 아닌지 궁금해서요.',
        hint: '동료들 이야기를 먼저 꺼낸다.',
      },
      { id: 'ret-open-observer-meeting-1', line: '드릴 말씀이 있는데... 비교하려는 건 아니고요.' },
    ],
    resignation: [
      {
        id: 'ret-open-observer-resign-0',
        line: '다른 곳은 다르더라고요. 사직서 드립니다.',
        hint: '더 이상 비교 얘기를 하지 않는다 — 이미 결론이 난 것처럼.',
      },
      { id: 'ret-open-observer-resign-1', line: '이제 결정했습니다. 정리하겠습니다.' },
    ],
  },
  bluffer: {
    meetingRequest: [
      {
        id: 'ret-open-bluffer-meeting-0',
        line: '저 요즘 진지하게 고민되는 게 있어서요. 시간 되실 때 얘기 좀...',
        hint: '평소 허풍과 달리 목소리가 낮고 담담하다.',
      },
      { id: 'ret-open-bluffer-meeting-1', line: '드릴 말씀이 있는데, 이번엔 진짜예요.' },
    ],
    resignation: [
      {
        id: 'ret-open-bluffer-resign-0',
        line: '사직서입니다. 이번엔 정말이에요.',
        hint: '늘 하던 "다른 제안" 얘기 없이, 그냥 서류만 내민다.',
      },
      { id: 'ret-open-bluffer-resign-1', line: '더 얘기할 것도 없이, 결정했습니다.' },
    ],
  },
};

type OutcomeTable = Record<Personality, { stay: RetentionDialogueEntry[]; leave: RetentionDialogueEntry[] }>;

export const RETENTION_OUTCOME_DIALOGUES: OutcomeTable = {
  aggressive: {
    stay: [
      { id: 'ret-outcome-aggressive-stay-0', line: '좋습니다. 이 정도면 좀 더 다녀보죠.' },
      { id: 'ret-outcome-aggressive-stay-1', line: '됐어요. 이번엔 믿어보겠습니다.' },
    ],
    leave: [
      {
        id: 'ret-outcome-aggressive-leave-0',
        line: '늦었습니다. 이미 결정했어요.',
        hint: '뒤도 안 돌아보고 자리로 돌아간다.',
      },
      { id: 'ret-outcome-aggressive-leave-1', line: '그걸로는 부족합니다. 그동안 감사했습니다.' },
    ],
  },
  accommodating: {
    stay: [
      { id: 'ret-outcome-accommodating-stay-0', line: '아... 감사합니다. 조금 더 해볼게요.' },
      { id: 'ret-outcome-accommodating-stay-1', line: '네, 그렇게 말씀해주시니 다시 생각해보겠습니다.' },
    ],
    leave: [
      {
        id: 'ret-outcome-accommodating-leave-0',
        line: '죄송해요. 그래도 마음을 정한 것 같아요.',
        hint: '끝까지 미안해하면서도 물러서지 않는다.',
      },
      { id: 'ret-outcome-accommodating-leave-1', line: '감사했습니다. 여기까지가 맞는 것 같아요.' },
    ],
  },
  observer: {
    stay: [
      { id: 'ret-outcome-observer-stay-0', line: '음, 이 정도면 다른 곳이랑 비교해도 괜찮네요. 남을게요.' },
      { id: 'ret-outcome-observer-stay-1', line: '알겠습니다. 이 정도면 더 다녀볼 이유가 생기네요.' },
    ],
    leave: [
      {
        id: 'ret-outcome-observer-leave-0',
        line: '그래도 다른 곳이 낫다는 결론엔 변함없네요.',
        hint: '이미 비교를 끝낸 표정이다.',
      },
      { id: 'ret-outcome-observer-leave-1', line: '결정은 그대로입니다. 감사했습니다.' },
    ],
  },
  bluffer: {
    stay: [
      { id: 'ret-outcome-bluffer-stay-0', line: '음, 그 정도면... 여기 더 있어볼게요.' },
      { id: 'ret-outcome-bluffer-stay-1', line: '좋아요, 그럼 이번엔 남겠습니다.' },
    ],
    leave: [
      {
        id: 'ret-outcome-bluffer-leave-0',
        line: '이번엔 진짜예요. 마음 정했습니다.',
        hint: '평소와 달리 더 이상 협상하려 들지 않는다.',
      },
      { id: 'ret-outcome-bluffer-leave-1', line: '아쉽지만 여기까지인 것 같습니다.' },
    ],
  },
};

export function pickRetentionOpeningDialogue(
  personality: Personality,
  kind: ResignationEventKind,
  rng: Rng,
): RetentionDialogueEntry {
  const pool = RETENTION_OPENING_DIALOGUES[personality][kind];
  return rng.pick(pool) ?? pool[0]!;
}

export function pickRetentionOutcomeDialogue(
  personality: Personality,
  stayed: boolean,
  rng: Rng,
): RetentionDialogueEntry {
  const pool = stayed
    ? RETENTION_OUTCOME_DIALOGUES[personality].stay
    : RETENTION_OUTCOME_DIALOGUES[personality].leave;
  return rng.pick(pool) ?? pool[0]!;
}
