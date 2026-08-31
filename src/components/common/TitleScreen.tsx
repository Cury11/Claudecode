import { useGameStore } from '../../store/gameStore';
import { selectHasSave } from '../../store/selectors';

/** 새 게임 / 이어하기 분기 화면. */
export default function TitleScreen({ onEnterGame }: { onEnterGame: () => void }) {
  const hasSave = useGameStore(selectHasSave);
  const savedYear = useGameStore((s) => s.game?.company.year);
  const startNewGame = useGameStore((s) => s.startNewGame);
  const abandonGame = useGameStore((s) => s.abandonGame);

  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-8 px-4">
      <div className="text-center">
        <h1 className="text-4xl font-black tracking-tight text-slate-100">
          인사(人事)가 만사
        </h1>
        <p className="mt-3 text-sm text-slate-400">
          직원 10명. 한정된 자금. 아무도 진짜 속마음을 말하지 않는다.
        </p>
      </div>

      <div className="flex w-full max-w-xs flex-col gap-3">
        {hasSave ? (
          <button
            type="button"
            onClick={onEnterGame}
            className="rounded-lg bg-sky-500 px-4 py-3 text-sm font-semibold text-slate-950 transition hover:bg-sky-400"
          >
            이어하기{savedYear ? ` (${savedYear}년차)` : ''}
          </button>
        ) : null}

        <button
          type="button"
          onClick={() => {
            if (hasSave && !window.confirm('기존 세이브를 지우고 새로 시작할까요?')) return;
            startNewGame();
            onEnterGame();
          }}
          className={`rounded-lg px-4 py-3 text-sm font-semibold transition ${
            hasSave
              ? 'border border-slate-700 text-slate-300 hover:border-slate-500'
              : 'bg-sky-500 text-slate-950 hover:bg-sky-400'
          }`}
        >
          새 게임 시작
        </button>

        {hasSave ? (
          <button
            type="button"
            onClick={() => {
              if (window.confirm('세이브를 삭제합니다. 되돌릴 수 없습니다.')) abandonGame();
            }}
            className="text-center text-xs text-slate-600 transition hover:text-rose-400"
          >
            세이브 삭제
          </button>
        ) : null}
      </div>
    </div>
  );
}
