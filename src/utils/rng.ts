/**
 * 시드 기반 RNG (mulberry32).
 *
 * 규칙: 게임 로직에서 `Math.random()` 직접 호출 금지.
 * 밸런싱 시뮬레이션과 테스트의 재현성을 위해 반드시 이 RNG 만 사용한다.
 */

export interface Rng {
  /** [0, 1) 실수. */
  next(): number;
  /** [min, max) 실수. */
  float(min: number, max: number): number;
  /** [min, max] 정수. */
  int(min: number, max: number): number;
  /** 확률 p (0~1) 로 true. */
  chance(p: number): boolean;
  /** 배열에서 하나 선택. 빈 배열이면 undefined. */
  pick<T>(items: readonly T[]): T | undefined;
  /** 원본을 건드리지 않고 섞은 새 배열 반환. */
  shuffle<T>(items: readonly T[]): T[];
  /** 현재 내부 상태. 세이브에 저장한다. */
  getState(): number;
}

/** 문자열을 32비트 시드로 변환 (테스트에서 의미 있는 시드명을 쓰기 위함). */
export function hashSeed(input: string): number {
  let h = 2166136261 >>> 0;
  for (let i = 0; i < input.length; i += 1) {
    h ^= input.charCodeAt(i);
    h = Math.imul(h, 16777619) >>> 0;
  }
  return h >>> 0;
}

export function createRng(seed: number): Rng {
  let state = seed >>> 0;

  const next = (): number => {
    state = (state + 0x6d2b79f5) >>> 0;
    let t = state;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };

  const float = (min: number, max: number): number => min + next() * (max - min);

  const int = (min: number, max: number): number =>
    Math.floor(float(min, max + 1));

  return {
    next,
    float,
    int,
    chance: (p) => next() < p,
    pick: <T,>(items: readonly T[]): T | undefined =>
      items.length === 0 ? undefined : items[int(0, items.length - 1)],
    shuffle: <T,>(items: readonly T[]): T[] => {
      const out = [...items];
      for (let i = out.length - 1; i > 0; i -= 1) {
        const j = int(0, i);
        const a = out[i] as T;
        const b = out[j] as T;
        out[i] = b;
        out[j] = a;
      }
      return out;
    },
    getState: () => state,
  };
}
