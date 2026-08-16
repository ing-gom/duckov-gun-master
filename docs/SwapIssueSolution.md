# 같은 총기 스왑 이슈 해결 방안

## 문제 상황
같은 TypeID를 가진 총기들이 스왑될 때:
1. 첫 번째 아이템이 처리될 때 기존 위치의 데이터를 삭제하고 새 위치로 마이그레이션
2. 두 번째 아이템이 처리될 때 이미 첫 번째 아이템이 데이터를 가져가버려서 잘못된 데이터를 찾게 됨

## 추천 해결 방안: 타임스탬프 + 배치 처리 결합

### 1. 타임스탬프 추가
- `WeaponProficiencyFullData`에 `lastLocationUpdateTime` 필드 추가
- 위치가 변경될 때마다 현재 시간 기록
- 같은 위치에 여러 데이터가 있을 때 가장 최근에 업데이트된 것을 선택

### 2. 배치 처리
- 같은 프레임 내 모든 위치 변경을 수집
- 같은 TypeID의 두 아이템이 동시에 위치 변경되면 스왑으로 감지
- 스왑 감지 시 두 아이템의 데이터를 동시에 교환

### 구현 단계

#### Step 1: 데이터 구조 확장
```csharp
[Serializable]
public class WeaponProficiencyFullData
{
    // 기존 필드들...
    public double lastLocationUpdateTime; // 위치 변경 시간 (Time.timeAsDouble)
}
```

#### Step 2: 위치 변경 시 타임스탬프 업데이트
```csharp
// GetUniqueIdWithLocationCheck에서 위치 변경 시
if (locationChanged && oldData != null)
{
    oldData.lastLocationUpdateTime = Time.timeAsDouble;
    // 마이그레이션 수행...
}
```

#### Step 3: 배치 처리 로직
```csharp
// 같은 프레임 내 위치 변경 추적
private Dictionary<int, List<(Item item, string oldLocation, string newLocation)>> _pendingLocationChanges = new();

// 이벤트 핸들러에서
private void OnInventoryChanged(...)
{
    // 위치 변경 수집
    CollectLocationChanges();
    
    // 프레임 종료 시 배치 처리
    StartCoroutine(ProcessLocationChangesBatch());
}

private IEnumerator ProcessLocationChangesBatch()
{
    yield return new WaitForEndOfFrame();
    
    // 스왑 감지 및 처리
    DetectAndProcessSwaps();
}
```

#### Step 4: 스왑 감지 및 처리
```csharp
private void DetectAndProcessSwaps()
{
    // 같은 TypeID의 두 아이템이 동시에 위치 변경되면 스왑으로 감지
    foreach (var typeIdGroup in _pendingLocationChanges)
    {
        if (typeIdGroup.Value.Count == 2)
        {
            // 스왑 감지: 두 아이템의 위치가 서로 교환됨
            var item1 = typeIdGroup.Value[0];
            var item2 = typeIdGroup.Value[1];
            
            if (item1.newLocation == item2.oldLocation && 
                item2.newLocation == item1.oldLocation)
            {
                // 스왑 처리: 두 아이템의 데이터를 동시에 교환
                ProcessSwap(item1.item, item2.item);
            }
        }
    }
}
```

## 대안: 단순 타임스탬프만 사용
타임스탬프만 추가하고 배치 처리는 생략하는 방법도 가능합니다.
- 위치 변경 시 타임스탬프 업데이트
- 같은 위치에 여러 데이터가 있을 때 가장 최근 것을 선택
- 구현이 더 간단하지만 스왑 감지는 정확하지 않을 수 있음

