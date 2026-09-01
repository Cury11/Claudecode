import { useState } from 'react';

import type { RetentionActionType } from '../../engine/retention';

interface RetentionActionBarProps {
  onAct: (action: RetentionActionType, raisePercent: number) => void;
}

/** 면담 요청에 대한 대응 3종: 카운터오퍼(금액) / 설득 / 방치. */
export default function RetentionActionBar({ onAct }: RetentionActionBarProps) {
  const [raiseValue, setRaiseValue] = useState(10);

  return (
    <div className="flex flex-col gap-3 rounded-xl border border-slate-700/70 bg-slate-800/30 p-3">
      <div className="flex items-center gap-2">
        <input
          type="number"
          step={0.5}
          min={0}
          max={60}
          value={raiseValue}
          onChange={(e) => setRaiseValue(Number(e.target.value))}
          aria-label="긴급 인상률 제시"
          className="w-20 rounded-lg border border-slate-700 bg-slate-900 px-2 py-1.5 text-sm text-slate-100"
        />
        <span className="text-xs text-slate-500">%</span>
        <button
          type="button"
          onClick={() => onAct('counterOffer', raiseValue)}
          className="flex-1 rounded-lg bg-sky-500 px-3 py-1.5 text-sm font-semibold text-slate-950 transition hover:bg-sky-400"
        >
          카운터오퍼
        </button>
      </div>
      <div className="grid grid-cols-2 gap-2">
        <button
          type="button"
          onClick={() => onAct('persuade', 0)}
          className="rounded-lg border border-slate-700 px-3 py-1.5 text-xs text-slate-300 transition hover:border-slate-500"
        >
          설득하기
        </button>
        <button
          type="button"
          onClick={() => onAct('ignore', 0)}
          className="rounded-lg border border-slate-700 px-3 py-1.5 text-xs text-slate-300 transition hover:border-slate-500"
        >
          방치하기
        </button>
      </div>
    </div>
  );
}
