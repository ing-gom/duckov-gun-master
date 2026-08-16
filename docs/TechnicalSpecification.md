# 총기 숙련도 시스템 기술 명세서 (GunMaster)

## 시스템 아키텍처

### 전체 구조

```
GunMaster/
├── ModBehaviour.cs (메인 진입점)
├── Systems/
│   ├── WeaponProficiencySystem.cs (숙련도 계산 및 관리)
│   ├── WeaponProficiencyDataManager.cs (데이터 저장/로드)
│   ├── WeaponDurabilityTracker.cs (내구도 추적 - Harmony 없이)
│   ├── ProficiencyBuffManager.cs (버프 관리)
│   └── WeaponBorderColorSystem.cs (UI 색상 변경)
├── UI/
│   └── ProficiencySelectionUI.cs (선택 UI)
├── Buffs/
│   ├── ProficiencyBuffRegistration.cs (버프 등록)
│   └── ProficiencyBuffs.cs (버프 구현)
└── Helpers/
    └── GunHelper.cs (총기 감지 헬퍼 - 모든 총기 타입 지원)
        - IsGun(Item): 모든 총기 타입 확인
        - IsGun(int): 아이템 ID로 총기 확인
        - GetGunType(Item): 총기 타입 반환 (PST, SMG, AR, SR, etc.)
```

---

## 데이터 구조

### WeaponProficiencyData

```csharp
[Serializable]
public class WeaponProficiencyData
{
    public int itemId;                          // 총기 아이템 ID
    public float proficiency;                  // 숙련도 (0.0 ~ 1.0)
    public ProficiencyStage currentStage;      // 현재 단계
    public float maxDurability;                // 최대 내구도 (초기값)
    public Dictionary<int, float> statBoosts;  // 능력치 상승 (statHash -> percent)
    public Dictionary<ProficiencyStage, string> selectedAbilities; // 선택한 능력
    public NewStartData? newStart;              // 새로운 시작 데이터
}

public enum ProficiencyStage
{
    None = 0,      // 아직 단계 미도달
    Beginner = 1,  // 0~20%
    Expert = 2,    // 20~50%
    Pro = 3,       // 50~75%
    Master = 4     // 75~100%
}

[Serializable]
public class NewStartData
{
    public bool selected;                      // 새로운 시작 선택 여부
    public string preservedStat;              // 유지된 능력치 이름
    public int resetCount;                     // 리셋 횟수
}
```

### 저장 파일 형식 (JSON)

```json
{
  "version": "1.0",
  "weapons": [
    {
      "itemId": 12345,
      "proficiency": 0.75,
      "currentStage": 3,
      "maxDurability": 100.0,
      "statBoosts": {
        "ADSTime": 0.03,
        "RecoilHMin": 0.01,
        "RecoilHMax": 0.01,
        "RecoilVMin": 0.01,
        "RecoilVMax": 0.01,
        "AdsWalkSpeedMultiplier": 0.01,
        "ReloadTime": 0.03,
        "ScatterFactor": 0.01,
        "Damage": 0.005
      },
      "selectedAbilities": {
        "Beginner": "statBoost",
        "Expert": "specialAbility_1",
        "Pro": "statBoost",
        "Master": "specialAbility_15"
      },
      "newStart": {
        "selected": false,
        "preservedStat": null,
        "resetCount": 0
      }
    }
  ]
}
```

---

## 핵심 시스템 구현

### 1. 내구도 추적 시스템 (Harmony 없이)

#### WeaponDurabilityTracker.cs

**핵심**: Harmony 패치 없이 이벤트 구독과 주기적 체크를 통해 내구도 변경을 감지합니다.

```csharp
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
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<WeaponDurabilityTracker>();
            }
            return _instance;
        }
    }
    
    // 총기별 최대 내구도 저장
    private Dictionary<int, float> _maxDurabilities = new();
    
    // 총기별 이전 내구도 저장 (변경 감지용)
    private Dictionary<int, float> _previousDurabilities = new();
    
    // 총기별 초기 내구도 저장 (최대 내구도 기준)
    private Dictionary<int, float> _initialDurabilities = new();
    
    // 내구도 변경 이벤트
    public event Action<int, float, float> OnDurabilityChanged; // itemId, oldDurability, newDurability
    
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
    
    // 총기 발사 이벤트 핸들러 (즉시 체크)
    private void OnGunShoot(ItemAgent_Gun gunAgent)
    {
        if (gunAgent == null || gunAgent.Item == null)
            return;
        
        int itemId = gunAgent.Item.TypeID;
        CheckDurabilityChange(itemId, gunAgent);
    }
    
    // Update에서 주기적으로 체크 (백업)
    private void Update()
    {
        _checkTimer += Time.deltaTime;
        if (_checkTimer >= CHECK_INTERVAL)
        {
            _checkTimer = 0f;
            CheckAllEquippedGuns();
        }
    }
    
    // 장착된 모든 총기 체크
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
    
    // 내구도 변경 체크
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
    
    // 최대 내구도 가져오기
    public float GetMaxDurability(int itemId)
    {
        return _maxDurabilities.GetValueOrDefault(itemId, 100f);
    }
    
    // 사용된 내구도 계산
    public float GetDurabilityUsed(int itemId)
    {
        float maxDurability = GetMaxDurability(itemId);
        float initialDurability = _initialDurabilities.GetValueOrDefault(itemId, maxDurability);
        float currentDurability = GetCurrentDurability(itemId);
        
        return Mathf.Max(0f, initialDurability - currentDurability);
    }
    
    // 현재 내구도 가져오기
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
    
    // 숙련도 계산
    public float CalculateProficiency(int itemId)
    {
        float maxDurability = GetMaxDurability(itemId);
        float durabilityUsed = GetDurabilityUsed(itemId);
        
        if (maxDurability <= 0) return 0f;
        
        return Mathf.Clamp01(durabilityUsed / maxDurability);
    }
    
    // 총기 장착 시 초기화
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
```

**장점**:
- Harmony 패치 불필요 (게임 업데이트에 더 안정적)
- 이벤트 기반 즉시 감지 + 주기적 체크로 누락 방지
- 기존 게임 이벤트 활용 (`ItemAgent_Gun.OnMainCharacterShootEvent`)

---

### 2. 숙련도 시스템

#### WeaponProficiencySystem.cs (주요 메서드)

```csharp
public class WeaponProficiencySystem
{
    private WeaponDurabilityTracker _durabilityTracker;
    private WeaponProficiencyDataManager _dataManager;
    
    // 숙련도 업데이트
    public void UpdateProficiency(int itemId)
    {
        float proficiency = _durabilityTracker.CalculateProficiency(itemId);
        var data = _dataManager.GetWeaponData(itemId);
        
        if (data == null)
        {
            // 새 데이터 생성
            data = new WeaponProficiencyData
            {
                itemId = itemId,
                proficiency = proficiency,
                currentStage = GetStageFromProficiency(proficiency),
                maxDurability = _durabilityTracker.GetMaxDurability(itemId)
            };
            _dataManager.SaveWeaponData(data);
        }
        else
        {
            // 기존 데이터 업데이트
            data.proficiency = proficiency;
            ProficiencyStage newStage = GetStageFromProficiency(proficiency);
            
            // 단계 변경 감지
            if (newStage != data.currentStage && newStage > data.currentStage)
            {
                OnStageReached(itemId, newStage);
                data.currentStage = newStage;
            }
            
            _dataManager.SaveWeaponData(data);
        }
    }
    
    // 단계별 능력치 상승 적용
    public void ApplyStatBoosts(Item item, ProficiencyStage stage)
    {
        int itemId = item.TypeID;
        var data = _dataManager.GetWeaponData(itemId);
        
        if (data == null || data.statBoosts == null)
            return;
        
        // 각 단계 도달 시 능력치 상승
        foreach (var statBoost in data.statBoosts)
        {
            int statHash = statBoost.Key;
            float boostPercent = statBoost.Value;
            
            // 능력치 적용 (기존 로직 재사용)
            ApplyStatModifier(item, statHash, boostPercent);
        }
    }
    
    // 단계 도달 이벤트
    private void OnStageReached(int itemId, ProficiencyStage stage)
    {
        // UI 표시 요청
        ProficiencySelectionUI.Instance?.ShowSelectionUI(itemId, stage);
    }
}
```

---

### 3. UI 시스템

#### ProficiencySelectionUI.cs (주요 구조)

```csharp
public class ProficiencySelectionUI : MonoBehaviour
{
    private static ProficiencySelectionUI _instance;
    public static ProficiencySelectionUI Instance => _instance;
    
    private GameObject _canvas;
    private bool _isPaused = false;
    
    // UI 표시
    public void ShowSelectionUI(int itemId, ProficiencyStage stage)
    {
        if (_canvas == null)
        {
            CreateUI();
        }
        
        // 시간 정지
        if (ShouldPauseTime())
        {
            Time.timeScale = 0f;
            _isPaused = true;
        }
        
        // UI 활성화
        _canvas.SetActive(true);
        
        // 선택지 표시
        DisplayChoices(itemId, stage);
    }
    
    // 선택지 표시
    private void DisplayChoices(int itemId, ProficiencyStage stage)
    {
        // 선택지 1: 능력치 극대화
        // 선택지 2: 특별한 능력 선택
        
        if (stage == ProficiencyStage.Master)
        {
            // 마스터 단계: 10~20개 특별한 능력 중 선택
            DisplayMasterAbilities(itemId);
        }
        else
        {
            // 다른 단계: 해당 단계에 맞는 특별한 능력 선택
            DisplayStageAbilities(itemId, stage);
        }
    }
    
    // 선택 처리
    public void OnChoiceSelected(int itemId, ProficiencyStage stage, string choice)
    {
        var system = WeaponProficiencySystem.Instance;
        system.ApplyChoice(itemId, stage, choice);
        
        // UI 닫기
        CloseUI();
    }
    
    // UI 닫기
    private void CloseUI()
    {
        if (_isPaused)
        {
            Time.timeScale = 1f;
            _isPaused = false;
        }
        
        _canvas.SetActive(false);
    }
}
```

---

### 4. 버프 시스템

#### ProficiencyBuffRegistration.cs

```csharp
public class ProficiencyBuffRegistration
{
    private static bool _isRegistered = false;
    
    public static void RegisterAllBuffs()
    {
        if (_isRegistered) return;
        
        var contract = BuffsContract.Instance;
        if (contract == null) return;
        
        contract.EnsureBuffIdRegion();
        
        // 모든 특별한 능력 버프 등록
        RegisterBuff<CriticalPointExpertBuff>("급소 전문가");
        RegisterBuff<StealthyBuff>("은밀하게");
        RegisterBuff<FastReloadBuff>("누구보다 빠르게");
        // ... 나머지 버프들
        
        _isRegistered = true;
    }
    
    private static int RegisterBuff<T>(string name) where T : Buff
    {
        return BuffsContract.Instance.RegisterBuff<T>(buff =>
        {
            buff.DisplayName = name;
            // 버프 설정
        });
    }
}
```

#### 버프 예시: 급소 전문가

```csharp
public class CriticalPointExpertBuff : Buff
{
    public override void OnUpdate()
    {
        // 크리 확률 +1% (헤드샷이 아니어도 치명타 데미지)
        // DamageInfo 생성 시 critRate 조정
    }
}
```

#### 버프 예시: 더블탭

```csharp
public class DoubleTapBuff : Buff
{
    private Dictionary<int, int> _hitCounts = new(); // enemyId -> hitCount
    
    public override void OnHurt(Health health, DamageInfo damageInfo)
    {
        int enemyId = health.GetInstanceID();
        
        if (!_hitCounts.ContainsKey(enemyId))
        {
            _hitCounts[enemyId] = 0;
        }
        
        _hitCounts[enemyId]++;
        
        // 첫 발: +20%, 두 번째: +50%
        if (_hitCounts[enemyId] == 1)
        {
            damageInfo.damageValue *= 1.2f;
        }
        else if (_hitCounts[enemyId] == 2)
        {
            damageInfo.damageValue *= 1.5f;
            _hitCounts[enemyId] = 0; // 리셋
        }
    }
}
```

---

### 5. 총기 테두리 색상 변경

#### WeaponBorderColorSystem.cs

```csharp
public class WeaponBorderColorSystem
{
    // 총기 아이템 UI 요소 찾기
    private GameObject FindWeaponUIElement(Item item)
    {
        // ItemHoveringUI 또는 다른 UI 시스템 사용
        // 총기 아이템의 UI 요소 반환
    }
    
    // 테두리 색상 변경
    public void UpdateBorderColor(Item item, ProficiencyStage stage)
    {
        var uiElement = FindWeaponUIElement(item);
        if (uiElement == null) return;
        
        Color borderColor = GetStageColor(stage);
        
        // UI 요소의 테두리 색상 변경
        // Image 컴포넌트 또는 다른 방법 사용
    }
    
    // 단계별 색상
    private Color GetStageColor(ProficiencyStage stage)
    {
        return stage switch
        {
            ProficiencyStage.Beginner => Color.green,
            ProficiencyStage.Expert => new Color(0.5f, 0f, 0.5f), // 보라색
            ProficiencyStage.Pro => Color.red,
            ProficiencyStage.Master => GetRainbowColor(), // 무지개색
            _ => Color.white
        };
    }
    
    // 무지개색 그라데이션
    private Color GetRainbowColor()
    {
        float time = Time.time % 1f;
        return Color.HSVToRGB(time, 1f, 1f);
    }
}
```

---

## 이벤트 흐름

### 숙련도 업데이트 흐름 (Harmony 없이)

```
1. 총기 발사
   ↓
2. ItemAgent_Gun.OnMainCharacterShootEvent 발생 (게임 내장 이벤트)
   ↓
3. WeaponDurabilityTracker.OnGunShoot (이벤트 구독)
   ↓
4. WeaponDurabilityTracker.CheckDurabilityChange (내구도 변경 감지)
   ↓
5. WeaponDurabilityTracker.OnDurabilityChanged 이벤트 발생
   ↓
6. WeaponProficiencySystem.UpdateProficiency
   ↓
7. 숙련도 계산 및 단계 확인
   ↓
8. 단계 변경 시 → ProficiencySelectionUI.ShowSelectionUI
   ↓
9. 사용자 선택
   ↓
10. WeaponProficiencySystem.ApplyChoice
   ↓
11. 능력치 적용 또는 버프 적용
   ↓
12. WeaponBorderColorSystem.UpdateBorderColor
```

**백업 메커니즘**: Update 루프에서 0.1초마다 장착된 총기의 내구도를 체크하여 이벤트를 놓친 경우를 대비합니다.

---

## 성능 최적화

### 1. 내구도 추적 최적화
- 이벤트 기반 즉시 감지 (발사 시)
- 주기적 체크는 0.1초 간격으로 최적화
- 캐싱을 통한 중복 계산 방지
- 장착되지 않은 총기는 체크하지 않음

### 2. UI 최적화
- UI는 필요할 때만 생성
- 오브젝트 풀링 사용 고려

### 3. 데이터 저장 최적화
- 비동기 저장 사용
- 변경사항이 있을 때만 저장

### 4. 버프 최적화
- 불필요한 업데이트 제거
- 이벤트 기반 처리

---

## 에러 처리

### 1. 데이터 로드 실패
- 기본값으로 초기화
- 로그 기록

### 2. UI 표시 실패
- 조용히 실패 (게임 플레이 방해 최소화)
- 로그 기록

### 3. 버프 적용 실패
- 버프 없이 계속 진행
- 로그 기록

---

## 테스트 시나리오

### 1. 기본 숙련도 증가
- 총기 발사 → 내구도 감소 → 숙련도 증가 확인

### 2. 단계 변경
- 20%, 50%, 75%, 100% 도달 시 UI 표시 확인

### 3. 선택 처리
- 능력치 극대화 선택 → 능력치 상승 확인
- 특별한 능력 선택 → 버프 적용 확인

### 4. 데이터 저장/로드
- 게임 종료 후 재시작 → 데이터 유지 확인

### 5. 버프 효과
- 각 버프의 효과 정확히 작동하는지 확인

---

## 확장 가능성

### 1. 모든 총기 타입 지원
- `PistolHelper`를 `WeaponHelper`로 확장
- 총기 타입별 설정 가능

### 2. 추가 특별한 능력
- 버프 시스템에 새로운 버프 추가만 하면 됨

### 3. 시각적 효과
- 버프 발동 시 파티클 효과 추가
- 총기 모델 변경 (선택사항)

### 4. 통계 시스템
- 총기별 사용 통계 표시
- 숙련도 히스토리 그래프

---

## Helper 클래스

### GunHelper.cs

```csharp
namespace GunMaster.Helpers
{
    /// <summary>
    /// 총기 감지 헬퍼 클래스 (모든 총기 타입 지원)
    /// </summary>
    public static class GunHelper
    {
        // 총기 타입 태그 목록
        private static readonly string[] GunTypeTags = new string[]
        {
            "GunType_PST",  // 권총
            "GunType_SMG",  // 기관단총
            "GunType_AR",   // 돌격소총
            "GunType_SR",   // 저격총
            "GunType_SNP",  // 스나이퍼
            "GunType_SG",   // 산탄총
            "GunType_LMG",  // 경기관총
            "GunType_DMR"   // 지정사수소총
        };
        
        /// <summary>
        /// 아이템이 총기인지 확인
        /// </summary>
        public static bool IsGun(Item? item)
        {
            if (item == null)
                return false;
            
            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(item.TypeID);
                if (metaData.id <= 0)
                    return false;
                
                var tags = metaData.tags;
                if (tags == null)
                    return false;
                
                // 총기 타입 태그 확인
                foreach (var tag in tags)
                {
                    if (tag != null && Array.Exists(GunTypeTags, t => t == tag.name))
                    {
                        return true;
                    }
                }
                
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }
        
        /// <summary>
        /// 무기 아이템 ID가 총기인지 확인
        /// </summary>
        public static bool IsGun(int weaponItemId)
        {
            if (weaponItemId <= 0)
                return false;
            
            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(weaponItemId);
                if (metaData.id <= 0)
                    return false;
                
                var tags = metaData.tags;
                if (tags == null)
                    return false;
                
                foreach (var tag in tags)
                {
                    if (tag != null && Array.Exists(GunTypeTags, t => t == tag.name))
                    {
                        return true;
                    }
                }
                
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }
        
        /// <summary>
        /// 총기 타입 가져오기
        /// </summary>
        public static string? GetGunType(Item? item)
        {
            if (item == null)
                return null;
            
            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(item.TypeID);
                if (metaData.id <= 0 || metaData.tags == null)
                    return null;
                
                foreach (var tag in metaData.tags)
                {
                    if (tag != null && Array.Exists(GunTypeTags, t => t == tag.name))
                    {
                        return tag.name.Replace("GunType_", "");
                    }
                }
                
                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
```

---

## 참고 자료

- 기존 `PistolProficiencySystem.cs`: 기존 숙련도 시스템 참고
- `DuckBlessingCurse`: 버프 등록 및 적용 예제
- `SniperBalanceMod`: 스탯 수정 예제 (Harmony 없이 구현)
- `files/ItemAgent_Gun.cs`: 총기 내구도 관련 코드
- `HarmonyFreeImplementation.md`: Harmony 없는 구현 가이드
- `ItemAgent_Gun.OnMainCharacterShootEvent`: 총기 발사 이벤트 (정적 이벤트)

