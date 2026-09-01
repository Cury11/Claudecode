import { useState } from 'react';

import EvaluationCard, { type ReactionDisplay } from './EvaluationCard';
import { usePublicEmployees } from '../../hooks/usePublicEmployees';
import { useGameStore } from '../../store/gameStore';

/** 인사평가 페이즈. 직원마다 등급을 매기고, 전원 평가가 끝나야 다음 페이즈로 넘어간다. */
export default function EvaluationPhase() {
  const activeEmployees = usePublicEmployees().filter((e) => e.status === 'active');
  const grades = useGameStore((s) => s.game?.yearProgress.grades ?? {});
  const advancePhase = useGameStore((s) => s.advancePhase);
  const [reactions, setReactions] = useState<Record<string, ReactionDisplay>>({});

  const gradedCount = activeEmployees.filter((e) => grades[e.id] !== undefined).length;
  const allGraded = activeEmployees.length > 0 && gradedCount === activeEmployees.length;

  const handleGraded = (employeeId: string, display: ReactionDisplay) => {
    setReactions((prev) => ({ ...prev, [employeeId]: display }));
  };

  return (
    <section className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h2 className="text-sm font-semibold text-slate-300">인사평가 면담</h2>
          <p className="text-xs text-slate-500">
            직원마다 등급(S~D)을 매기세요. 자기 인식(공개된 성과 점수)보다 낮은 등급은 신뢰를
            깎고, 격차가 클수록 반발이 커집니다. 확정하면 되돌릴 수 없습니다.
          </p>
        </div>
        <span className="whitespace-nowrap text-xs text-slate-500">
          {gradedCount} / {activeEmployees.length}명 평가 완료
        </span>
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-3">
        {activeEmployees.map((e) => (
          <EvaluationCard
            key={e.id}
            employee={e}
            assignedGrade={grades[e.id] ?? null}
            reaction={reactions[e.id] ?? null}
            onGraded={handleGraded}
          />
        ))}
      </div>

      <div className="flex justify-end">
        <button
          type="button"
          disabled={!allGraded}
          onClick={advancePhase}
          className="rounded-lg bg-sky-500 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-sky-400 disabled:cursor-not-allowed disabled:bg-slate-700 disabled:text-slate-500"
        >
          {allGraded
            ? '연봉협상으로 →'
            : `평가를 모두 마쳐야 합니다 (${activeEmployees.length - gradedCount}명 남음)`}
        </button>
      </div>
    </section>
  );
}
