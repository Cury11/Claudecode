import { useGameStore } from '../../store/gameStore';
import { PHASE_LABEL, PHASE_ORDER } from '../../types/game';

/** 1년 사이클 진행 표시. 페이즈 화면 자체는 M2~M5 에서 붙인다. */
export default function PhaseTracker() {
  const phase = useGameStore((s) => s.game?.phase);
  if (!phase) return null;

  const currentIndex = PHASE_ORDER.indexOf(phase);

  return (
    <nav className="flex flex-wrap items-center gap-2 text-xs">
      {PHASE_ORDER.map((p, i) => {
        const done = i < currentIndex;
        const active = i === currentIndex;
        return (
          <div key={p} className="flex items-center gap-2">
            <span
              className={`rounded-full px-3 py-1 font-medium ${
                active
                  ? 'bg-sky-500/20 text-sky-300 ring-1 ring-sky-500/50'
                  : done
                    ? 'text-slate-500 line-through'
                    : 'text-slate-500'
              }`}
            >
              {PHASE_LABEL[p]}
            </span>
            {i < PHASE_ORDER.length - 1 ? (
              <span className="text-slate-700" aria-hidden>
                ›
              </span>
            ) : null}
          </div>
        );
      })}
    </nav>
  );
}
