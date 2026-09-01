import { useSalaryPreview } from '../../hooks/useSalaryPreview';
import { useGameStore } from '../../store/gameStore';
import { formatMoney, formatRate } from '../../utils/math';

function SummaryTile({
  label,
  value,
  warn = false,
}: {
  label: string;
  value: string;
  warn?: boolean;
}) {
  return (
    <div
      className={`rounded-xl border px-4 py-3 ${
        warn ? 'border-amber-500/40 bg-amber-500/5' : 'border-slate-700/70 bg-slate-800/30'
      }`}
    >
      <p className="text-[11px] uppercase tracking-wide text-slate-500">{label}</p>
      <p className={`mt-1 font-mono text-lg font-semibold ${warn ? 'text-amber-300' : 'text-slate-100'}`}>
        {value}
      </p>
    </div>
  );
}

/**
 * 연봉책정 페이즈.
 *
 * 협상에서 합의된 인상률을 확인하고 확정한다. 실제 salary 는 여기서 바뀌지
 * 않는다 — "다음 해부터 반영"이 확정된 설계라, 이 화면은 다음 해 예상 인건비를
 * 미리 보여주는 예산 검증일 뿐이다. 예산을 넘어도 확정 자체는 항상 가능하다.
 */
export default function SalaryPhase() {
  const preview = useSalaryPreview();
  const confirmSalaries = useGameStore((s) => s.confirmSalaries);

  return (
    <section className="flex flex-col gap-4">
      <div>
        <h2 className="text-sm font-semibold text-slate-300">연봉책정</h2>
        <p className="text-xs text-slate-500">
          협상 결과를 확정합니다. 인상률은 다음 해부터 실제 연봉에 반영됩니다.
        </p>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <SummaryTile label="다음 해 예상 매출" value={formatMoney(preview.revenue)} />
        <SummaryTile label="현재 총 연봉" value={formatMoney(preview.currentLaborCost)} />
        <SummaryTile
          label="다음 해 예상 총 인건비"
          value={formatMoney(preview.projectedLaborCost)}
          warn={preview.projectedDeficit}
        />
      </div>

      {preview.projectedDeficit ? (
        <div className="rounded-xl border border-amber-500/40 bg-amber-500/10 px-4 py-3 text-sm text-amber-300">
          ⚠ 이대로면 다음 해 인건비(+고정비)가 예상 매출을 넘어섭니다. 확정은 할 수 있지만,
          회사 자금이 계속 줄어들 수 있습니다.
        </div>
      ) : null}

      <div className="overflow-x-auto rounded-xl border border-slate-700/70">
        <table className="w-full text-left text-sm">
          <thead className="bg-slate-800/60 text-xs text-slate-500">
            <tr className="[&>th]:px-4 [&>th]:py-2 [&>th]:font-normal">
              <th>이름</th>
              <th>직무</th>
              <th className="text-right">현재 연봉</th>
              <th className="text-right">인상률</th>
              <th className="text-right">다음 해 연봉</th>
            </tr>
          </thead>
          <tbody>
            {preview.rows.map((r) => (
              <tr key={r.id} className="border-t border-slate-800 [&>td]:px-4 [&>td]:py-2">
                <td className="text-slate-100">{r.name}</td>
                <td className="text-slate-500">{r.role}</td>
                <td className="text-right font-mono text-slate-300">{formatMoney(r.currentSalary)}</td>
                <td className={`text-right font-mono ${r.failed ? 'text-rose-400' : 'text-emerald-400'}`}>
                  {r.failed ? '결렬' : formatRate(r.raisePercent)}
                </td>
                <td className="text-right font-mono text-slate-100">{formatMoney(r.nextSalary)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="flex justify-end">
        <button
          type="button"
          onClick={confirmSalaries}
          className="rounded-lg bg-sky-500 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-sky-400"
        >
          연봉책정 확정 →
        </button>
      </div>
    </section>
  );
}
