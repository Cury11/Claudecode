import type { NegotiationCardType, NegotiationRoundResult } from '../../types/negotiation';

const REACTION_TONE: Record<NegotiationRoundResult['reaction'], string> = {
  accept: 'border-emerald-500/40 bg-emerald-500/5',
  counter: 'border-amber-500/40 bg-amber-500/5',
  reject: 'border-rose-500/40 bg-rose-500/5',
};

const CARD_LABEL: Record<NegotiationCardType, string> = {
  offerRaise: '인상률 제시',
  bonus: '성과급 제안',
  promotion: '승진 카드',
  pressure: '압박',
  empathy: '공감',
  delay: '지연',
};

/** 협상 라운드 히스토리. 항상 뒤에만 추가되므로 index 를 key 로 써도 안전하다. */
export default function NegotiationHistory({ history }: { history: NegotiationRoundResult[] }) {
  if (history.length === 0) {
    return <p className="text-xs text-slate-600">아직 카드를 내지 않았습니다.</p>;
  }

  return (
    <ol className="flex flex-col gap-2">
      {history.map((r, i) => (
        <li key={i} className={`rounded-xl border px-3 py-2 text-xs leading-relaxed ${REACTION_TONE[r.reaction]}`}>
          <div className="mb-1 flex items-center justify-between text-[11px] text-slate-500">
            <span>
              {i + 1}라운드 · {CARD_LABEL[r.card]}
            </span>
            {r.counterRaise !== undefined ? (
              <span className="font-mono text-amber-300">역제안 {r.counterRaise.toFixed(1)}%</span>
            ) : null}
          </div>
          <p className="text-slate-200">“{r.line}”</p>
          {r.hint ? <p className="mt-1 text-slate-500">💭 {r.hint}</p> : null}
        </li>
      ))}
    </ol>
  );
}
