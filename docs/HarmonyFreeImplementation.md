# Harmony 없는 내구도 추적 구현 가이드

## 개요

GunMaster는 Harmony 패치를 사용하지 않고 게임의 내장 이벤트 시스템을 활용하여 내구도를 추적합니다. 이는 게임 업데이트에 더 안정적이고 유지보수가 쉽습니다.

## 구현 방법

### 1. 이벤트 기반 즉시 감지

`ItemAgent_Gun` 클래스에는 플레이어가 총기를 발사할 때 발생하는 정적 이벤트가 있습니다:

```csharp
public static event Action<ItemAgent_Gun> OnMainCharacterShootEvent;
```

이 이벤트를 구독하면 총기 발사 시점을 즉시 감지할 수 있습니다.

### 2. 주기적 체크 (백업)

이벤트만으로는 모든 경우를 커버하지 못할 수 있으므로, Update 루프에서 주기적으로 장착된 총기의 내구도를 체크합니다.

## 구현 예시

### WeaponDurabilityTracker.cs

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using Duckov;
using ItemStatsSystem;

namespace GunMaster.Systems
{
    /// <summary>
    /// 총기 내구도 추적 시스템 (Harmony 없이)
    /// 이벤트 구독과 주기적 체크를 통해 내구도 변경을 감지합니다.
    /// </summary>
    public class WeaponDurabilityTracker : MonoBehaviour
    {
        private static WeaponDurabilityTracker? _instance;
        public static WeaponDurabilityTracker Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("GunMaster_DurabilityTracker");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _instance = go.AddComponent<WeaponDurabilityTracker>();
                }
                return _instance;
            }
        }
        
        // 총기별 최대 내구도 저장
        private Dictionary<int, float> _maxDurabilities = new Dictionary<int, float>();
        
        // 총기별 이전 내구도 저장 (변경 감지용)
        private Dictionary<int, float> _previousDurabilities = new Dictionary<int, float>();
        
        // 총기별 초기 내구도 저장 (최대 내구도 기준)
        private Dictionary<int, float> _initialDurabilities = new Dictionary<int, float>();
        
        // 내구도 변경 이벤트
        public event Action<int, float, float> OnDurabilityChanged; 
        // itemId, oldDurability, newDurability
        
        // 체크 주기 (초)
        private const float CHECK_INTERVAL = 0.1f; // 0.1초마다 체크
        private float _checkTimer = 0f;
        
        private void Awake()
        {
            // ItemAgent_Gun.OnMainCharacterShootEvent 구독
            ItemAgent_Gun.OnMainCharacterShootEvent += OnGunShoot;
        }
        
        private void OnDestroy()
        {
            ItemAgent_Gun.OnMainCharacterShootEvent -= OnGunShoot;
        }
        
        /// <summary>
        /// 총기 발사 이벤트 핸들러 (즉시 체크)
        /// </summary>
        private void OnGunShoot(ItemAgent_Gun gunAgent)
        {
            if (gunAgent == null || gunAgent.Item == null)
                return;
            
            int itemId = gunAgent.Item.TypeID;
            CheckDurabilityChange(itemId, gunAgent);
        }
        
        /// <summary>
        /// Update에서 주기적으로 체크 (백업)
        /// </summary>
        private void Update()
        {
            _checkTimer += Time.deltaTime;
            if (_checkTimer >= CHECK_INTERVAL)
            {
                _checkTimer = 0f;
                CheckAllEquippedGuns();
            }
        }
        
        /// <summary>
        /// 장착된 모든 총기 체크
        /// </summary>
        private void CheckAllEquippedGuns()
        {
            var player = CharacterMainControl.Main;
            if (player == null || player.CharacterItem == null)
                return;
            
            var slots = player.CharacterItem.Slots;
            if (slots == null)
                return;
            
            foreach (var slot in slots)
            {
                if (slot?.Content == null)
                    continue;
                
                var item = slot.Content;
                if (!GunHelper.IsGun(item))
                    continue;
                
                var gunAgent = item.GetComponent<ItemAgent_Gun>();
                if (gunAgent != null)
                {
                    CheckDurabilityChange(item.TypeID, gunAgent);
                }
            }
        }
        
        /// <summary>
        /// 내구도 변경 체크
        /// </summary>
        private void CheckDurabilityChange(int itemId, ItemAgent_Gun gunAgent)
        {
            float currentDurability = gunAgent.Durability;
            float maxDurability = gunAgent.MaxDurability;
            
            // 최대 내구도 저장 (최초 1회)
            if (!_maxDurabilities.ContainsKey(itemId))
            {
                _maxDurabilities[itemId] = maxDurability;
                _initialDurabilities[itemId] = maxDurability; // 초기 내구도 = 최대 내구도
                _previousDurabilities[itemId] = maxDurability;
                return;
            }
            
            // 이전 내구도와 비교
            float previousDurability = _previousDurabilities.GetValueOrDefault(itemId, maxDurability);
            
            if (Mathf.Abs(currentDurability - previousDurability) > 0.001f) // 변경 감지
            {
                OnDurabilityChanged?.Invoke(itemId, previousDurability, currentDurability);
                _previousDurabilities[itemId] = currentDurability;
            }
        }
        
        /// <summary>
        /// 최대 내구도 가져오기
        /// </summary>
        public float GetMaxDurability(int itemId)
        {
            return _maxDurabilities.GetValueOrDefault(itemId, 100f);
        }
        
        /// <summary>
        /// 사용된 내구도 계산
        /// </summary>
        public float GetDurabilityUsed(int itemId)
        {
            float maxDurability = GetMaxDurability(itemId);
            float initialDurability = _initialDurabilities.GetValueOrDefault(itemId, maxDurability);
            float currentDurability = GetCurrentDurability(itemId);
            
            return Mathf.Max(0f, initialDurability - currentDurability);
        }
        
        /// <summary>
        /// 현재 내구도 가져오기
        /// </summary>
        private float GetCurrentDurability(int itemId)
        {
            var player = CharacterMainControl.Main;
            if (player == null || player.CharacterItem == null)
                return _previousDurabilities.GetValueOrDefault(itemId, 0f);
            
            var slots = player.CharacterItem.Slots;
            if (slots == null)
                return _previousDurabilities.GetValueOrDefault(itemId, 0f);
            
            foreach (var slot in slots)
            {
                if (slot?.Content == null)
                    continue;
                
                if (slot.Content.TypeID == itemId)
                {
                    var gunAgent = slot.Content.GetComponent<ItemAgent_Gun>();
                    if (gunAgent != null)
                    {
                        return gunAgent.Durability;
                    }
                }
            }
            
            return _previousDurabilities.GetValueOrDefault(itemId, 0f);
        }
        
        /// <summary>
        /// 숙련도 계산
        /// </summary>
        public float CalculateProficiency(int itemId)
        {
            float maxDurability = GetMaxDurability(itemId);
            float durabilityUsed = GetDurabilityUsed(itemId);
            
            if (maxDurability <= 0) return 0f;
            
            return Mathf.Clamp01(durabilityUsed / maxDurability);
        }
        
        /// <summary>
        /// 총기 장착 시 초기화
        /// </summary>
        public void OnGunEquipped(int itemId, ItemAgent_Gun gunAgent)
        {
            if (gunAgent == null)
                return;
            
            float maxDurability = gunAgent.MaxDurability;
            float currentDurability = gunAgent.Durability;
            
            // 최대 내구도 저장
            _maxDurabilities[itemId] = maxDurability;
            _initialDurabilities[itemId] = maxDurability;
            _previousDurabilities[itemId] = currentDurability;
        }
    }
}
```

## 장점

### 1. 안정성
- Harmony 패치 없이 게임의 공개 API만 사용
- 게임 업데이트 시 깨질 가능성 낮음
- 내부 구현 변경에 영향받지 않음

### 2. 성능
- 이벤트 기반 즉시 감지로 지연 최소화
- 주기적 체크는 0.1초 간격으로 최적화
- 장착되지 않은 총기는 체크하지 않음

### 3. 유지보수
- 코드가 단순하고 이해하기 쉬움
- 디버깅이 쉬움
- 다른 모드와의 호환성 문제 없음

## 주의사항

### 1. 이벤트 구독 해제
- `OnDestroy`에서 반드시 이벤트 구독 해제
- 메모리 누수 방지

### 2. 초기화 타이밍
- `ItemAgent_Gun.OnMainCharacterShootEvent`는 정적 이벤트이므로 언제든 구독 가능
- 하지만 게임이 완전히 로드된 후 구독하는 것이 안전

### 3. 주기적 체크 최적화
- 체크 주기는 0.1초로 설정 (너무 짧으면 성능 저하)
- 장착된 총기만 체크하여 불필요한 연산 방지

## 대안 방법 (참고)

만약 이벤트가 작동하지 않는 경우를 대비한 대안:

### 1. 아이템 변경 감지
```csharp
// CharacterMainControl.OnHoldAgentChanged 이벤트 구독
// 총기 장착 시 최대 내구도 저장
```

### 2. 더 자주 체크
```csharp
// Update에서 매 프레임 체크 (성능 고려 필요)
```

### 3. 코루틴 사용
```csharp
// StartCoroutine을 사용한 주기적 체크
```

## 테스트 방법

1. **이벤트 감지 테스트**
   - 총기 발사 시 로그 출력
   - 내구도 변경 즉시 감지 확인

2. **주기적 체크 테스트**
   - 이벤트를 일시적으로 비활성화
   - 주기적 체크만으로도 정상 작동 확인

3. **정확도 테스트**
   - 실제 내구도 감소량과 추적된 감소량 비교
   - 숙련도 계산 정확도 확인

## 결론

Harmony 없이도 충분히 정확하고 안정적으로 내구도를 추적할 수 있습니다. 이벤트 기반 즉시 감지와 주기적 체크를 병행하여 누락 없이 작동합니다.

