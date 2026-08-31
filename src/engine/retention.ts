/**
 * 퇴사위험 / 퇴사방어. 구현 예정: M5.
 *
 * 규칙(기획): quitRisk 는 파생값이다. 만족도↓, 신뢰↓,
 * (시장가치 − 현재연봉) 격차↑, 평판(블랙)↓ 일수록 상승한다.
 */
import type { Employee } from '../types/employee';
import type { CompanyState } from '../types/game';
import type { Rng } from '../utils/rng';
import { notImplemented } from './notImplemented';

export interface ResignationEvent {
  employeeId: string;
  /** 사직서 제출인지 면담 요청인지. */
  kind: 'resignation' | 'meetingRequest';
  dialogueId: string;
}

/** quitRisk 파생 계산. 상수는 `RETENTION` 참조. */
export function deriveQuitRisk(
  _employee: Employee,
  _company: CompanyState,
): number {
  return notImplemented('deriveQuitRisk', 'M5');
}

/** 이번 페이즈에 발생할 사직/면담 이벤트 목록. */
export function rollResignationEvents(
  _employees: readonly Employee[],
  _company: CompanyState,
  _rng: Rng,
): ResignationEvent[] {
  return notImplemented('rollResignationEvents', 'M5');
}

/** 퇴사 확정 시 남은 직원의 업무 부하 증가를 반영한다 (연쇄 퇴사 메커니즘). */
export function applyOverload(
  _employees: readonly Employee[],
  _resignedCount: number,
): Employee[] {
  return notImplemented('applyOverload', 'M5');
}
