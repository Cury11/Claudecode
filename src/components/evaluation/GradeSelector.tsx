import type { EvaluationGrade } from '../../types/employee';

const GRADES: readonly EvaluationGrade[] = ['S', 'A', 'B', 'C', 'D'];

const GRADE_ACCENT: Record<EvaluationGrade, string> = {
  S: 'border-amber-400 bg-amber-400/15 text-amber-300',
  A: 'border-emerald-400 bg-emerald-400/15 text-emerald-300',
  B: 'border-sky-400 bg-sky-400/15 text-sky-300',
  C: 'border-orange-400 bg-orange-400/15 text-orange-300',
  D: 'border-rose-400 bg-rose-400/15 text-rose-300',
};

interface GradeSelectorProps {
  selected: EvaluationGrade | null;
  disabled: boolean;
  onSelect: (grade: EvaluationGrade) => void;
}

/** S~D 등급 부여 버튼. 한 번 확정되면 부모가 `disabled` 를 켜서 잠근다. */
export default function GradeSelector({ selected, disabled, onSelect }: GradeSelectorProps) {
  return (
    <div className="flex gap-1.5" role="group" aria-label="평가 등급 선택">
      {GRADES.map((grade) => {
        const active = selected === grade;
        return (
          <button
            key={grade}
            type="button"
            disabled={disabled}
            aria-pressed={active}
            onClick={() => onSelect(grade)}
            className={`h-8 w-8 rounded-lg border text-sm font-bold transition disabled:cursor-not-allowed disabled:opacity-40 ${
              active
                ? GRADE_ACCENT[grade]
                : 'border-slate-700 text-slate-500 hover:border-slate-500 hover:text-slate-300'
            }`}
          >
            {grade}
          </button>
        );
      })}
    </div>
  );
}
