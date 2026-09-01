import HiringOfferCard from './HiringOfferCard';
import RetentionEventCard from './RetentionEventCard';
import { usePublicEmployees } from '../../hooks/usePublicEmployees';
import { useGameStore } from '../../store/gameStore';

/** 퇴사방어 페이즈. 위기 직원 대응 → 결원 채용 → 연말정산 순으로 진행한다. */
export default function RetentionPhase() {
  const retentionQueue = useGameStore((s) => s.retentionQueue);
  const hiringQueue = useGameStore((s) => s.hiringQueue);
  const proceedToYearEnd = useGameStore((s) => s.proceedToYearEnd);
  const employees = usePublicEmployees();

  const currentEvent = retentionQueue[0];
  const currentEmployee = currentEvent
    ? employees.find((e) => e.id === currentEvent.event.employeeId)
    : undefined;

  if (currentEvent && currentEmployee) {
    return (
      <section className="flex flex-col gap-4">
        <div>
          <h2 className="text-sm font-semibold text-slate-300">퇴사방어</h2>
          <p className="text-xs text-slate-500">
            퇴사위험이 임계치를 넘은 직원이 있습니다. ({retentionQueue.length}명 남음)
          </p>
        </div>
        <RetentionEventCard employee={currentEmployee} />
      </section>
    );
  }

  const currentHiring = hiringQueue?.[0];
  if (currentHiring) {
    return (
      <section className="flex flex-col gap-4">
        <div>
          <h2 className="text-sm font-semibold text-slate-300">신규 채용</h2>
          <p className="text-xs text-slate-500">
            {currentHiring.vacatedByName}의 빈 자리를 채울 후보입니다. ({hiringQueue.length}건 남음)
          </p>
        </div>
        <HiringOfferCard item={currentHiring} />
      </section>
    );
  }

  return (
    <section className="flex flex-col items-center gap-4 rounded-xl border border-dashed border-slate-700 bg-slate-800/20 px-6 py-16 text-center">
      <p className="text-sm text-slate-400">이번 해 퇴사방어를 마쳤습니다.</p>
      <button
        type="button"
        onClick={proceedToYearEnd}
        className="rounded-lg bg-sky-500 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-sky-400"
      >
        연말정산으로 →
      </button>
    </section>
  );
}
