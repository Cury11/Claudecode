import { useGameStore } from '../../store/gameStore';
import type { GameOverReason } from '../../types/game';

const REASON_TEXT: Record<Exclude<GameOverReason, null>, { title: string; body: string }> = {
  bankrupt: {
    title: '파산',
    body: '회사 자금이 바닥났습니다. 인건비를 더 신중하게 관리해야 했습니다.',
  },
  understaffed: {
    title: '업무 마비',
    body: '재직 인원이 너무 줄어 회사가 정상적으로 돌아가지 않습니다.',
  },
  reputation: {
    title: '악덕기업 확정',
    body: '평판이 바닥까지 떨어졌습니다. 아무도 이 회사에 지원하지도, 남아있으려 하지도 않습니다.',
  },
};

/** game.gameOver 가 있으면 페이즈와 무관하게 이 화면을 보여준다. */
export default function GameOverScreen({ onExitToTitle }: { onExitToTitle: () => void }) {
  const reason = useGameStore((s) => s.game?.gameOver);
  const year = useGameStore((s) => s.game?.company.year);
  const abandonGame = useGameStore((s) => s.abandonGame);

  if (!reason) return null;
  const text = REASON_TEXT[reason];

  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-6 px-4 text-center">
      <div>
        <h1 className="text-3xl font-black tracking-tight text-rose-400">게임 오버 · {text.title}</h1>
        <p className="mt-3 max-w-md text-sm text-slate-400">{text.body}</p>
        {year ? <p className="mt-2 text-xs text-slate-600">{year}년차에 문을 닫았습니다.</p> : null}
      </div>
      <button
        type="button"
        onClick={() => {
          abandonGame();
          onExitToTitle();
        }}
        className="rounded-lg bg-sky-500 px-4 py-3 text-sm font-semibold text-slate-950 transition hover:bg-sky-400"
      >
        타이틀로
      </button>
    </div>
  );
}
