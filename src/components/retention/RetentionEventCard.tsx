import RetentionActionBar from './RetentionActionBar';
import MoodBadge from '../common/MoodBadge';
import { useGameStore } from '../../store/gameStore';
import type { RetentionActionType } from '../../engine/retention';
import type { PublicEmployeeView } from '../../types/employee';

/** retentionQueue 맨 앞 칸을 표시한다 — 면담 요청/사직서 대응 및 결과. */
export default function RetentionEventCard({ employee }: { employee: PublicEmployeeView }) {
  const queueHead = useGameStore((s) => s.retentionQueue[0]);
  const resolveRetentionEvent = useGameStore((s) => s.resolveRetentionEvent);
  const acknowledgeInstantResignation = useGameStore((s) => s.acknowledgeInstantResignation);
  const dismissRetentionQueueHead = useGameStore((s) => s.dismissRetentionQueueHead);

  if (!queueHead) return null;
  const { event, resolution } = queueHead;

  const handleAct = (action: RetentionActionType, raisePercent: number): void => {
    resolveRetentionEvent(action, raisePercent);
  };

  return (
    <div className="flex flex-col gap-4 rounded-xl border border-slate-700/70 bg-slate-800/40 p-4">
      <header className="flex items-center justify-between gap-2">
        <div>
          <h3 className="text-base font-semibold text-slate-100">
            {employee.name} · {event.kind === 'resignation' ? '사직서 제출' : '면담 요청'}
          </h3>
          <p className="text-xs text-slate-500">
            {employee.role} · {employee.tenure}년차
          </p>
        </div>
        <MoodBadge mood={employee.visibleMood} />
      </header>

      <div
        className={`rounded-xl border px-3 py-2 text-xs leading-relaxed ${
          event.kind === 'resignation' ? 'border-rose-500/40 bg-rose-500/5' : 'border-amber-500/40 bg-amber-500/5'
        }`}
      >
        <p className="text-slate-200">“{event.line}”</p>
        {event.hint ? <p className="mt-1 text-slate-500">💭 {event.hint}</p> : null}
      </div>

      {resolution ? (
        <div
          className={`rounded-xl border px-3 py-3 text-sm font-medium ${
            resolution.stayed
              ? 'border-emerald-500/40 bg-emerald-500/10 text-emerald-300'
              : 'border-rose-500/40 bg-rose-500/10 text-rose-300'
          }`}
        >
          <p>“{resolution.line}”</p>
          {resolution.hint ? (
            <p className="mt-1 text-xs font-normal text-slate-400">💭 {resolution.hint}</p>
          ) : null}
          <p className="mt-2 text-xs font-normal">
            {resolution.stayed ? '잔류했습니다.' : '퇴사가 확정됐습니다.'}
          </p>
          <button
            type="button"
            onClick={dismissRetentionQueueHead}
            className="mt-3 rounded-lg bg-sky-500 px-3 py-1.5 text-xs font-semibold text-slate-950 transition hover:bg-sky-400"
          >
            다음으로 →
          </button>
        </div>
      ) : event.kind === 'resignation' ? (
        <button
          type="button"
          onClick={acknowledgeInstantResignation}
          className="self-start rounded-lg border border-rose-700/50 px-3 py-1.5 text-xs text-rose-300 transition hover:bg-rose-500/10"
        >
          확인, 정리하겠습니다
        </button>
      ) : (
        <RetentionActionBar onAct={handleAct} />
      )}
    </div>
  );
}
