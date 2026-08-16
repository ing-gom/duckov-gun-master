# 총기 숙련도 시스템 개발 계획 (GunMaster)

## 개발 단계별 계획

### Phase 1: 기본 숙련도 시스템 구현

#### 1.1 데이터 구조 설계 및 구현

**파일**: `Systems/WeaponProficiencyDataManager.cs` (기존 파일 확장)

**작업 내용**:
- 숙련도 수치 저장 (0.0 ~ 1.0, 계산된 비율)
- 숙련도 카운터 저장 (proficiencyCount: 정수, +1씩 증가)
- 최대 숙련도 카운터 저장 (maxProficiencyCount: 최대 내구도와 동일)
- 현재 단계 저장 (None, Beginner, Expert, Pro, Master)
- 선택한 특별한 능력 저장 (단계별)
- 능력치 상승 수치 저장 (단계 도달 시에만 적용)
- "새로운 시작" 관련 데이터 저장

**데이터 구조**:
```csharp
[Serializable]
public class WeaponProficiencyData
{
    public int itemId;
    public float proficiency; // 0.0 ~ 1.0 (계산된 비율)
    public int proficiencyCount; // 숙련도 카운터 (정수, +1씩 증가)
    public int maxProficiencyCount; // 최대 숙련도 카운터 (최대 내구도와 동일)
    public ProficiencyStage currentStage;
    public Dictionary<ProficiencyStage, string> selectedAbilities;
    public Dictionary<int, float> statBoosts; // statHash -> boost percent
    public NewStartData? newStart;
}

public enum ProficiencyStage
{
    None = 0,      // 아직 단계 미도달
    Beginner = 1,  // 0~20%
    Expert = 2,    // 20~50%
    Pro = 3,       // 50~75%
    Master = 4     // 75~100%
}
```

**중요 사항**:
- **카운터 기반**: 내구도 기반이 아닌 카운터 기반으로 변경됨
  - `proficiencyCount`: 정수, +1씩 증가
  - `maxProficiencyCount`: 최대 내구도와 동일
  - `proficiency`: 계산된 비율 (0.0 ~ 1.0) = `proficiencyCount / maxProficiencyCount`
- **숙련도 증가 조건**:
  - 디버그 모드: 헤드샷 공격 성공 시 +1
  - 릴리즈 모드: 적 킬 시 +1
- **총기 개조 기능은 특정 값 기준으로만 변경**: 각 단계(20%, 50%, 75%, 100%) 도달 시에만 능력치가 상승합니다.

**예상 작업 시간**: 2시간

---

#### 1.2 숙련도 카운터 시스템 (카운터 기반)

**파일**: `Systems/WeaponDurabilityTracker.cs` (신규)

**작업 내용**:
- `ItemAgent_Gun.OnMainCharacterShootEvent` 이벤트 구독
- 총기 발사 시 최대 내구도를 최대 숙련도 카운터로 설정
- `Health.OnDead` 이벤트 구독 (릴리즈 모드: 적 킬 시 +1)
- `Health.OnHurt` 이벤트 구독 (디버그 모드: 헤드샷 공격 성공 시 +1)
- Update 루프에서 주기적 체크 (0.1초 간격, 백업)
- 최대 내구도 저장 (초기값, maxProficiencyCount로 사용)

**핵심 로직**:
```csharp
// Harmony 없이 이벤트 구독 방식
// ItemAgent_Gun.OnMainCharacterShootEvent 구독 (최대 내구도 저장용)
// Health.OnDead 구독 (릴리즈 모드: 적 킬 시 proficiencyCount +1)
// Health.OnHurt 구독 (디버그 모드: 헤드샷 공격 성공 시 proficiencyCount +1)
// 숙련도 = (proficiencyCount / maxProficiencyCount) × 100
// 소수점 버림, 정수로 표시
// 단계 변경 시 이벤트 발생
```

**예상 작업 시간**: 4시간

---

#### 1.3 숙련도 시스템 메인 로직

**파일**: `Systems/WeaponProficiencySystem.cs` (기존 파일 대폭 수정)

**작업 내용**:
- 카운터 기반 숙련도 시스템 구현
- `proficiencyCount` (정수) 관리
- `maxProficiencyCount` (최대 내구도와 동일) 관리
- 단계별 능력치 상승 적용 (단계 도달 시에만 적용)
- 단계 변경 시 이벤트 처리
- 능력치 적용 로직 (기존 로직 재사용)

**주요 메서드**:
- `AddProficiencyCount(int itemId, int count)`: 숙련도 카운터 증가
- `UpdateProficiency(int itemId)`: 숙련도 업데이트 (카운터 기반)
- `GetStageFromProficiency(float proficiency)`: 단계 계산
- `ApplyStatBoosts(Item item, ProficiencyStage stage)`: 능력치 적용 (단계 도달 시에만)
- `OnStageReached(int itemId, ProficiencyStage stage)`: 단계 도달 이벤트

**중요 사항**:
- **총기 개조 기능은 특정 값 기준으로만 변경됩니다**: 각 단계(20%, 50%, 75%, 100%) 도달 시에만 능력치가 상승합니다. 단계 도달 전에는 변경되지 않습니다.
- 예: 숙련도가 0%에서 19%까지 증가해도 Beginner 단계(20%)에 도달하기 전까지는 능력치가 변경되지 않음

**예상 작업 시간**: 6시간

---

### Phase 2: UI 시스템 구현

#### 2.1 선택 UI 기본 구조

**파일**: `UI/ProficiencySelectionUI.cs` (신규)

**작업 내용**:
- Unity UI Canvas 생성
- 선택 화면 기본 레이아웃
- 버튼 및 설명 텍스트
- 시간 정지 기능

**UI 구성 요소**:
- 배경 패널 (반투명)
- 제목 텍스트
- 현재 단계 표시
- 선택지 버튼 2개 (또는 마스터 단계의 경우 여러 개)
- 설명 패널

**예상 작업 시간**: 4시간

---

#### 2.2 선택지 표시 및 처리

**파일**: `UI/ProficiencySelectionUI.cs` (확장)

**작업 내용**:
- 선택지 1: 능력치 극대화 표시 및 선택 처리
- 선택지 2: 특별한 능력 목록 표시 (마스터 단계)
- 선택 완료 시 데이터 저장 및 적용
- ESC 키, 닫기 버튼 처리

**예상 작업 시간**: 4시간

---

#### 2.3 총기 테두리 색상 변경

**파일**: `Systems/WeaponBorderColorSystem.cs` (신규)

**작업 내용**:
- 총기 아이템 UI 요소 찾기
- 테두리 색상 변경 로직
- 단계별 색상 적용
- 무지개색 그라데이션 구현

**색상 정의**:
- Beginner: `Color.green`
- Expert: `new Color(0.5f, 0f, 0.5f)` (보라색)
- Pro: `Color.red`
- Master: 그라데이션 (무지개색)

**예상 작업 시간**: 3시간

---

### Phase 3: 특별한 능력 구현

#### 3.1 버프 등록 시스템

**파일**: `Buffs/ProficiencyBuffRegistration.cs` (신규)

**작업 내용**:
- Ducky SDK의 `BuffsContract` 사용
- 모든 특별한 능력을 버프로 등록
- 버프 ID 관리

**예상 작업 시간**: 2시간

---

#### 3.2 기본 특별한 능력 구현 (1~10번)

**파일**: `Buffs/ProficiencyBuffs.cs` (신규)

**작업 내용**:
- 급소 전문가
- 은밀하게
- 누구보다 빠르게
- 조준 이동 전문가
- 일심동탄
- 저격수
- 블랙홀
- 더블탭
- 조준 전문가
- 타격 전문가

**각 버프별 구현**:
- `Buff` 클래스 상속
- `OnUpdate` 또는 적절한 메서드 오버라이드
- 효과 적용 로직

**예상 작업 시간**: 10시간 (각 1시간)

---

#### 3.3 고급 특별한 능력 구현 (11~20번)

**파일**: `Buffs/ProficiencyBuffs.cs` (확장)

**작업 내용**:
- 타격 애호가
- 모잠비크 드릴
- 머리 애호가
- 머리 전문가
- 지향사격 전문가
- 지향사격 애호가
- 총알 애호가
- 총기 전문가
- 총기 애호가
- 새로운 시작

**예상 작업 시간**: 10시간 (각 1시간)

---

#### 3.4 버프 적용/해제 시스템

**파일**: `Systems/ProficiencyBuffManager.cs` (신규)

**작업 내용**:
- 총기 장착 시 선택한 버프 적용
- 총기 해제 시 버프 제거
- 버프 상태 관리

**예상 작업 시간**: 3시간

---

### Phase 4: 통합 및 테스트

#### 4.1 시스템 통합

**파일**: `ModBehaviour.cs` (수정)

**작업 내용**:
- 모든 시스템 초기화 순서 조정
- 이벤트 구독 관리
- 에러 처리 강화

**예상 작업 시간**: 2시간

---

#### 4.2 테스트 및 디버깅

**작업 내용**:
- 각 단계별 테스트
- UI 동작 테스트
- 버프 효과 테스트
- 데이터 저장/로드 테스트
- 성능 테스트

**예상 작업 시간**: 6시간

---

#### 4.3 문서화 및 정리

**작업 내용**:
- 코드 주석 추가
- 사용자 가이드 작성
- 개발 문서 정리

**예상 작업 시간**: 2시간

---

## 전체 개발 일정

| Phase | 작업 내용 | 예상 시간 | 우선순위 |
|-------|----------|----------|---------|
| Phase 1 | 기본 숙련도 시스템 | 12시간 | 높음 |
| Phase 2 | UI 시스템 | 11시간 | 높음 |
| Phase 3 | 특별한 능력 | 25시간 | 중간 |
| Phase 4 | 통합 및 테스트 | 10시간 | 높음 |
| **총계** | | **58시간** | |

**예상 개발 기간**: 약 7~8일 (하루 8시간 기준)

---

## 개발 우선순위

### 최소 구현 (MVP)
1. ✅ Phase 1: 기본 숙련도 시스템
2. ✅ Phase 2.1, 2.2: 선택 UI 기본 구조 및 처리
3. ✅ Phase 3.1: 버프 등록 시스템
4. ✅ Phase 3.2: 기본 특별한 능력 5개만 구현
5. ✅ Phase 4: 통합 및 테스트

**예상 시간**: 약 30시간

### 완전 구현
- 위 MVP + 나머지 모든 기능

---

## 기술 스택 및 의존성

### 필수
- Ducky SDK 0.1.5+
- Lib.Harmony 2.4.1+
- Unity (게임 엔진)

### 사용할 게임 API
- `ItemAgent_Gun`: 총기 내구도 정보
- `Item`: 아이템 스탯 관리
- `CharacterMainControl`: 플레이어 제어
- `BuffsContract`: 버프 등록 및 관리
- `Health.OnHurt`, `Health.OnDead`: 데미지 이벤트

---

## 리스크 및 대응 방안

### 리스크 1: 숙련도 카운터 추적의 정확성
**문제**: 이벤트 기반 추적만으로는 누락 가능성
**대응**: 
- `Health.OnDead` 이벤트 구독 (릴리즈 모드: 적 킬 시 즉시 감지)
- `Health.OnHurt` 이벤트 구독 (디버그 모드: 헤드샷 공격 성공 시 즉시 감지)
- `ItemAgent_Gun.OnMainCharacterShootEvent` 이벤트 구독 (최대 내구도 저장용)
- Update 루프에서 0.1초마다 주기적 체크 (백업, 최대 내구도 저장용)
- 두 가지 방법을 병행하여 누락 방지

### 리스크 2: UI 표시 타이밍
**문제**: 게임 중 UI 표시가 방해가 될 수 있음
**대응**: 설정으로 시간 정지 여부 선택 가능하게 구현

### 리스크 3: 버프 성능
**문제**: 많은 버프가 동시에 적용되면 성능 저하
**대응**: 버프 효과를 최적화하고 불필요한 업데이트 제거

### 리스크 4: 데이터 호환성
**문제**: 기존 데이터와의 호환성 문제
**대응**: 마이그레이션 로직 추가 또는 기존 데이터 초기화 옵션 제공

---

## 다음 단계

1. **Phase 1 시작**: 데이터 구조 설계부터 시작
2. **프로토타입**: 기본 숙련도 계산만 먼저 구현하여 검증
3. **점진적 확장**: 각 Phase를 순차적으로 구현
4. **피드백 수집**: 각 Phase 완료 후 테스트 및 피드백 반영

---

## 참고 자료

- 기존 `PistolProficiencySystem.cs`: 기존 숙련도 시스템 참고
- `DuckBlessingCurse`: 버프 등록 및 적용 예제
- `SniperBalanceMod`: 스탯 수정 예제 (Harmony 없이 구현)
- `files/ItemAgent_Gun.cs`: 총기 내구도 관련 코드
- `HarmonyFreeImplementation.md`: Harmony 없는 구현 가이드
- `ItemAgent_Gun.OnMainCharacterShootEvent`: 총기 발사 이벤트 (정적 이벤트)

