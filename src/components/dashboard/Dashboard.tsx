import CompanyStatusBar from './CompanyStatusBar';
import EmployeeCard from './EmployeeCard';
import PhaseTracker from './PhaseTracker';
import DebugPanel from '../debug/DebugPanel';
import { usePublicEmployees } from '../../hooks/usePublicEmployees';
import { useGameStore } from '../../store/gameStore';
import { PHASE_LABEL } from '../../types/game';

export default function Dashboard({ onExitToTitle }: { onExitToTitle: () => void }) {
  const employees = usePublicEmployees();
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

      <section>
        <h2 className="mb-3 text-sm font-semibold text-slate-300">
          직원 목록{' '}
          <span className="font-normal text-slate-500">({employees.length}명)</span>
        </h2>
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
          {employees.map((e) => (
            <EmployeeCard key={e.id} employee={e} />
          ))}
        </div>
      </section>

      <p className="text-xs text-slate-600">
        인사평가·연봉협상 화면은 다음 마일스톤(M2~M5)에서 추가됩니다.
      </p>

      <DebugPanel />
    </div>
  );
}
