import { useGameStore } from '../../store/gameStore';
import { selectActiveHeadcount, selectTotalSalary } from '../../store/selectors';
import { formatMoney } from '../../utils/math';

function Stat({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="flex flex-col">
      <span className="text-[11px] uppercase tracking-wide text-slate-500">{label}</span>
      <span className="font-mono text-lg font-semibold text-slate-100">{value}</span>
      {hint ? <span className="text-[11px] text-slate-500">{hint}</span> : null}
    </div>
  );
}

function reputationLabel(reputation: number): string {
  if (reputation >= 40) return '화이트';
  if (reputation >= 10) return '준수';
  if (reputation > -10) return '보통';
  if (reputation > -40) return '흐림';
  return '블랙';
}

export default function CompanyStatusBar() {
  const company = useGameStore((s) => s.game?.company);
  const headcount = useGameStore(selectActiveHeadcount);
  const totalSalary = useGameStore(selectTotalSalary);

  if (!company) return null;

  return (
    <section className="grid grid-cols-2 gap-4 rounded-xl border border-slate-700/70 bg-slate-800/30 p-4 sm:grid-cols-3 lg:grid-cols-5">
      <Stat label="연차" value={`${company.year}년차`} />
      <Stat label="회사 자금" value={formatMoney(company.cash)} />
      <Stat label="작년 매출" value={formatMoney(company.revenue)} />
      <Stat
        label="총 연봉"
        value={formatMoney(totalSalary)}
        hint={`재직 ${headcount}명`}
      />
      <Stat
        label="사장 평판"
        value={reputationLabel(company.reputation)}
        hint={`${company.reputation > 0 ? '+' : ''}${company.reputation}`}
      />
    </section>
  );
}
