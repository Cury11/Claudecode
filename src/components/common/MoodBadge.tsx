import type { MoodLevel } from '../../types/employee';

const MOOD_META: Record<MoodLevel, { label: string; face: string; className: string }> = {
  great: { label: '아주 좋음', face: '◎', className: 'bg-emerald-500/15 text-emerald-300' },
  good: { label: '좋음', face: '○', className: 'bg-teal-500/15 text-teal-300' },
  neutral: { label: '보통', face: '—', className: 'bg-slate-500/15 text-slate-300' },
  bad: { label: '나쁨', face: '△', className: 'bg-amber-500/15 text-amber-300' },
  terrible: { label: '아주 나쁨', face: '×', className: 'bg-rose-500/15 text-rose-300' },
};

export default function MoodBadge({ mood }: { mood: MoodLevel }) {
  const meta = MOOD_META[mood];
  return (
    <span
      className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium ${meta.className}`}
      title="겉으로 보이는 기분입니다. 실제 만족도와 다를 수 있습니다."
    >
      <span aria-hidden>{meta.face}</span>
      {meta.label}
    </span>
  );
}
