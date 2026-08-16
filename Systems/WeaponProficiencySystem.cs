using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Duckov;
using Duckov.Utilities;
using Duckov.UI;
using Duckov.Economy;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;
using GunMaster.Settings;
using GunMaster.Patches;
using SodaCraft.Localizations;

namespace GunMaster.Systems
{
    /// <summary>
    /// 총기 숙련도 시스템 (경험치 시스템 기반)
    /// 경험치를 획득하여 숙련도를 증가시키고, 숙련도가 증가할 때마다 랜덤 능력치를 상승시킵니다.
    /// </summary>
    public class WeaponProficiencySystem
    {
           private static HealthBar _cachedLocalBar;

        /// <summary>
        /// 초기화 비용: 레벨에 비례한 포인트당 비용
        /// 1레벨: 100원, 100레벨: 500원 (선형 증가)
        /// </summary>
        private const int RESET_COST_MIN = 100; // 1레벨 기준 포인트당 비용
        private const int RESET_COST_MAX = 500; // 100레벨 기준 포인트당 비용
        
        private static WeaponProficiencySystem? _instance;
        public static WeaponProficiencySystem Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new WeaponProficiencySystem();
                }
                return _instance;
            }
        }

        private WeaponProficiencyDataManager _dataManager;
        private bool _isSubscribed = false;
        
        // 적별 피해 추적 (최대 10 XP/적) - 호환성 유지용
        private Dictionary<int, Dictionary<int, int>> _enemyDamageCount = new Dictionary<int, Dictionary<int, int>>();
        // itemId -> enemyId -> damageCount
        
        // 적별 헤드샷 경험치 획득 시간 추적 (중복 경험치 방지)
        // enemyId -> 마지막 헤드샷 경험치 획득 시간
        private Dictionary<int, float> _enemyHeadshotXPTime = new Dictionary<int, float>();
        private const float HEADSHOT_XP_COOLDOWN = 0.15f; // 0.15초 쿨다운 (샷건 등 다발 무기 대응)
        
        // 스왑 감지를 위한 위치 변경 추적 (같은 프레임 내 위치 변경)
        // 키: Item 객체, 값: (이전 위치, 현재 위치, 변경 시간)
        private Dictionary<Item, (string oldLocation, string newLocation, float changeTime)> _pendingLocationChanges = 
            new Dictionary<Item, (string, string, float)>();
        private readonly object _locationChangeLock = new object();
        private const float SWAP_DETECTION_TIME_WINDOW = 0.1f; // 0.1초 내 위치 교환 시 스왑으로 감지
        
        // 소수점 경험치 누적 시스템 (배율이 1 미만일 때 소수점 경험치를 누적)
        // 키: itemId, 값: 누적된 소수점 경험치
        private Dictionary<int, float> _fractionalXPAccumulator = new Dictionary<int, float>();
        
        // Rocket 타입 범위 피해 추적 (여러 적에게 동시 피해 시 보너스 경험치)
        // 키: weaponItemId, 값: (피해를 입힌 적 ID 리스트, 마지막 피해 시간, 코루틴, 무기 아이템)
        private Dictionary<int, (List<int> enemyIds, float lastHitTime, Coroutine? coroutine, Item? weapon)> _rocketMultiHitTracker = 
            new Dictionary<int, (List<int>, float, Coroutine?, Item?)>();
        private const float ROCKET_MULTI_HIT_TIME_WINDOW = 0.15f; // 0.15초 내 여러 적에게 피해를 입혔으면 범위 피해로 간주
        private const int ROCKET_MAX_HITS = 4; // 최대 4개 적까지 경험치 계산
        
        // 일반 총기 동시 피해 추적 (여러 적에게 동시 피해 시 각 적마다 기본 경험치 지급, 보너스 없음)
        // 키: weaponItemId, 값: (피해를 입힌 적 ID 리스트, 마지막 피해 시간, 코루틴, 무기 아이템, 무기 타입)
        private Dictionary<int, (List<int> enemyIds, float lastHitTime, Coroutine? coroutine, Item? weapon, string? weaponType)> _gunMultiHitTracker = 
            new Dictionary<int, (List<int>, float, Coroutine?, Item?, string?)>();
        private const float GUN_MULTI_HIT_TIME_WINDOW = 0.15f; // 0.15초 내 여러 적에게 피해를 입혔으면 동시 피해로 간주

        private WeaponProficiencySystem()
        {
            _dataManager = WeaponProficiencyDataManager.Instance;
        }

        /// <summary>
        /// 시스템 초기화 및 이벤트 구독
        /// </summary>
        public void Initialize()
        {
            if (_isSubscribed)
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] WeaponProficiencySystem: 이미 구독되어 있음");
#endif
                return;
            }

            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] WeaponProficiencySystem: 이벤트 구독 시작");
#endif
                
                // Health.OnHurt 이벤트 구독 (피해, 헤드샷 감지)
                Health.OnHurt += OnEnemyHurt;
                
                // Health.OnDead 이벤트 구독 (처치 감지)
                Health.OnDead += OnEnemyKilled;
                
                // 아이템이 표시될 때 저장된 강화 수치 복원
                ItemHoveringUI.onSetupItem += OnItemHoveringUI;
                
                // 인벤토리/슬롯 변경 이벤트 구독 (위치 변경 감지) - 리플렉션 사용
                SubscribeToItemChangeEvents();

                // 인벤토리 레벨 배지 시스템 초기화
                InventoryLevelBadgeSystem.Instance.Initialize();

           

                _isSubscribed = true;

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] WeaponProficiencySystem 초기화 완료 - 모든 이벤트 구독됨");
                UnityEngine.Debug.Log("[GunMaster]   - Health.OnHurt 구독됨");
                UnityEngine.Debug.Log("[GunMaster]   - Health.OnDead 구독됨");
                UnityEngine.Debug.Log("[GunMaster]   - ItemHoveringUI.onSetupItem 구독됨");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] WeaponProficiencySystem 초기화 오류: {ex}");
                UnityEngine.Debug.LogError($"[GunMaster] 스택 트레이스: {ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 로드된 데이터를 아이템에 적용
        /// </summary>
        public void ApplyLoadedDataToItems()
        {
            try
            {
                // 플레이어 인벤토리의 모든 아이템 확인
                var player = CharacterMainControl.Main;
                if (player == null || player.CharacterItem == null || player.CharacterItem.Inventory == null)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] OnSceneInitialize: 플레이어를 찾을 수 없습니다. 나중에 다시 시도합니다.");
#endif
                    // 플레이어가 아직 로드되지 않았을 수 있으므로, 약간 지연 후 다시 시도
                    // 코루틴을 실행할 MonoBehaviour가 필요하므로 ModBehaviour에서 처리하도록 함
                    return;
                }
                
                // 플레이어 인벤토리와 슬롯의 아이템만 로드
                // Container에 있는 아이템은 실제로 사용될 때 (인벤토리로 옮겨지거나 호버링될 때)
                // OnItemHoveringUI나 인벤토리 변경 이벤트를 통해 자동으로 로드됨
                int restoredCount = 0;
                var restoredWeapons = new List<int>();
                var processedItems = new HashSet<Item>();
                
                try
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ApplyLoadedDataToItems: 플레이어 인벤토리 및 슬롯 아이템 로드 시작");
#endif
                    
                    // 1. 플레이어 인벤토리의 아이템
                    if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                    {
                        foreach (var item in player.CharacterItem.Inventory.Content)
                        {
                            if (item == null || !GunHelper.IsWeapon(item) || processedItems.Contains(item))
                                continue;
                            
                            processedItems.Add(item);
                            
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ApplyLoadedDataToItems: 인벤토리 아이템 발견 - itemId={item.TypeID}");
#endif
                            
                            RestoreWeaponStats(item);
                            restoredCount++;
                            if (!restoredWeapons.Contains(item.TypeID))
                            {
                                restoredWeapons.Add(item.TypeID);
                            }
                        }
                    }
                    
                    // 2. 플레이어 슬롯의 아이템
                    if (player.CharacterItem.Slots != null)
                    {
                        foreach (var slot in player.CharacterItem.Slots)
                        {
                            if (slot?.Content == null)
                                continue;
                            
                            var item = slot.Content;
                            if (!GunHelper.IsWeapon(item) || processedItems.Contains(item))
                                continue;
                            
                            processedItems.Add(item);
                            
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ApplyLoadedDataToItems: 슬롯 아이템 발견 - itemId={item.TypeID}");
#endif
                            
                            RestoreWeaponStats(item);
                            restoredCount++;
                            if (!restoredWeapons.Contains(item.TypeID))
                            {
                                restoredWeapons.Add(item.TypeID);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyLoadedDataToItems: 아이템 로드 중 오류 (무시됨): {ex.Message}");
#endif
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ApplyLoadedDataToItems: 플레이어 인벤토리 및 슬롯 아이템 로드 완료 - 총기 개수: {restoredCount}개, 총기 ID: {string.Join(", ", restoredWeapons)}");
#endif
                
                // 복원 후 현재 표시 중인 아이템이면 UI 업데이트
                try
                {
                    if (ItemHoveringUI.Instance != null && ItemHoveringUI.Shown && ItemHoveringUI.DisplayingItemID > 0)
                    {
                        int displayedItemId = ItemHoveringUI.DisplayingItemID;
                        if (restoredWeapons.Contains(displayedItemId))
                        {
                            // 플레이어 인벤토리나 슬롯에서 아이템 찾기
                            Item? displayedItem = null;
                            
                            // 슬롯에서 찾기
                            if (player.CharacterItem.Slots != null)
                            {
                                foreach (var slot in player.CharacterItem.Slots)
                                {
                                    if (slot?.Content != null && slot.Content.TypeID == displayedItemId)
                                    {
                                        displayedItem = slot.Content;
                                        break;
                                    }
                                }
                            }
                            
                            // 인벤토리에서 찾기
                            if (displayedItem == null && player.CharacterItem.Inventory != null)
                            {
                                foreach (var item in player.CharacterItem.Inventory.Content)
                                {
                                    if (item != null && item.TypeID == displayedItemId)
                                    {
                                        displayedItem = item;
                                        break;
                                    }
                                }
                            }
                            
                            if (displayedItem != null)
                            {
                                var uiDisplay = WeaponProficiencyUIDisplay.Instance;
                                if (uiDisplay != null)
                                {
                                    // 약간 지연 후 UI 업데이트 (UI가 완전히 로드될 때까지 대기)
                                    // ModBehaviour를 통해 코루틴 실행
                                    var modBehaviour = UnityEngine.Object.FindObjectOfType<GunMaster.ModBehaviour>();
                                    if (modBehaviour != null)
                                    {
                                        modBehaviour.StartCoroutine(DelayedUIUpdate(ItemHoveringUI.Instance, displayedItem, 0.5f));
                                    }
                                    else
                                    {
                                        // ModBehaviour를 찾을 수 없으면 즉시 업데이트
                                        uiDisplay.RefreshItemDisplay(ItemHoveringUI.Instance, displayedItem);
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception uiEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyLoadedDataToItems: UI 업데이트 오류 (무시됨): {uiEx.Message}");
#endif
                }

                // Item.variables에 데이터를 저장하므로 바이너리 파일 기반 동기화는 더 이상 필요 없음
                // 데이터는 Item.variables에서 직접 로드되므로 별도의 동기화 과정이 불필요
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ApplyLoadedDataToItems] Item.variables 기반 저장 사용 중 - 바이너리 파일 동기화 스킵");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ApplyLoadedDataToItems 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 지연된 UI 업데이트 코루틴
        /// </summary>
        private static IEnumerator DelayedUIUpdate(ItemHoveringUI uiInstance, Item item, float delay)
        {
            yield return new WaitForSeconds(delay);
            
            try
            {
                var uiDisplay = WeaponProficiencyUIDisplay.Instance;
                if (uiDisplay != null && uiInstance != null && item != null)
                {
                    uiDisplay.RefreshItemDisplay(uiInstance, item);
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] DelayedUIUpdate 오류 (무시됨): {ex.Message}");
#endif
            }
        }
        
        // 이미 복원된 아이템 추적 (중복 복원 방지)
        // 키: Item.GetHashCode(), 값: 복원 시간
        private Dictionary<int, float> _restoredItems = new Dictionary<int, float>();
        private const float RESTORE_COOLDOWN = 5.0f; // 5초 쿨다운 (프레임드랍 방지)
        
        /// <summary>
        /// ItemHoveringUI에 아이템이 설정될 때 호출
        /// 아이템이 표시될 때 저장된 강화 수치를 복원 (중복 복원 방지)
        /// </summary>
        private void OnItemHoveringUI(ItemHoveringUI uiInstance, Item item)
        {
            if (item == null)
                return;
            
            try
            {
                // 무기인지 확인 (총기 또는 근접 무기)
                if (!GunHelper.IsWeapon(item))
                    return;
                
                // 이미 복원된 아이템인지 확인 (Item 객체의 해시코드 사용)
                int itemHash = item.GetHashCode();
                float currentTime = Time.time;
                
                if (_restoredItems.TryGetValue(itemHash, out float lastRestoreTime))
                {
                    // 쿨다운 시간이 지나지 않았으면 스킵 (프레임드랍 방지)
                    if (currentTime - lastRestoreTime < RESTORE_COOLDOWN)
                    {
                        return;
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] OnItemHoveringUI: 아이템 호버 시 스탯 복원 시작 - 아이템 ID: {item.TypeID}");
#endif
                
                // 저장된 강화 수치 복원
                RestoreWeaponStats(item);
                
                // 복원 완료 표시 (시간 기록)
                _restoredItems[itemHash] = currentTime;
                
                // UI 업데이트 (복원된 데이터를 UI에 반영)
                try
                {
                    var uiDisplay = WeaponProficiencyUIDisplay.Instance;
                    if (uiDisplay != null && uiInstance != null)
                    {
                        uiDisplay.RefreshItemDisplay(uiInstance, item);
                    }
                }
                catch (Exception uiEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] OnItemHoveringUI: UI 업데이트 오류 (무시됨): {uiEx.Message}");
#endif
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] OnItemHoveringUI 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 특정 총기의 저장된 강화 수치 복원
        /// </summary>
        private void RestoreWeaponStats(Item item)
        {
            if (item == null)
                return;
            
            try
            {
                int itemId = item.TypeID;
                string currentLocation = GunMaster.Helpers.ItemLocationHelper.GetItemLocation(item);
                int itemAddress = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item);
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: 시작 - itemId={itemId}, itemAddress={itemAddress}, currentLocation={currentLocation}");
#endif
                
                // Item.variables에서 데이터 로드 (모든 데이터는 Item.variables에 저장됨)
                var fullData = _dataManager.GetRuntimeProficiencyData(item);
                
#if DEBUG
                if (fullData != null)
                {
                    int statBoostsCount = fullData.statBoosts?.Count ?? 0;
                    UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: Item.variables에서 데이터 로드 - itemId={itemId}, 레벨={fullData.proficiencyCount}, 경험치={fullData.currentXP}, statBoosts={statBoostsCount}개");
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: Item.variables에 데이터 없음 - itemId={itemId}, 새로 생성");
                }
#endif
                
                // 데이터가 없으면 새로 생성
                if (fullData == null)
                {
                    fullData = new WeaponProficiencyFullData
                    {
                        itemId = itemId,
                        uniqueId = $"{itemId}_{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item)}_{currentLocation}",
                        currentXP = 0,
                        maxXP = int.MaxValue,
                        proficiencyCount = 0,
                        maxProficiencyCount = 100,
                        proficiency = 0f,
                        lastLocationUpdateTime = Time.timeAsDouble
                    };
                    
                    // 런타임 데이터로 저장
                    _dataManager.SaveRuntimeProficiencyData(item, fullData);
                    return; // 새로 생성된 데이터는 복원할 것이 없음
                }
                
                // randomBoosts와 investedBoosts 복원 (Item.variables에서 로드된 데이터 사용)
                // ItemVariablesHelper.LoadProficiencyData에서 이미 로드했지만, 없으면 statBoosts에서 복원
                if (fullData.randomBoosts == null || fullData.randomBoosts.Count == 0)
                {
                    fullData.randomBoosts = new Dictionary<int, float>();
                }
                if (fullData.investedBoosts == null || fullData.investedBoosts.Count == 0)
                {
                    fullData.investedBoosts = new Dictionary<int, float>();
                }
                
                // statBoosts가 있지만 randomBoosts와 investedBoosts가 비어있으면 분리
                if (fullData.statBoosts != null && fullData.statBoosts.Count > 0)
                {
                    // investedStatPoints에 있는 것은 investedBoosts, 나머지는 randomBoosts
                    if (fullData.investedStatPoints != null && fullData.investedStatPoints.Count > 0)
                    {
                        foreach (var kvp in fullData.statBoosts)
                        {
                            int statHash = kvp.Key;
                            float totalBoost = kvp.Value;
                            
                            if (fullData.investedStatPoints.ContainsKey(statHash))
                            {
                                // investedStatPoints에 있으면 investedBoosts에 추가
                                if (!fullData.investedBoosts.ContainsKey(statHash))
                                {
                                    fullData.investedBoosts[statHash] = totalBoost;
                                }
                            }
                            else
                            {
                                // 없으면 randomBoosts에 추가
                                if (!fullData.randomBoosts.ContainsKey(statHash))
                                {
                                    fullData.randomBoosts[statHash] = totalBoost;
                                }
                            }
                        }
                    }
                    else
                    {
                        // investedStatPoints가 없으면 모두 randomBoosts로 간주
                        foreach (var kvp in fullData.statBoosts)
                        {
                            if (!fullData.randomBoosts.ContainsKey(kvp.Key))
                            {
                                fullData.randomBoosts[kvp.Key] = kvp.Value;
                            }
                        }
                    }
                }
                
                // statBoosts 복원 (statBoostsList에서)
                if (fullData.statBoosts == null || fullData.statBoosts.Count == 0)
                {
                    if (fullData.statBoostsList != null && fullData.statBoostsList.Count > 0)
                    {
                        fullData.statBoosts = new Dictionary<int, float>();
                        foreach (var entry in fullData.statBoostsList)
                        {
                            if (entry != null)
                                fullData.statBoosts[entry.statHash] = entry.value;
                        }
                    }
                    else if (fullData.randomBoosts.Count > 0 || fullData.investedBoosts.Count > 0)
                    {
                        // randomBoosts와 investedBoosts에서 statBoosts 복원
                        fullData.statBoosts = new Dictionary<int, float>();
                        foreach (var kvp in fullData.randomBoosts)
                        {
                            fullData.statBoosts[kvp.Key] = kvp.Value;
                        }
                        foreach (var kvp in fullData.investedBoosts)
                        {
                            if (fullData.statBoosts.ContainsKey(kvp.Key))
                                fullData.statBoosts[kvp.Key] += kvp.Value;
                            else
                                fullData.statBoosts[kvp.Key] = kvp.Value;
                        }
                    }
                }
                
                // originalStats 복원
                if (fullData.originalStats == null || fullData.originalStats.Count == 0)
                {
                    if (fullData.originalStatsList != null && fullData.originalStatsList.Count > 0)
                    {
                        fullData.originalStats = new Dictionary<int, float>();
                        foreach (var entry in fullData.originalStatsList)
                        {
                            if (entry != null)
                                fullData.originalStats[entry.statHash] = entry.value;
                        }
                    }
                }
                
                // 강화 수치가 없으면 복원 스킵
                if (fullData.statBoosts == null || fullData.statBoosts.Count == 0)
                {
                    if (fullData.statBoostsList != null && fullData.statBoostsList.Count > 0)
                    {
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: statBoosts가 비어있지만 statBoostsList에 {fullData.statBoostsList.Count}개 데이터가 있습니다. 복원 시도...");
#endif
                        // statBoostsList에서 Dictionary 복원
                        fullData.statBoosts = new Dictionary<int, float>();
                        foreach (var entry in fullData.statBoostsList)
                        {
                            if (entry != null)
                                fullData.statBoosts[entry.statHash] = entry.value;
                        }
                        
                        // originalStats도 복원
                        if (fullData.originalStats == null || fullData.originalStats.Count == 0)
                        {
                            if (fullData.originalStatsList != null && fullData.originalStatsList.Count > 0)
                            {
                                fullData.originalStats = new Dictionary<int, float>();
                                foreach (var entry in fullData.originalStatsList)
                                {
                                    if (entry != null)
                                        fullData.originalStats[entry.statHash] = entry.value;
                                }
                            }
                        }
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: 복원 완료 - statBoosts={fullData.statBoosts.Count}개, originalStats={fullData.originalStats?.Count ?? 0}개");
#endif
                    }
                    else
                    {
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: 강화 수치가 없어 복원 스킵 - itemId={itemId}");
#endif
                        return;
                    }
                }
                
                // 제외된 스탯을 저장된 데이터에서 제거 (이동 속도 배율, 조준 이동 배율, 치명타율 등)
                // 단, 근접 무기 전용 스탯(CritRate, ArmorPiercing)은 제외하지 않음
                bool isMeleeWeapon = GunHelper.IsMeleeWeapon(item);
                var meleeStats = isMeleeWeapon ? StatBoostSystem.GetMeleeWeaponStats() : null;
                
                bool hasExcludedStats = false;
                var statsToRemove = new List<int>();
                foreach (var statBoost in fullData.statBoosts)
                {
                    int statHash = statBoost.Key;
                    
                    // 근접 무기 전용 스탯인지 확인
                    bool isMeleeStat = meleeStats != null && meleeStats.Contains(statHash);
                    
                    // ExcludedStats에 포함되어 있지만, 근접 무기 전용 스탯이면 제거하지 않음
                    if (StatBoostSystem.ExcludedStats.Contains(statHash) && !isMeleeStat)
                    {
                        statsToRemove.Add(statHash);
                        hasExcludedStats = true;
#if DEBUG
                        string statName = StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                        UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: 제외된 스탯 '{statName}' (해시: {statHash})를 저장된 데이터에서 제거");
#endif
                    }
                }
                
                // 제외된 스탯을 저장된 데이터에서 제거
                if (hasExcludedStats)
                {
                    foreach (int statHash in statsToRemove)
                    {
                        fullData.statBoosts.Remove(statHash);
                    }
                    // 데이터 저장 (제외된 스탯 제거 반영) - 런타임 데이터로 저장
                    _dataManager.SaveRuntimeProficiencyData(item, fullData);
                }
                
                // 먼저 원본 스탯 값들을 복원 (originalStats에서)
                // 컬렉션 수정 오류 방지를 위해 복사본 사용
                Dictionary<int, float>? originalStatsCopy = null;
                if (fullData.originalStats != null && fullData.originalStats.Count > 0)
                {
                    originalStatsCopy = new Dictionary<int, float>(fullData.originalStats);
                }
                
                if (originalStatsCopy != null && originalStatsCopy.Count > 0)
                {
                    foreach (var originalStat in originalStatsCopy)
                    {
                        int statHash = originalStat.Key;
                        float originalValue = originalStat.Value;
                        
                        var stat = item.GetStat(statHash);
                        if (stat != null)
                        {
                            // 원본 값 복원 (강화 전 값으로 되돌림)
                            stat.BaseValue = originalValue;
                            
                            // 원본 값 저장 (런타임 데이터에 저장)
                            if (fullData.originalStats == null)
                                fullData.originalStats = new Dictionary<int, float>();
                            fullData.originalStats[statHash] = originalValue;
                            _dataManager.SaveRuntimeProficiencyData(item, fullData);
                            
#if DEBUG
                            string statName = StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                            UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: 원본 값 복원 - {statName} (해시:{statHash}) = {originalValue:F2}");
#endif
                        }
                    }
                }
                
                // 저장된 모든 강화 수치 적용
                // 컬렉션 수정 오류 방지를 위해 복사본 사용
                Dictionary<int, float>? statBoostsCopy = null;
                if (fullData.statBoosts != null && fullData.statBoosts.Count > 0)
                {
                    statBoostsCopy = new Dictionary<int, float>(fullData.statBoosts);
                }
                
                var restoredStats = new List<string>();
                if (statBoostsCopy != null)
                {
                    foreach (var statBoost in statBoostsCopy)
                    {
                        int statHash = statBoost.Key;
                        float totalBoostAmount = statBoost.Value;
                        
                        // 원본 값이 저장되어 있지 않으면 fullData에서 확인
                        bool hasOriginalStat = (originalStatsCopy != null && originalStatsCopy.ContainsKey(statHash)) ||
                                               (fullData.originalStats != null && fullData.originalStats.ContainsKey(statHash));
                        if (!hasOriginalStat)
                        {
                            // 저장된 데이터의 originalStats에서 찾기 (복사본 사용)
                            if (originalStatsCopy != null && originalStatsCopy.ContainsKey(statHash))
                            {
                                float originalValue = originalStatsCopy[statHash];
                                
                                // 런타임 데이터에 원본 값 저장
                                if (fullData.originalStats == null)
                                    fullData.originalStats = new Dictionary<int, float>();
                                fullData.originalStats[statHash] = originalValue;
                                
                                // 원본 값으로 복원
                                var stat = item.GetStat(statHash);
                                if (stat != null)
                                {
                                    stat.BaseValue = originalValue;
                                }
                            }
                            else
                            {
                                // 저장된 원본 값도 없으면 현재 값을 원본으로 저장 (경고)
                                var stat = item.GetStat(statHash);
                                if (stat != null)
                                {
                                    // 런타임 데이터에 원본 값 저장
                                    if (fullData.originalStats == null)
                                        fullData.originalStats = new Dictionary<int, float>();
                                    fullData.originalStats[statHash] = stat.BaseValue;
#if DEBUG
                                    UnityEngine.Debug.LogWarning($"[GunMaster] RestoreWeaponStats: 원본 값이 없어 현재 값을 원본으로 저장 - statHash={statHash}, 원본={stat.BaseValue:F2} (이미 강화된 값일 수 있음)");
#endif
                                }
                            }
                        }
                        
                        // 강화 수치 적용
                        // 원본 값 가져오기 (originalStatsCopy에서 직접 가져오기)
                        float? originalValueNullable = null;
                        
                        // 먼저 originalStatsCopy에서 가져오기
                        if (originalStatsCopy != null && originalStatsCopy.ContainsKey(statHash))
                        {
                            originalValueNullable = originalStatsCopy[statHash];
                        }
                        // 없으면 fullData의 originalStats에서 가져오기
                        else if (fullData.originalStats != null && fullData.originalStats.ContainsKey(statHash))
                        {
                            originalValueNullable = fullData.originalStats[statHash];
                        }
                        
                        if (originalValueNullable.HasValue)
                        {
                            // ApplyStatModifier에 uniqueId와 originalValue를 명시적으로 전달
                            ApplyStatModifierWithOriginalValue(item, statHash, totalBoostAmount, itemId, fullData.uniqueId, originalValueNullable.Value);
                            
#if DEBUG
                            var stat = item.GetStat(statHash);
                            float currentValue = stat?.BaseValue ?? 0f;
                            string statName = StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                            if (StatBoostSystem.IntegerStats.Contains(statHash))
                            {
                                restoredStats.Add($"{statName}:+{(int)totalBoostAmount} (원본:{(int)originalValueNullable.Value}, 현재:{(int)currentValue})");
                            }
                            else
                            {
                                restoredStats.Add($"{statName}:+{totalBoostAmount:F2}% (원본:{originalValueNullable.Value:F2}, 현재:{currentValue:F2})");
                            }
#endif
                        }
                        else
                        {
#if DEBUG
                            UnityEngine.Debug.LogWarning($"[GunMaster] RestoreWeaponStats: 원본 값이 없어 강화 수치 적용 스킵 - statHash={statHash}, itemId={itemId}");
#endif
                        }
                    }
                }
                
#if DEBUG
                if (restoredStats.Count > 0)
                {
                    UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStats: 총기 {itemId} 스탯 복원 완료 ({restoredStats.Count}개): {string.Join(", ", restoredStats)}");
                }
#endif
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 총기 {itemId}의 강화 수치 복원 완료: {fullData.statBoosts.Count}개 스탯");
#endif
                
                // UI 업데이트 트리거 (현재 표시 중인 아이템이면 즉시 업데이트)
                try
                {
                    if (ItemHoveringUI.Instance != null && ItemHoveringUI.Shown && ItemHoveringUI.DisplayingItemID == itemId)
                    {
                        var uiDisplay = WeaponProficiencyUIDisplay.Instance;
                        if (uiDisplay != null)
                        {
                            uiDisplay.RefreshItemDisplay(ItemHoveringUI.Instance, item);
                        }
                    }
                }
                catch (Exception uiEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] RestoreWeaponStats: UI 업데이트 오류 (무시됨): {uiEx.Message}");
#endif
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] RestoreWeaponStats 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 시스템 정리
        /// </summary>
        public void Cleanup()
        {
            if (!_isSubscribed)
                return;

            try
            {
                Health.OnHurt -= OnEnemyHurt;
                Health.OnDead -= OnEnemyKilled;
                ItemHoveringUI.onSetupItem -= OnItemHoveringUI;

                // 인벤토리 레벨 배지 시스템 정리
                InventoryLevelBadgeSystem.Instance.Dispose();

                _isSubscribed = false;
                _enemyDamageCount.Clear();
                _enemyHeadshotXPTime.Clear();
                _fractionalXPAccumulator.Clear();
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] WeaponProficiencySystem 정리 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 적이 데미지를 받았을 때 호출 (피해, 헤드샷 경험치 획득)
        /// </summary>
        private void OnEnemyHurt(Health health, DamageInfo damageInfo)
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: 이벤트 발생 - health={health != null}, fromCharacter={damageInfo.fromCharacter != null}, weaponItemId={damageInfo.fromWeaponItemID}");
#endif
                
                // 플레이어가 공격한 것인지 확인
                if (damageInfo.fromCharacter == null || !damageInfo.fromCharacter.IsMainCharacter)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: 플레이어 공격 아님 - fromCharacter={damageInfo.fromCharacter != null}, IsMainCharacter={damageInfo.fromCharacter?.IsMainCharacter ?? false}");
#endif
                    return;
                }

                // 무기인지 확인 (총기 또는 근접 무기)
                int weaponItemId = damageInfo.fromWeaponItemID;
                if (weaponItemId <= 0)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: weaponItemId가 유효하지 않음 - weaponItemId={weaponItemId}");
#endif
                    return;
                }

                if (!GunHelper.IsWeapon(weaponItemId))
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: 무기가 아님 (총기 또는 근접 무기 아님) - weaponItemId={weaponItemId}");
#endif
                    return;
                }

#if DEBUG
                bool isMelee = GunHelper.IsMeleeWeapon(weaponItemId);
                UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: {(isMelee ? "근접 무기" : "총기")} 확인됨 - weaponItemId={weaponItemId}");
#endif

                // 근접 무기인지 확인
                bool isMeleeWeapon = GunHelper.IsMeleeWeapon(weaponItemId);
                
                // Rocket 타입인지 확인
                bool isRocketWeapon = GunHelper.IsRocketWeapon(weaponItemId);
                
                // 헤드샷 확인 (critRate >= 0.99f, 총기만 해당)
                bool isHeadshot = damageInfo.critRate >= 0.99f;
                
                // 근접 무기와 Rocket 타입은 일반 공격에도 경험치 획득, 총기는 헤드샷일 때만 경험치 획득
                bool shouldGiveXP = isMeleeWeapon || isRocketWeapon || isHeadshot;
                
                if (shouldGiveXP)
                {
                    int enemyId = health.GetInstanceID();
                    float currentTime = Time.time;
                    
                    // 현재 장착된 무기 확인 (실제로 사용하고 있는 무기)
                    var player = CharacterMainControl.Main;
                    Item? currentWeapon = player?.CurrentHoldItemAgent?.Item;
                    
                    // 현재 장착된 무기가 맞는지 확인 (TypeID 일치, 총기 또는 근접 무기)
                    if (currentWeapon != null && currentWeapon.TypeID == weaponItemId && GunHelper.IsWeapon(currentWeapon))
                    {
                        string? weaponType = GunHelper.GetWeaponType(currentWeapon);
                        
                        if (isMeleeWeapon)
                        {
                            // 근접 무기: 중복 경험치 방지 (같은 적에게 짧은 시간 내에 여러 번 경험치를 주지 않음)
                            if (_enemyHeadshotXPTime.TryGetValue(enemyId, out float lastXPTime))
                            {
                                float timeSinceLastXP = currentTime - lastXPTime;
                                if (timeSinceLastXP < HEADSHOT_XP_COOLDOWN)
                                {
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: 근접 무기 경험치 쿨다운 중 - enemyId={enemyId}, timeSinceLastXP={timeSinceLastXP:F3}초, 쿨다운={HEADSHOT_XP_COOLDOWN}초");
#endif
                                    return; // 쿨다운 중이면 경험치를 주지 않음
                                }
                            }
                            
                            // 근접 무기: 일반 공격 경험치 3 XP (고정값)
                            int xpAmount = 3;
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: 근접 무기 공격 경험치 추가 - weaponItemId={weaponItemId}, weaponType={weaponType}, xpAmount={xpAmount}, enemyId={enemyId}, 현재 장착 무기: {currentWeapon.TypeID}");
#endif
                            
                            // 경험치 보너스를 위한 컨텍스트 설정 (AddExperience 호출 전에 설정)
                            Patches.PlayerProficiencyPatches.SetXPContext(currentWeapon, false, false);
                            
                            AddExperience(currentWeapon, xpAmount);
                            
                            // 경험치를 준 시간 기록
                            _enemyHeadshotXPTime[enemyId] = currentTime;
                        }
                        else if (isRocketWeapon)
                        {
                            // Rocket 타입: 여러 적에게 피해를 입힌 후 종합 경험치 계산 (보너스 포함)
                            // 즉시 경험치를 주지 않고, 추적만 함
                            TrackRocketHit(weaponItemId, enemyId, currentTime, currentWeapon);
                            
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: Rocket 타입 피해 추적 - weaponItemId={weaponItemId}, weaponType={weaponType}, enemyId={enemyId}, 현재 장착 무기: {currentWeapon.TypeID}");
#endif
                            
                            // 경험치를 주지 않으므로 여기서 리턴
                            return;
                        }
                        else
                        {
                            // 일반 총기: 동시 피해 추적 (로켓과 유사하지만 보너스 없음)
                            // 여러 적에게 동시에 피해를 입혔을 때 각 적마다 기본 경험치 지급
                            TrackGunHit(weaponItemId, enemyId, currentTime, currentWeapon, weaponType, isHeadshot);
                            
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] OnEnemyHurt: 일반 총기 피해 추적 - weaponItemId={weaponItemId}, weaponType={weaponType}, enemyId={enemyId}, isHeadshot={isHeadshot}, 현재 장착 무기: {currentWeapon.TypeID}");
#endif
                            
                            // 경험치를 주지 않으므로 여기서 리턴
                            return;
                        }
                    }
#if DEBUG
                    else
                    {
                        UnityEngine.Debug.LogWarning($"[GunMaster] OnEnemyHurt: {(isMeleeWeapon ? "근접 무기 공격" : "헤드샷")}이지만 현재 장착된 무기와 일치하지 않음 - weaponItemId={weaponItemId}, currentWeapon={currentWeapon?.TypeID ?? -1}");
                    }
#endif
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] OnEnemyHurt 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 적이 죽었을 때 호출 (처치 경험치 획득)
        /// </summary>
        private void OnEnemyKilled(Health health, DamageInfo damageInfo)
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] OnEnemyKilled: 이벤트 발생 - health={health != null}, fromCharacter={damageInfo.fromCharacter != null}, weaponItemId={damageInfo.fromWeaponItemID}");
#endif
                
                // 플레이어가 공격한 것인지 확인
                if (damageInfo.fromCharacter == null || !damageInfo.fromCharacter.IsMainCharacter)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnEnemyKilled: 플레이어 공격 아님");
#endif
                    return;
                }

                int weaponItemId = damageInfo.fromWeaponItemID;
                if (weaponItemId <= 0)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnEnemyKilled: weaponItemId가 유효하지 않음 - weaponItemId={weaponItemId}");
#endif
                    return;
                }

                if (!GunHelper.IsWeapon(weaponItemId))
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnEnemyKilled: 무기가 아님 (총기 또는 근접 무기 아님) - weaponItemId={weaponItemId}");
#endif
                    return;
                }

                // 현재 장착된 무기 확인 (실제로 사용하고 있는 무기)
                var player = CharacterMainControl.Main;
                Item? currentWeapon = player?.CurrentHoldItemAgent?.Item;
                
                // 현재 장착된 무기가 맞는지 확인 (TypeID 일치, 총기 또는 근접 무기)
                if (currentWeapon == null || currentWeapon.TypeID != weaponItemId || !GunHelper.IsWeapon(currentWeapon))
                {
#if DEBUG
                    bool isMelee = GunHelper.IsMeleeWeapon(weaponItemId);
                    UnityEngine.Debug.LogWarning($"[GunMaster] OnEnemyKilled: 현재 장착된 {(isMelee ? "근접 무기" : "총기")}와 일치하지 않음 - weaponItemId={weaponItemId}, currentWeapon={currentWeapon?.TypeID ?? -1}");
#endif
                    return;
                }

                // 처치 경험치 (무기 타입별 차등)
                string? weaponType = GunHelper.GetWeaponType(currentWeapon);
                bool isMeleeWeapon = GunHelper.IsMeleeWeapon(currentWeapon);
                bool isRocketWeapon = GunHelper.IsRocketWeapon(currentWeapon);
                int killXP = GetKillXP(weaponType);
                
                // Rocket 타입은 근접무기처럼 처치 경험치 10 XP 고정
                if (isRocketWeapon)
                {
                    killXP = 10;
                }
                
                int totalXP = killXP;
                
                // 헤드샷 킬 확인 (마지막 피해가 헤드샷이었는지 확인)
                // damageInfo에서 critRate를 확인하여 헤드샷 킬인지 판단
                // 근접 무기와 Rocket 타입은 헤드샷 킬 보너스 없음
                bool isHeadshotKill = damageInfo.critRate >= 0.99f;
                
                // 헤드샷 킬인 경우 보너스 경험치 추가 (근접 무기와 Rocket 타입은 제외)
                if (isHeadshotKill && !isMeleeWeapon && !isRocketWeapon)
                {
                    int headshotKillBonus = GetHeadshotKillBonusXP(weaponType);
                    totalXP += headshotKillBonus;
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnEnemyKilled: 헤드샷 킬 보너스 추가 - weaponItemId={weaponItemId}, weaponType={weaponType}, killXP={killXP}, headshotKillBonus={headshotKillBonus}, 총 경험치={totalXP}");
#endif
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] OnEnemyKilled: 처치 경험치 추가 - weaponItemId={weaponItemId}, weaponType={weaponType}, killXP={killXP}, isHeadshotKill={isHeadshotKill}, 총 경험치={totalXP}, 현재 장착 무기: {currentWeapon.TypeID}");
#endif
                
                // 경험치 보너스를 위한 컨텍스트 설정 (AddExperience 호출 전에 설정)
                Patches.PlayerProficiencyPatches.SetXPContext(currentWeapon, isHeadshotKill, true);
                
                AddExperience(currentWeapon, totalXP);

                // 적별 피해 추적 데이터 정리 (더 이상 사용하지 않음, 호환성 유지)
                if (_enemyDamageCount.ContainsKey(weaponItemId))
                {
                    int enemyId = health.GetInstanceID();
                    _enemyDamageCount[weaponItemId].Remove(enemyId);
                }
                
                // 적별 헤드샷 경험치 시간 추적 데이터 정리 (적이 죽으면 제거)
                int enemyIdForCleanup = health.GetInstanceID();
                _enemyHeadshotXPTime.Remove(enemyIdForCleanup);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] OnEnemyKilled 오류: {ex}");
#endif
            }
        }

        #region 총기 타입별 경험치 시스템

        /// <summary>
        /// 총기 타입별 경험치 테이블 (헤드샷, 처치, 헤드샷 킬 보너스)
        /// </summary>
        private static readonly Dictionary<string, (int headshot, int kill, int headshotKillBonus)> GunTypeXPTable = new Dictionary<string, (int, int, int)>
        {
            { "BR", (3, 6, 2) },   // 전투 소총: 중~장거리 특화
            { "AR", (2, 5, 1) },   // 돌격소총: 균형잡힌 성능
            { "SNP", (8, 6, 3) },  // 스나이퍼: 헤드샷 특화 (발당 맞추기 어려움)
            { "SMG", (2, 4, 1) },  // 기관단총: 근거리 특화
            { "SHT", (3, 5, 2) },  // 샷건: 근거리 특화
            { "PST", (2, 10, 2) }, // 권총: 처치 특화
            { "MAG", (8, 6, 3) },  // 매그넘: SNP와 동일한 경험치
            { "Rocket", (8, 6, 3) },  // 로켓: 매그넘과 동일한 경험치
            { "ARR", (3, 6, 2) },  // 활: 조용함 특화
            { "PWS", (2, 5, 1) },  // 소형 에너지 건: 에너지 특화
            { "Melee", (0, 10, 0) } // 근접 무기: 처치 특화 (일반 공격 3 XP, 처치 10 XP, 헤드샷/헤드샷 킬 보너스 없음)
        };

        /// <summary>
        /// 총기 타입별 헤드샷 경험치 반환
        /// </summary>
        private int GetHeadshotXP(string? gunType)
        {
            if (string.IsNullOrEmpty(gunType))
                return 2; // 기본값
            
            if (GunTypeXPTable.TryGetValue(gunType, out var xpData))
            {
                return xpData.headshot;
            }
            
            return 2; // 기본값 (알 수 없는 총기 타입)
        }

        /// <summary>
        /// 총기 타입별 처치 경험치 반환
        /// </summary>
        private int GetKillXP(string? gunType)
        {
            if (string.IsNullOrEmpty(gunType))
                return 5; // 기본값
            
            if (GunTypeXPTable.TryGetValue(gunType, out var xpData))
            {
                return xpData.kill;
            }
            
            return 5; // 기본값 (알 수 없는 총기 타입)
        }

        /// <summary>
        /// 총기 타입별 헤드샷 킬 보너스 경험치 반환
        /// </summary>
        private int GetHeadshotKillBonusXP(string? gunType)
        {
            if (string.IsNullOrEmpty(gunType))
                return 1; // 기본값
            
            if (GunTypeXPTable.TryGetValue(gunType, out var xpData))
            {
                return xpData.headshotKillBonus;
            }
            
            return 1; // 기본값 (알 수 없는 총기 타입)
        }

        /// <summary>
        /// Rocket 타입 피해 추적 (여러 적에게 피해를 입힌 후 종합 경험치 계산)
        /// </summary>
        /// <param name="weaponItemId">무기 아이템 ID</param>
        /// <param name="enemyId">피해를 입은 적의 ID</param>
        /// <param name="currentTime">현재 시간</param>
        /// <param name="weapon">무기 아이템</param>
        private void TrackRocketHit(int weaponItemId, int enemyId, float currentTime, Item weapon)
        {
            try
            {
                // 시간 윈도우 내의 피해 추적
                if (!_rocketMultiHitTracker.TryGetValue(weaponItemId, out var tracker))
                {
                    // 첫 번째 피해: 추적 시작
                    var coroutine = CoroutineHelper.StartCoroutine(RocketXPCalculationCoroutine(weaponItemId, currentTime, weapon));
                    _rocketMultiHitTracker[weaponItemId] = (new List<int> { enemyId }, currentTime, coroutine, weapon);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] Rocket 피해 추적 시작 - weaponItemId={weaponItemId}, enemyId={enemyId}");
#endif
                    return;
                }
                
                var (enemyIds, lastHitTime, existingCoroutine, existingWeapon) = tracker;
                
                // 시간 윈도우가 지난 적들은 제거하고 새로운 그룹 시작
                float timeSinceLastHit = currentTime - lastHitTime;
                if (timeSinceLastHit > ROCKET_MULTI_HIT_TIME_WINDOW)
                {
                    // 기존 코루틴 취소
                    if (existingCoroutine != null)
                    {
                        CoroutineHelper.StopCoroutine(existingCoroutine);
                    }
                    
                    // 새로운 그룹 시작
                    var newCoroutine = CoroutineHelper.StartCoroutine(RocketXPCalculationCoroutine(weaponItemId, currentTime, weapon));
                    _rocketMultiHitTracker[weaponItemId] = (new List<int> { enemyId }, currentTime, newCoroutine, weapon);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] Rocket 피해 추적 재시작 (시간 윈도우 초과) - weaponItemId={weaponItemId}, enemyId={enemyId}");
#endif
                    return;
                }
                
                // 같은 적에게 중복 피해를 입혔는지 확인
                if (enemyIds.Contains(enemyId))
                {
                    // 같은 적이므로 무시
                    return;
                }
                
                // 새로운 적에게 피해를 입힘
                enemyIds.Add(enemyId);
                _rocketMultiHitTracker[weaponItemId] = (enemyIds, currentTime, existingCoroutine, weapon);
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] Rocket 피해 추적 업데이트 - weaponItemId={weaponItemId}, hitCount={enemyIds.Count}, enemyId={enemyId}");
#endif
                
                // 최대 4개 적에 도달하면 즉시 경험치 지급
                if (enemyIds.Count >= ROCKET_MAX_HITS)
                {
                    // 코루틴 취소
                    if (existingCoroutine != null)
                    {
                        CoroutineHelper.StopCoroutine(existingCoroutine);
                    }
                    
                    // 즉시 경험치 지급
                    GiveRocketXP(weaponItemId, enemyIds, weapon);
                    
                    // 추적 초기화
                    _rocketMultiHitTracker.Remove(weaponItemId);
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] TrackRocketHit 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// Rocket 타입 경험치 계산 코루틴 (시간 윈도우가 지나면 경험치 지급)
        /// </summary>
        private IEnumerator RocketXPCalculationCoroutine(int weaponItemId, float startTime, Item weapon)
        {
            yield return new WaitForSeconds(ROCKET_MULTI_HIT_TIME_WINDOW);
            
            // 시간 윈도우가 지났으므로 경험치 지급
            if (_rocketMultiHitTracker.TryGetValue(weaponItemId, out var tracker))
            {
                var (enemyIds, lastHitTime, coroutine, existingWeapon) = tracker;
                
                // 경험치 지급
                GiveRocketXP(weaponItemId, enemyIds, existingWeapon ?? weapon);
                
                // 추적 초기화
                _rocketMultiHitTracker.Remove(weaponItemId);
            }
        }
        
        /// <summary>
        /// Rocket 타입 경험치 지급 (종합 계산)
        /// 최대 4개 적: 4 * 5 = 20 XP (기본 경험치)
        /// 추가 보너스 경험치 (2회부터 적용, 누적):
        /// - 2개 적: +1 XP
        /// - 3개 적: +5 XP (총 +6 XP)
        /// - 4개 적: +10 XP (총 +16 XP)
        /// </summary>
        /// <param name="weaponItemId">무기 아이템 ID</param>
        /// <param name="enemyIds">피해를 입힌 적 ID 리스트</param>
        /// <param name="weapon">무기 아이템</param>
        private void GiveRocketXP(int weaponItemId, List<int> enemyIds, Item weapon)
        {
            try
            {
                if (weapon == null || enemyIds == null || enemyIds.Count == 0)
                    return;
                
                int hitCount = Mathf.Min(enemyIds.Count, ROCKET_MAX_HITS);
                
                // 종합 경험치: hitCount * 5 (최대 4개까지)
                // 예: 4개 적 = 4 * 5 = 20 XP
                int baseXP = hitCount * 5;
                
                // 추가 보너스 경험치 (2회부터 적용, 누적 방식)
                int bonusXP = 0;
                if (hitCount >= 2)
                {
                    bonusXP += 1; // 2개 적: +1 XP
                }
                if (hitCount >= 3)
                {
                    bonusXP += 5; // 3개 적: +5 XP 추가 (총 +6 XP)
                }
                if (hitCount >= 4)
                {
                    bonusXP += 10; // 4개 적: +10 XP 추가 (총 +16 XP)
                }
                
                int totalXP = baseXP + bonusXP;
                
                // 경험치 보너스를 위한 컨텍스트 설정
                Patches.PlayerProficiencyPatches.SetXPContext(weapon, false, false);
                
                // 경험치 지급
                AddExperience(weapon, totalXP);
                
                // 로켓 공격 횟수 추적 (마일스톤용)
                try
                {
                    var playerProficiencySystem = GunMaster.Systems.PlayerProficiency.PlayerProficiencySystem.Instance;
                    if (playerProficiencySystem != null)
                    {
                        var milestoneTracker = playerProficiencySystem.GetMilestoneTracker();
                        if (milestoneTracker != null)
                        {
                            milestoneTracker.TrackRocketAttack(weapon, weaponItemId);
                        }
                    }
                }
                catch (Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] GiveRocketXP: 로켓 공격 횟수 추적 오류 (무시됨): {ex.Message}");
#endif
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] Rocket 경험치 지급 - weaponItemId={weaponItemId}, hitCount={hitCount}, baseXP={baseXP}, bonusXP={bonusXP}, totalXP={totalXP}, enemyIds={string.Join(",", enemyIds)}");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] GiveRocketXP 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 일반 총기 동시 피해 추적 (여러 적에게 피해를 입힌 후 각 적마다 기본 경험치 지급, 보너스 없음)
        /// </summary>
        /// <param name="weaponItemId">무기 아이템 ID</param>
        /// <param name="enemyId">피해를 입은 적의 ID</param>
        /// <param name="currentTime">현재 시간</param>
        /// <param name="weapon">무기 아이템</param>
        /// <param name="weaponType">무기 타입</param>
        /// <param name="isHeadshot">헤드샷 여부</param>
        private void TrackGunHit(int weaponItemId, int enemyId, float currentTime, Item weapon, string? weaponType, bool isHeadshot)
        {
            try
            {
                // 시간 윈도우 내의 피해 추적
                if (!_gunMultiHitTracker.TryGetValue(weaponItemId, out var tracker))
                {
                    // 첫 번째 피해: 추적 시작
                    var coroutine = CoroutineHelper.StartCoroutine(GunXPCalculationCoroutine(weaponItemId, currentTime, weapon, weaponType));
                    _gunMultiHitTracker[weaponItemId] = (new List<int> { enemyId }, currentTime, coroutine, weapon, weaponType);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 일반 총기 피해 추적 시작 - weaponItemId={weaponItemId}, enemyId={enemyId}, isHeadshot={isHeadshot}");
#endif
                    return;
                }
                
                var (enemyIds, lastHitTime, existingCoroutine, existingWeapon, existingWeaponType) = tracker;
                
                // 시간 윈도우가 지난 적들은 제거하고 새로운 그룹 시작
                float timeSinceLastHit = currentTime - lastHitTime;
                if (timeSinceLastHit > GUN_MULTI_HIT_TIME_WINDOW)
                {
                    // 기존 코루틴 취소
                    if (existingCoroutine != null)
                    {
                        CoroutineHelper.StopCoroutine(existingCoroutine);
                    }
                    
                    // 기존 피해들에 대해 경험치 지급 (시간 윈도우가 지났으므로)
                    GiveGunXP(weaponItemId, enemyIds, existingWeapon ?? weapon, existingWeaponType ?? weaponType);
                    
                    // 새로운 그룹 시작
                    var newCoroutine = CoroutineHelper.StartCoroutine(GunXPCalculationCoroutine(weaponItemId, currentTime, weapon, weaponType));
                    _gunMultiHitTracker[weaponItemId] = (new List<int> { enemyId }, currentTime, newCoroutine, weapon, weaponType);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 일반 총기 피해 추적 재시작 (시간 윈도우 초과) - weaponItemId={weaponItemId}, enemyId={enemyId}, isHeadshot={isHeadshot}");
#endif
                    return;
                }
                
                // 같은 적에게 중복 피해를 입혔는지 확인
                if (enemyIds.Contains(enemyId))
                {
                    // 같은 적이므로 무시 (중복 방지)
                    return;
                }
                
                // 새로운 적에게 피해를 입힘
                enemyIds.Add(enemyId);
                _gunMultiHitTracker[weaponItemId] = (enemyIds, currentTime, existingCoroutine, weapon, weaponType);
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 일반 총기 피해 추적 업데이트 - weaponItemId={weaponItemId}, hitCount={enemyIds.Count}, enemyId={enemyId}, isHeadshot={isHeadshot}");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] TrackGunHit 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 일반 총기 경험치 계산 코루틴 (시간 윈도우가 지나면 경험치 지급)
        /// </summary>
        private IEnumerator GunXPCalculationCoroutine(int weaponItemId, float startTime, Item weapon, string? weaponType)
        {
            yield return new WaitForSeconds(GUN_MULTI_HIT_TIME_WINDOW);
            
            // 시간 윈도우가 지났으므로 경험치 지급
            if (_gunMultiHitTracker.TryGetValue(weaponItemId, out var tracker))
            {
                var (enemyIds, lastHitTime, coroutine, existingWeapon, existingWeaponType) = tracker;
                
                // 경험치 지급
                GiveGunXP(weaponItemId, enemyIds, existingWeapon ?? weapon, existingWeaponType ?? weaponType);
                
                // 추적 초기화
                _gunMultiHitTracker.Remove(weaponItemId);
            }
        }
        
        /// <summary>
        /// 일반 총기 경험치 지급 (각 적마다 기본 경험치만 지급, 보너스 없음)
        /// </summary>
        /// <param name="weaponItemId">무기 아이템 ID</param>
        /// <param name="enemyIds">피해를 입힌 적 ID 리스트</param>
        /// <param name="weapon">무기 아이템</param>
        /// <param name="weaponType">무기 타입</param>
        private void GiveGunXP(int weaponItemId, List<int> enemyIds, Item weapon, string? weaponType)
        {
            try
            {
                if (weapon == null || enemyIds == null || enemyIds.Count == 0)
                    return;
                
                // 각 적마다 기본 헤드샷 경험치 지급 (보너스 없음)
                int baseXP = GetHeadshotXP(weaponType);
                int totalXP = baseXP * enemyIds.Count;
                
                // 경험치 보너스를 위한 컨텍스트 설정
                Patches.PlayerProficiencyPatches.SetXPContext(weapon, true, false);
                
                // 경험치 지급
                AddExperience(weapon, totalXP);
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 일반 총기 경험치 지급 - weaponItemId={weaponItemId}, hitCount={enemyIds.Count}, baseXP={baseXP}, totalXP={totalXP}, enemyIds={string.Join(",", enemyIds)}");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] GiveGunXP 오류: {ex}");
#endif
            }
        }

        #endregion

        #region 레벨 스케일링 시스템

        /// <summary>
        /// 특정 레벨에 도달하기 위해 필요한 경험치 계산
        /// </summary>
        /// <param name="level">목표 레벨 (1부터 시작)</param>
        /// <param name="isRocket">Rocket 타입인지 여부 (Rocket 타입은 50레벨 이후 경험치 통이 더 어려워짐)</param>
        /// <returns>해당 레벨까지 필요한 총 경험치</returns>
        public static int GetXPRequiredForLevel(int level, bool isRocket = false)
        {
            if (level <= 0)
                return 0;
            
            if (level > 100)
            {
                // 100레벨 이후 처리
                if (isRocket)
                {
                    // 로켓 타입: 100레벨까지 계산 (일반 총기의 60%)
                    int xpTo100 = 1350; // 1~50레벨
                    for (int i = 51; i <= 60; i++)
                    {
                        int baseXP = 75 + (i - 50) * 10;
                        xpTo100 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 61; i <= 70; i++)
                    {
                        int baseXP = 90 + (i - 60) * 10;
                        xpTo100 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 71; i <= 80; i++)
                    {
                        int baseXP = 105 + (i - 70) * 10;
                        xpTo100 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 81; i <= 90; i++)
                    {
                        int baseXP = 120 + (i - 80) * 10;
                        xpTo100 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 91; i <= 99; i++)
                    {
                        int baseXP = 135 + (i - 90) * 10;
                        xpTo100 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    xpTo100 += 900; // 99->100레벨
                    
                    // 100레벨 이후: 일반 총기의 60% (600 XP 기준, 레벨업당 60 XP 추가)
                    int overLevel = level - 100;
                    
                    // 오버플로우 방지
                    if (overLevel > 1000)
                    {
                        return int.MaxValue;
                    }
                    
                    long totalXP = xpTo100; // long으로 계산하여 오버플로우 방지
                    
                    // 각 레벨업에 필요한 경험치 누적 (일반 총기의 60%)
                    for (int i = 0; i < overLevel; i++)
                    {
                        long baseXPForLevel = 1000L + i * 100L; // 일반 총기 경험치
                        long xpForLevel = (long)Mathf.RoundToInt((float)baseXPForLevel * 0.6f);
                        
                        // 오버플로우 체크
                        if (xpForLevel > int.MaxValue || totalXP + xpForLevel > int.MaxValue)
                        {
                            return int.MaxValue;
                        }
                        
                        totalXP += xpForLevel;
                    }
                    
                    return (int)totalXP;
                }
                else
                {
                    // 일반 총기: 100레벨 이후 선형 증가 (1000 XP 기준, 레벨업당 100 XP 추가)
                    // 100레벨까지 필요한 경험치: 약 12,000 XP (각 구간 기본값 증가 적용)
                    int baseXP = 12000;
                    int level100XP = baseXP;
                    
                    // 100레벨 이후 각 레벨당 필요 경험치 계산
                    // 레벨 101부터 시작: 101레벨 = 1000 XP, 102레벨 = 1100 XP, 103레벨 = 1200 XP...
                    int overLevel = level - 100;
                    
                    // 오버플로우 방지: int.MaxValue를 초과하지 않도록 제한
                    // 레벨이 너무 높으면 int.MaxValue 반환
                    if (overLevel > 1000) // 대략 레벨 1100 이상
                    {
                        return int.MaxValue;
                    }
                    
                    // 100레벨까지의 경험치 + 100레벨 이후 누적 경험치
                    // 101레벨: 1000 XP, 102레벨: 1100 XP, 103레벨: 1200 XP...
                    // 총 경험치 = 19000 + sum(1000 + i*100) for i=0 to (overLevel-1)
                    // = 19000 + overLevel * 1000 + overLevel * (overLevel - 1) / 2 * 100
                    long totalXP = level100XP; // long으로 계산하여 오버플로우 방지
                    
                    // 각 레벨업에 필요한 경험치 누적
                    for (int i = 0; i < overLevel; i++)
                    {
                        long xpForLevel = 1000L + i * 100L;
                        
                        // 오버플로우 체크
                        if (xpForLevel > int.MaxValue || totalXP + xpForLevel > int.MaxValue)
                        {
                            return int.MaxValue;
                        }
                        
                        totalXP += xpForLevel;
                    }
                    
                    // long을 int로 변환 (이미 오버플로우 체크 완료)
                    return (int)totalXP;
                }
            }
            
            // 1~100레벨: 구간별 레벨당 필요 경험치
            int totalRequiredXP = 0;
            
            // Rocket 타입: 일반 총기 경험치 통의 60% 사용
            // 로켓은 최대 36 XP까지 획득 가능하므로 경험치 통을 낮춰 밸런스 조정
            if (isRocket)
            {
                // 일반 총기 경험치 통의 60%로 계산
                // 레벨 1~10: 레벨당 9 XP (일반 15 XP의 60%)
                if (level <= 10)
                {
                    totalRequiredXP = level * 9;
                }
                // 레벨 11~20: 레벨당 18 XP (일반 30 XP의 60%)
                else if (level <= 20)
                {
                    totalRequiredXP = 10 * 9; // 1~10레벨 (90 XP)
                    totalRequiredXP += (level - 10) * 18;
                }
                // 레벨 21~30: 레벨당 27 XP (일반 45 XP의 60%)
                else if (level <= 30)
                {
                    totalRequiredXP = 10 * 9 + 10 * 18; // 1~20레벨 (270 XP)
                    totalRequiredXP += (level - 20) * 27;
                }
                // 레벨 31~40: 레벨당 36 XP (일반 60 XP의 60%)
                else if (level <= 40)
                {
                    totalRequiredXP = 10 * 9 + 10 * 18 + 10 * 27; // 1~30레벨 (540 XP)
                    totalRequiredXP += (level - 30) * 36;
                }
                // 레벨 41~50: 레벨당 45 XP (일반 75 XP의 60%)
                else if (level <= 50)
                {
                    totalRequiredXP = 10 * 9 + 10 * 18 + 10 * 27 + 10 * 36; // 1~40레벨 (900 XP)
                    totalRequiredXP += (level - 40) * 45;
                }
                // 레벨 51~60: 점진적 증가 (일반 총기의 60%)
                else if (level <= 60)
                {
                    totalRequiredXP = 10 * 9 + 10 * 18 + 10 * 27 + 10 * 36 + 10 * 45; // 1~50레벨 (1,350 XP)
                    // 51레벨: 45 XP, 52레벨: 51 XP, ..., 60레벨: 99 XP (일반 총기의 60%)
                    for (int i = 51; i <= level; i++)
                    {
                        int baseXP = 75 + (i - 50) * 10; // 일반 총기 경험치
                        totalRequiredXP += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                }
                // 레벨 61~70: 점진적 증가 (일반 총기의 60%)
                else if (level <= 70)
                {
                    // 1~60레벨까지 계산
                    int xpTo60 = 1350;
                    for (int i = 51; i <= 60; i++)
                    {
                        int baseXP = 75 + (i - 50) * 10;
                        xpTo60 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    totalRequiredXP = xpTo60;
                    // 61레벨: 54 XP, 62레벨: 60 XP, ..., 70레벨: 108 XP (일반 총기의 60%)
                    for (int i = 61; i <= level; i++)
                    {
                        int baseXP = 90 + (i - 60) * 10;
                        totalRequiredXP += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                }
                // 레벨 71~80: 점진적 증가 (일반 총기의 60%)
                else if (level <= 80)
                {
                    // 1~70레벨까지 계산
                    int xpTo70 = 1350;
                    for (int i = 51; i <= 60; i++)
                    {
                        int baseXP = 75 + (i - 50) * 10;
                        xpTo70 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 61; i <= 70; i++)
                    {
                        int baseXP = 90 + (i - 60) * 10;
                        xpTo70 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    totalRequiredXP = xpTo70;
                    // 71레벨: 63 XP, 72레벨: 69 XP, ..., 80레벨: 117 XP (일반 총기의 60%)
                    for (int i = 71; i <= level; i++)
                    {
                        int baseXP = 105 + (i - 70) * 10;
                        totalRequiredXP += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                }
                // 레벨 81~90: 점진적 증가 (일반 총기의 60%)
                else if (level <= 90)
                {
                    // 1~80레벨까지 계산
                    int xpTo80 = 1350;
                    for (int i = 51; i <= 60; i++)
                    {
                        int baseXP = 75 + (i - 50) * 10;
                        xpTo80 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 61; i <= 70; i++)
                    {
                        int baseXP = 90 + (i - 60) * 10;
                        xpTo80 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 71; i <= 80; i++)
                    {
                        int baseXP = 105 + (i - 70) * 10;
                        xpTo80 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    totalRequiredXP = xpTo80;
                    // 81레벨: 72 XP, 82레벨: 78 XP, ..., 90레벨: 126 XP (일반 총기의 60%)
                    for (int i = 81; i <= level; i++)
                    {
                        int baseXP = 120 + (i - 80) * 10;
                        totalRequiredXP += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                }
                // 레벨 91~100: 점진적 증가 (일반 총기의 60%)
                else
                {
                    // 1~90레벨까지 계산
                    int xpTo90 = 1350;
                    for (int i = 51; i <= 60; i++)
                    {
                        int baseXP = 75 + (i - 50) * 10;
                        xpTo90 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 61; i <= 70; i++)
                    {
                        int baseXP = 90 + (i - 60) * 10;
                        xpTo90 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 71; i <= 80; i++)
                    {
                        int baseXP = 105 + (i - 70) * 10;
                        xpTo90 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    for (int i = 81; i <= 90; i++)
                    {
                        int baseXP = 120 + (i - 80) * 10;
                        xpTo90 += Mathf.RoundToInt(baseXP * 0.6f);
                    }
                    totalRequiredXP = xpTo90;
                    
                    if (level <= 99)
                    {
                        // 91~99레벨: 일반 총기의 60%
                        for (int i = 91; i <= level; i++)
                        {
                            int baseXP = 135 + (i - 90) * 10;
                            totalRequiredXP += Mathf.RoundToInt(baseXP * 0.6f);
                        }
                    }
                    else
                    {
                        // 91~99레벨 계산
                        for (int i = 91; i <= 99; i++)
                        {
                            int baseXP = 135 + (i - 90) * 10;
                            totalRequiredXP += Mathf.RoundToInt(baseXP * 0.6f);
                        }
                        // 99->100레벨: 900 XP (일반 총기 1500 XP의 60%)
                        totalRequiredXP += 900;
                    }
                }
            }
            else
            {
                // 일반 총기: 기존 로직 유지
                // 1~10레벨: 레벨당 15 XP (기본값 증가: 10 → 15)
                if (level <= 10)
                {
                    totalRequiredXP = level * 15;
                }
                // 11~20레벨: 레벨당 30 XP (기본값 증가: 20 → 30)
                else if (level <= 20)
                {
                    totalRequiredXP = 10 * 15; // 1~10레벨 (150 XP)
                    totalRequiredXP += (level - 10) * 30;
                }
                // 21~30레벨: 레벨당 45 XP (기본값 증가: 30 → 45)
                else if (level <= 30)
                {
                    totalRequiredXP = 10 * 15 + 10 * 30; // 1~20레벨 (450 XP)
                    totalRequiredXP += (level - 20) * 45;
                }
                // 31~40레벨: 레벨당 60 XP (기본값 증가: 40 → 60)
                else if (level <= 40)
                {
                    totalRequiredXP = 10 * 15 + 10 * 30 + 10 * 45; // 1~30레벨 (900 XP)
                    totalRequiredXP += (level - 30) * 60;
                }
                // 41~50레벨: 레벨당 75 XP (기본값 증가: 50 → 75)
                else if (level <= 50)
                {
                    totalRequiredXP = 10 * 15 + 10 * 30 + 10 * 45 + 10 * 60; // 1~40레벨 (1,500 XP)
                    totalRequiredXP += (level - 40) * 75;
                }
                // 51~60레벨: 레벨당 점진적 증가 (75 + (레벨-50)*10, 기본값 증가: 50 → 75)
                else if (level <= 60)
                {
                    totalRequiredXP = 10 * 15 + 10 * 30 + 10 * 45 + 10 * 60 + 10 * 75; // 1~50레벨 (2,250 XP)
                    // 51레벨: 75 XP, 52레벨: 85 XP, ..., 60레벨: 165 XP
                    for (int i = 51; i <= level; i++)
                    {
                        totalRequiredXP += 75 + (i - 50) * 10;
                    }
                }
                // 61~70레벨: 레벨당 점진적 증가 (90 + (레벨-60)*10, 기본값 증가: 60 → 90)
                else if (level <= 70)
                {
                    // 1~60레벨까지 계산
                    int xpTo60 = 2250;
                    for (int i = 51; i <= 60; i++)
                    {
                        xpTo60 += 75 + (i - 50) * 10;
                    }
                    totalRequiredXP = xpTo60;
                    // 61레벨: 90 XP, 62레벨: 100 XP, ..., 70레벨: 180 XP
                    for (int i = 61; i <= level; i++)
                    {
                        totalRequiredXP += 90 + (i - 60) * 10;
                    }
                }
                // 71~80레벨: 레벨당 점진적 증가 (105 + (레벨-70)*10, 기본값 증가: 70 → 105)
                else if (level <= 80)
                {
                    // 1~70레벨까지 계산
                    int xpTo70 = 2250;
                    for (int i = 51; i <= 60; i++)
                    {
                        xpTo70 += 75 + (i - 50) * 10;
                    }
                    for (int i = 61; i <= 70; i++)
                    {
                        xpTo70 += 90 + (i - 60) * 10;
                    }
                    totalRequiredXP = xpTo70;
                    // 71레벨: 105 XP, 72레벨: 115 XP, ..., 80레벨: 195 XP
                    for (int i = 71; i <= level; i++)
                    {
                        totalRequiredXP += 105 + (i - 70) * 10;
                    }
                }
                // 81~90레벨: 레벨당 점진적 증가 (120 + (레벨-80)*10, 기본값 증가: 80 → 120)
                else if (level <= 90)
                {
                    // 1~80레벨까지 계산
                    int xpTo80 = 2250;
                    for (int i = 51; i <= 60; i++)
                    {
                        xpTo80 += 75 + (i - 50) * 10;
                    }
                    for (int i = 61; i <= 70; i++)
                    {
                        xpTo80 += 90 + (i - 60) * 10;
                    }
                    for (int i = 71; i <= 80; i++)
                    {
                        xpTo80 += 105 + (i - 70) * 10;
                    }
                    totalRequiredXP = xpTo80;
                    // 81레벨: 120 XP, 82레벨: 130 XP, ..., 90레벨: 210 XP
                    for (int i = 81; i <= level; i++)
                    {
                        totalRequiredXP += 120 + (i - 80) * 10;
                    }
                }
                // 91~100레벨: 91~99레벨은 점진적 증가 (135 + (레벨-90)*10, 기본값 증가: 90 → 135), 99->100레벨은 1500 XP 고정
                else
                {
                    // 1~90레벨까지 계산
                    int xpTo90 = 2250;
                    for (int i = 51; i <= 60; i++)
                    {
                        xpTo90 += 75 + (i - 50) * 10;
                    }
                    for (int i = 61; i <= 70; i++)
                    {
                        xpTo90 += 90 + (i - 60) * 10;
                    }
                    for (int i = 71; i <= 80; i++)
                    {
                        xpTo90 += 105 + (i - 70) * 10;
                    }
                    for (int i = 81; i <= 90; i++)
                    {
                        xpTo90 += 120 + (i - 80) * 10;
                    }
                    totalRequiredXP = xpTo90;
                    
                    if (level <= 99)
                    {
                        // 91~99레벨: 91레벨 135 XP, 92레벨 145 XP, ..., 99레벨 225 XP
                        for (int i = 91; i <= level; i++)
                        {
                            totalRequiredXP += 135 + (i - 90) * 10;
                        }
                    }
                    else
                    {
                        // 91~99레벨 계산
                        for (int i = 91; i <= 99; i++)
                        {
                            totalRequiredXP += 135 + (i - 90) * 10;
                        }
                        // 99->100레벨: 1,500 XP 고정 (기본값 증가: 1,000 → 1,500)
                        totalRequiredXP += 1500;
                    }
                }
            }
            
            return totalRequiredXP;
        }

        /// <summary>
        /// 현재 경험치로부터 레벨 계산
        /// </summary>
        /// <param name="xp">현재 경험치</param>
        /// <param name="isRocket">Rocket 타입인지 여부</param>
        /// <returns>현재 레벨 (0부터 시작, 0은 레벨 1 미만)</returns>
        public static int GetLevelFromXP(int xp, bool isRocket = false)
        {
            if (xp <= 0)
                return 0;
            
            // 레벨 1에 필요한 경험치 확인
            int level1RequiredXP = GetXPRequiredForLevel(1, isRocket);
            // 경험치가 레벨 1에 필요한 경험치 미만이면 레벨 0 반환
            if (xp < level1RequiredXP)
            {
                return 0;
            }
            
            // 선형 탐색으로 레벨 찾기 (안정성 우선)
            // 경험치가 낮을 때는 선형 탐색이 더 안전하고 빠름
            // 레벨 1부터 시작하여 순차적으로 확인
            int level = 1;
            int maxLevel = 300; // 오버플로우 방지를 위해 레벨 300까지만 확인
            
            while (level <= maxLevel)
            {
                int requiredXP = GetXPRequiredForLevel(level, isRocket);
                int nextRequiredXP = GetXPRequiredForLevel(level + 1, isRocket);
                
                // 오버플로우 체크: requiredXP가 int.MaxValue이면 더 이상 진행 불가
                if (requiredXP == int.MaxValue)
                {
                    // 이전 레벨 반환 (또는 현재 레벨이 1이면 0 반환)
                    return level > 1 ? level - 1 : 0;
                }
                
                // 오버플로우 체크: nextRequiredXP가 int.MaxValue이면 현재 레벨 반환
                if (nextRequiredXP == int.MaxValue)
                {
                    // 현재 경험치가 현재 레벨에 도달했는지 확인
                    if (requiredXP <= xp)
                    {
                        return level;
                    }
                    else
                    {
                        // level이 1보다 크면 이전 레벨 반환, 아니면 0 반환
                        return level > 1 ? level - 1 : 0;
                    }
                }
                
                // 현재 레벨에 도달했는지 확인
                // requiredXP <= xp < nextRequiredXP이면 현재 레벨
                if (requiredXP <= xp)
                {
                    // xp가 nextRequiredXP 미만이면 현재 레벨
                    if (xp < nextRequiredXP)
                    {
                        return level;
                    }
                    // xp >= nextRequiredXP이면 다음 레벨로 진행
                    level++;
                }
                else
                {
                    // xp < requiredXP이면 이전 레벨
                    // level이 1보다 크면 이전 레벨 반환, 아니면 0 반환
                    return level > 1 ? level - 1 : 0;
                }
            }
            
            // 최대 레벨을 초과한 경우 (레벨 300 이상)
            // 경험치가 매우 높은 경우이므로 최대 레벨 반환
            return maxLevel;
        }

        /// <summary>
        /// 다음 레벨까지 필요한 경험치 계산
        /// </summary>
        /// <param name="currentLevel">현재 레벨</param>
        /// <param name="isRocket">Rocket 타입인지 여부</param>
        /// <returns>다음 레벨까지 필요한 경험치</returns>
        public static int GetXPForNextLevel(int currentLevel, bool isRocket = false)
        {
            if (currentLevel < 0)
                return 0;
            
            // 레벨 0일 때는 레벨 1에 필요한 경험치 반환
            if (currentLevel == 0)
            {
                return GetXPRequiredForLevel(1, isRocket);
            }
            
            int nextLevel = currentLevel + 1;
            int currentLevelXP = GetXPRequiredForLevel(currentLevel, isRocket);
            int nextLevelXP = GetXPRequiredForLevel(nextLevel, isRocket);
            
            // 안전장치: 음수 방지
            int xpForNextLevel = nextLevelXP - currentLevelXP;
            if (xpForNextLevel < 0)
            {
                // 오버플로우나 계산 오류 방지
                return 0;
            }
            
            return xpForNextLevel;
        }

        /// <summary>
        /// 무기별 자동 스탯 분배 설정 가져오기 (개별 설정 우선, 없으면 글로벌 설정 사용)
        /// </summary>
        /// <param name="fullData">무기 숙련도 데이터</param>
        /// <returns>자동 분배 여부 (true = 자동 분배, false = 수동 분배)</returns>
        private static bool GetAutoStatAllocationForWeapon(WeaponProficiencyFullData fullData)
        {
            if (fullData == null)
                return ProficiencySettings.AutoStatAllocation;
            
            // autoStatAllocationMode: -1 = 글로벌 설정 사용, 0 = 수동 분배, 1 = 자동 분배
            if (fullData.autoStatAllocationMode == -1)
            {
                // 글로벌 설정 사용
                return ProficiencySettings.AutoStatAllocation;
            }
            else if (fullData.autoStatAllocationMode == 1)
            {
                // 자동 분배
                return true;
            }
            else
            {
                // 수동 분배 (0 또는 기타 값)
                return false;
            }
        }
        
        /// <summary>
        /// 레벨에 따른 성능 향상률 배율 반환
        /// </summary>
        /// <param name="level">현재 레벨</param>
        /// <returns>성능 향상률 배율</returns>
        private float GetPerformanceBoostMultiplier(int level)
        {
            if (level <= 50)
            {
                // 1~50레벨: 0.5배 → 1.0배로 점진적 증가 (선형 보간)
                // 1레벨: 0.5배, 50레벨: 1.0배
                // 배율 = 0.5 + (레벨 - 1) * (1.0 - 0.5) / (50 - 1)
                // 배율 = 0.5 + (레벨 - 1) / 98
                float multiplier = 0.5f + (level - 1) / 98.0f;
                return multiplier;
            }
            else if (level < 90)
            {
                // 51~89레벨: 1.0배 → 2.0배로 점진적 증가 (선형 보간)
                // 50레벨: 1.0배, 90레벨: 2.0배
                // 배율 = 1.0 + (레벨 - 50) * (2.0 - 1.0) / (90 - 50)
                // 배율 = 1.0 + (레벨 - 50) / 40
                float multiplier = 1.0f + (level - 50) / 40.0f;
                return multiplier;
            }
            else if (level < 100)
            {
                // 90~99레벨: 200% 배율 (2.0f) 고정
                return 2.0f;
            }
            else if (level == 100)
            {
                // 99->100레벨 상승 시: 300% 배율 (3.0f) - 딱 1레벨만
                return 3.0f;
            }
            else
            {
                // 100레벨 이후: 200% 배율 (2.0f) 유지
                return 2.0f;
            }
        }

        #endregion

        /// <summary>
        /// 100레벨 기준 총 스탯 포인트 (1포인트 모드 강화량 계산 기준)
        /// 레벨 1~9: 각 1pt, 10/20/.../100: 각 3pt → 90+30 = 120
        /// </summary>
        private const int TotalStatPointsAtLevel100 = 120;
        
        /// <summary>
        /// 일반 모드에서 120포인트를 한 스탯에 투자 시 투자 횟수 (1+2+...+15=120)
        /// </summary>
        private const int InvestmentsWith120Points = 15;
        
        /// <summary>
        /// 일반 모드 15회 투자 시 기대 총 강화량 (%)
        /// baseBoost 평균 1.299, multiplier 합 = 15 + 0.1*(0+1+...+14) = 25.5 → 1.299*25.5 ≈ 33.12
        /// </summary>
        private const float ExpectedTotalBoostPercentAt120Points = 33.12f;
        
        /// <summary>
        /// 레벨업 시 획득하는 스텟 포인트 계산
        /// - 기본: 1포인트
        /// - 10레벨 단위 (10, 20, 30, 40, 50, 60, 70, 80, 90, 100...): 추가 2포인트
        /// </summary>
        /// <param name="level">레벨업 후 레벨</param>
        /// <returns>획득 포인트</returns>
        private int GetStatPointsForLevelUp(int level)
        {
            int points = 1; // 기본 1포인트
            
            // 10레벨 단위 보너스
            if (level % 10 == 0)
            {
                points += 2; // 추가 2포인트
            }
            
            return points;
        }

        /// <summary>
        /// 현재 레벨까지의 총 스탯 포인트 계산 (레벨업 포인트만, 투자된 포인트는 제외)
        /// </summary>
        /// <param name="currentLevel">현재 레벨</param>
        /// <returns>총 획득 포인트</returns>
        private int CalculateTotalStatPointsForLevel(int currentLevel)
        {
            if (currentLevel <= 0)
                return 0;
            
            int totalPoints = 0;
            for (int level = 1; level <= currentLevel; level++)
            {
                totalPoints += GetStatPointsForLevelUp(level);
            }
            
            return totalPoints;
        }

        /// <summary>
        /// 투자 비용 계산
        /// - 일반 스탯: n번째 투자 비용 = n (1, 2, 3, 4...)
        /// - 이동속도 스탯: n번째 투자 비용 = 2^(n-1) (1, 2, 4, 8, 16, 32...)
        /// </summary>
        /// <param name="investmentCount">현재 투자 횟수 (다음 투자 시 투자 횟수)</param>
        /// <param name="statHash">스탯 해시 (DoubleCostStats 체크용)</param>
        /// <returns>필요한 포인트</returns>
        public int GetInvestmentCost(int investmentCount, int statHash = 0)
        {
            // 1포인트 고정 모드: 모든 스탯 투자 비용 1포인트
            if (ProficiencySettings.OnePointPerInvestment)
            {
                return 1;
            }
            
            // 이동속도 스탯은 제곱으로 포인트 소모 (1, 4, 9, 16, 25, 36...)
            if (statHash != 0 && StatBoostSystem.DoubleCostStats.Contains(statHash))
            {
                return investmentCount * investmentCount;
            }
            
            // 일반 스탯: n번째 투자 비용 = n
            return investmentCount;
        }

        /// <summary>
        /// 투자 강화량 계산
        /// - Capacity (탄창 용량): 투자 횟수에 따라 고정값 증가 (1회: +1, 2회: +2, 3회: +3, 4회: +4, 5회: +5...)
        /// - 그 외 정수 스탯: 투자 횟수에 따라 랜덤 범위 증가 (1회: 1~5, 2회: 2~8, 3회: 3~11...)
        /// - 이동 속도 계수 (MoveSpeedMultiplier): 0.01~0.05 범위 랜덤 증가 (투자 횟수에 따라 범위 조정)
        /// - 조준 이동 배율 (AdsWalkSpeedMultiplier): 0.01~0.05 범위 랜덤 증가
        /// - 일반 스탯: 랜덤 범위 적용
        /// </summary>
        /// <param name="investmentCount">투자 횟수 (1부터 시작)</param>
        /// <param name="isIntegerStat">정수 스탯 여부</param>
        /// <param name="statHash">스탯 해시 (HalfBoostStats, FixedIncrementStats 체크용)</param>
        /// <returns>강화량 (정수 스탯은 정수, 고정 증가량 스탯은 절대값, 일반 스탯은 퍼센트)</returns>
        private float CalculateInvestmentBoost(int investmentCount, bool isIntegerStat, int statHash)
        {
            bool onePointMode = ProficiencySettings.OnePointPerInvestment;
            
            if (isIntegerStat)
            {
                // Capacity (탄창 용량)만 고정값으로 증가
                int capacityHash = "Capacity".GetHashCode();
                if (statHash == capacityHash)
                {
                    // 1포인트 모드: 1포인트당 +1. 그 외: 투자 횟수 = 강화량 (1회: +1, 2회: +2...)
                    return onePointMode ? 1f : (float)investmentCount;
                }
                
                // 그 외 정수 스탯: 투자 횟수에 따라 랜덤 범위 증가
                // 1회: 1~5, 2회: 2~8, 3회: 3~11, 4회: 4~14...
                float minValue = investmentCount;
                float maxValue = 5f + (investmentCount - 1) * 3f;
                return UnityEngine.Random.Range(minValue, maxValue + 1f); // maxValue 포함을 위해 +1
            }
            else if (StatBoostSystem.FixedIncrementStats.Contains(statHash))
            {
                // 1포인트 모드: 이동속도/조준이동 1포인트당 +0.001
                if (onePointMode)
                {
                    return 0.001f;
                }
                
                int moveSpeedMultiplierHash = "MoveSpeedMultiplier".GetHashCode();
                if (statHash == moveSpeedMultiplierHash)
                {
                    // 이동 속도 계수: 투자 횟수에 따라 범위 조정
                    float minValue = 0.01f * investmentCount;
                    float maxValue = investmentCount <= 3 ? 0.05f : 0.05f + 0.01f * (investmentCount - 3);
                    return UnityEngine.Random.Range(minValue, maxValue);
                }
                
                // 조준 이동 배율은 0.01~0.05 범위 랜덤 증가 (변경 없음)
                return UnityEngine.Random.Range(0.01f, 0.05f);
            }
            else
            {
                // 일반 스탯
                if (onePointMode)
                {
                    // 1포인트 모드: 100레벨 기준 동일 포인트(120) 투자 시 총 강화량이 일반 모드와 같도록 1포인트당 강화량 설정
                    // 일반 모드 120pt → 15회 투자 → 기대 총량 약 33.12% → 1포인트당 33.12/120 ≈ 0.276%
                    float boostPerPoint = ExpectedTotalBoostPercentAt120Points / TotalStatPointsAtLevel100;
                    float variance = boostPerPoint * 0.2f; // ±20% 랜덤
                    float onePointBoost = UnityEngine.Random.Range(boostPerPoint - variance, boostPerPoint + variance);
                    if (StatBoostSystem.HalfBoostStats.Contains(statHash))
                    {
                        onePointBoost *= 0.5f;
                    }
                    return Mathf.Max(0.01f, onePointBoost);
                }
                
                // 기존: 랜덤 범위 적용
                float minBaseBoost = 0.866f; // 최소 기본 강화량 (%) - 14회 투자 시 20% 달성
                float maxBaseBoost = 1.732f; // 최대 기본 강화량 (%) - 14회 투자 시 40% 달성
                float incrementRate = 0.1f; // 증가율
                
                float randomBaseBoost = UnityEngine.Random.Range(minBaseBoost, maxBaseBoost);
                float multiplier = 1f + (investmentCount - 1) * incrementRate;
                float boostAmount = randomBaseBoost * multiplier;
                
                if (StatBoostSystem.HalfBoostStats.Contains(statHash))
                {
                    boostAmount *= 0.5f;
                }
                
                return boostAmount;
            }
        }

        /// <summary>
        /// 레벨에 따른 스탯 강화 개수 결정 (레벨별 가중치 시스템)
        /// - 10레벨 단위 (10, 20, 30, 40, 50, 60, 70, 80, 90, 100 등): 10% 확률로 3개 스탯 강화
        /// - 그 외 레벨: 3% 확률로 2개 스탯 강화
        /// - 기본: 1개 스탯 강화
        /// </summary>
        /// <param name="level">현재 레벨</param>
        /// <returns>강화할 스탯 개수 (1, 2, 또는 3)</returns>
        private int GetStatBoostCountForLevel(int level)
        {
            // 10레벨 단위인지 확인 (10, 20, 30, 40, 50, 60, 70, 80, 90, 100 등)
            bool isMilestoneLevel = (level % 10 == 0);
            
            if (isMilestoneLevel)
            {
                // 마일스톤 레벨: 10% 확률로 3개 스탯 강화
                float randomValue = UnityEngine.Random.Range(0f, 100f);
                if (randomValue < 10f)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] GetStatBoostCountForLevel: 레벨 {level} 마일스톤 보너스! 3개 스탯 강화 (확률: 10%)");
#endif
                    return 3;
                }
            }
            else
            {
                // 일반 레벨: 3% 확률로 2개 스탯 강화
                float randomValue = UnityEngine.Random.Range(0f, 100f);
                if (randomValue < 3f)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] GetStatBoostCountForLevel: 레벨 {level} 보너스! 2개 스탯 강화 (확률: 3%)");
#endif
                    return 2;
                }
            }
            
            // 기본: 1개 스탯 강화
            return 1;
        }

        /// <summary>
        /// 기지 씬인지 확인
        /// 전승 창이 열려있을 때도 기지 씬으로 간주
        /// (전승 창은 기지에서만 열 수 있으므로, 전승 창이 열려있을 때도 레벨 제한이 적용되어야 함)
        /// </summary>
        private bool IsBaseScene()
        {
            try
            {
                // 전승 창이 열려있으면 기지 씬으로 간주
                // (예전에는 활성 씬 이름이 "ExperienceInheritanceUIScene"인지도 확인했으나,
                //  전승 창이 더 이상 UI 전용 씬을 만들지 않으므로 IsOpen 확인만으로 충분하다)
                if (UI.ExperienceInheritanceWindowCanvas.Instance != null && UI.ExperienceInheritanceWindowCanvas.Instance.IsOpen)
                {
                    return true;
                }

                // 씬 이름 부분 매칭 대신 SceneHelper 사용 (전투맵 오판 방지)
                return SceneHelper.IsBaseScene();
            }
            catch
            {
                return false;
            }
        }
        
        /// <summary>
        /// 기지에서 경험치 획득 제한 메시지 표시 (다국어 지원)
        /// </summary>
        private void ShowBaseXPLimitMessage()
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player == null)
                    return;
                
                // 다국어 지원 메시지
                string message = GetLocalizedBaseXPLimitMessage();
                player.PopText(message);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ShowBaseXPLimitMessage 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 기지 경험치 제한 메시지를 다국어로 가져오기
        /// </summary>
        private string GetLocalizedBaseXPLimitMessage()
        {
            try
            {
                // 게임의 LocalizationManager를 통해 텍스트 가져오기 시도
                string? localizedText = StatLocalizationHelper.GetGameLocalizedText("BaseXP_Limit");
                if (!string.IsNullOrEmpty(localizedText))
                {
                    return localizedText;
                }
                
                // LocalizationManager에서 가져오지 못했으면 언어별 기본값 사용
                SystemLanguage currentLanguage = SodaCraft.Localizations.LocalizationManager.CurrentLanguage;
                return currentLanguage switch
                {
                    SystemLanguage.Korean => "여기서 경험치를 더이상 얻을수 없어",
                    SystemLanguage.English => "You can no longer gain experience here",
                    SystemLanguage.Japanese => "ここではもう経験値を得られません",
                    SystemLanguage.ChineseSimplified => "在这里无法再获得经验",
                    SystemLanguage.ChineseTraditional => "在這裡無法再獲得經驗",
                    SystemLanguage.Russian => "Здесь вы больше не можете получать опыт",
                    SystemLanguage.German => "Hier kannst du keine Erfahrung mehr sammeln",
                    SystemLanguage.French => "Vous ne pouvez plus gagner d'expérience ici",
                    SystemLanguage.Spanish => "Ya no puedes ganar experiencia aquí",
                    SystemLanguage.Portuguese => "Você não pode mais ganhar experiência aqui",
                    SystemLanguage.Italian => "Non puoi più guadagnare esperienza qui",
                    _ => "You can no longer gain experience here" // 기본값 (영어)
                };
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] GetLocalizedBaseXPLimitMessage 오류: {ex.Message}");
#endif
                return "You can no longer gain experience here"; // 오류 시 기본값
            }
        }
        
        /// <summary>
        /// 경험치 추가 및 숙련도 변환 (객체 주소 기반)
        /// </summary>
        private void AddExperience(Item item, int xpAmount)
        {
            if (item == null)
                return;
                
            try
            {
                int itemId = item.TypeID;
                string currentLocation = GunMaster.Helpers.ItemLocationHelper.GetItemLocation(item);
                
                // 런타임 객체 주소 기반으로 데이터 가져오기
                var fullData = _dataManager.GetRuntimeProficiencyData(item);
                
                // 데이터가 없으면 새로 생성
                if (fullData == null)
                {
                    fullData = new WeaponProficiencyFullData
                    {
                        itemId = itemId,
                        uniqueId = $"{itemId}_{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item)}_{currentLocation}",
                        currentXP = 0,
                        maxXP = int.MaxValue,
                        proficiencyCount = 0,
                        maxProficiencyCount = 100,
                        proficiency = 0f,
                        lastLocationUpdateTime = Time.timeAsDouble
                    };
                    
                    // 런타임 데이터로 저장
                    _dataManager.SaveRuntimeProficiencyData(item, fullData);
                }
                
                // 베이스가 아닌 맵에서는 항상 경험치 획득, 베이스 맵에서는 5레벨 미만만 허용 (IsRaidMap 대신 IsBaseLevel 사용)
                // LevelManager 있으면 IsBaseLevel, 없으면 씬 이름 기반 IsBaseScene() 사용 (전승 창 등)
                bool isBaseMap = LevelManager.Instance == null ? IsBaseScene() : LevelManager.Instance.IsBaseLevel;
                string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                bool allowBaseXP = false; // 베이스 맵에서 무기 레벨 5 미만으로 허용된 경우만 true
                
                if (isBaseMap)
                {
                    // 전승 후 데이터가 업데이트되었을 수 있으므로, Item.variables에서 직접 로드하여 캐시 문제 방지
                    // GetRuntimeProficiencyData는 내부적으로 ItemVariablesHelper.LoadProficiencyData를 호출하므로 최신 데이터를 반환해야 함
                    // 하지만 확실하게 하기 위해 Item.variables에서 직접 로드
                    var latestFullData = GunMaster.Helpers.ItemVariablesHelper.LoadProficiencyData(item);
                    
                    if (latestFullData != null)
                    {
                        int currentLevel = latestFullData.proficiencyCount;
                        
                        // 현재 레벨이 5 이상이면 허수아비로 더 이상 경험치 획득 불가
                        // (전승으로 올라간 무기도 경험치가 통합되어 레벨이 올라가므로, 현재 레벨만 체크하면 됨)
                        if (currentLevel >= 5)
                        {
#if !DEBUG
                            // 릴리즈 모드에서만 차단 (디버그 모드에서는 제한 해제)
                            // 경험치를 주지 않고 메시지 표시
                            ShowBaseXPLimitMessage();
                            return;
#else
                            UnityEngine.Debug.Log($"[GunMaster] AddExperience: 기지에서 경험치 획득 제한 (디버그 모드 - 제한 해제) - 총기 {itemId}, 현재 레벨: {currentLevel}, 요청 경험치: {xpAmount}, 씬: {currentSceneName}");
#endif
                        }
                        allowBaseXP = true; // 기지이고 레벨 5 미만 → 경험치 허용
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] AddExperience: 기지에서 경험치 획득 허용 - 총기 {itemId}, 현재 레벨: {currentLevel} (< 5), 요청 경험치: {xpAmount}, 씬: {currentSceneName}");
#endif
                    }
#if DEBUG
                    else
                    {
                        UnityEngine.Debug.LogWarning($"[GunMaster] AddExperience: 기지 씬이지만 latestFullData가 null - 총기 {itemId}, 씬: {currentSceneName}");
                    }
#endif
                }

                // 베이스가 아닌 맵에서는 항상 경험치 지급, 베이스 맵에서는 레벨 5 미만만 지급
                bool canGainXP = (LevelManager.Instance != null && !LevelManager.Instance.IsBaseLevel) || allowBaseXP;
                if (!canGainXP)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] AddExperience: 베이스 맵이고 레벨 제한 또는 미허용 - 경험치 미지급, 총기 {itemId}, 씬: {currentSceneName}");
#endif
                    return;
                }

                // 무기 레벨 제한 확인
                if (fullData != null)
                {
                    int currentLevel = fullData.proficiencyCount;
                    var levelLimitMode = ProficiencySettings.LevelLimitMode;
                    int maxLevel = 0;
                    
                    switch (levelLimitMode)
                    {
                        case WeaponLevelLimitMode.Level50:
                            maxLevel = 50;
                            break;
                        case WeaponLevelLimitMode.Level100:
                            maxLevel = 100;
                            break;
                        case WeaponLevelLimitMode.Unlimited:
                        default:
                            maxLevel = int.MaxValue; // 제한없음
                            break;
                    }
                    
                    // 레벨 제한에 도달한 경우 경험치 획득 불가
                    if (currentLevel >= maxLevel)
                    {
                        UnityEngine.Debug.Log($"[GunMaster] AddExperience: 레벨 제한 도달 - 총기 {itemId}, 현재 레벨: {currentLevel}, 최대 레벨: {maxLevel}, 요청 경험치: {xpAmount}");
                        return;
                    }
                }

                int oldXP = fullData.currentXP;
                int oldProficiencyCount = fullData.proficiencyCount;

                int adjustedXPAmount = 0;
                
#if DEBUG
                // 개발 모드 자동 레벨업 기능 제거됨
#endif
                {
                    // 사용자 설정 경험치 획득량 배율 적용
                    float experienceMultiplier = ProficiencySettings.ExperienceMultiplier;
                    float adjustedXPFloat = xpAmount * experienceMultiplier;
                    
                    // 소수점 경험치 누적 시스템: 배율이 1 미만일 때 소수점 경험치를 누적
                    float accumulatedXP = adjustedXPFloat;
                    if (_fractionalXPAccumulator.TryGetValue(itemId, out float existingFractional))
                    {
                        accumulatedXP += existingFractional;
                    }
                    
                    // 누적된 경험치에서 정수 부분만 추출하여 추가
                    adjustedXPAmount = Mathf.FloorToInt(accumulatedXP);
                    float remainingFractional = accumulatedXP - adjustedXPAmount;
                    
                    // 남은 소수점 경험치 저장 (다음 경험치 획득 시 누적)
                    if (remainingFractional > 0.0001f) // 부동소수점 오차 방지
                    {
                        _fractionalXPAccumulator[itemId] = remainingFractional;
                    }
                    else
                    {
                        _fractionalXPAccumulator.Remove(itemId);
                    }

                    // 경험치 추가 (무한 레벨업 지원, 제한 없음)
                    fullData.currentXP = fullData.currentXP + adjustedXPAmount;

#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] AddExperience: 총기 {itemId} (위치: {currentLocation}), 경험치 +{xpAmount} (배율: {experienceMultiplier:F2}x) = {adjustedXPFloat:F2} → +{adjustedXPAmount} (누적 소수점: {remainingFractional:F2}) (이전: {oldXP}, 현재: {fullData.currentXP})");
#endif
                }

                // 경험치를 레벨로 변환 (레벨 스케일링 시스템 사용)
                // proficiencyCount는 레벨을 나타냄 (1부터 시작, 무한대)
                int newProficiencyCount;
                
#if DEBUG
                // 디버그 모드에서 DevModeInstantLevelUp이 활성화되면 proficiencyCount가 이미 업데이트되었을 수 있음
                if (ProficiencySettings.DevModeInstantLevelUp && fullData.proficiencyCount > oldProficiencyCount)
                {
                    // 이미 업데이트된 proficiencyCount 사용
                    newProficiencyCount = fullData.proficiencyCount;
                }
                else
#endif
                {
                    // 일반 모드: currentXP에서 레벨 계산
                    // Rocket 타입은 특별한 경험치 통 사용
                    string? weaponType = GunHelper.GetWeaponType(item);
                    bool isRocket = weaponType == "Rocket";
                    newProficiencyCount = GetLevelFromXP(fullData.currentXP, isRocket);
                }
                
                // 강화된 스탯이 있으면 최소 숙련도 1 이상 보장
                // (이전에 강화가 적용되었지만 경험치가 10 미만인 경우를 처리)
                if (fullData.statBoosts != null && fullData.statBoosts.Count > 0 && newProficiencyCount == 0)
                {
                    newProficiencyCount = 1; // 강화가 있으면 최소 1
                }
                
                // proficiencyCount가 currentXP와 불일치하면 수정
                if (fullData.proficiencyCount != newProficiencyCount)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] AddExperience: proficiencyCount 불일치 수정 - 이전: {fullData.proficiencyCount}, 수정 후: {newProficiencyCount}, currentXP: {fullData.currentXP}, statBoosts: {fullData.statBoosts?.Count ?? 0}");
#endif
                    fullData.proficiencyCount = newProficiencyCount;
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] AddExperience: 숙련도 계산 - 이전: {oldProficiencyCount}, 새로 계산된: {newProficiencyCount}, currentXP: {fullData.currentXP}");
#endif

                // 숙련도가 증가했는지 확인
                if (newProficiencyCount > oldProficiencyCount)
                {
                    int proficiencyIncrease = newProficiencyCount - oldProficiencyCount;

#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] AddExperience: 숙련도 증가! 총기 {itemId}, 숙련도 {oldProficiencyCount} -> {newProficiencyCount} (+{proficiencyIncrease})");
#endif
                    
                    // 스텟 포인트 분배 시스템 활성화 여부에 따라 분기 (개별 설정 우선, 없으면 글로벌 설정 사용)
                    List<(int statHash, float boostPercent)> boostedStats = new List<(int, float)>();
                    
                    // 개별 설정이 있으면 그것을 사용, 없으면 글로벌 설정 사용
                    bool autoStatAllocation = GetAutoStatAllocationForWeapon(fullData);
                    bool isManualMode = !autoStatAllocation;
                    
                    if (isManualMode)
                    {
                        // 수동 분배 모드: 스텟 포인트만 획득, 자동 강화 없음
                        // 중복 지급 방지: 이미 지급된 레벨의 포인트는 계산하지 않음
                        // 데이터 로드 시 이미 계산된 포인트가 있을 수 있으므로, 실제 레벨업에 대해서만 포인트 지급
                        int totalPointsGained = 0;
                        int previousStatPoints = fullData.statPoints; // 현재 포인트 저장
                        
                        for (int i = 0; i < proficiencyIncrease; i++)
                        {
                            int currentLevel = oldProficiencyCount + i + 1; // 현재 레벨 (레벨업 후)
                            int points = GetStatPointsForLevelUp(currentLevel);
                            totalPointsGained += points;
                            
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] AddExperience: 레벨 {currentLevel} 스텟 포인트 획득 - {points}포인트 (누적: {totalPointsGained})");
#endif
                        }
                        
                        // 포인트 추가 (중복 지급 방지: 실제 레벨업에 대해서만 지급)
                        fullData.statPoints += totalPointsGained;
                        
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] AddExperience: 수동 분배 모드 - 이전 포인트: {previousStatPoints}, 획득: {totalPointsGained}, 현재 포인트: {fullData.statPoints}");
#endif
                    }
                    else
                    {
                        // 자동 강화 모드: 기존 로직 실행 (랜덤 스탯 강화)
                        for (int i = 0; i < proficiencyIncrease; i++)
                        {
                            int currentLevel = oldProficiencyCount + i + 1; // 현재 레벨 (레벨업 후)
                            
                            // 레벨별 가중치 시스템 적용
                            int statBoostCount = GetStatBoostCountForLevel(currentLevel);
                            
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] AddExperience: 레벨 {currentLevel} 스탯 강화 - {statBoostCount}개 스탯 강화 적용");
#endif
                            
                            // 여러 스탯 강화 적용
                            for (int j = 0; j < statBoostCount; j++)
                            {
                                var boostResult = ApplyRandomStatBoost(item, fullData.uniqueId);
                                if (boostResult.HasValue)
                                {
                                    boostedStats.Add(boostResult.Value);
                                }
                            }
                        }
                    }
                    
                    // ApplyRandomStatBoost가 저장한 최신 데이터를 다시 가져오기
                    // (ApplyRandomStatBoost는 내부에서 GetRuntimeProficiencyData를 호출하여 별도의 fullData 인스턴스를 사용하므로,
                    //  AddExperience의 fullData와 동기화되지 않을 수 있음)
                    var updatedFullData = _dataManager.GetRuntimeProficiencyData(item);
                    if (updatedFullData != null)
                    {
                        // randomBoosts와 investedBoosts를 최신 데이터로 업데이트
                        if (updatedFullData.randomBoosts != null && updatedFullData.randomBoosts.Count > 0)
                        {
                            fullData.randomBoosts = new Dictionary<int, float>(updatedFullData.randomBoosts);
                        }
                        if (updatedFullData.investedBoosts != null && updatedFullData.investedBoosts.Count > 0)
                        {
                            fullData.investedBoosts = new Dictionary<int, float>(updatedFullData.investedBoosts);
                        }
                        if (updatedFullData.statBoosts != null && updatedFullData.statBoosts.Count > 0)
                        {
                            fullData.statBoosts = new Dictionary<int, float>(updatedFullData.statBoosts);
                        }
                        if (updatedFullData.originalStats != null && updatedFullData.originalStats.Count > 0)
                        {
                            fullData.originalStats = new Dictionary<int, float>(updatedFullData.originalStats);
                        }
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] AddExperience: ApplyRandomStatBoost 후 데이터 동기화 - randomBoosts={fullData.randomBoosts?.Count ?? 0}, statBoosts={fullData.statBoosts?.Count ?? 0}");
#endif
                    }
                    
                    // 레벨 상승 표시 (UI에 알림) - 강화된 스탯 정보 포함
                    try
                    {
                        var uiDisplay = WeaponProficiencyUIDisplay.Instance;
                        if (uiDisplay != null)
                        {
                            uiDisplay.ShowLevelUp(itemId, newProficiencyCount, boostedStats);
                        }
                    }
                    catch (Exception levelUpEx)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] AddExperience: 레벨 상승 표시 오류 (무시됨): {levelUpEx.Message}");
#endif
                    }
                    
                    // 주의: RestoreWeaponStats를 호출하면 원본 값으로 되돌린 후 다시 적용하므로,
                    // ApplyRandomStatBoost 후에는 호출하면 안 됨 (이미 ApplyStatModifier로 적용되었으므로)
                    // RestoreWeaponStats(item); // 제거 - 이미 ApplyStatModifier로 적용됨

                    // 숙련도 업데이트
                    UpdateProficiency(fullData);
                    
                    // 플레이어 숙련도 시스템에 레벨업 알림 (마일스톤 기록용)
                    try
                    {
                        var playerProficiencySystem = GunMaster.Systems.PlayerProficiency.PlayerProficiencySystem.Instance;
                        if (playerProficiencySystem != null)
                        {
                            playerProficiencySystem.OnWeaponLevelUp(item, newProficiencyCount, oldProficiencyCount);
                        }
                    }
                    catch (Exception levelUpNotifyEx)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] AddExperience: 레벨업 알림 오류 (무시됨): {levelUpNotifyEx.Message}");
#endif
                    }
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] AddExperience: 숙련도 증가 없음 - 이전: {oldProficiencyCount}, 현재: {newProficiencyCount}");
#endif
                }

                // 경험치나 숙련도가 변경되었으므로 즉시 저장 (런타임 데이터로 저장)
                // ApplyRandomStatBoost에서 이미 저장했지만, 경험치 변경사항도 반영하기 위해 다시 저장
                // 단, 스텟 강화 데이터가 없으면 Item.variables에서 다시 로드하여 보존
                if ((fullData.randomBoosts == null || fullData.randomBoosts.Count == 0) &&
                    (fullData.investedBoosts == null || fullData.investedBoosts.Count == 0))
                {
                    // 스텟 강화 데이터가 없으면 Item.variables에서 다시 로드
                    var reloadedData = _dataManager.GetRuntimeProficiencyData(item);
                    if (reloadedData != null)
                    {
                        // 스텟 강화 데이터 보존
                        if (reloadedData.randomBoosts != null && reloadedData.randomBoosts.Count > 0)
                        {
                            fullData.randomBoosts = new Dictionary<int, float>(reloadedData.randomBoosts);
                        }
                        if (reloadedData.investedBoosts != null && reloadedData.investedBoosts.Count > 0)
                        {
                            fullData.investedBoosts = new Dictionary<int, float>(reloadedData.investedBoosts);
                        }
                        if (reloadedData.originalStats != null && reloadedData.originalStats.Count > 0)
                        {
                            fullData.originalStats = new Dictionary<int, float>(reloadedData.originalStats);
                        }
                        if (reloadedData.statBoosts != null && reloadedData.statBoosts.Count > 0)
                        {
                            fullData.statBoosts = new Dictionary<int, float>(reloadedData.statBoosts);
                        }
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] AddExperience: 스텟 강화 데이터 복원 - randomBoosts={fullData.randomBoosts?.Count ?? 0}, investedBoosts={fullData.investedBoosts?.Count ?? 0}");
#endif
                    }
                }
                
                _dataManager.SaveRuntimeProficiencyData(item, fullData);
                
                // 경험치 증가 표시를 위해 UI에 알림 (배율이 적용된 값 표시)
                try
                {
                    var uiDisplay = WeaponProficiencyUIDisplay.Instance;
                    if (uiDisplay != null)
                    {
                        uiDisplay.ShowXPGain(itemId, adjustedXPAmount);
                    }
                }
                catch (Exception uiEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] AddExperience: 경험치 증가 표시 오류 (무시됨): {uiEx.Message}");
#endif
                }
                
                // 현재 표시 중인 아이템이 이 아이템이면 UI 업데이트
                if (ItemHoveringUI.Instance != null && ItemHoveringUI.Shown && ItemHoveringUI.DisplayingItemID == itemId)
                {
                    // UI 업데이트를 위해 WeaponProficiencyUIDisplay에 직접 요청
                    try
                    {
                        var uiDisplay = WeaponProficiencyUIDisplay.Instance;
                        if (uiDisplay != null)
                        {
                            uiDisplay.RefreshItemDisplay(ItemHoveringUI.Instance, item);
                        }
                    }
                    catch (Exception uiEx)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] AddExperience: UI 업데이트 오류 (무시됨): {uiEx.Message}");
#endif
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] AddExperience: 데이터 저장 완료 - itemId: {itemId}, 위치: {currentLocation}, currentXP: {fullData.currentXP}, proficiencyCount: {fullData.proficiencyCount}");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] AddExperience 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 숙련도 업데이트 (비율 계산 및 단계 확인)
        /// </summary>
        private void UpdateProficiency(WeaponProficiencyFullData fullData)
        {
            try
            {
                // 숙련도 비율 계산 (0.0 ~ 1.0)
                fullData.proficiency = fullData.proficiencyCount / (float)fullData.maxProficiencyCount;

                // 단계 확인
                ProficiencyStage newStage = GetStageFromProficiency(fullData.proficiency);
                if (newStage != fullData.currentStage && newStage > fullData.currentStage)
                {
                    fullData.currentStage = newStage;
                }

                // 숙련도가 업데이트되었으므로 즉시 저장
                _dataManager.SaveWeaponProficiencyFullData(fullData, immediateSave: true);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] UpdateProficiency 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 숙련도에서 단계 계산
        /// </summary>
        private ProficiencyStage GetStageFromProficiency(float proficiency)
        {
            if (proficiency >= 0.75f) return ProficiencyStage.Master;
            if (proficiency >= 0.50f) return ProficiencyStage.Pro;
            if (proficiency >= 0.20f) return ProficiencyStage.Expert;
            if (proficiency > 0f) return ProficiencyStage.Beginner;
            return ProficiencyStage.None;
        }

        /// <summary>
        /// 랜덤 능력치 상승 적용 (증가 스탯만)
        /// 디버그 모드일 때는 모든 스탯을 강화하고, 일반 모드일 때는 랜덤 스탯 하나만 강화
        /// </summary>
        /// <param name="item">강화할 아이템</param>
        /// <param name="uniqueId">사용할 uniqueId (null이면 새로 생성)</param>
        /// <returns>강화된 스탯 정보 (statHash, boostPercent), 실패 시 null</returns>
        private (int statHash, float boostPercent)? ApplyRandomStatBoost(Item item, string? uniqueId = null)
        {
            if (item == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] ApplyRandomStatBoost: 아이템이 null입니다.");
#endif
                return null;
            }
            
            try
            {
                int itemId = item.TypeID;
                string currentLocation = GunMaster.Helpers.ItemLocationHelper.GetItemLocation(item);
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 총기 {itemId} 강화 시작");
#endif

                // 런타임 객체 주소 기반으로 데이터 가져오기
                var fullData = _dataManager.GetRuntimeProficiencyData(item);
                if (fullData == null)
                {
                    // 데이터가 없으면 새로 생성
                    // 유니크 ID가 없으면 생성 (복원을 위한 매칭에 사용)
                    string? existingUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(item);
                    if (string.IsNullOrEmpty(existingUniqueId))
                    {
                        existingUniqueId = GunMaster.Helpers.ItemVariablesHelper.GenerateUniqueId();
                        GunMaster.Helpers.ItemVariablesHelper.SetUniqueId(item, existingUniqueId);
                    }
                    
                    fullData = new WeaponProficiencyFullData
                    {
                        itemId = itemId,
                        uniqueId = existingUniqueId,
                        lastLocationUpdateTime = Time.timeAsDouble
                    };
                    // 런타임 데이터로 저장
                    _dataManager.SaveRuntimeProficiencyData(item, fullData);
                }
                else
                {
                    // 유니크 ID가 없으면 생성 (복원을 위한 매칭에 사용)
                    if (string.IsNullOrEmpty(fullData.uniqueId))
                    {
                        string newUniqueId = GunMaster.Helpers.ItemVariablesHelper.GenerateUniqueId();
                        fullData.uniqueId = newUniqueId;
                        GunMaster.Helpers.ItemVariablesHelper.SetUniqueId(item, newUniqueId);
                    }
                    
                    // 위치가 변경되었는지 확인
                    string savedLocation = GunMaster.Helpers.ItemUniqueIdMatcher.ExtractLocationFromUniqueId(fullData.uniqueId);
                    if (savedLocation != currentLocation)
                    {
                        fullData.lastLocationUpdateTime = Time.timeAsDouble;
                    }
                }
                
                // statBoosts, randomBoosts, investedBoosts, originalStats 초기화 확인
                if (fullData.statBoosts == null)
                {
                    fullData.statBoosts = new Dictionary<int, float>();
                }
                if (fullData.randomBoosts == null)
                {
                    fullData.randomBoosts = new Dictionary<int, float>();
                }
                if (fullData.investedBoosts == null)
                {
                    fullData.investedBoosts = new Dictionary<int, float>();
                }
                if (fullData.originalStats == null)
                {
                    fullData.originalStats = new Dictionary<int, float>();
                }

                // 아이템에서 사용 가능한 증가 스탯 목록 가져오기
                List<int> availableStats = StatBoostSystem.GetAvailableIncreaseStats(item);
                if (availableStats.Count == 0)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 총기 {itemId}에 사용 가능한 증가 스탯이 없음");
#endif
                    return null;
                }

                // 무기 타입별 상승량 범위 가져오기 (총기 또는 근접 무기)
                string? weaponType = GunHelper.GetWeaponType(item);
                var (minIncrease, maxIncrease) = StatBoostSystem.GetStatBoostRange(weaponType);

                // 가중치 기반 스탯 선택 (감소 스탯이 -90% 이상 도달한 경우 확률 절반)
                // 이동속도와 조준 이동 스탯은 확률을 많이 줄임
                // 감소 스탯이 -90% 이상 도달했는지 확인하고 가중치 적용
                List<(int statHash, float weight)> weightedStats = new List<(int, float)>();
                float totalWeight = 0f;
                
                // 이동속도와 조준 이동 스탯 해시
                int moveSpeedMultiplierHash = "MoveSpeedMultiplier".GetHashCode();
                int adsWalkSpeedMultiplierHash = "AdsWalkSpeedMultiplier".GetHashCode();
                
                foreach (int statHash in availableStats)
                {
                    float weight = 1.0f; // 기본 가중치
                    
                    // 이동속도와 조준 이동 스탯은 가중치를 많이 줄임 (0.1 = 10% 확률)
                    if (statHash == moveSpeedMultiplierHash || statHash == adsWalkSpeedMultiplierHash)
                    {
                        weight = 0.1f;
                    }
                    else
                    {
                        bool isDecreaseStat = StatBoostSystem.DecreaseStats.Contains(statHash);
                        if (isDecreaseStat && fullData.statBoosts != null && fullData.statBoosts.ContainsKey(statHash))
                        {
                            // 감소 스탯이고 현재 강화량이 90% 이상인 경우
                            float currentBoost = fullData.statBoosts[statHash];
                            if (currentBoost >= 90f)
                            {
                                // 가중치 0.5 (확률 절반)
                                weight = 0.5f;
                            }
                        }
                    }
                    
                    weightedStats.Add((statHash, weight));
                    totalWeight += weight;
                }
                
                // 랜덤 선택을 위해 weightedStats 리스트를 랜덤하게 섞기 (Fisher-Yates shuffle)
                // 이렇게 하면 리스트 순서에 따른 편향을 방지할 수 있습니다
                for (int i = weightedStats.Count - 1; i > 0; i--)
                {
                    int j = UnityEngine.Random.Range(0, i + 1);
                    var temp = weightedStats[i];
                    weightedStats[i] = weightedStats[j];
                    weightedStats[j] = temp;
                }
                
                // 랜덤 스탯 하나만 강화 (디버그 모드와 릴리즈 모드 동일)
                int selectedStatHash = availableStats.Count > 0 ? availableStats[0] : 0; // 기본값 (반환용)
                float boostPercent = 0f; // 반환용
                
                // 가중치 기반 랜덤 선택
                if (weightedStats.Count == 0 || totalWeight <= 0f)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyRandomStatBoost: 가중치 리스트가 비어있거나 총 가중치가 0입니다 - availableStats.Count={availableStats.Count}, weightedStats.Count={weightedStats.Count}, totalWeight={totalWeight}");
#endif
                    return null;
                }
                
                float randomValue = UnityEngine.Random.Range(0f, totalWeight);
                float cumulativeWeight = 0f;
                
                foreach (var (statHash, weight) in weightedStats)
                {
                    cumulativeWeight += weight;
                    if (randomValue <= cumulativeWeight)
                    {
                        selectedStatHash = statHash;
                        break;
                    }
                }
                
                // 선택된 스탯이 유효한지 확인 (혹시 모를 안전장치)
                if (selectedStatHash == 0 || !availableStats.Contains(selectedStatHash))
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyRandomStatBoost: 선택된 스탯이 유효하지 않습니다 - selectedStatHash={selectedStatHash}, availableStats.Count={availableStats.Count}");
#endif
                    // 폴백: 첫 번째 사용 가능한 스탯 선택
                    if (availableStats.Count > 0)
                    {
                        selectedStatHash = availableStats[0];
                    }
                    else
                    {
                        return null;
                    }
                }

#if DEBUG
                string selectedStatName = StatLocalizationHelper.GetLocalizedStatName(selectedStatHash, item) ?? $"Stat_{selectedStatHash}";
                bool isMelee = GunHelper.IsMeleeWeapon(item);
                string weaponTypeName = isMelee ? "근접 무기" : (weaponType ?? "알 수 없음");
                UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: {(isMelee ? "근접 무기" : "총기")} {itemId} ({weaponTypeName}) - 사용 가능한 스탯 {availableStats.Count}개 중 '{selectedStatName}' (해시:{selectedStatHash}) 선택");
#endif

                // 스탯 상승량 계산
                // Capacity는 정수 단위로 강화 (최소 단위 1)
                bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(selectedStatHash);
                bool isFixedIncrementStat = StatBoostSystem.FixedIncrementStats.Contains(selectedStatHash);
                
                if (isIntegerStat)
                {
                    // 탄창 용량: 정수 단위 강화 (레벨별 고정값)
                    // 100레벨 이하: +1 고정
                    // 101레벨 이상: +2 고정
                    int currentLevel = fullData.proficiencyCount;
                    if (currentLevel <= 100)
                    {
                        boostPercent = 1f;
                    }
                    else
                    {
                        boostPercent = 2f;
                    }
                    
                    // 사용자 설정 강화 배율은 적용하지 않음 (밸런스 조정)
                    // float enhancementMultiplier = ProficiencySettings.EnhancementMultiplier;
                    // boostPercent *= enhancementMultiplier;
                    
                    // 정수 스탯은 반올림하여 정수값으로 변환
                    boostPercent = Mathf.RoundToInt(boostPercent);
                    
                    // 최소 1은 보장
                    boostPercent = Mathf.Max(1f, boostPercent);
                }
                else if (isFixedIncrementStat)
                {
                    // 고정 증가량 스탯: EnhancementMultiplier 적용
                    // 랜덤 강화는 항상 고정 범위를 사용 (수동 투자 횟수와 무관)
                    // 이동 속도 계수: 0.01~0.05 범위
                    // 조준 이동 배율: 0.01~0.05 범위
                    boostPercent = UnityEngine.Random.Range(0.01f, 0.05f);
                    
                    // 사용자 설정 강화 배율 적용
                    float enhancementMultiplier = ProficiencySettings.EnhancementMultiplier;
                    boostPercent *= enhancementMultiplier;
                }
                else
                {
                    // 일반 스탯: 퍼센트 기반 강화
                    float enhancementMultiplier = ProficiencySettings.EnhancementMultiplier;
                    
                    // 강화 배율 적용 로직:
                    // - 1배율 이상: 최대값만 배율 적용, 최소값은 그대로 유지
                    // - 1배율 미만: 최소값과 최대값 모두 배율 적용
                    float adjustedMaxIncrease = maxIncrease;
                    float adjustedMinIncrease = minIncrease;
                    if (enhancementMultiplier >= 1.0f)
                    {
                        // 1배율 이상: 최대값만 배율 적용
                        adjustedMaxIncrease = maxIncrease * enhancementMultiplier;
                        // adjustedMinIncrease는 그대로 유지 (minIncrease 값 사용)
                    }
                    else
                    {
                        // 1배율 미만: 최소값과 최대값 모두 배율 적용
                        adjustedMinIncrease = minIncrease * enhancementMultiplier;
                        adjustedMaxIncrease = maxIncrease * enhancementMultiplier;
                    }
                    
                    boostPercent = UnityEngine.Random.Range(adjustedMinIncrease, adjustedMaxIncrease);
                    
                    // 레벨에 따른 성능 향상률 배율 적용
                    int currentLevel = fullData.proficiencyCount;
                    float performanceMultiplier = GetPerformanceBoostMultiplier(currentLevel);
                    boostPercent *= performanceMultiplier;
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 레벨 {currentLevel}에 따른 성능 향상률 배율 {performanceMultiplier:F2}, 랜덤 범위 - min={adjustedMinIncrease:F2}%, max={adjustedMaxIncrease:F2}% (원본 min={minIncrease:F2}%, max={maxIncrease:F2}%, 배율={enhancementMultiplier:F2}x) - 최종 강화량: {boostPercent:F2}%");
#endif
                }
                
#if DEBUG
                if (isIntegerStat)
                {
                    UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 정수 스탯 강화 - 최종 강화량: +{(int)boostPercent}");
                }
#endif

                // 원본 스탯 값 가져오기 (저장된 데이터에서 먼저 확인)
                float? originalValueNullable = null;
                
                // 먼저 저장된 데이터의 originalStats에서 가져오기
                if (fullData.originalStats != null && fullData.originalStats.ContainsKey(selectedStatHash))
                {
                    originalValueNullable = fullData.originalStats[selectedStatHash];
                }
                // 없으면 현재 값을 원본으로 저장 (첫 적용 시)
                if (!originalValueNullable.HasValue)
                {
                    var stat = item.GetStat(selectedStatHash);
                    if (stat != null)
                    {
                        originalValueNullable = stat.BaseValue;
                        
                        // fullData.originalStats에 저장
                        if (fullData.originalStats == null)
                        {
                            fullData.originalStats = new Dictionary<int, float>();
                        }
                        fullData.originalStats[selectedStatHash] = stat.BaseValue;
                        
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 현재 값을 원본으로 저장 - statHash={selectedStatHash}, 원본={stat.BaseValue:F2}");
#endif
                    }
                }
                
                if (!originalValueNullable.HasValue)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyRandomStatBoost: 원본 값을 찾을 수 없어 스탯 강화를 건너뜁니다 - statHash={selectedStatHash}");
#endif
                    return null;
                }
                
                float originalValue = originalValueNullable.Value;

                // 누적 상승량 저장 (랜덤 강화로 저장)
                if (fullData.statBoosts == null)
                {
                    fullData.statBoosts = new Dictionary<int, float>();
                }
                if (fullData.randomBoosts == null)
                {
                    fullData.randomBoosts = new Dictionary<int, float>();
                }
                if (fullData.investedBoosts == null)
                {
                    fullData.investedBoosts = new Dictionary<int, float>();
                }
                if (!fullData.statBoosts.ContainsKey(selectedStatHash))
                {
                    fullData.statBoosts[selectedStatHash] = 0f;
                }
                if (!fullData.randomBoosts.ContainsKey(selectedStatHash))
                {
                    fullData.randomBoosts[selectedStatHash] = 0f;
                }
                if (!fullData.investedBoosts.ContainsKey(selectedStatHash))
                {
                    fullData.investedBoosts[selectedStatHash] = 0f;
                }
                
                // 랜덤 강화에 추가 (investedBoosts에 있는 값은 제외)
                float existingInvestedBoost = fullData.investedBoosts[selectedStatHash];
                float currentRandomBoost = fullData.randomBoosts[selectedStatHash];
                
                // 정수 스탯의 경우 저장 시에도 정수값으로 변환
                float randomBoostToAdd = boostPercent;
                if (isIntegerStat)
                {
                    randomBoostToAdd = Mathf.RoundToInt(randomBoostToAdd);
                }
                
                // 랜덤 강화량 누적
                fullData.randomBoosts[selectedStatHash] = currentRandomBoost + randomBoostToAdd;
                
                // 전체 강화량 = 랜덤 강화량 + 투자 강화량
                float totalBoost = fullData.randomBoosts[selectedStatHash] + existingInvestedBoost;
                
                // 정수 스탯의 경우 최종 값도 정수로 변환
                if (isIntegerStat)
                {
                    totalBoost = Mathf.RoundToInt(totalBoost);
                }
                
                fullData.statBoosts[selectedStatHash] = totalBoost;

                // 스탯 적용 (원본 값과 uniqueId를 명시적으로 전달)
                ApplyStatModifierWithOriginalValue(item, selectedStatHash, fullData.statBoosts[selectedStatHash], itemId, fullData.uniqueId, originalValue);
                
#if DEBUG
                string statName = StatLocalizationHelper.GetLocalizedStatName(selectedStatHash) ?? $"Stat_{selectedStatHash}";
                var currentStat = item.GetStat(selectedStatHash);
                float currentValue = currentStat?.BaseValue ?? 0f;
                
                // Capacity는 정수 단위로 표시
                if (StatBoostSystem.IntegerStats.Contains(selectedStatHash))
                {
                    UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 스탯 {statName} (해시:{selectedStatHash}), 상승량 +{(int)boostPercent}, 누적 +{(int)fullData.statBoosts[selectedStatHash]}, 원본값:{(int)originalValue}, 현재값:{(int)currentValue}");
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 스탯 {statName} (해시:{selectedStatHash}), 상승량 +{boostPercent:F2}%, 누적 +{fullData.statBoosts[selectedStatHash]:F2}%, 원본값:{originalValue:F2}, 현재값:{currentValue:F2}");
                }
#endif

                // 스탯 강화가 적용되었으므로 즉시 저장 (런타임 데이터로 저장)
                // 주의: RestoreWeaponStats를 호출하면 원본 값으로 되돌린 후 다시 적용하므로,
                // 저장 후 호출하면 안 됨 (이미 ApplyStatModifier로 적용되었으므로)
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 일반 모드 저장 전 - randomBoosts={fullData.randomBoosts?.Count ?? 0}, statBoosts={fullData.statBoosts?.Count ?? 0}, selectedStatHash={selectedStatHash}");
#endif
                _dataManager.SaveRuntimeProficiencyData(item, fullData);
                
#if DEBUG
                // 저장 완료 상태 확인
                int statBoostsCount = fullData.statBoosts?.Count ?? 0;
                int originalStatsCount = fullData.originalStats?.Count ?? 0;
                int randomBoostsCount = fullData.randomBoosts?.Count ?? 0;
                UnityEngine.Debug.Log($"[GunMaster] ApplyRandomStatBoost: 저장 완료 - statBoosts={statBoostsCount}개, randomBoosts={randomBoostsCount}개, originalStats={originalStatsCount}개");
#endif
                
                // UI 업데이트 트리거 (현재 표시 중인 아이템이면 즉시 업데이트)
                try
                {
                    if (ItemHoveringUI.Instance != null && ItemHoveringUI.Shown && ItemHoveringUI.DisplayingItemID == itemId)
                    {
                        var uiDisplay = WeaponProficiencyUIDisplay.Instance;
                        if (uiDisplay != null)
                        {
                            uiDisplay.RefreshItemDisplay(ItemHoveringUI.Instance, item);
                        }
                    }
                }
                catch (Exception uiEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyRandomStatBoost: UI 업데이트 오류 (무시됨): {uiEx.Message}");
#endif
                }
                
                // 인벤토리 레벨 배지 업데이트 (즉시 표시)
                try
                {
                    var badgeSystem = InventoryLevelBadgeSystem.Instance;
                    if (badgeSystem != null)
                    {
                        badgeSystem.RefreshAllBadges();
                    }
                }
                catch (Exception badgeEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyRandomStatBoost: 배지 업데이트 오류 (무시됨): {badgeEx.Message}");
#endif
                }
                
                // 스탯 강화 목표 확인 (자동 분배 모드에서도 목표 달성 알림 표시)
                try
                {
                    var playerProficiencySystem = GunMaster.Systems.PlayerProficiency.PlayerProficiencySystem.Instance;
                    if (playerProficiencySystem != null)
                    {
                        // 현재 강화량을 퍼센트로 계산
                        float currentBoostPercent = 0f;
                        bool isIntegerStatForGoal = StatBoostSystem.IntegerStats.Contains(selectedStatHash);
                        bool isDecreaseStatForGoal = StatBoostSystem.DecreaseStats.Contains(selectedStatHash);
                        bool isFixedIncrementStatForGoal = StatBoostSystem.FixedIncrementStats.Contains(selectedStatHash);
                        
                        if (isIntegerStatForGoal)
                        {
                            // 정수 스탯: 절대값 그대로 사용
                            currentBoostPercent = fullData.statBoosts[selectedStatHash];
                        }
                        else if (isFixedIncrementStatForGoal && originalValue > 0f)
                        {
                            // 고정 증가량 스탯 (이동속도 계수, 조준 이동 계수): statBoosts에는 절대값 증가량이 저장되어 있음
                            // 하지만 목표 달성 체크는 비율(%)로 해야 하므로 원본값과 현재값을 비교하여 비율 계산
                            var fixedIncrementStat = item.GetStat(selectedStatHash);
                            float fixedIncrementValue = fixedIncrementStat?.BaseValue ?? originalValue;
                            
                            // 증가 비율 계산: (현재 - 원본) / 원본 * 100
                            // 예: 원본 0.5, 현재 0.75이면 (0.75 - 0.5) / 0.5 * 100 = 50%
                            currentBoostPercent = ((fixedIncrementValue - originalValue) / originalValue) * 100f;
                        }
                        else if (isDecreaseStatForGoal && originalValue > 0f)
                        {
                            // 감소 스탯: 원본 값과 현재 값을 비교하여 실제 감소 비율 계산
                            var decreaseStat = item.GetStat(selectedStatHash);
                            float decreaseValue = decreaseStat?.BaseValue ?? originalValue;
                            
                            // 감소 비율 계산: (원본 - 현재) / 원본 * 100
                            // 예: 원본 0.30, 현재 0.15이면 (0.30 - 0.15) / 0.30 * 100 = 50%
                            currentBoostPercent = ((originalValue - decreaseValue) / originalValue) * 100f;
                        }
                        else
                        {
                            // 일반 증가 스탯: statBoosts에는 이미 비율(%)이 저장되어 있음
                            // statBoosts 값이 이미 퍼센트이므로 그대로 사용
                            currentBoostPercent = fullData.statBoosts[selectedStatHash];
                        }
                        
                        // 스탯 강화 목표 확인
                        playerProficiencySystem.OnStatInvested(item, selectedStatHash, currentBoostPercent);
                    }
                }
                catch (Exception goalEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyRandomStatBoost: 목표 확인 오류 (무시됨): {goalEx.Message}");
#endif
                }
                
                // 강화된 스탯 정보 반환
                return (selectedStatHash, boostPercent);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ApplyRandomStatBoost 오류: {ex}");
#endif
                return null;
            }
        }

        /// <summary>
        /// 장착된 아이템 찾기
        /// </summary>
        private Item? FindEquippedItem(int itemId)
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return null;

                // 슬롯의 아이템 확인 (우선순위: 슬롯에 장착된 아이템)
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && slot.Content.TypeID == itemId)
                        {
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] FindEquippedItem: 총기 {itemId}를 슬롯에서 찾음");
#endif
                            return slot.Content;
                        }
                    }
                }

                // 인벤토리의 아이템 확인
                if (player.CharacterItem.Inventory != null)
                {
                    foreach (Item item in player.CharacterItem.Inventory)
                    {
                        if (item != null && item.TypeID == itemId)
                        {
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] FindEquippedItem: 총기 {itemId}를 인벤토리에서 찾음");
#endif
                            return item;
                        }
                    }
                }

#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] FindEquippedItem: 총기 {itemId}를 찾을 수 없음");
#endif
                return null;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] FindEquippedItem 오류: {ex}");
#endif
                return null;
            }
        }

        /// <summary>
        /// 스탯 모디파이어 적용 (원본 값과 uniqueId를 명시적으로 전달)
        /// </summary>
        private void ApplyStatModifierWithOriginalValue(Item item, int statHash, float totalBoostAmount, int expectedItemId, string uniqueId, float originalValue)
        {
            try
            {
                // 아이템 ID 검증
                int actualItemId = item.TypeID;
                if (actualItemId != expectedItemId)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyStatModifierWithOriginalValue: 아이템 ID 불일치 - 예상: {expectedItemId}, 실제: {actualItemId}. 스탯 적용을 건너뜁니다.");
#endif
                    return;
                }

                var stat = item.GetStat(statHash);
                if (stat == null)
                    return;

                // 먼저 원본 값으로 복원 (이미 강화가 적용된 상태일 수 있으므로)
                stat.BaseValue = originalValue;
                
                // 원본 값 저장 (데이터 매니저에도 저장)
                _dataManager.SaveOriginalStat(uniqueId, statHash, originalValue);

                // 정수 단위로 강화되는 스탯 (Capacity 등)
                bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
                
                // 고정 증가량 스탯 (MoveSpeedMultiplier, AdsWalkSpeedMultiplier)
                bool isFixedIncrementStat = StatBoostSystem.FixedIncrementStats.Contains(statHash);
                
                // 최소 증가량이 필요한 스탯들 (CritRate, ArmorPiercing)
                int critRateHash = "CritRate".GetHashCode();
                int armorPiercingHash = "ArmorPiercing".GetHashCode();
                bool isMinimumIncrementStat = (statHash == critRateHash || statHash == armorPiercingHash);
                
                // 조준 이동 배율 해시
                int adsWalkSpeedMultiplierHash = "AdsWalkSpeedMultiplier".GetHashCode();
                int moveSpeedMultiplierHash = "MoveSpeedMultiplier".GetHashCode();
                
                float newValue;
                if (isIntegerStat)
                {
                    // 정수 단위 스탯: 원본 값에 정수 값 추가
                    newValue = originalValue + totalBoostAmount;
                    
                    // 최소값 보장 (1 이상)
                    if (newValue < 1f)
                        newValue = 1f;
                }
                else if (isFixedIncrementStat)
                {
                    // 고정 증가량 스탯: 원본 값에 절대값 추가 (totalBoostAmount는 누적 절대값)
                    // totalBoostAmount는 이미 0.1씩 누적된 값 (예: 3번 강화 시 0.3)
                    newValue = originalValue + totalBoostAmount;
                    
                    // 조준 이동 배율은 최대치 제한 (이동속도의 80%)
                    if (statHash == adsWalkSpeedMultiplierHash)
                    {
                        // 이동속도 배율 가져오기
                        var moveSpeedStat = item.GetStat(moveSpeedMultiplierHash);
                        if (moveSpeedStat != null)
                        {
                            float moveSpeedValue = moveSpeedStat.BaseValue;
                            // 최대치는 이동속도의 80%
                            float maxValue = moveSpeedValue * 0.8f;
                            newValue = Mathf.Min(newValue, maxValue);
                        }
                    }

                    // 최소값 보장 (0.1 이상)
                    if (newValue < 0.1f)
                        newValue = 0.1f;
                }
                else
                {
                    // 감소해야 좋은 스탯들 (ReloadTime, ScatterFactor, RecoilScale 등)
                    bool isDecreaseStat = StatBoostSystem.DecreaseStats.Contains(statHash);
                    
                    if (isDecreaseStat)
                    {
                        // 감소 스탯: 원본 값에 비율 적용하여 감소
                        // 최대 90%까지만 감소하도록 제한 (100% 감소 방지)
                        float clampedBoostAmount = Mathf.Min(totalBoostAmount, 90f);
                        newValue = originalValue * (1f - clampedBoostAmount / 100f);
                        
                        // 최소값 보장 (0.01f 이상)
                        if (newValue < 0.01f)
                            newValue = 0.01f;
                    }
                    else
                    {
                        // 증가 스탯: 원본 값에 비율 적용
                        newValue = originalValue * (1f + totalBoostAmount / 100f);
                        
                        // CritRate와 ArmorPiercing은 최소 0.01씩 증가 보장
                        // 누적 강화 비율을 고려하여 최소 증가량 계산
                        if (isMinimumIncrementStat)
                        {
                            // totalBoostAmount는 누적 강화 비율(%)이므로,
                            // 비율 기반 계산: newValue = originalValue * (1 + totalBoostAmount / 100)
                            // 하지만 최소 증가량을 보장하기 위해:
                            // 1. 비율 기반 계산값
                            float ratioBasedValue = newValue;
                            
                            // 2. 최소 증가량 기반 계산값
                            // 각 강화마다 최소 0.01씩 증가해야 하므로,
                            // 강화 횟수를 추정: totalBoostAmount를 평균 강화량(약 1.2~1.5%)으로 나눔
                            // 더 보수적으로 평균 1.0%로 가정하여 최소 증가량 보장
                            float averageBoostPerLevel = 1.0f; // 평균 강화량 1.0%로 가정
                            float estimatedLevels = Mathf.Max(1f, totalBoostAmount / averageBoostPerLevel);
                            float minimumIncrementPerLevel = 0.01f;
                            float minimumTotalIncrement = originalValue + (estimatedLevels * minimumIncrementPerLevel);
                            
                            // 두 값 중 큰 값 사용 (비율 기반 계산과 최소 증가량 중 큰 값)
                            newValue = Mathf.Max(ratioBasedValue, minimumTotalIncrement);
                        }
                    }
                }
                
                stat.BaseValue = newValue;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ApplyStatModifierWithOriginalValue 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 스탯 모디파이어 적용
        /// BaseValue를 직접 수정하여 스탯 강화 적용
        /// </summary>
        private void ApplyStatModifier(Item item, int statHash, float totalBoostAmount, int expectedItemId)
        {
            try
            {
                // 아이템 ID 검증: 전달받은 아이템이 실제로 강화하려는 아이템인지 확인
                int actualItemId = item.TypeID;
                if (actualItemId != expectedItemId)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ApplyStatModifier: 아이템 ID 불일치 - 예상: {expectedItemId}, 실제: {actualItemId}. 스탯 적용을 건너뜁니다.");
#endif
                    return;
                }

                var stat = item.GetStat(statHash);
                if (stat == null)
                    return;

                // 고유 ID 생성 (위치 변경 체크 포함)
                string uniqueId = GunMaster.Helpers.ItemUniqueIdHelper.GetUniqueIdWithLocationCheck(item, _dataManager);
                int itemId = item.TypeID;
                
                // 원본 값 가져오기
                float? originalValueNullable = _dataManager.GetOriginalStat(uniqueId, statHash);
                float originalValue;
                
                // 원본 값이 저장되어 있는지 확인
                if (originalValueNullable.HasValue)
                {
                    originalValue = originalValueNullable.Value;
                }
                else
                {
                    // 원본 값이 없으면 현재 값을 원본으로 저장
                    // 하지만 이미 강화가 적용된 상태라면 문제가 될 수 있음
                    // 저장된 데이터에서 원본 값을 찾아보기
                    var fullData = _dataManager.GetWeaponProficiencyFullData(uniqueId);
                    if (fullData != null && fullData.originalStats != null && fullData.originalStats.ContainsKey(statHash))
                    {
                        originalValue = fullData.originalStats[statHash];
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ApplyStatModifier: 저장된 데이터에서 원본 값 복원 - statHash={statHash}, 원본={originalValue:F2}");
#endif
                    }
                    else
                    {
                        // 저장된 원본 값도 없으면 현재 값을 원본으로 저장
                        originalValue = stat.BaseValue;
                        _dataManager.SaveOriginalStat(uniqueId, statHash, originalValue);
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] ApplyStatModifier: 원본 값이 없어 현재 값을 원본으로 저장 - statHash={statHash}, 원본={originalValue:F2} (이미 강화된 값일 수 있음)");
#endif
                    }
                }

                // 정수 단위로 강화되는 스탯 (Capacity 등)
                bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
                
                // 최소 증가량이 필요한 스탯들 (CritRate, ArmorPiercing)
                int critRateHash = "CritRate".GetHashCode();
                int armorPiercingHash = "ArmorPiercing".GetHashCode();
                bool isMinimumIncrementStat = (statHash == critRateHash || statHash == armorPiercingHash);
                
                float newValue;
                if (isIntegerStat)
                {
                    // 정수 단위 스탯: 원본 값에 정수 값 추가
                    // 예: 원본 30, +1 = 31, +2 = 32
                    // totalBoostAmount는 정수 값 (1.0 = +1, 2.0 = +2)
                    newValue = originalValue + totalBoostAmount;
                    
                    // 최소값 보장 (1 이상)
                    if (newValue < 1f)
                        newValue = 1f;
                }
                else
                {
                    // 감소해야 좋은 스탯들 (ReloadTime, ScatterFactor, RecoilScale 등)
                    // DuckBlessingCurse 방식: gain이 양수면 값을 감소시킴
                    bool isDecreaseStat = StatBoostSystem.DecreaseStats.Contains(statHash);
                    
                    if (isDecreaseStat)
                    {
                        // 감소 스탯: 원본 값에 비율 적용하여 감소
                        // 예: 원본 2.0, +10% = 2.0 * (1 - 0.10) = 1.8
                        // DuckBlessingCurse 방식: newValue = originalValue * (1f - effectiveGain)
                        // 최대 90%까지만 감소하도록 제한 (100% 감소 방지)
                        float clampedBoostAmount = Mathf.Min(totalBoostAmount, 90f);
                        newValue = originalValue * (1f - clampedBoostAmount / 100f);
                        
                        // 최소값 보장 (0.01f 이상)
                        if (newValue < 0.01f)
                            newValue = 0.01f;
                    }
                    else
                    {
                        // 증가 스탯: 원본 값에 비율 적용
                        // 예: 원본 100, +10% = 110
                        newValue = originalValue * (1f + totalBoostAmount / 100f);
                        
                        // CritRate와 ArmorPiercing은 최소 0.01씩 증가 보장
                        // 누적 강화 비율을 고려하여 최소 증가량 계산
                        if (isMinimumIncrementStat)
                        {
                            // totalBoostAmount는 누적 강화 비율(%)이므로,
                            // 비율 기반 계산: newValue = originalValue * (1 + totalBoostAmount / 100)
                            // 하지만 최소 증가량을 보장하기 위해:
                            // 1. 비율 기반 계산값
                            float ratioBasedValue = newValue;
                            
                            // 2. 최소 증가량 기반 계산값
                            // 각 강화마다 최소 0.01씩 증가해야 하므로,
                            // 강화 횟수를 추정: totalBoostAmount를 평균 강화량(약 1.2~1.5%)으로 나눔
                            // 더 보수적으로 평균 1.0%로 가정하여 최소 증가량 보장
                            float averageBoostPerLevel = 1.0f; // 평균 강화량 1.0%로 가정
                            float estimatedLevels = Mathf.Max(1f, totalBoostAmount / averageBoostPerLevel);
                            float minimumIncrementPerLevel = 0.01f;
                            float minimumTotalIncrement = originalValue + (estimatedLevels * minimumIncrementPerLevel);
                            
                            // 두 값 중 큰 값 사용 (비율 기반 계산과 최소 증가량 중 큰 값)
                            newValue = Mathf.Max(ratioBasedValue, minimumTotalIncrement);
                        }
                    }
                }
                
                stat.BaseValue = newValue;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ApplyStatModifier 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 모든 데이터 초기화 (디버그용)
        /// </summary>
        /// <summary>
        /// 모든 숙련도 데이터 초기화 (디버그용)
        /// 데이터 삭제 전에 모든 아이템의 스탯을 원본 값으로 복원
        /// </summary>
        public void ResetAllData()
        {
            try
            {
                // 데이터 삭제 전에 모든 아이템의 스탯을 원본 값으로 복원
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem != null)
                {
                    // 모든 총기 아이템 수집
                    var allGunItems = new List<Item>();
                    
                    // 인벤토리의 모든 아이템 확인
                    if (player.CharacterItem.Inventory != null)
                    {
                        foreach (var item in player.CharacterItem.Inventory.Content)
                        {
                            if (item != null && GunHelper.IsWeapon(item))
                            {
                                allGunItems.Add(item);
                            }
                        }
                    }
                    
                    // 장착 슬롯의 아이템도 확인
                    if (player.CharacterItem.Slots != null)
                    {
                        foreach (var slot in player.CharacterItem.Slots)
                        {
                            if (slot?.Content != null && GunHelper.IsGun(slot.Content))
                            {
                                if (!allGunItems.Contains(slot.Content))
                                {
                                    allGunItems.Add(slot.Content);
                                }
                            }
                        }
                    }
                    
                    // 각 총기의 스탯을 원본 값으로 복원
                    // 데이터 삭제 전에 먼저 원본 값을 가져와서 복원
                    // ItemUniqueIdMatcher를 사용하여 기존 데이터를 찾아야 함
                    var allSavedData = _dataManager.GetAllProficiencyData();
                    var allSavedUniqueIds = new List<string>(allSavedData.Keys);
                    
                    foreach (var item in allGunItems)
                    {
                        // ItemUniqueIdMatcher를 사용하여 기존 데이터 찾기
                        string? matchedUniqueId = GunMaster.Helpers.ItemUniqueIdMatcher.FindMatchingUniqueId(
                            item, allSavedUniqueIds, _dataManager);
                        
                        if (string.IsNullOrEmpty(matchedUniqueId))
                        {
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ResetAllData: 아이템 {item.TypeID}의 매칭된 데이터를 찾지 못함");
#endif
                            continue;
                        }
                        
                        var fullData = _dataManager.GetWeaponProficiencyFullData(matchedUniqueId);
                        
                        if (fullData != null && fullData.originalStats != null && fullData.originalStats.Count > 0)
                        {
                            // 원본 스탯 값들을 복원
                            foreach (var originalStat in fullData.originalStats)
                            {
                                int statHash = originalStat.Key;
                                float originalValue = originalStat.Value;
                                
                                var stat = item.GetStat(statHash);
                                if (stat != null)
                                {
                                    // 원본 값 복원 (강화 전 값으로 되돌림)
                                    stat.BaseValue = originalValue;
                                    
#if DEBUG
                                    string statName = StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                                    UnityEngine.Debug.Log($"[GunMaster] ResetAllData: 원본 값 복원 - {statName} (해시:{statHash}) = {originalValue:F2}");
#endif
                                }
                            }
                        }
#if DEBUG
                        else
                        {
                            UnityEngine.Debug.Log($"[GunMaster] ResetAllData: 저장된 원본 값이 없어 복원하지 않음 - matchedUniqueId: {matchedUniqueId}");
                        }
#endif
                    }
                    
                    // UI 업데이트
                    if (allGunItems.Count > 0 && ItemHoveringUI.Instance != null)
                    {
                        // 현재 표시 중인 아이템이 있으면 해당 아이템 업데이트, 없으면 첫 번째 아이템 업데이트
                        Item? itemToRefresh = null;
                        if (ItemHoveringUI.Shown && ItemHoveringUI.DisplayingItemID > 0)
                        {
                            int displayedItemId = ItemHoveringUI.DisplayingItemID;
                            foreach (var item in allGunItems)
                            {
                                if (item != null && item.TypeID == displayedItemId)
                                {
                                    itemToRefresh = item;
                                    break;
                                }
                            }
                        }
                        
                        if (itemToRefresh == null && allGunItems.Count > 0)
                        {
                            itemToRefresh = allGunItems[0];
                        }
                        
                        if (itemToRefresh != null)
                        {
                            WeaponProficiencyUIDisplay.Instance.RefreshItemDisplay(
                                ItemHoveringUI.Instance, 
                                itemToRefresh);
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ResetAllData: 스탯 복원 오류: {ex.Message}");
#endif
            }
            
            // 데이터 삭제
            _dataManager.ResetAllData();
            _enemyDamageCount.Clear();
            _fractionalXPAccumulator.Clear();
        }

        /// <summary>
        /// 특정 총기 데이터 초기화 (디버그용)
        /// 데이터 삭제 전에 아이템의 스탯을 원본 값으로 복원
        /// </summary>
        public void ResetWeaponData(Item item)
        {
            if (item == null)
                return;
            
            try
            {
                // 데이터 삭제 전에 아이템의 스탯을 원본 값으로 복원
                // ItemUniqueIdMatcher를 사용하여 기존 데이터 찾기
                var allSavedData = _dataManager.GetAllProficiencyData();
                var allSavedUniqueIds = new List<string>(allSavedData.Keys);
                
                string? matchedUniqueId = GunMaster.Helpers.ItemUniqueIdMatcher.FindMatchingUniqueId(
                    item, allSavedUniqueIds, _dataManager);
                
                if (string.IsNullOrEmpty(matchedUniqueId))
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ResetWeaponData: 아이템 {item.TypeID}의 매칭된 데이터를 찾지 못함");
#endif
                    return;
                }
                
                var fullData = _dataManager.GetWeaponProficiencyFullData(matchedUniqueId);
                
                if (fullData != null && fullData.originalStats != null && fullData.originalStats.Count > 0)
                {
                    // 원본 스탯 값들을 복원
                    foreach (var originalStat in fullData.originalStats)
                    {
                        int statHash = originalStat.Key;
                        float originalValue = originalStat.Value;
                        
                        var stat = item.GetStat(statHash);
                        if (stat != null)
                        {
                            // 원본 값 복원 (강화 전 값으로 되돌림)
                            stat.BaseValue = originalValue;
                            
#if DEBUG
                            string statName = StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                            UnityEngine.Debug.Log($"[GunMaster] ResetWeaponData: 원본 값 복원 - {statName} (해시:{statHash}) = {originalValue:F2}");
#endif
                        }
                    }
                }
#if DEBUG
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster] ResetWeaponData: 저장된 원본 값이 없어 복원하지 않음 - matchedUniqueId: {matchedUniqueId}");
                }
#endif
                
                // UI 업데이트
                WeaponProficiencyUIDisplay.Instance.RefreshItemDisplay(
                    ItemHoveringUI.Instance, 
                    item);
                
                // 데이터 삭제
                _dataManager.ResetWeaponData(matchedUniqueId);
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ResetWeaponData: 스탯 복원 오류: {ex.Message}");
#endif
            }
            
            int itemId = item.TypeID;
            if (_enemyDamageCount.ContainsKey(itemId))
            {
                _enemyDamageCount[itemId].Clear();
            }
        }

        /// <summary>
        /// 근접 무기 데이터만 초기화 (디버그용)
        /// 데이터 삭제 전에 모든 근접 무기의 스탯을 원본 값으로 복원
        /// </summary>
        public void ResetMeleeWeaponData()
        {
            try
            {
                // 데이터 삭제 전에 모든 근접 무기의 스탯을 원본 값으로 복원
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem != null)
                {
                    // 모든 근접 무기 아이템 수집
                    var allMeleeItems = new List<Item>();
                    
                    // 인벤토리의 모든 아이템 확인
                    if (player.CharacterItem.Inventory != null)
                    {
                        foreach (var item in player.CharacterItem.Inventory.Content)
                        {
                            if (item != null && GunHelper.IsMeleeWeapon(item))
                            {
                                allMeleeItems.Add(item);
                            }
                        }
                    }
                    
                    // 장착 슬롯의 아이템도 확인
                    if (player.CharacterItem.Slots != null)
                    {
                        foreach (var slot in player.CharacterItem.Slots)
                        {
                            if (slot?.Content != null && GunHelper.IsMeleeWeapon(slot.Content))
                            {
                                if (!allMeleeItems.Contains(slot.Content))
                                {
                                    allMeleeItems.Add(slot.Content);
                                }
                            }
                        }
                    }
                    
                    if (allMeleeItems.Count == 0)
                    {
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] ResetMeleeWeaponData: 근접 무기를 찾을 수 없습니다.");
#endif
                        return;
                    }
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ResetMeleeWeaponData: {allMeleeItems.Count}개의 근접 무기를 찾았습니다.");
#endif
                    
                    // 각 근접 무기의 스탯을 원본 값으로 복원
                    // 저장된 데이터와 런타임 데이터 모두 확인
                    var allSavedData = _dataManager.GetAllProficiencyData();
                    var allSavedUniqueIds = new List<string>(allSavedData.Keys);
                    
                    int resetCount = 0;
                    foreach (var item in allMeleeItems)
                    {
                        // 먼저 런타임 데이터 확인
                        var runtimeData = _dataManager.GetRuntimeProficiencyData(item);
                        WeaponProficiencyFullData? fullData = runtimeData;
                        
                        // 런타임 데이터가 없으면 저장된 데이터에서 찾기
                        if (fullData == null)
                        {
                            // ItemUniqueIdMatcher를 사용하여 기존 데이터 찾기
                            string? matchedUniqueId = GunMaster.Helpers.ItemUniqueIdMatcher.FindMatchingUniqueId(
                                item, allSavedUniqueIds, _dataManager);
                            
                            if (!string.IsNullOrEmpty(matchedUniqueId))
                            {
                                fullData = _dataManager.GetWeaponProficiencyFullData(matchedUniqueId);
                            }
                        }
                        
                        if (fullData == null)
                        {
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ResetMeleeWeaponData: 아이템 {item.TypeID}의 데이터를 찾지 못함");
#endif
                            continue;
                        }
                        
                        // 원본 스탯 값들을 복원
                        if (fullData.originalStats != null && fullData.originalStats.Count > 0)
                        {
                            foreach (var originalStat in fullData.originalStats)
                            {
                                int statHash = originalStat.Key;
                                float originalValue = originalStat.Value;
                                
                                var stat = item.GetStat(statHash);
                                if (stat != null)
                                {
                                    // 원본 값 복원 (강화 전 값으로 되돌림)
                                    stat.BaseValue = originalValue;
                                    
#if DEBUG
                                    string statName = StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                                    UnityEngine.Debug.Log($"[GunMaster] ResetMeleeWeaponData: 원본 값 복원 - {statName} (해시:{statHash}) = {originalValue:F2}");
#endif
                                }
                            }
                        }
                        
                        // 런타임 데이터 삭제 (런타임 데이터가 있는 경우)
                        if (runtimeData != null)
                        {
                            _dataManager.ClearRuntimeDataForItem(item);
                        }
                        
                        // 저장된 데이터 삭제 (uniqueId가 있는 경우)
                        if (!string.IsNullOrEmpty(fullData.uniqueId))
                        {
                            _dataManager.ResetWeaponData(fullData.uniqueId);
                        }
                        
                        resetCount++;
                    }
                    
                    // UI 업데이트
                    if (allMeleeItems.Count > 0 && ItemHoveringUI.Instance != null)
                    {
                        // 현재 표시 중인 아이템이 있으면 해당 아이템 업데이트, 없으면 첫 번째 근접 무기 업데이트
                        Item? itemToRefresh = null;
                        if (ItemHoveringUI.Shown && ItemHoveringUI.DisplayingItemID > 0)
                        {
                            int displayedItemId = ItemHoveringUI.DisplayingItemID;
                            foreach (var item in allMeleeItems)
                            {
                                if (item != null && item.TypeID == displayedItemId)
                                {
                                    itemToRefresh = item;
                                    break;
                                }
                            }
                        }
                        
                        if (itemToRefresh == null && allMeleeItems.Count > 0)
                        {
                            itemToRefresh = allMeleeItems[0];
                        }
                        
                        if (itemToRefresh != null)
                        {
                            WeaponProficiencyUIDisplay.Instance.RefreshItemDisplay(
                                ItemHoveringUI.Instance, 
                                itemToRefresh);
                        }
                    }
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ResetMeleeWeaponData: {resetCount}개의 근접 무기 데이터가 초기화되었습니다.");
#endif
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ResetMeleeWeaponData: 스탯 복원 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 매핑되지 않는 데이터 삭제 (저장된 총기와 실제 인벤토리/슬롯의 총기가 매칭되지 않는 경우)
        /// </summary>

        /// <summary>
        /// 아이템의 스탯을 원본 값으로 복원 (데이터 삭제 전에 사용)
        /// </summary>
        private void RestoreWeaponStatsToOriginal(Item item)
        {
            if (item == null)
                return;
            
            string uniqueId = GunMaster.Helpers.ItemUniqueIdHelper.GetUniqueIdWithLocationCheck(item, _dataManager);
            var fullData = _dataManager.GetWeaponProficiencyFullData(uniqueId);
            
            if (fullData == null || fullData.originalStats == null || fullData.originalStats.Count == 0)
            {
                // 저장된 원본 값이 없으면 현재 값을 원본으로 간주하고 복원하지 않음
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStatsToOriginal: 저장된 원본 값이 없어 복원하지 않음 - uniqueId: {uniqueId}");
#endif
                return;
            }
            
            // 원본 스탯 값들을 복원
            foreach (var originalStat in fullData.originalStats)
            {
                int statHash = originalStat.Key;
                float originalValue = originalStat.Value;
                
                var stat = item.GetStat(statHash);
                if (stat != null)
                {
                    // 원본 값 복원 (강화 전 값으로 되돌림)
                    stat.BaseValue = originalValue;
                    
#if DEBUG
                    string statName = StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                    UnityEngine.Debug.Log($"[GunMaster] RestoreWeaponStatsToOriginal: 원본 값 복원 - {statName} (해시:{statHash}) = {originalValue:F2}");
#endif
                }
            }
        }
        
        /// <summary>
        /// 인벤토리/슬롯 변경 이벤트 구독 (리플렉션 사용)
        /// </summary>
        private void SubscribeToItemChangeEvents()
        {
            try
            {
                // 인벤토리 변경 이벤트 구독
                var inventoryChangedEventField = typeof(CharacterMainControl).GetField("OnMainCharacterInventoryChangedEvent",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (inventoryChangedEventField != null)
                {
                    var currentHandler = inventoryChangedEventField.GetValue(null) as System.Action<CharacterMainControl, Inventory, int>;
                    System.Action<CharacterMainControl, Inventory, int> newHandler = OnInventoryChanged;
                    
                    if (currentHandler != null)
                    {
                        newHandler = (System.Action<CharacterMainControl, Inventory, int>)System.Delegate.Combine(currentHandler, newHandler);
                    }
                    
                    inventoryChangedEventField.SetValue(null, newHandler);
                }
                
                // 슬롯 내용 변경 이벤트 구독
                var slotChangedEventField = typeof(CharacterMainControl).GetField("OnMainCharacterSlotContentChangedEvent",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (slotChangedEventField != null)
                {
                    var currentHandler = slotChangedEventField.GetValue(null) as System.Action<CharacterMainControl, Slot>;
                    System.Action<CharacterMainControl, Slot> newHandler = OnSlotContentChanged;
                    
                    if (currentHandler != null)
                    {
                        newHandler = (System.Action<CharacterMainControl, Slot>)System.Delegate.Combine(currentHandler, newHandler);
                    }
                    
                    slotChangedEventField.SetValue(null, newHandler);
                }
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] WeaponProficiencySystem: 인벤토리/슬롯 변경 이벤트 구독 완료");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SubscribeToItemChangeEvents 오류: {ex.Message}");
#endif
            }
        }
        
        // 인벤토리 변경 처리 지연을 위한 큐 (프레임 드랍 방지)
        private System.Collections.Generic.Queue<(CharacterMainControl character, Inventory inventory, int index)> _inventoryChangeQueue = 
            new System.Collections.Generic.Queue<(CharacterMainControl, Inventory, int)>();
        private bool _isProcessingInventoryChanges = false;
        
        /// <summary>
        /// 인벤토리 변경 이벤트 핸들러
        /// 아이템의 위치가 변경되었을 때 uniqueId를 재생성하고 데이터를 마이그레이션합니다.
        /// 성능 최적화: 배치 처리로 프레임 드랍을 방지합니다.
        /// </summary>
        private void OnInventoryChanged(CharacterMainControl character, Inventory inventory, int index)
        {
            try
            {
                if (character?.CharacterItem == null || inventory == null)
                    return;
                
                // 큐에 추가 (배치 처리)
                lock (_inventoryChangeQueue)
                {
                    _inventoryChangeQueue.Enqueue((character, inventory, index));
                }
                
                // 코루틴으로 지연 처리 (프레임 드랍 방지)
                if (!_isProcessingInventoryChanges)
                {
                    var modBehaviour = UnityEngine.Object.FindObjectOfType<GunMaster.ModBehaviour>();
                    if (modBehaviour != null && modBehaviour.gameObject != null)
                    {
                        _isProcessingInventoryChanges = true;
                        modBehaviour.StartCoroutine(ProcessInventoryChangesDelayed());
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] OnInventoryChanged 오류: {ex.Message}");
                UnityEngine.Debug.LogError($"[GunMaster] 스택 트레이스: {ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 인벤토리 변경 사항을 지연 처리하는 코루틴 (프레임 드랍 방지)
        /// </summary>
        private System.Collections.IEnumerator ProcessInventoryChangesDelayed()
        {
            // 한 프레임 대기 (여러 변경을 모아서 처리)
            yield return null;
            
            // 큐에서 모든 변경 사항 처리
            System.Collections.Generic.HashSet<Item> processedItems = new System.Collections.Generic.HashSet<Item>();
            
            while (true)
            {
                (CharacterMainControl character, Inventory inventory, int index) change;
                lock (_inventoryChangeQueue)
                {
                    if (_inventoryChangeQueue.Count == 0)
                    {
                        _isProcessingInventoryChanges = false;
                        yield break;
                    }
                    change = _inventoryChangeQueue.Dequeue();
                }
                
                try
                {
                    var character = change.character;
                    var inventory = change.inventory;
                    
                    if (character?.CharacterItem == null || inventory == null)
                        continue;
                    
                    var itemsToProcess = new List<Item>();
                    
                    // 변경된 인덱스의 아이템만 처리 (성능 최적화)
                    if (inventory.Content != null && change.index >= 0 && change.index < inventory.Content.Count)
                    {
                        var item = inventory.Content[change.index];
                        if (item != null && GunHelper.IsWeapon(item) && !processedItems.Contains(item))
                        {
                            itemsToProcess.Add(item);
                            processedItems.Add(item);
                        }
                    }
                    
                    // 슬롯-인벤토리 스왑 시 슬롯의 아이템도 확인 (필요한 경우에만)
                    if (character.CharacterItem.Slots != null && itemsToProcess.Count == 0)
                    {
                        foreach (var slot in character.CharacterItem.Slots)
                        {
                            if (slot?.Content != null && GunHelper.IsGun(slot.Content) && !processedItems.Contains(slot.Content))
                            {
                                itemsToProcess.Add(slot.Content);
                                processedItems.Add(slot.Content);
                            }
                        }
                    }
                    
                    // 각 아이템 처리
                    foreach (var item in itemsToProcess)
                    {
                        if (item == null)
                            continue;
                        
                        try
                        {
                            // 위치 변경 체크 및 uniqueId 재생성 (위치가 변경되었으면 즉시 데이터 마이그레이션)
                            string oldLocation = ItemLocationHelper.GetItemLocation(item);
                            string newUniqueId = GunMaster.Helpers.ItemUniqueIdHelper.GetUniqueIdWithLocationCheck(item, _dataManager);
                            string newLocation = ItemLocationHelper.GetItemLocation(item);
                            
                            // 위치 변경 추적 (스왑 감지용)
                            if (oldLocation != newLocation && oldLocation != "Unknown" && newLocation != "Unknown")
                            {
                                lock (_locationChangeLock)
                                {
                                    _pendingLocationChanges[item] = (oldLocation, newLocation, Time.time);
                                }
                                
                                // 스왑 감지 및 처리 (같은 프레임 내 위치 교환)
                                DetectAndProcessSwap(item, oldLocation, newLocation);
                            }
                            
                            // 위치가 변경되었을 수 있으므로 강화 수치 복원
                            RestoreWeaponStats(item);
                            
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] OnInventoryChanged: 아이템 {item.TypeID} 위치 확인 완료 (위치: {oldLocation} -> {newLocation}, uniqueId: {newUniqueId})");
#endif
                        }
                        catch (Exception itemEx)
                        {
#if DEBUG
                            UnityEngine.Debug.LogError($"[GunMaster] ProcessInventoryChangesDelayed: 아이템 {item?.TypeID ?? -1} 처리 중 오류 발생 - {itemEx.Message}");
#endif
                        }
                    }
                }
                catch (Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] ProcessInventoryChangesDelayed 오류: {ex.Message}");
#endif
                }
                
                // 여러 아이템을 한 프레임에 처리하지 않도록 약간의 지연
                if (_inventoryChangeQueue.Count > 0)
                {
                    yield return null;
                }
            }
        }
        
        // 슬롯 변경 처리 지연을 위한 큐 (프레임 드랍 방지)
        private System.Collections.Generic.Queue<(CharacterMainControl character, Slot slot)> _slotChangeQueue = 
            new System.Collections.Generic.Queue<(CharacterMainControl, Slot)>();
        private bool _isProcessingSlotChanges = false;
        
        /// <summary>
        /// 슬롯 내용 변경 이벤트 핸들러
        /// 슬롯의 아이템이 변경되었을 때 uniqueId를 재생성하고 데이터를 마이그레이션합니다.
        /// 성능 최적화: 변경된 슬롯의 아이템만 처리하고, 배치 처리로 프레임 드랍을 방지합니다.
        /// </summary>
        private void OnSlotContentChanged(CharacterMainControl character, Slot slot)
        {
            try
            {
                if (character?.CharacterItem == null || slot == null)
                    return;
                
                // 큐에 추가 (배치 처리)
                lock (_slotChangeQueue)
                {
                    _slotChangeQueue.Enqueue((character, slot));
                }
                
                // 코루틴으로 지연 처리 (프레임 드랍 방지)
                if (!_isProcessingSlotChanges)
                {
                    var modBehaviour = UnityEngine.Object.FindObjectOfType<GunMaster.ModBehaviour>();
                    if (modBehaviour != null && modBehaviour.gameObject != null)
                    {
                        _isProcessingSlotChanges = true;
                        modBehaviour.StartCoroutine(ProcessSlotChangesDelayed());
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] OnSlotContentChanged 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 슬롯 변경 사항을 지연 처리하는 코루틴 (프레임 드랍 방지)
        /// </summary>
        private System.Collections.IEnumerator ProcessSlotChangesDelayed()
        {
            // 한 프레임 대기 (여러 변경을 모아서 처리)
            yield return null;
            
            // 큐에서 모든 변경 사항 처리
            System.Collections.Generic.HashSet<Item> processedItems = new System.Collections.Generic.HashSet<Item>();
            
            while (true)
            {
                (CharacterMainControl character, Slot slot) change;
                lock (_slotChangeQueue)
                {
                    if (_slotChangeQueue.Count == 0)
                    {
                        _isProcessingSlotChanges = false;
                        yield break;
                    }
                    change = _slotChangeQueue.Dequeue();
                }
                
                try
                {
                    var character = change.character;
                    var slot = change.slot;
                    
                    if (character?.CharacterItem == null || slot == null)
                        continue;
                    
                    // 변경된 슬롯의 아이템만 처리 (성능 최적화)
                    var item = slot.Content;
                    if (item != null && GunHelper.IsWeapon(item))
                    {
                        // 이미 처리된 아이템은 건너뛰기 (중복 처리 방지)
                        if (processedItems.Contains(item))
                            continue;
                        
                        processedItems.Add(item);
                        
                        // 위치 변경 체크 및 uniqueId 재생성 (위치가 변경되었으면 즉시 데이터 마이그레이션)
                        string oldLocation = ItemLocationHelper.GetItemLocation(item);
                        string newUniqueId = GunMaster.Helpers.ItemUniqueIdHelper.GetUniqueIdWithLocationCheck(item, _dataManager);
                        string newLocation = ItemLocationHelper.GetItemLocation(item);
                        
                        // 위치 변경 추적 (스왑 감지용)
                        if (oldLocation != newLocation && oldLocation != "Unknown" && newLocation != "Unknown")
                        {
                            lock (_locationChangeLock)
                            {
                                _pendingLocationChanges[item] = (oldLocation, newLocation, Time.time);
                            }
                            
                            // 스왑 감지 및 처리 (같은 프레임 내 위치 교환)
                            DetectAndProcessSwap(item, oldLocation, newLocation);
                        }
                        
                        // 위치가 변경되었을 수 있으므로 강화 수치 복원
                        RestoreWeaponStats(item);
                        
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] OnSlotContentChanged: 아이템 {item.TypeID} 위치 확인 완료 (위치: {oldLocation} -> {newLocation}, uniqueId: {newUniqueId})");
#endif
                    }
                }
                catch (Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] ProcessSlotChangesDelayed 오류: {ex.Message}");
#endif
                }
                
                // 여러 아이템을 한 프레임에 처리하지 않도록 약간의 지연
                if (_slotChangeQueue.Count > 0)
                {
                    yield return null;
                }
            }
        }
        
        /// <summary>
        /// 스왑 감지 및 처리
        /// 같은 프레임 내 두 아이템의 위치가 서로 교환되면 스왑으로 감지하고 양쪽 모두 마이그레이션
        /// </summary>
        private void DetectAndProcessSwap(Item item, string oldLocation, string newLocation)
        {
            if (item == null || oldLocation == "Unknown" || newLocation == "Unknown")
                return;
            
            try
            {
                lock (_locationChangeLock)
                {
                    // 같은 프레임 내 다른 아이템이 이 위치로 이동했는지 확인
                    foreach (var kvp in _pendingLocationChanges)
                    {
                        Item otherItem = kvp.Key;
                        if (otherItem == item || otherItem == null)
                            continue;
                        
                        string otherOldLocation = kvp.Value.oldLocation;
                        string otherNewLocation = kvp.Value.newLocation;
                        float otherChangeTime = kvp.Value.changeTime;
                        
                        // 스왑 감지: 두 아이템의 위치가 서로 교환됨
                        // item: oldLocation -> newLocation
                        // otherItem: otherOldLocation -> otherNewLocation
                        // 스왑 조건: item의 oldLocation == otherItem의 newLocation && item의 newLocation == otherItem의 oldLocation
                        if (oldLocation == otherNewLocation && newLocation == otherOldLocation)
                        {
                            // 같은 시간대에 변경되었는지 확인 (0.1초 내)
                            float currentTime = Time.time;
                            if (Mathf.Abs(currentTime - otherChangeTime) < SWAP_DETECTION_TIME_WINDOW)
                            {
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] 스왑 감지! 아이템1: {item.TypeID} ({oldLocation} -> {newLocation}), 아이템2: {otherItem.TypeID} ({otherOldLocation} -> {otherNewLocation})");
#endif
                                
                                // 스왑 처리: 두 아이템의 데이터를 각각의 새 위치로 마이그레이션
                                // GetUniqueIdWithLocationCheck가 이미 마이그레이션을 처리하므로 여기서는 로그만 출력
                                // 실제 마이그레이션은 GetUniqueIdWithLocationCheck에서 수행됨
                                
                                // 위치 변경 추적에서 제거 (처리 완료)
                                _pendingLocationChanges.Remove(item);
                                _pendingLocationChanges.Remove(otherItem);
                                
                                return;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] DetectAndProcessSwap 오류: {ex.Message}");
#endif
            }
        }

        /// <summary>
        /// uniqueId에서 상자 위치 정보를 추출합니다.
        /// </summary>
        /// <param name="uniqueId">고유 ID 문자열</param>
        /// <returns>상자 위치 정보 또는 빈 문자열</returns>
        private string ExtractContainerLocationFromUniqueIdInternal(string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return "";

            // 형식: "itemId_address_location_Extra_containerLocation"
            if (uniqueId.Contains("_Extra_"))
            {
                int extraIndex = uniqueId.IndexOf("_Extra_");
                if (extraIndex >= 0)
                {
                    string containerPart = uniqueId.Substring(extraIndex + "_Extra_".Length);
                    return containerPart;
                }
            }

            return "";
        }

        #region 스텟 포인트 투자 시스템

        /// <summary>
        /// 무기별 자유 포인트 가져오기
        /// </summary>
        private int GetFreePointsForWeapon(Item weapon)
        {
            if (weapon == null)
                return 0;
            
            try
            {
                var system = GunMaster.Systems.PlayerProficiency.PlayerProficiencySystem.Instance;
                if (system == null)
                    return 0;
                
                string weaponId = weapon.TypeID.ToString();
                var data = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.Instance.GetData();
                
                int weaponFreePoints = 0;
                
                // 100레벨 달성
                if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_100_level"))
                {
                    weaponFreePoints += 1;
                }
                
                // 101레벨 달성
                if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_101_level"))
                {
                    weaponFreePoints += 1;
                }
                
                // 스탯 강화 달성 확인
                var availableStats = StatBoostSystem.GetAvailableIncreaseStats(weapon);
                if (availableStats != null)
                {
                    bool isMelee = GunHelper.IsMeleeWeapon(weapon);
                    foreach (var statHash in availableStats)
                    {
                        if (isMelee)
                        {
                            // 근접무기: 40%, 50% 확인
                            if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "40"))
                            {
                                weaponFreePoints += 1;
                            }
                            
                            if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "50"))
                            {
                                weaponFreePoints += 1;
                            }
                        }
                        else
                        {
                            // 총기: 50%만 확인
                            if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "50"))
                            {
                                weaponFreePoints += 1;
                            }
                        }
                    }
                }
                
                return weaponFreePoints;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] GetFreePointsForWeapon 오류: {ex.Message}");
#endif
                return 0;
            }
        }

        /// <summary>
        /// 스텟 포인트 투자 처리
        /// </summary>
        /// <param name="item">아이템</param>
        /// <param name="statHash">투자할 스탯 해시</param>
        /// <param name="overrideRequiredPoints">UI 등에서 표시한 필요 포인트(지정 시 이 값으로 차감, 표시와 실제 차감 일치용)</param>
        /// <returns>투자 성공 여부</returns>
        public bool InvestStatPoint(Item item, int statHash, int? overrideRequiredPoints = null)
        {
            if (item == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] InvestStatPoint: item이 null입니다.");
#endif
                return false;
            }

            int itemId = item.TypeID; // 메서드 전체에서 사용할 itemId 선언
            var fullData = _dataManager.GetRuntimeProficiencyData(item);
            if (fullData == null)
            {
                // 데이터가 없으면 새로 생성 (레벨 0이어도 자유 포인트로 투자 가능하도록)
                string currentLocation = GunMaster.Helpers.ItemLocationHelper.GetItemLocation(item);
                
                // 유니크 ID가 없으면 생성 (복원을 위한 매칭에 사용)
                string? existingUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(item);
                if (string.IsNullOrEmpty(existingUniqueId))
                {
                    existingUniqueId = GunMaster.Helpers.ItemVariablesHelper.GenerateUniqueId();
                    GunMaster.Helpers.ItemVariablesHelper.SetUniqueId(item, existingUniqueId);
                }
                
                fullData = new WeaponProficiencyFullData
                {
                    itemId = itemId,
                    uniqueId = existingUniqueId,
                    currentXP = 0,
                    maxXP = int.MaxValue,
                    proficiencyCount = 0,
                    maxProficiencyCount = 100,
                    proficiency = 0f,
                    statPoints = 0,
                    freePointsUsed = 0,
                    lastLocationUpdateTime = Time.timeAsDouble
                };
                
                // 런타임 데이터로 저장
                _dataManager.SaveRuntimeProficiencyData(item, fullData);
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] InvestStatPoint: fullData가 없어 새로 생성했습니다. - itemId={itemId}, uniqueId={existingUniqueId}");
#endif
            }
            
            // 유니크 ID가 없으면 생성 (복원을 위한 매칭에 사용)
            if (string.IsNullOrEmpty(fullData.uniqueId))
            {
                string newUniqueId = GunMaster.Helpers.ItemVariablesHelper.GenerateUniqueId();
                fullData.uniqueId = newUniqueId;
                GunMaster.Helpers.ItemVariablesHelper.SetUniqueId(item, newUniqueId);
            }

            // 투자 횟수 확인
            int currentInvestmentCount = 0;
            if (fullData.investedStatPoints != null && fullData.investedStatPoints.ContainsKey(statHash))
            {
                currentInvestmentCount = fullData.investedStatPoints[statHash];
            }

            // 다음 투자 비용 계산
            int nextInvestmentCount = currentInvestmentCount + 1;
            int requiredPoints = GetInvestmentCost(nextInvestmentCount, statHash);
            if (ProficiencySettings.OnePointPerInvestment)
            {
                requiredPoints = 1;
            }
            // 자유 포인트 가져오기 (무기별) - WeaponProficiencyDataManager의 GetFreePointsForWeapon 사용 (statBoost + otherGoals 모두 카운트)
            int totalFreePoints = _dataManager != null ? _dataManager.GetFreePointsForWeapon(item) : 0; // 목표 달성으로 얻은 총 자유 포인트
            int freePointsUsed = fullData.freePointsUsed; // 사용한 자유 포인트
            int availableFreePoints = Mathf.Max(0, totalFreePoints - freePointsUsed); // 실제 사용 가능한 자유 포인트
            int totalAvailablePoints = fullData.statPoints + availableFreePoints;

            // 잔여 포인트 확인 (자유 포인트 포함)
            // 자동 분배 모드일 때: 레벨 포인트와 사용 가능한 자유 포인트가 모두 없으면 투자 불가
            // 단, 사용 가능한 자유 포인트만 있어도 투자 가능 (레벨 0일 때도 마일스톤 포인트만으로 투자 가능)
            // 예: 레벨 0, 자유 포인트 20, 사용한 자유 포인트 0 → totalAvailablePoints = 0 + 20 = 20 → 투자 가능
            // 개별 설정이 있으면 그것을 사용, 없으면 글로벌 설정 사용
            bool autoStatAllocation = GetAutoStatAllocationForWeapon(fullData);
            if (autoStatAllocation && fullData.statPoints <= 0 && availableFreePoints <= 0)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] InvestStatPoint: 자동 분배 모드이고 잔여 포인트와 사용 가능한 자유 포인트가 모두 없어 수동 투자가 불가능합니다.");
#endif
                return false;
            }

            // 잔여 포인트 확인 (자유 포인트 포함) - 레벨 포인트가 0이어도 자유 포인트만으로 투자 가능
            if (totalAvailablePoints < requiredPoints)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] InvestStatPoint: 포인트 부족 - 필요: {requiredPoints}, 잔여: {fullData.statPoints}, 총자유포인트: {totalFreePoints}, 사용한자유포인트: {freePointsUsed}, 사용가능자유포인트: {availableFreePoints}, 총: {totalAvailablePoints}");
#endif
                return false;
            }

            // 정수 스탯 여부 확인
            bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);

            // 강화량 계산
            float boostAmount = CalculateInvestmentBoost(nextInvestmentCount, isIntegerStat, statHash);
            
            // 사용자 설정 강화 배율 적용 (모든 스탯에 적용)
            float enhancementMultiplier = ProficiencySettings.EnhancementMultiplier;
            boostAmount *= enhancementMultiplier;
            
            // 정수 스탯의 경우 정수값으로 변환
            if (isIntegerStat)
            {
                // 정수 스탯은 반올림하여 정수값으로 변환
                boostAmount = Mathf.RoundToInt(boostAmount);
                
                // 최소 1은 보장 (enhancementMultiplier가 1 미만일 때도 최소 1)
                boostAmount = Mathf.Max(1f, boostAmount);
            }

            // 원본 스탯 값 가져오기
            float? originalValueNullable = null;
            if (fullData.originalStats != null && fullData.originalStats.ContainsKey(statHash))
            {
                originalValueNullable = fullData.originalStats[statHash];
            }
            
            // 없으면 현재 값을 원본으로 저장
            if (!originalValueNullable.HasValue)
            {
                var stat = item.GetStat(statHash);
                if (stat != null)
                {
                    originalValueNullable = stat.BaseValue;
                    
                    // fullData.originalStats에 저장
                    if (fullData.originalStats == null)
                    {
                        fullData.originalStats = new Dictionary<int, float>();
                    }
                    fullData.originalStats[statHash] = stat.BaseValue;
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] InvestStatPoint: 현재 값을 원본으로 저장 - statHash={statHash}, 원본={stat.BaseValue:F2}");
#endif
                }
            }

            if (!originalValueNullable.HasValue)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] InvestStatPoint: 원본 값을 찾을 수 없어 스탯 투자를 건너뜁니다 - statHash={statHash}");
#endif
                return false;
            }

            float originalValue = originalValueNullable.Value;

            // 포인트 차감 (사용 가능한 자유 포인트 우선 사용, 부족하면 기본 스탯 포인트 사용)
            int remainingRequired = requiredPoints;
            int freePointsToUse = 0;
            if (availableFreePoints > 0)
            {
                freePointsToUse = Mathf.Min(availableFreePoints, remainingRequired);
                remainingRequired -= freePointsToUse;
            }
            
            // 기본 스탯 포인트 차감 (자유 포인트를 사용한 경우 남은 비용만 차감)
            // statPoints는 음수가 되지 않도록 보장 (자유 포인트 사용 시)
            int previousStatPoints = fullData.statPoints;
            int actualDeduction = 0;
            if (remainingRequired > 0)
            {
                // 남은 비용이 있으면 statPoints에서 차감 (단, 음수가 되지 않도록)
                actualDeduction = Mathf.Min(remainingRequired, fullData.statPoints);
                fullData.statPoints -= actualDeduction;
                
                // actualDeduction이 remainingRequired보다 작으면 자유 포인트를 추가로 사용
                if (actualDeduction < remainingRequired)
                {
                    freePointsToUse += (remainingRequired - actualDeduction);
                }
            }
            
            // 사용한 자유 포인트 추적 (재계산 시 사용)
            // freePointsUsed가 초기화되지 않았거나 음수인 경우 0으로 설정
            if (fullData.freePointsUsed < 0)
            {
                fullData.freePointsUsed = 0;
            }
            fullData.freePointsUsed = fullData.freePointsUsed + freePointsToUse;

#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] InvestStatPoint: 포인트 차감 - 필요포인트: {requiredPoints}, 이전statPoints: {previousStatPoints}, 총자유포인트: {totalFreePoints}, 사용한자유포인트: {freePointsUsed}, 사용가능자유포인트: {availableFreePoints}, 자유포인트사용: {freePointsToUse}, statPoints차감: {actualDeduction}, 남은필요: {remainingRequired}, 현재statPoints: {fullData.statPoints}, 누적자유포인트사용: {fullData.freePointsUsed}");
#endif

            // 투자 횟수 증가
            if (fullData.investedStatPoints == null)
            {
                fullData.investedStatPoints = new Dictionary<int, int>();
            }
            fullData.investedStatPoints[statHash] = nextInvestmentCount;

            // 강화량을 statBoosts와 investedBoosts에 누적 저장 (포인트로 강화한 스텟)
            if (fullData.statBoosts == null)
            {
                fullData.statBoosts = new Dictionary<int, float>();
            }
            if (fullData.investedBoosts == null)
            {
                fullData.investedBoosts = new Dictionary<int, float>();
            }
            if (fullData.randomBoosts == null)
            {
                fullData.randomBoosts = new Dictionary<int, float>();
            }
            if (!fullData.statBoosts.ContainsKey(statHash))
            {
                fullData.statBoosts[statHash] = 0f;
            }
            if (!fullData.investedBoosts.ContainsKey(statHash))
            {
                fullData.investedBoosts[statHash] = 0f;
            }
            if (!fullData.randomBoosts.ContainsKey(statHash))
            {
                fullData.randomBoosts[statHash] = 0f;
            }
            
            // 포인트로 강화한 스텟에 추가 (랜덤 강화 값은 유지)
            float existingRandomBoost = fullData.randomBoosts[statHash];
            float investedBoostToAdd = boostAmount;
            
            // 정수 스탯의 경우 투자 강화량도 정수값으로 변환
            if (isIntegerStat)
            {
                investedBoostToAdd = Mathf.RoundToInt(investedBoostToAdd);
            }
            
            fullData.investedBoosts[statHash] += investedBoostToAdd;
            
            // 전체 강화량 = 랜덤 강화량 + 투자 강화량
            float totalBoost = existingRandomBoost + fullData.investedBoosts[statHash];
            
            // 정수 스탯의 경우 최종 값도 정수로 변환
            if (isIntegerStat)
            {
                totalBoost = Mathf.RoundToInt(totalBoost);
            }
            
            fullData.statBoosts[statHash] = totalBoost;

            // 스탯 적용
            ApplyStatModifierWithOriginalValue(item, statHash, fullData.statBoosts[statHash], itemId, fullData.uniqueId, originalValue);

            // 데이터 저장
            _dataManager.SaveRuntimeProficiencyData(item, fullData);

            // 스탯 강화 목표 확인 (마일스톤 기록용)
            try
            {
                var playerProficiencySystem = GunMaster.Systems.PlayerProficiency.PlayerProficiencySystem.Instance;
                if (playerProficiencySystem != null)
                {
                    // 현재 강화량을 퍼센트로 계산
                    float currentBoostPercent = 0f;
                    bool isIntegerStatForGoal = StatBoostSystem.IntegerStats.Contains(statHash);
                    bool isDecreaseStatForGoal = StatBoostSystem.DecreaseStats.Contains(statHash);
                    bool isFixedIncrementStatForGoal = StatBoostSystem.FixedIncrementStats.Contains(statHash);
                    
                    if (isIntegerStatForGoal)
                    {
                        // 정수 스탯: 절대값 그대로 사용
                        currentBoostPercent = fullData.statBoosts[statHash];
                    }
                    else if (isFixedIncrementStatForGoal && originalValue > 0f)
                    {
                        // 고정 증가량 스탯 (이동속도 계수, 조준 이동 계수): statBoosts에는 절대값 증가량이 저장되어 있음
                        // 하지만 목표 달성 체크는 비율(%)로 해야 하므로 원본값과 현재값을 비교하여 비율 계산
                        var fixedIncrementStat = item.GetStat(statHash);
                        float fixedIncrementValue = fixedIncrementStat?.BaseValue ?? originalValue;
                        
                        // 증가 비율 계산: (현재 - 원본) / 원본 * 100
                        // 예: 원본 0.5, 현재 0.75이면 (0.75 - 0.5) / 0.5 * 100 = 50%
                        currentBoostPercent = ((fixedIncrementValue - originalValue) / originalValue) * 100f;
                    }
                    else if (isDecreaseStatForGoal && originalValue > 0f)
                    {
                        // 감소 스탯: 원본 값과 현재 값을 비교하여 실제 감소 비율 계산
                        var decreaseStat = item.GetStat(statHash);
                        float decreaseValue = decreaseStat?.BaseValue ?? originalValue;
                        
                        // 감소 비율 계산: (원본 - 현재) / 원본 * 100
                        currentBoostPercent = ((originalValue - decreaseValue) / originalValue) * 100f;
                    }
                    else
                    {
                        // 일반 증가 스탯: statBoosts에는 이미 비율(%)이 저장되어 있음
                        currentBoostPercent = fullData.statBoosts[statHash];
                    }
                    
                    // 스탯 강화 목표 확인
                    playerProficiencySystem.OnStatInvested(item, statHash, currentBoostPercent);
                }
            }
            catch (Exception goalEx)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] InvestStatPoint: 목표 확인 오류 (무시됨): {goalEx.Message}");
#endif
            }

#if DEBUG
            string statName = StatLocalizationHelper.GetLocalizedStatName(statHash, item) ?? $"Stat_{statHash}";
            if (isIntegerStat)
            {
                UnityEngine.Debug.Log($"[GunMaster] InvestStatPoint: 스탯 {statName} (해시:{statHash}), 투자 횟수: {nextInvestmentCount}, 강화량 +{(int)boostAmount}, 누적 +{(int)fullData.statBoosts[statHash]}, 잔여 포인트: {fullData.statPoints}");
            }
            else
            {
                UnityEngine.Debug.Log($"[GunMaster] InvestStatPoint: 스탯 {statName} (해시:{statHash}), 투자 횟수: {nextInvestmentCount}, 강화량 +{boostAmount:F2}%, 누적 +{fullData.statBoosts[statHash]:F2}%, 잔여 포인트: {fullData.statPoints}");
            }
#endif

            return true;
        }

        /// <summary>
        /// 스텟 포인트 시스템 활성화/비활성화
        /// </summary>
        /// <param name="item">아이템</param>
        /// <param name="enabled">활성화 여부</param>
        public void SetStatPointSystemEnabled(Item item, bool enabled)
        {
            if (item == null)
                return;

            var fullData = _dataManager.GetRuntimeProficiencyData(item);
            if (fullData == null)
                return;

            fullData.isStatPointSystemEnabled = enabled;
            _dataManager.SaveRuntimeProficiencyData(item, fullData);

#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] SetStatPointSystemEnabled: 아이템 {item.TypeID}, 활성화: {enabled}");
#endif
        }

        /// <summary>
        /// 레벨에 따른 포인트당 초기화 비용 계산
        /// 1레벨: 100원, 100레벨: 500원 (선형 증가)
        /// </summary>
        /// <param name="level">현재 레벨</param>
        /// <returns>포인트당 비용 (원)</returns>
        public int CalculateResetCostPerPoint(int level)
        {
#if DEBUG
            // 디버그 모드일 때 초기화 비용을 0원으로 설정
            if (ProficiencySettings.DevModeInstantLevelUp)
            {
                return 0;
            }
#endif
            
            if (level <= 1)
                return RESET_COST_MIN;
            if (level >= 100)
                return RESET_COST_MAX;
            
            // 선형 보간: cost = 100 + (level - 1) * (500 - 100) / (100 - 1)
            int costPerPoint = RESET_COST_MIN + (level - 1) * (RESET_COST_MAX - RESET_COST_MIN) / 99;
            return costPerPoint;
        }

        /// <summary>
        /// 스텟 포인트 초기화 비용 계산 (레벨에 비례)
        /// </summary>
        /// <param name="item">아이템</param>
        /// <returns>초기화 비용 (원)</returns>
        public int CalculateResetCost(Item item)
        {
            if (item == null)
                return 0;

#if DEBUG
            // 디버그 모드일 때 초기화 비용을 0원으로 설정
            if (ProficiencySettings.DevModeInstantLevelUp)
            {
                return 0;
            }
#endif

            var fullData = _dataManager.GetRuntimeProficiencyData(item);
            if (fullData == null || fullData.investedStatPoints == null || fullData.investedStatPoints.Count == 0)
                return 0;

            int totalInvestedPoints = 0;
            foreach (var kvp in fullData.investedStatPoints)
            {
                int investmentCount = kvp.Value;
                // 투자한 포인트 계산 (누적 비용)
                for (int i = 1; i <= investmentCount; i++)
                {
                    totalInvestedPoints += i; // 1 + 2 + 3 + ... + n = n(n+1)/2
                }
            }

            // 레벨에 따른 포인트당 비용 계산
            string? weaponType = GunHelper.GetWeaponType(item);
            bool isRocket = weaponType == "Rocket";
            int level = GetLevelFromXP(fullData.currentXP, isRocket);
            int costPerPoint = CalculateResetCostPerPoint(level);
            
            // 초기화 비용 = 투자한 총 포인트 × 레벨에 따른 포인트당 비용
            return totalInvestedPoints * costPerPoint;
        }

        /// <summary>
        /// 플레이어 돈 가져오기
        /// </summary>
        private float GetPlayerMoney()
        {
            try
            {
                // EconomyManager 사용 (정적 속성 Money 사용)
                if (EconomyManager.Instance != null)
                {
                    long money = EconomyManager.Money;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] GetPlayerMoney: EconomyManager.Money = {money}원");
#endif
                    return (float)money;
                }
                
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] GetPlayerMoney: EconomyManager.Instance가 null입니다.");
#endif
                
                return 0f;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] GetPlayerMoney 오류: {ex.Message}\n{ex.StackTrace}");
#endif
                return 0f;
            }
        }

        /// <summary>
        /// 플레이어 돈 차감
        /// </summary>
        private bool DeductPlayerMoney(float amount)
        {
            try
            {
                // EconomyManager.Pay() 사용 (Cost 구조체 사용)
                if (EconomyManager.Instance != null)
                {
                    long amountLong = (long)amount;
                    Cost cost = new Cost(amountLong);
                    bool result = EconomyManager.Pay(cost, true, true);
                    
#if DEBUG
                    if (result)
                    {
                        long remainingMoney = EconomyManager.Money;
                        UnityEngine.Debug.Log($"[GunMaster] DeductPlayerMoney: EconomyManager.Pay(Cost({amountLong})) 성공 - 잔액: {remainingMoney}원");
                    }
                    else
                    {
                        long currentMoney = EconomyManager.Money;
                        UnityEngine.Debug.LogWarning($"[GunMaster] DeductPlayerMoney: EconomyManager.Pay(Cost({amountLong})) 실패 - 필요: {amountLong}원, 보유: {currentMoney}원");
                    }
#endif
                    
                    return result;
                }
                
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] DeductPlayerMoney: EconomyManager.Instance가 null입니다.");
#endif
                
                return false;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] DeductPlayerMoney 오류: {ex.Message}\n{ex.StackTrace}");
#endif
                return false;
            }
        }

        /// <summary>
        /// 스텟 포인트 초기화 (투자 포인트 환원, 수동 투자 강화량 제거)
        /// </summary>
        /// <param name="item">아이템</param>
        /// <returns>환원된 포인트 수 (실패 시 -1)</returns>
        public int ResetStatPoints(Item item)
        {
            if (item == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] ResetStatPoints: item이 null입니다.");
#endif
                return 0;
            }

            var fullData = _dataManager.GetRuntimeProficiencyData(item);
            if (fullData == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] ResetStatPoints: fullData를 가져올 수 없습니다.");
#endif
                return 0;
            }

            if (fullData.investedStatPoints == null || fullData.investedStatPoints.Count == 0)
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ResetStatPoints: 투자된 포인트가 없습니다.");
#endif
                return 0;
            }

            // 초기화 비용 계산
            int resetCost = CalculateResetCost(item);
            
#if DEBUG
            // 디버그 모드일 때 초기화 비용을 0원으로 강제 설정
            if (ProficiencySettings.DevModeInstantLevelUp)
            {
                resetCost = 0;
            }
#endif
            
            // 돈 체크 및 차감 (디버그 모드일 때는 비용이 0이므로 건너뜀)
            if (resetCost > 0)
            {
                float playerMoney = GetPlayerMoney();
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ResetStatPoints: 초기화 비용 확인 - 필요: {resetCost}원, 보유: {playerMoney}원");
#endif
                
                if (playerMoney < resetCost)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ResetStatPoints: 돈이 부족합니다. 필요: {resetCost}원, 보유: {playerMoney}원");
#endif
                    return -1; // 실패 표시
                }
                
                // 돈 차감
                if (!DeductPlayerMoney(resetCost))
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ResetStatPoints: 돈 차감 실패");
#endif
                    return -1;
                }
                
#if DEBUG
                float remainingMoney = GetPlayerMoney();
                UnityEngine.Debug.Log($"[GunMaster] ResetStatPoints: 돈 차감 완료 - 차감: {resetCost}원, 잔액: {remainingMoney}원");
#endif
            }

            int totalRefundedPoints = 0;

            // 각 스탯의 투자 포인트 환원 계산 및 강화량 제거
            var investedStatsCopy = new Dictionary<int, int>(fullData.investedStatPoints);
            foreach (var kvp in investedStatsCopy)
            {
                int statHash = kvp.Key;
                int investmentCount = kvp.Value;

                // 투자한 포인트 계산 (누적 비용)
                int totalInvestedPoints = 0;
                for (int i = 1; i <= investmentCount; i++)
                {
                    // 이동속도 스탯은 두 배씩 포인트 소모 (1, 2, 4, 8, 16, 32...)
                    // 일반 스탯은 n번째 투자 비용 = n (1, 2, 3, 4...)
                    totalInvestedPoints += GetInvestmentCost(i, statHash);
                }

                totalRefundedPoints += totalInvestedPoints;

                // statBoosts에서 수동 투자 강화량 제거
                // 주의: 자동 강화량은 유지해야 하므로, 전체 강화량에서 수동 투자 강화량만 제거
                // 하지만 실제로는 수동 투자 강화량을 정확히 계산하기 어려우므로,
                // investedStatPoints에 기록된 투자 횟수를 기반으로 추정하여 제거
                // 더 정확한 방법: 투자 시마다 수동 투자 강화량을 별도로 저장하거나,
                // 초기화 시 전체 강화량을 제거하고 자동 강화량만 다시 적용
                // 현재는 간단하게: investedStatPoints에 기록된 스탯의 강화량을 모두 제거
                // (자동 강화와 수동 투자가 섞여 있으면 정확하지 않을 수 있음)
                
                // investedBoosts 초기화 및 statBoosts 재계산
                if (fullData.investedBoosts == null)
                {
                    fullData.investedBoosts = new Dictionary<int, float>();
                }
                if (fullData.randomBoosts == null)
                {
                    fullData.randomBoosts = new Dictionary<int, float>();
                }
                if (fullData.statBoosts == null)
                {
                    fullData.statBoosts = new Dictionary<int, float>();
                }
                
                // 투자 강화량 제거 (Dictionary에서 완전히 제거)
                if (fullData.investedBoosts.ContainsKey(statHash))
                {
                    fullData.investedBoosts.Remove(statHash);
                }
                
                // statBoosts 재계산: randomBoosts만 남김 (investedBoosts 제거)
                float randomBoost = fullData.randomBoosts.ContainsKey(statHash) ? fullData.randomBoosts[statHash] : 0f;
                
                // randomBoost가 0이면 statBoosts에서 완전히 제거
                if (randomBoost < 0.001f)
                {
                    if (fullData.statBoosts.ContainsKey(statHash))
                    {
                        fullData.statBoosts.Remove(statHash);
                    }
                }
                else
                {
                    fullData.statBoosts[statHash] = randomBoost;
                }
                
                // 스탯 재적용 (randomBoosts만 적용)
                float? originalValue = null;
                if (fullData.originalStats != null && fullData.originalStats.ContainsKey(statHash))
                {
                    originalValue = fullData.originalStats[statHash];
                }
                
                if (originalValue.HasValue)
                {
                    int itemId = item.TypeID;
                    ApplyStatModifierWithOriginalValue(item, statHash, randomBoost, itemId, fullData.uniqueId, originalValue.Value);
                }
            }

            // 포인트 환원
            fullData.statPoints += totalRefundedPoints;

            // 투자 정보 초기화
            fullData.investedStatPoints.Clear();

            // 데이터 저장
            _dataManager.SaveRuntimeProficiencyData(item, fullData);

#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] ResetStatPoints: 총 {totalRefundedPoints}포인트 환원, 잔여 포인트: {fullData.statPoints}");
#endif

            return totalRefundedPoints;
        }

        #endregion
    }
}
