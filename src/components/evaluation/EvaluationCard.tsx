import { useState } from 'react';

import EmployeeCard from '../dashboard/EmployeeCard';
import GradeSelector from './GradeSelector';
import { useGameStore } from '../../store/gameStore';
import type {
  EvaluationGrade,
  EvaluationReactionType,
  PublicEmployeeView,
} from '../../types/employee';

export interface ReactionDisplay {
  line: string;
  hint?: string;
  reaction: EvaluationReactionType;
}

const REACTION_TONE: Record<EvaluationReactionType, string> = {
  underrated: 'border-rose-500/40 bg-rose-500/5',
  fair: 'border-slate-600 bg-slate-800/40',
  generous: 'border-emerald-500/40 bg-emerald-500/5',
};

interface EvaluationCardProps {
  employee: PublicEmployeeView;
  assignedGrade: EvaluationGrade | null;
  reaction: ReactionDisplay | null;
  onGraded: (employeeId: string, display: ReactionDisplay) => void;
}

/** EmployeeCard 에 등급 부여 UI와 면담 반응을 덧붙인 평가 페이즈 전용 카드. */
export default function EvaluationCard({
  employee,
  assignedGrade,
  reaction,
  onGraded,
}: EvaluationCardProps) {
  const evaluateEmployee = useGameStore((s) => s.evaluateEmployee);
  const [pending, setPending] = useState(false);

  const handleSelect = (grade: EvaluationGrade) => {
    if (assignedGrade !== null || pending) return;
    setPending(true);
    const outcome = evaluateEmployee(employee.id, grade);
    setPending(false);
    if (!outcome) return;
    onGraded(employee.id, {
      line: outcome.dialogueLine,
      reaction: outcome.reaction,
      ...(outcome.dialogueHint !== undefined ? { hint: outcome.dialogueHint } : {}),
    });
  };

  return (
    <div className="flex flex-col gap-2">
      <EmployeeCard employee={employee} />

      <div className="flex items-center justify-between rounded-xl border border-slate-700/70 bg-slate-800/20 px-3 py-2">
        <span className="text-xs text-slate-400">
          {assignedGrade ? `평가 완료 · ${assignedGrade}등급` : '등급 부여'}
        </span>
        <GradeSelector
          selected={assignedGrade}
          disabled={assignedGrade !== null || pending}
          onSelect={handleSelect}
        />
      </div>

      {reaction ? (
        <div
          className={`rounded-xl border px-3 py-2 text-xs leading-relaxed ${REACTION_TONE[reaction.reaction]}`}
        >
          <p className="text-slate-200">“{reaction.line}”</p>
          {reaction.hint ? <p className="mt-1 text-slate-500">💭 {reaction.hint}</p> : null}
        </div>
      ) : null}
    </div>
  );
}
