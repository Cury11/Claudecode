interface StatBarProps {
  label: string;
  /** 0~100. */
  value: number;
  tone?: 'blue' | 'violet';
}

const TONE: Record<NonNullable<StatBarProps['tone']>, string> = {
  blue: 'bg-sky-400',
  violet: 'bg-violet-400',
};

export default function StatBar({ label, value, tone = 'blue' }: StatBarProps) {
  return (
    <div>
      <div className="mb-1 flex items-baseline justify-between text-xs text-slate-400">
        <span>{label}</span>
        <span className="font-mono text-slate-200">{Math.round(value)}</span>
      </div>
      <div className="h-1.5 w-full overflow-hidden rounded-full bg-slate-700/60">
        <div
          className={`h-full rounded-full ${TONE[tone]}`}
          style={{ width: `${Math.max(0, Math.min(100, value))}%` }}
        />
      </div>
    </div>
  );
}
