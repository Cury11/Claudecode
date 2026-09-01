import { useState } from 'react';

import GameOverScreen from './components/common/GameOverScreen';
import TitleScreen from './components/common/TitleScreen';
import Dashboard from './components/dashboard/Dashboard';
import { useGameStore } from './store/gameStore';
import { selectHasSave } from './store/selectors';

type Screen = 'game' | 'title';

export default function App() {
  const hydrated = useGameStore((s) => s.hydrated);
  const hasSave = useGameStore(selectHasSave);
  const gameOver = useGameStore((s) => s.game?.gameOver ?? null);
  // 세이브가 있으면 새로고침 후 곧바로 대시보드로 돌아간다.
  const [screen, setScreen] = useState<Screen>('game');

  // localStorage 복원 전에는 타이틀/대시보드 중 무엇을 보여줄지 알 수 없다.
  if (!hydrated) {
    return (
      <div className="flex min-h-screen items-center justify-center text-sm text-slate-500">
        불러오는 중…
      </div>
    );
  }

  if (!hasSave || screen === 'title') {
    return <TitleScreen onEnterGame={() => setScreen('game')} />;
  }

  // 어느 페이즈에 있든, 게임오버 조건을 만족하면 다른 화면보다 이걸 우선한다.
  if (gameOver) {
    return <GameOverScreen onExitToTitle={() => setScreen('title')} />;
  }

  return <Dashboard onExitToTitle={() => setScreen('title')} />;
}
