import NegotiationCardBar from './NegotiationCardBar';
import NegotiationHistory from './NegotiationHistory';
import MoodBadge from '../common/MoodBadge';
import { useGameStore } from '../../store/gameStore';
import type { PublicEmployeeView } from '../../types/employee';
import type { NegotiationCard } from '../../types/negotiation';
import { formatMoney } from '../../utils/math';

interface NegotiationRoomProps {
  employee: PublicEmployeeView;
  onDone: () => void;
}

/** 직원 한 명과의 협상 세션 전체 — 오프닝 대사, 라운드 히스토리, 카드 바, 결과. */
export default function NegotiationRoom({ employee, onDone }: NegotiationRoomProps) {
  const session = useGameStore((s) => s.activeNegotiation);
  const playNegotiationCard = useGameStore((s) => s.playNegotiationCard);

  if (!session) return null;

  const handlePlay = (card: NegotiationCard): void => {
    playNegotiationCard(card);
  };

  return (
    <div className="flex flex-col gap-4 rounded-xl border border-slate-700/70 bg-slate-800/40 p-4">
      <header className="flex items-center justify-between gap-2">
        <div>
          <h3 className="text-base font-semibold text-slate-100">{employee.name}와의 협상</h3>
          <p className="text-xs text-slate-500">
            {employee.role} · 현재 연봉 {formatMoney(employee.salary)} ·{' '}
            {session.settled ? session.history.length : session.round} / {session.maxRounds} 라운드
          </p>
        </div>
        <MoodBadge mood={employee.visibleMood} />
      </header>

      {session.openingLine ? (
        <div className="rounded-xl border border-violet-500/30 bg-violet-500/5 px-3 py-2 text-xs leading-relaxed">
          <p className="text-slate-200">“{session.openingLine}”</p>
          {session.openingHint ? <p className="mt-1 text-slate-500">💭 {session.openingHint}</p> : null}
        </div>
      ) : null}

      <NegotiationHistory history={session.history} />

      {session.settled ? (
        <div
          className={`rounded-xl border px-3 py-3 text-sm font-medium ${
            session.outcome === 'accepted'
              ? 'border-emerald-500/40 bg-emerald-500/10 text-emerald-300'
              : 'border-rose-500/40 bg-rose-500/10 text-rose-300'
          }`}
        >
          {session.outcome === 'accepted' && session.agreedRaise !== undefined
            ? `합의 완료 · 인상률 ${session.agreedRaise.toFixed(1)}%`
            : '협상 결렬 · 이번 해엔 인상 없음'}
          <div className="mt-3">
            <button
              type="button"
              onClick={onDone}
              className="rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-slate-950 transition hover:bg-sky-400"
            >
              다음 직원으로 →
            </button>
          </div>
        </div>
      ) : (
        <NegotiationCardBar usedCards={session.usedCards} disabled={session.settled} onPlay={handlePlay} />
      )}
    </div>
  );
}
