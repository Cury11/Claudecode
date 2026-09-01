import { useState } from 'react';

import type { NegotiationCard, NegotiationCardType } from '../../types/negotiation';

const CARD_LABEL: Record<NegotiationCardType, string> = {
  offerRaise: '인상률 제시',
  bonus: '성과급 제안',
  promotion: '승진 카드',
  pressure: '압박 ("회사가 어렵다")',
  empathy: '공감',
  delay: '지연',
};

const ONE_TIME_CARDS: readonly NegotiationCardType[] = ['bonus', 'promotion', 'pressure'];
const OTHER_CARDS: readonly NegotiationCardType[] = ['bonus', 'promotion', 'pressure', 'empathy', 'delay'];

interface NegotiationCardBarProps {
  usedCards: readonly NegotiationCardType[];
  disabled: boolean;
  onPlay: (card: NegotiationCard) => void;
}

/** 협상 라운드에서 낼 카드 6종. offerRaise 만 인상률 값을 입력받는다. */
export default function NegotiationCardBar({ usedCards, disabled, onPlay }: NegotiationCardBarProps) {
  const [offerValue, setOfferValue] = useState(5);

  const isUsed = (type: NegotiationCardType): boolean =>
    ONE_TIME_CARDS.includes(type) && usedCards.includes(type);

  return (
    <div className="flex flex-col gap-3 rounded-xl border border-slate-700/70 bg-slate-800/30 p-3">
      <div className="flex items-center gap-2">
        <input
          type="number"
          step={0.5}
          min={0}
          max={40}
          value={offerValue}
          disabled={disabled}
          onChange={(e) => setOfferValue(Number(e.target.value))}
          aria-label="제시할 인상률"
          className="w-20 rounded-lg border border-slate-700 bg-slate-900 px-2 py-1.5 text-sm text-slate-100 disabled:opacity-40"
        />
        <span className="text-xs text-slate-500">%</span>
        <button
          type="button"
          disabled={disabled}
          onClick={() => onPlay({ type: 'offerRaise', value: offerValue })}
          className="flex-1 rounded-lg bg-sky-500 px-3 py-1.5 text-sm font-semibold text-slate-950 transition hover:bg-sky-400 disabled:cursor-not-allowed disabled:bg-slate-700 disabled:text-slate-500"
        >
          {CARD_LABEL.offerRaise}
        </button>
      </div>

      <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
        {OTHER_CARDS.map((type) => (
          <button
            key={type}
            type="button"
            disabled={disabled || isUsed(type)}
            onClick={() => onPlay({ type })}
            className="rounded-lg border border-slate-700 px-2 py-1.5 text-xs text-slate-300 transition hover:border-slate-500 disabled:cursor-not-allowed disabled:opacity-40"
          >
            {CARD_LABEL[type]}
            {isUsed(type) ? ' ✓' : ''}
          </button>
        ))}
      </div>
    </div>
  );
}
