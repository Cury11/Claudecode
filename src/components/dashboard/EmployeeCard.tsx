import MoodBadge from '../common/MoodBadge';
import StatBar from '../common/StatBar';
import type { PublicEmployeeView } from '../../types/employee';
import { formatMoney } from '../../utils/math';

const ROLE_COLOR: Record<string, string> = {
  개발: 'bg-sky-500/15 text-sky-300',
  영업: 'bg-orange-500/15 text-orange-300',
  디자인: 'bg-pink-500/15 text-pink-300',
  경영지원: 'bg-lime-500/15 text-lime-300',
  신입: 'bg-slate-500/15 text-slate-300',
};

/** 공개 스탯만 보여주는 직원 카드. 숨김 스탯은 타입상 접근할 수 없다. */
export default function EmployeeCard({ employee }: { employee: PublicEmployeeView }) {
  return (
    <article className="flex flex-col gap-3 rounded-xl border border-slate-700/70 bg-slate-800/40 p-4 transition hover:border-slate-500">
      <header className="flex items-start justify-between gap-2">
        <div>
          <div className="flex items-center gap-2">
            <h3 className="text-base font-semibold text-slate-100">{employee.name}</h3>
            <span
              className={`rounded px-1.5 py-0.5 text-[11px] font-medium ${
                ROLE_COLOR[employee.role] ?? 'bg-slate-500/15 text-slate-300'
              }`}
            >
              {employee.role}
            </span>
          </div>
          <p className="mt-0.5 text-xs text-slate-500">{employee.tenure}년차</p>
        </div>
        <MoodBadge mood={employee.visibleMood} />
      </header>

      <p className="min-h-[2.5rem] text-xs leading-relaxed text-slate-400">
        {employee.intro}
      </p>

      <div className="flex items-baseline justify-between border-y border-slate-700/60 py-2">
        <span className="text-xs text-slate-400">현재 연봉</span>
        <span className="font-mono text-lg font-semibold text-slate-100">
          {formatMoney(employee.salary)}
        </span>
      </div>

      <div className="flex flex-col gap-2">
        <StatBar label="올해 성과" value={employee.performance} tone="blue" />
        <StatBar label="역량" value={employee.skill} tone="violet" />
      </div>

      <footer className="flex justify-between text-[11px] text-slate-500">
        <span>작년 등급 {employee.lastGrade ?? '—'}</span>
        <span>
          작년 인상률{' '}
          {employee.lastRaiseRate === null ? '—' : `${employee.lastRaiseRate.toFixed(1)}%`}
        </span>
      </footer>
    </article>
  );
}
