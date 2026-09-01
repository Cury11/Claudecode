import { describe, expect, it } from 'vitest';
import { createRng, hashSeed } from './rng';

describe('createRng', () => {
  it('같은 시드는 같은 수열을 만든다', () => {
    const r1 = createRng(42);
    const r2 = createRng(42);
    const s1 = [r1.next(), r1.next(), r1.next()];
    const s2 = [r2.next(), r2.next(), r2.next()];
    expect(s1).toEqual(s2);
  });

  it('다른 시드는 다른 수열을 만든다', () => {
    const r1 = createRng(1);
    const r2 = createRng(2);
    expect(r1.next()).not.toBe(r2.next());
  });

  it('next() 는 [0, 1) 범위를 벗어나지 않는다', () => {
    const rng = createRng(7);
    for (let i = 0; i < 1000; i += 1) {
      const v = rng.next();
      expect(v).toBeGreaterThanOrEqual(0);
      expect(v).toBeLessThan(1);
    }
  });

  it('int() 는 min/max 경계를 포함한다', () => {
    const rng = createRng(hashSeed('boundary'));
    const seen = new Set<number>();
    for (let i = 0; i < 500; i += 1) seen.add(rng.int(1, 3));
    expect([...seen].sort()).toEqual([1, 2, 3]);
  });

  it('int(n, n) 은 항상 n 이다', () => {
    const rng = createRng(3);
    expect(rng.int(5, 5)).toBe(5);
  });

  it('shuffle 은 원본을 변형하지 않고 같은 원소를 유지한다', () => {
    const src = [1, 2, 3, 4, 5];
    const out = createRng(9).shuffle(src);
    expect(src).toEqual([1, 2, 3, 4, 5]);
    expect([...out].sort()).toEqual(src);
  });

  it('pick 은 빈 배열에서 undefined 를 반환한다', () => {
    expect(createRng(1).pick([])).toBeUndefined();
  });

  it('getState 로 이어받으면 수열이 이어진다', () => {
    const r1 = createRng(123);
    r1.next();
    r1.next();
    const resumed = createRng(r1.getState());
    expect(resumed.next()).toBe(r1.next());
  });
});
