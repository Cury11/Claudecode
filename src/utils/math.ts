/** 값을 [min, max] 로 자른다. */
export function clamp(value: number, min: number, max: number): number {
  if (value < min) return min;
  if (value > max) return max;
  return value;
}

/** 0~100 스탯 전용 clamp. */
export function clampStat(value: number): number {
  return clamp(value, 0, 100);
}

/** 만원 단위 금액을 "6,500만원" 형태로. */
export function formatMoney(manwon: number): string {
  return `${Math.round(manwon).toLocaleString('ko-KR')}만원`;
}

/** 인상률을 "+8.0%" 형태로. */
export function formatRate(rate: number): string {
  const sign = rate > 0 ? '+' : '';
  return `${sign}${rate.toFixed(1)}%`;
}

/** 인상률(%) 을 적용한 금액. 만원 단위 정수로 반올림한다. */
export function applyRaise(baseSalary: number, raisePercent: number): number {
  return Math.round(baseSalary * (1 + raisePercent / 100));
}
