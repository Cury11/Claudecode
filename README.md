# 인사(人事)가 만사 (가제)

연봉 협상 심리전 기반 인사 경영 시뮬레이션. 웹 브라우저 게임.

플레이어는 직원 10명 중소기업의 사장으로서, 인건비를 아끼면서도 퇴사를 막아야 한다.
직원의 기대 연봉과 퇴사 의지는 **숨김 스탯**이며, 대사와 힌트로 추론해야 한다.

- 기획/마일스톤: [`docs/DEVELOPMENT_PLAN.md`](docs/DEVELOPMENT_PLAN.md)
- 아키텍처 규칙: [`CLAUDE.md`](CLAUDE.md)

## 실행

```bash
npm install
npm run dev        # 개발 서버 (디버그 패널 활성화)
npm run build      # 타입체크 + 프로덕션 빌드
npm run typecheck  # tsc --noEmit
npm test           # Vitest
```

## 진행 상황

M0 (프로젝트 셋업), M1 (데이터 모델 & 게임 상태) 완료.
`src/engine/` 은 현재 시그니처만 정의된 골격이며 M2~M5 에서 구현한다.
