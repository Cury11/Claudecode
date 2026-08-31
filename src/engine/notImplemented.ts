/** 아직 구현되지 않은 엔진 함수 표식. 해당 마일스톤에서 제거된다. */
export function notImplemented(fn: string, milestone: string): never {
  throw new Error(`[engine] ${fn}() 는 아직 구현되지 않았습니다 (${milestone} 예정).`);
}
