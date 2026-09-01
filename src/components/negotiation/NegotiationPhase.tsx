import NegotiationRoom from './NegotiationRoom';
import { usePublicEmployees } from '../../hooks/usePublicEmployees';
import { useGameStore } from '../../store/gameStore';
import { formatMoney } from '../../utils/math';

/** 연봉협상 페이즈. 직원을 한 명씩 골라 라운드제 협상을 진행한다. */
export default function NegotiationPhase() {
  const activeEmployees = usePublicEmployees().filter((e) => e.status === 'active');
  const settledRaises = useGameStore((s) => s.game?.yearProgress.settledRaises ?? {});
  const failedIds = useGameStore((s) => s.game?.yearProgress.failedNegotiationIds ?? []);
  const activeNegotiation = useGameStore((s) => s.activeNegotiation);
  const beginNegotiation = useGameStore((s) => s.beginNegotiation);
  const endNegotiationSession = useGameStore((s) => s.endNegotiationSession);
  const advancePhase = useGameStore((s) => s.advancePhase);

  const isDone = (id: string): boolean => settledRaises[id] !== undefined || failedIds.includes(id);
  const doneCount = activeEmployees.filter((e) => isDone(e.id)).length;
  const allDone = activeEmployees.length > 0 && doneCount === activeEmployees.length;

  const activeEmployee = activeNegotiation
    ? activeEmployees.find((e) => e.id === activeNegotiation.employeeId)
    : undefined;

  if (activeNegotiation && activeEmployee) {
    return (
      <section className="flex flex-col gap-4">
        <NegotiationRoom employee={activeEmployee} onDone={endNegotiationSession} />
      </section>
    );
  }

  return (
    <section className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h2 className="text-sm font-semibold text-slate-300">연봉협상</h2>
          <p className="text-xs text-slate-500">
            직원마다 인상률을 협상하세요. 라운드는 최대 5회 — 카드는 신중하게 고르세요.
          </p>
        </div>
        <span className="whitespace-nowrap text-xs text-slate-500">
          {doneCount} / {activeEmployees.length}명 협상 완료
        </span>
      </div>

      <ul className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-3">
        {activeEmployees.map((e) => {
          const raise = settledRaises[e.id];
          const failed = failedIds.includes(e.id);
          return (
            <li
              key={e.id}
              className="flex items-center justify-between gap-3 rounded-xl border border-slate-700/70 bg-slate-800/30 px-4 py-3"
            >
              <div>
                <p className="text-sm font-medium text-slate-100">{e.name}</p>
                <p className="text-xs text-slate-500">
                  {e.role} · {formatMoney(e.salary)}
                </p>
              </div>
              {raise !== undefined ? (
                <span className="text-xs font-semibold text-emerald-300">+{raise.toFixed(1)}%</span>
              ) : failed ? (
                <span className="text-xs font-semibold text-rose-300">결렬</span>
              ) : (
                <button
                  type="button"
                  onClick={() => beginNegotiation(e.id)}
                  className="rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-slate-950 transition hover:bg-sky-400"
                >
                  협상 시작
                </button>
              )}
            </li>
          );
        })}
      </ul>

      <div className="flex justify-end">
        <button
          type="button"
          disabled={!allDone}
          onClick={advancePhase}
          className="rounded-lg bg-sky-500 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-sky-400 disabled:cursor-not-allowed disabled:bg-slate-700 disabled:text-slate-500"
        >
          {allDone
            ? '연봉책정으로 →'
            : `협상을 모두 마쳐야 합니다 (${activeEmployees.length - doneCount}명 남음)`}
        </button>
      </div>
    </section>
  );
}
