import { useGameStore } from '../../store/gameStore';
import type { GamePhase } from '../../types/game';
import { PHASE_LABEL } from '../../types/game';

const NEXT_MILESTONE: Partial<Record<GamePhase, string>> = {
  negotiation: 'M3',
  salary: 'M4',
  retention: 'M5',
  yearEnd: 'M5',
};

/** 아직 구현되지 않은 페이즈의 자리표시자. */
export default function PhaseComingSoon({ phase }: { phase: GamePhase }) {
  const setPhase = useGameStore((s) => s.setPhase);

  return (
    <section className="flex flex-col items-center gap-3 rounded-xl border border-dashed border-slate-700 bg-slate-800/20 px-6 py-16 text-center">
      <p className="text-sm text-slate-400">
        {PHASE_LABEL[phase]} 화면은 {NEXT_MILESTONE[phase] ?? '다음 마일스톤'}에서 구현됩니다.
      </p>
      {import.meta.env.DEV ? (
        <button
          type="button"
          onClick={() => setPhase('evaluation')}
          className="rounded-lg border border-fuchsia-700/50 px-3 py-1.5 text-xs text-fuchsia-300 transition hover:bg-fuchsia-500/10"
        >
          DEV · 인사평가로 되돌리기
        </button>
      ) : null}
    </section>
  );
}
