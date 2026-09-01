import { useState } from 'react';

import { useGameStore } from '../../store/gameStore';
import type { Employee, Personality } from '../../types/employee';

/**
 * 개발 모드 전용 디버그 패널.
 *
 * 이 컴포넌트는 게임에서 **유일하게** 숨김 스탯에 직접 접근하는 UI 다.
 * `import.meta.env.DEV` 가 아니면 아무것도 렌더하지 않으며,
 * 프로덕션 빌드에서는 트리 셰이킹으로 제거된다.
 */

const PERSONALITY_LABEL: Record<Personality, string> = {
  aggressive: '강경',
  accommodating: '수용',
  observer: '눈치',
  bluffer: '블러핑',
};

function riskColor(risk: number): string {
  if (risk >= 60) return 'text-rose-400';
  if (risk >= 40) return 'text-amber-400';
  return 'text-slate-300';
}

function Row({ e }: { e: Employee }) {
  const gap = ((e.marketValue - e.salary) / e.salary) * 100;
  return (
    <tr className="border-t border-slate-800 [&>td]:px-2 [&>td]:py-1">
      <td className="text-slate-200">{e.name}</td>
      <td className="text-slate-500">{e.role}</td>
      <td>{PERSONALITY_LABEL[e.personality]}</td>
      <td className="text-right">{e.satisfaction.toFixed(1)}</td>
      <td className="text-right">{e.trust.toFixed(1)}</td>
      <td className="text-right">{e.expectedRaise}%</td>
      <td className="text-right">{e.marketValue.toLocaleString('ko-KR')}</td>
      <td className={`text-right ${gap > 15 ? 'text-amber-400' : 'text-slate-400'}`}>
        {gap > 0 ? '+' : ''}
        {gap.toFixed(1)}%
      </td>
      <td className={`text-right font-semibold ${riskColor(e.quitRisk)}`}>{e.quitRisk}</td>
      <td className="text-slate-500">{e.visibleMood}</td>
    </tr>
  );
}

export default function DebugPanel() {
  const [open, setOpen] = useState(false);
  const game = useGameStore((s) => s.game);

  if (!import.meta.env.DEV) return null;
  if (!game) return null;

  return (
    <section className="rounded-xl border border-dashed border-fuchsia-700/50 bg-fuchsia-950/10">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        className="flex w-full items-center justify-between px-4 py-2 text-left text-xs font-semibold text-fuchsia-300"
      >
        <span>DEBUG · 숨김 스탯 (개발 모드 전용)</span>
        <span className="font-mono text-fuchsia-400">
          seed {game.rngSeed} {open ? '▾' : '▸'}
        </span>
      </button>

      {open ? (
        <div className="overflow-x-auto px-4 pb-4">
          <table className="w-full text-left font-mono text-[11px] text-slate-400">
            <thead className="text-slate-500">
              <tr className="[&>th]:px-2 [&>th]:py-1 [&>th]:font-normal">
                <th>이름</th>
                <th>직무</th>
                <th>성향</th>
                <th className="text-right">만족</th>
                <th className="text-right">신뢰</th>
                <th className="text-right">기대인상</th>
                <th className="text-right">시장가치</th>
                <th className="text-right">격차</th>
                <th className="text-right">퇴사위험</th>
                <th>표시기분</th>
              </tr>
            </thead>
            <tbody>
              {game.employees.map((e) => (
                <Row key={e.id} e={e} />
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
    </section>
  );
}
