import CompanyStatusBar from './CompanyStatusBar';
import PhaseTracker from './PhaseTracker';
import DebugPanel from '../debug/DebugPanel';
import EvaluationPhase from '../evaluation/EvaluationPhase';
import NegotiationPhase from '../negotiation/NegotiationPhase';
import YearEndReportScreen from '../report/YearEndReportScreen';
import RetentionPhase from '../retention/RetentionPhase';
import SalaryPhase from '../salary/SalaryPhase';
import { useGameStore } from '../../store/gameStore';
import { PHASE_LABEL } from '../../types/game';

export default function Dashboard({ onExitToTitle }: { onExitToTitle: () => void }) {
  const phase = useGameStore((s) => s.game?.phase);

  return (
    <div className="mx-auto flex min-h-screen max-w-6xl flex-col gap-6 px-4 py-8">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-bold tracking-tight text-slate-100">
            인사(人事)가 만사
          </h1>
          <p className="text-xs text-slate-500">
            현재 페이즈: {phase ? PHASE_LABEL[phase] : '—'}
          </p>
        </div>
        <button
          type="button"
          onClick={onExitToTitle}
          className="rounded-lg border border-slate-700 px-3 py-1.5 text-xs text-slate-400 transition hover:border-slate-500 hover:text-slate-200"
        >
          타이틀로
        </button>
      </header>

      <PhaseTracker />
      <CompanyStatusBar />

      {phase === 'evaluation' ? (
        <EvaluationPhase />
      ) : phase === 'negotiation' ? (
        <NegotiationPhase />
      ) : phase === 'salary' ? (
        <SalaryPhase />
      ) : phase === 'retention' ? (
        <RetentionPhase />
      ) : phase === 'yearEnd' ? (
        <YearEndReportScreen />
      ) : null}

      <DebugPanel />
    </div>
  );
}
