import { useGameStore } from '../../store/gameStore';
import { formatMoney } from '../../utils/math';

function ReportTile({ label, value, tone }: { label: string; value: string; tone?: 'good' | 'bad' }) {
  const toneClass =
    tone === 'good' ? 'text-emerald-300' : tone === 'bad' ? 'text-rose-300' : 'text-slate-100';
  return (
    <div className="rounded-xl border border-slate-700/70 bg-slate-800/30 px-4 py-3">
      <p className="text-[11px] uppercase tracking-wide text-slate-500">{label}</p>
      <p className={`mt-1 font-mono text-lg font-semibold ${toneClass}`}>{value}</p>
    </div>
  );
}

/** 연말정산 페이즈. closeYear 로 미리 계산해둔 리포트를 보여주고 다음 해로 넘어간다. */
export default function YearEndReportScreen() {
  const report = useGameStore((s) => s.yearEndReport);
  const startNextYear = useGameStore((s) => s.startNextYear);

  if (!report) return null;

  const { finance } = report;

  return (
    <section className="flex flex-col gap-4">
      <div>
        <h2 className="text-sm font-semibold text-slate-300">{report.year}년차 연말정산</h2>
        <p className="text-xs italic text-slate-500">“{report.comment}”</p>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <ReportTile label="매출" value={formatMoney(finance.revenue)} />
        <ReportTile label="총 인건비" value={formatMoney(finance.laborCost)} />
        <ReportTile label="고정비" value={formatMoney(finance.fixedCost)} />
        <ReportTile
          label="순이익"
          value={formatMoney(finance.netProfit)}
          tone={finance.netProfit >= 0 ? 'good' : 'bad'}
        />
        <ReportTile
          label="결산 후 자금"
          value={formatMoney(finance.endingCash)}
          tone={finance.endingCash >= 0 ? 'good' : 'bad'}
        />
        <ReportTile
          label="퇴사율"
          value={`${report.turnoverRate.toFixed(1)}%`}
          tone={report.turnoverRate > 0 ? 'bad' : 'good'}
        />
      </div>

      <div className="rounded-xl border border-slate-700/70 bg-slate-800/20 px-4 py-3 text-sm text-slate-300">
        <p>평균 만족도: {report.averageSatisfaction.toFixed(0)} / 100</p>
        <p className="mt-1">
          사장 평판 변화: {report.reputationDelta > 0 ? '+' : ''}
          {report.reputationDelta.toFixed(1)}
        </p>
        {report.resignedNames.length > 0 ? (
          <p className="mt-1">퇴사: {report.resignedNames.join(', ')}</p>
        ) : (
          <p className="mt-1 text-slate-500">올해는 퇴사자가 없었습니다.</p>
        )}
      </div>

      <div className="flex justify-end">
        <button
          type="button"
          onClick={startNextYear}
          className="rounded-lg bg-sky-500 px-4 py-2 text-sm font-semibold text-slate-950 transition hover:bg-sky-400"
        >
          다음 해로 →
        </button>
      </div>
    </section>
  );
}
