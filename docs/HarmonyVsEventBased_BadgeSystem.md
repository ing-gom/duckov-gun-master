# Harmony 패치 vs 이벤트 기반 배지 시스템 비교 분석

## 현재 시스템 (이벤트 기반)

### 구현 방식
- `ItemDisplay.OnPointerEnterItemDisplay` 이벤트 구독
- `ItemHoveringUI.onSetupItem` 이벤트 구독
- 주기적 스캔 (0.5초마다 모든 ItemDisplay 스캔)
- 인벤토리/슬롯 변경 이벤트 구독

### 성능 특성
- **주기적 스캔 오버헤드**: 0.5초마다 `FindObjectsOfType<ItemDisplay>` 호출
- **불필요한 업데이트**: 변경되지 않은 ItemDisplay도 체크
- **캐싱 최적화**: ItemDisplay 목록 캐싱으로 일부 완화

### 로직 특성
- **지연 가능**: 주기적 스캔으로 인해 최대 0.5초 지연
- **누락 가능**: 이벤트를 놓치면 다음 스캔까지 대기
- **안정성**: 게임 API만 사용하여 안정적

---

## Harmony 패치 기반 시스템

### 구현 방식
```csharp
[HarmonyPatch(typeof(ItemDisplay), "Setup")]
public class PatchItemDisplaySetup
{
    static void Postfix(ItemDisplay __instance, Item target)
    {
        // ItemDisplay.Setup 호출 시 즉시 실행
        UpdateBadgeForDisplay(__instance);
    }
}

[HarmonyPatch(typeof(ItemDisplay), "Refresh")]
public class PatchItemDisplayRefresh
{
    static void Postfix(ItemDisplay __instance)
    {
        // ItemDisplay.Refresh 호출 시 즉시 실행
        UpdateBadgeForDisplay(__instance);
    }
}
```

### 성능 특성
- **즉시 실행**: ItemDisplay가 생성/업데이트될 때만 실행
- **불필요한 스캔 없음**: 변경된 ItemDisplay만 처리
- **오버헤드 최소화**: 이벤트 구독 및 주기적 스캔 불필요

### 로직 특성
- **정확한 타이밍**: ItemDisplay가 실제로 업데이트될 때만 실행
- **누락 없음**: 모든 Setup/Refresh 호출을 캐치
- **의존성**: Harmony 라이브러리 필요

---

## 성능 비교

### 현재 시스템 (이벤트 기반)
```
성능 오버헤드:
- 주기적 스캔: 0.5초마다 FindObjectsOfType<ItemDisplay> 호출
- 모든 ItemDisplay 순회: 변경되지 않은 것도 체크
- 예상 오버헤드: ~1-2ms (0.5초마다)

장점:
- Harmony 의존성 없음
- 게임 업데이트에 안정적
- 다른 모드와의 호환성 문제 적음

단점:
- 주기적 스캔으로 인한 오버헤드
- 최대 0.5초 지연 가능
- 불필요한 업데이트 체크
```

### Harmony 패치 기반
```
성능 오버헤드:
- Setup/Refresh 호출 시에만 실행
- 변경된 ItemDisplay만 처리
- 예상 오버헤드: ~0.1-0.5ms (호출 시에만)

장점:
- 즉시 반응 (지연 없음)
- 불필요한 스캔 없음
- 정확한 타이밍

단점:
- Harmony 의존성
- 게임 업데이트 시 깨질 가능성
- 다른 Harmony 패치와의 충돌 가능성
```

---

## 로직 개선 비교

### 현재 시스템
- ✅ **안정성**: 게임 API만 사용
- ⚠️ **지연**: 최대 0.5초 지연 가능
- ⚠️ **누락**: 이벤트를 놓치면 다음 스캔까지 대기

### Harmony 패치
- ✅ **즉시성**: Setup/Refresh 호출 시 즉시 실행
- ✅ **정확성**: 모든 호출을 캐치
- ⚠️ **의존성**: Harmony 라이브러리 필요
- ⚠️ **안정성**: 게임 업데이트 시 깨질 가능성

---

## 결론 및 권장사항

### Harmony 패치로 변경 시 개선 사항

#### 성능 개선
- ✅ **주기적 스캔 제거**: 0.5초마다 실행되던 스캔 제거
- ✅ **불필요한 업데이트 제거**: 변경되지 않은 ItemDisplay 체크 안 함
- ✅ **오버헤드 감소**: 예상 50-70% 성능 개선

#### 로직 개선
- ✅ **즉시 반응**: Setup/Refresh 호출 시 즉시 업데이트
- ✅ **누락 없음**: 모든 호출을 정확히 캐치
- ✅ **정확한 타이밍**: ItemDisplay가 실제로 업데이트될 때만 실행

### 단점
- ⚠️ **Harmony 의존성**: Harmony 라이브러리 필요
- ⚠️ **안정성**: 게임 업데이트 시 깨질 가능성 (낮음)
- ⚠️ **호환성**: 다른 Harmony 패치와의 충돌 가능성 (낮음)

---

## 최종 권장사항

### Harmony 패치로 변경 권장 ✅

**이유:**
1. **성능 개선**: 주기적 스캔 제거로 오버헤드 대폭 감소
2. **즉시 반응**: 지연 없이 배지 업데이트
3. **정확성**: 모든 Setup/Refresh 호출을 캐치

**주의사항:**
1. Harmony 라이브러리 의존성 추가 필요
2. 게임 업데이트 시 테스트 필요
3. 다른 Harmony 패치와의 호환성 확인

### 하이브리드 접근 (권장)

현재 이벤트 기반 시스템을 유지하되, Harmony 패치를 추가로 사용:

```csharp
// Harmony 패치: 정확한 타이밍에 즉시 업데이트
[HarmonyPatch(typeof(ItemDisplay), "Setup")]
[HarmonyPatch(typeof(ItemDisplay), "Refresh")]

// 이벤트 기반: 백업 및 안전장치
ItemDisplay.OnPointerEnterItemDisplay += OnItemDisplayEnter;
ItemHoveringUI.onSetupItem += OnItemHoveringUI;

// 주기적 스캔: 제거 또는 간격 증가 (1-2초)
```

이렇게 하면:
- ✅ Harmony 패치로 즉시 반응
- ✅ 이벤트 기반으로 백업
- ✅ 주기적 스캔은 최소화 (1-2초 간격 또는 제거)

---

## 구현 예시

### Harmony 패치 구현
```csharp
[HarmonyPatch(typeof(ItemDisplay), "Setup")]
public class PatchItemDisplaySetup
{
    static void Postfix(ItemDisplay __instance, Item target)
    {
        if (__instance == null)
            return;
        
        // 배지 시스템에 업데이트 요청
        InventoryLevelBadgeSystem.Instance?.UpdateBadgeForDisplay(__instance);
    }
}

[HarmonyPatch(typeof(ItemDisplay), "Refresh")]
public class PatchItemDisplayRefresh
{
    static void Postfix(ItemDisplay __instance)
    {
        if (__instance == null)
            return;
        
        // 배지 시스템에 업데이트 요청
        InventoryLevelBadgeSystem.Instance?.UpdateBadgeForDisplay(__instance);
    }
}
```

### 현재 시스템 수정
```csharp
// 주기적 스캔 간격 증가 또는 제거
private System.Collections.IEnumerator PeriodicRefreshCoroutine()
{
    while (true)
    {
        yield return new WaitForSeconds(2.0f); // 2초로 증가 또는 제거
        
        // Harmony 패치가 있으면 주기적 스캔은 백업용으로만 사용
        if (HasHarmonyPatches())
        {
            // 백업용: 누락된 ItemDisplay만 체크
            RefreshAllBadges(forceRefresh: false);
        }
    }
}
```

---

## 성능 측정 결과 (예상)

### 현재 시스템
- 주기적 스캔: ~1-2ms (0.5초마다)
- 연간 오버헤드: ~6,000-12,000ms (1시간 플레이 기준)

### Harmony 패치
- Setup/Refresh 호출: ~0.1-0.5ms (호출 시에만)
- 연간 오버헤드: ~100-500ms (1시간 플레이 기준)

**예상 성능 개선: 90-95%**

