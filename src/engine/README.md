# engine/

순수 게임 로직. **React / Zustand 의존성 금지.**

- 모든 함수는 `(state, action, rng) => result` 형태의 순수 함수다.
- 입력 상태를 변형(mutate)하지 않고 새 값을 반환한다.
- 랜덤이 필요하면 `Rng` 를 인자로 주입받는다. `Math.random()` 직접 호출 금지.

이 제약 덕분에 M6 의 밸런싱 시뮬레이터(`scripts/simulate.ts`)가
UI 없이 게임 전체를 자동 플레이할 수 있다.

## 구현 상태

| 파일 | 담당 | 마일스톤 |
|---|---|---|
| `evaluation.ts` | 인사평가 판정 | M2 |
| `negotiation.ts` | 협상 엔진 | M3 |
| `finance.ts` | 재무 계산 | M4 |
| `retention.ts` | 퇴사위험/퇴사방어 | M5 |
| `yearEnd.ts` | 연말 정산 | M5 |

현재는 시그니처만 정의된 골격 상태다 (`NOT_IMPLEMENTED` throw).
