import { useGameStore } from '../../store/gameStore';
import type { HiringChoice, HiringQueueItem } from '../../store/gameStore';
import { toPublicView } from '../../utils/employeeView';
import { formatMoney } from '../../utils/math';

function CandidateColumn({
  title,
  employee,
  onPick,
}: {
  title: string;
  employee: ReturnType<typeof toPublicView>;
  onPick: () => void;
}) {
  return (
    <div className="flex flex-1 flex-col gap-2 rounded-xl border border-slate-700/70 bg-slate-800/30 p-4">
      <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">{title}</p>
      <p className="text-base font-semibold text-slate-100">{employee.name}</p>
      <p className="text-xs text-slate-400">{employee.intro}</p>
      <div className="mt-1 flex items-baseline justify-between border-t border-slate-700/60 pt-2">
        <span className="text-xs text-slate-500">연봉</span>
        <span className="font-mono text-sm font-semibold text-slate-100">{formatMoney(employee.salary)}</span>
      </div>
      <div className="flex items-baseline justify-between text-xs text-slate-500">
        <span>역량</span>
        <span className="font-mono text-slate-300">{employee.skill}</span>
      </div>
      <button
        type="button"
        onClick={onPick}
        className="mt-2 rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-slate-950 transition hover:bg-sky-400"
      >
        채용하기
      </button>
    </div>
  );
}

/** hiringQueue 맨 앞 칸 — 신입/경력직 후보 비교 및 선택. */
export default function HiringOfferCard({ item }: { item: HiringQueueItem }) {
  const resolveHiringOffer = useGameStore((s) => s.resolveHiringOffer);
  const dismissHiringQueueHead = useGameStore((s) => s.dismissHiringQueueHead);

  const handlePick = (choice: HiringChoice): void => {
    resolveHiringOffer(choice);
  };

  if (item.resolution) {
    const label =
      item.resolution === 'skip'
        ? '채용을 보류했습니다.'
        : item.resolution === 'newcomer'
          ? '신입을 채용했습니다.'
          : '경력직을 채용했습니다.';
    return (
      <div className="rounded-xl border border-emerald-500/40 bg-emerald-500/10 px-4 py-3 text-sm text-emerald-300">
        {label}
        <div className="mt-3">
          <button
            type="button"
            onClick={dismissHiringQueueHead}
            className="rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-slate-950 transition hover:bg-sky-400"
          >
            다음으로 →
          </button>
        </div>
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-col gap-3 sm:flex-row">
        <CandidateColumn title="신입" employee={toPublicView(item.newcomer)} onPick={() => handlePick('newcomer')} />
        <CandidateColumn
          title="경력직"
          employee={toPublicView(item.experienced)}
          onPick={() => handlePick('experienced')}
        />
      </div>
      <button
        type="button"
        onClick={() => handlePick('skip')}
        className="self-center rounded-lg border border-slate-700 px-3 py-1.5 text-xs text-slate-400 transition hover:border-slate-500"
      >
        이번엔 채용하지 않기
      </button>
    </div>
  );
}
