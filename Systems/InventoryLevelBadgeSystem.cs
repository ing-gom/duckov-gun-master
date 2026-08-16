using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Duckov;
using Duckov.UI;
using Ducky.Sdk.GameApis;
using ItemStatsSystem;
using GunMaster.Helpers;

namespace GunMaster.Systems
{
    /// <summary>
    /// 인벤토리 아이템 아이콘 위에 레벨 배지를 표시하는 시스템
    /// </summary>
    public class InventoryLevelBadgeSystem
    {
        private static InventoryLevelBadgeSystem? _instance;
        public static InventoryLevelBadgeSystem Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new InventoryLevelBadgeSystem();
                }
                return _instance;
            }
        }

        // ItemDisplay별 배지 추적 (ItemDisplay -> GameObject)
        private Dictionary<MonoBehaviour, GameObject> _badgeCache = new Dictionary<MonoBehaviour, GameObject>();
        
        // ItemDisplay와 Item의 매핑 추적 (ItemDisplay -> Item TypeID + Location) - 정확한 매핑을 위해
        private Dictionary<MonoBehaviour, (int typeId, string location)> _displayItemMapping = new Dictionary<MonoBehaviour, (int, string)>();
        
        // 배치 업데이트를 위한 큐 (프레임드랍 방지)
        private HashSet<MonoBehaviour> _pendingUpdates = new HashSet<MonoBehaviour>();
        private bool _isBatchUpdateScheduled = false;
        
        // 인벤토리 열림 추적 (중복 업데이트 방지)
        private bool _isInventoryOpenRefreshScheduled = false;
        
        // 리플렉션 결과 캐싱 (성능 최적화)
        private static PropertyInfo? _cachedTargetProperty = null;
        
        // ItemDisplay 목록 캐싱 (최적화)
        private ItemDisplay[]? _cachedItemDisplays = null;
        private float _lastItemDisplayCacheTime = 0f;
        private const float ITEM_DISPLAY_CACHE_DURATION = 0.5f; // 0.5초 캐시 유지 (과도한 FindObjectsOfType 호출 방지, 프레임 드롭 완화)

        private InventoryLevelBadgeSystem()
        {
            // 리플렉션 결과 캐싱 (한 번만 수행)
            if (_cachedTargetProperty == null)
            {
                _cachedTargetProperty = typeof(ItemDisplay).GetProperty("Target", 
                    BindingFlags.Public | BindingFlags.Instance);
                if (_cachedTargetProperty == null)
                {
                    _cachedTargetProperty = typeof(ItemDisplay).GetProperty("Target");
                }
            }
        }

        /// <summary>
        /// 시스템 초기화
        /// </summary>
        public void Initialize()
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] InventoryLevelBadgeSystem.Initialize 시작");
#endif
                
                // 인벤토리/슬롯 변경 이벤트 구독 (위치 변경 감지)
                SubscribeToItemChangeEvents();
                
                // 인벤토리가 열렸을 때 배지 새로고침 (ItemHoveringUI.onSetupItem 이벤트)
                ItemHoveringUI.onSetupItem += OnItemHoveringUI;
                
                // 씬 초기화 후 배지 생성
                SceneLoader.onAfterSceneInitialize += OnSceneInitialize;
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] InventoryLevelBadgeSystem: SceneLoader.onAfterSceneInitialize 구독 완료");
#endif
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] InventoryLevelBadgeSystem.Initialize 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.Initialize 오류: {ex.Message}");
            }
        }
        /// <summary>
        /// 씬 초기화 후 배지 생성
        /// </summary>
        private void OnSceneInitialize(SceneLoadingContext context)
        {
            try
            {
#if DEBUG
                // SceneLoadingContext는 struct이므로 null 체크 불필요
                string sceneName = "Unknown";
                try
                {
                    var sceneNameProp = context.GetType().GetProperty("sceneName", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                    if (sceneNameProp != null)
                    {
                        sceneName = sceneNameProp.GetValue(context) as string ?? "Unknown";
                    }
                }
                catch
                {
                    // 속성 접근 실패 시 기본값 사용
                }
                UnityEngine.Debug.Log($"[GunMaster] InventoryLevelBadgeSystem.OnSceneInitialize: 씬 초기화 완료 - 씬 이름: {sceneName}");
#endif
                
                // 씬 로드 후 0.5초 대기 후 배지 생성
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.OnSceneInitialize 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 인벤토리 아이템 호버링 시 배지 새로고침 (인벤토리가 열렸을 때)
        /// 성능 최적화: 즉시 실행하지 않고 배치 처리로 지연 실행하여 프레임 드랍 방지
        /// </summary>
        private void OnItemHoveringUI(ItemHoveringUI uiInstance, Item item)
        {
            try
            {
                // 인벤토리가 열릴 때마다 배지 새로고침 (배치 처리)
                // 중복 스케줄링 방지
                if (!_isInventoryOpenRefreshScheduled)
                {
                    _isInventoryOpenRefreshScheduled = true;
                    
                    // 즉시 실행하지 않고 배치 처리로 지연 실행 (프레임 드랍 방지)
                    // 인벤토리를 열 때 여러 아이템이 한 번에 표시되므로, 모든 이벤트가 완료된 후 한 번만 처리
                    ScheduleInventoryOpenRefresh();
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.OnItemHoveringUI 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 인벤토리 열림 시 배지 새로고침 스케줄링
        /// </summary>
        private void ScheduleInventoryOpenRefresh()
        {
            var player = CharacterMainControl.Main;
            if (player == null)
                return; // 플레이어가 없으면 스케줄링하지 않음
            
            var monoBehaviour = player as MonoBehaviour;
            if (monoBehaviour == null)
                return; // MonoBehaviour가 아니면 스케줄링하지 않음
            
            // 게임 오브젝트가 비활성화되었거나 파괴되었으면 스케줄링하지 않음
            if (!monoBehaviour.gameObject.activeInHierarchy || monoBehaviour.gameObject == null)
                return;
            
            monoBehaviour.StartCoroutine(InventoryOpenRefreshCoroutine());
        }
        
        /// <summary>
        /// 인벤토리 열림 시 배지 새로고침 코루틴
        /// ItemDisplay가 완전히 초기화될 때까지 대기
        /// </summary>
        private System.Collections.IEnumerator InventoryOpenRefreshCoroutine()
        {
            // 첫 번째 프레임 대기 (ItemDisplay 생성 대기 및 여러 이벤트가 완료되도록)
            yield return null;
            
            // 프레임 끝까지 대기 (ItemDisplay 초기화 완료 대기)
            yield return new WaitForEndOfFrame();
            
            // 추가로 약간 대기 (ItemDisplay의 Target 속성이 설정될 시간 제공 및 인벤토리 열림 완료 대기)
            yield return new WaitForSeconds(0.3f);
            
            try
            {
                // ItemDisplay를 찾을 때까지 재시도 (최대 3회로 감소)
                int maxRetries = 3;
                int retryCount = 0;
                ItemDisplay[]? allItemDisplays = null;
                
                while (retryCount < maxRetries)
                {
                    // 캐시 무효화하여 최신 ItemDisplay를 가져오도록 함
                    _cachedItemDisplays = null;
                    _lastItemDisplayCacheTime = 0f;
                    
                    // ItemDisplay 찾기
                    allItemDisplays = GetItemDisplays(forceRefresh: true);
                    
                    if (allItemDisplays.Length > 0)
                    {
                        // ItemDisplay를 찾았으면 배지 업데이트 (한 번만 실행)
                        RefreshAllBadges(forceRefresh: true);
                        break;
                    }
                    
                    // ItemDisplay를 찾지 못했으면 대기 후 재시도
                    retryCount++;
                    if (retryCount < maxRetries)
                    {
                        yield return new WaitForSeconds(0.2f);
                    }
                }
                
                // 최종적으로 ItemDisplay를 찾지 못했어도 배지 업데이트 시도 (호버로 등록된 배지 유지)
                if (allItemDisplays == null || allItemDisplays.Length == 0)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] InventoryLevelBadgeSystem.InventoryOpenRefreshCoroutine: ItemDisplay를 찾지 못했지만 배지 업데이트 시도");
#endif
                    RefreshAllBadges(forceRefresh: true);
                }
            }
            finally
            {
                _isInventoryOpenRefreshScheduled = false;
            }
        }
        
        /// <summary>
        /// 인벤토리가 닫혔을 때 호출 (플래그 리셋)
        /// </summary>
        public void OnInventoryClosed()
        {
            _isInventoryOpenRefreshScheduled = false; // 다음 인벤토리 열림을 위해 리셋
        }
        
        /// <summary>
        /// 인벤토리/슬롯 변경 이벤트 구독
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
                // WeaponProficiencySystem과 동일한 방식으로 처리
                var slotChangedEventField = typeof(CharacterMainControl).GetField("OnMainCharacterSlotContentChangedEvent",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (slotChangedEventField != null)
                {
                    // 이벤트 필드 타입에서 Slot 타입 추출
                    var eventFieldType = slotChangedEventField.FieldType;
                    if (eventFieldType.IsGenericType && eventFieldType.GetGenericTypeDefinition() == typeof(System.Action<,>))
                    {
                        var genericArgs = eventFieldType.GetGenericArguments();
                        if (genericArgs.Length == 2 && genericArgs[0] == typeof(CharacterMainControl))
                        {
                            var slotType = genericArgs[1];
                            
                            // Action<CharacterMainControl, Slot> 타입 생성
                            var actionType = typeof(System.Action<,>).MakeGenericType(typeof(CharacterMainControl), slotType);
                            
                            // 현재 핸들러 가져오기
                            var currentHandler = slotChangedEventField.GetValue(null);
                            
                            // 새 핸들러 생성 (OnSlotContentChanged를 래핑)
                            var newHandlerMethod = typeof(InventoryLevelBadgeSystem).GetMethod("OnSlotContentChangedWrapper",
                                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            
                            if (newHandlerMethod != null)
                            {
                                var newHandler = System.Delegate.CreateDelegate(actionType, this, newHandlerMethod);
                                
                                if (currentHandler != null)
                                {
                                    newHandler = System.Delegate.Combine(currentHandler as System.Delegate, newHandler);
                                }
                                
                                slotChangedEventField.SetValue(null, newHandler);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.SubscribeToItemChangeEvents 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 슬롯 내용 변경 이벤트 핸들러 래퍼 (리플렉션용)
        /// </summary>
        private void OnSlotContentChangedWrapper(CharacterMainControl character, object slot)
        {
            OnSlotContentChanged(character, slot);
        }
        
        /// <summary>
        /// 인벤토리 변경 이벤트 핸들러 - 모든 배지 업데이트
        /// </summary>
        private void OnInventoryChanged(CharacterMainControl character, Inventory inventory, int index)
        {
            try
            {
                // 배치 업데이트로 스케줄링 (프레임드랍 방지)
                // InvalidateBadgeCache()를 호출하지 않음 - 깜박임 방지
                // RefreshAllBadges에서 기존 배지를 업데이트만 수행
                ScheduleBatchUpdate();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.OnInventoryChanged 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 슬롯 내용 변경 이벤트 핸들러 - 모든 배지 업데이트
        /// </summary>
        private void OnSlotContentChanged(CharacterMainControl character, object slot)
        {
            try
            {
                // 배치 업데이트로 스케줄링 (프레임드랍 방지)
                // InvalidateBadgeCache()를 호출하지 않음 - 깜박임 방지
                // RefreshAllBadges에서 기존 배지를 업데이트만 수행
                ScheduleBatchUpdate();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.OnSlotContentChanged 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 배지 캐시 무효화 (위치 변경 시 기존 배지 제거)
        /// </summary>
        private void InvalidateBadgeCache()
        {
            try
            {
                // 모든 배지 제거 (위치가 변경되었을 수 있으므로)
                var displaysToRemove = new List<MonoBehaviour>();
                foreach (var kvp in _badgeCache)
                {
                    if (kvp.Value != null)
                    {
                        UnityEngine.Object.Destroy(kvp.Value);
                    }
                    displaysToRemove.Add(kvp.Key);
                }
                
                foreach (var key in displaysToRemove)
                {
                    _badgeCache.Remove(key);
                    _displayItemMapping.Remove(key);
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.InvalidateBadgeCache 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 배치 업데이트 스케줄링 (프레임드랍 방지)
        /// </summary>
        private void ScheduleBatchUpdate()
        {
            if (_isBatchUpdateScheduled)
                return; // 이미 스케줄링됨
            
            var player = CharacterMainControl.Main;
            if (player == null)
                return; // 플레이어가 없으면 스케줄링하지 않음
            
            var monoBehaviour = player as MonoBehaviour;
            if (monoBehaviour == null)
                return; // MonoBehaviour가 아니면 스케줄링하지 않음
            
            // 게임 오브젝트가 비활성화되었거나 파괴되었으면 스케줄링하지 않음
            if (!monoBehaviour.gameObject.activeInHierarchy || monoBehaviour.gameObject == null)
                return;
            
            _isBatchUpdateScheduled = true;
            monoBehaviour.StartCoroutine(BatchUpdateCoroutine());
        }
        
        /// <summary>
        /// 배치 업데이트 코루틴 (프레임드랍 방지)
        /// </summary>
        private System.Collections.IEnumerator BatchUpdateCoroutine()
        {
            // 다음 프레임까지 대기 (현재 프레임의 모든 변경사항이 완료되도록)
            yield return null;
            
            // 프레임 끝까지 대기 (ItemDisplay가 완전히 업데이트되도록)
            yield return new WaitForEndOfFrame();
            
            try
            {
                // 캐시 무효화하여 최신 ItemDisplay를 가져오도록 함
                _cachedItemDisplays = null;
                _lastItemDisplayCacheTime = 0f;
                
                // 모든 배지 업데이트 (위치 변경 감지, 강제 새로고침)
                RefreshAllBadges(forceRefresh: true);
            }
            finally
            {
                _isBatchUpdateScheduled = false;
            }
        }
        
        /// <summary>
        /// ItemDisplay의 Target 속성을 가져옵니다 (캐시된 리플렉션 사용)
        /// </summary>
        private Item? GetItemFromDisplay(ItemDisplay display)
        {
            if (display == null || _cachedTargetProperty == null)
                return null;
            
            try
            {
                return _cachedTargetProperty.GetValue(display) as Item;
            }
            catch
            {
                return null;
            }
        }
        
        /// <summary>
        /// ItemDisplay 목록을 가져옵니다 (캐싱 최적화)
        /// </summary>
        private ItemDisplay[] GetItemDisplays(bool forceRefresh = false)
        {
            float currentTime = Time.time;
            
            // 강제 새로고침이 아니고 캐시가 유효하고 비어있지 않으면 재사용
            // 빈 배열은 캐시하지 않음 (ItemDisplay가 아직 생성되지 않았을 수 있음)
            if (!forceRefresh && _cachedItemDisplays != null && 
                _cachedItemDisplays.Length > 0 &&
                (currentTime - _lastItemDisplayCacheTime) < ITEM_DISPLAY_CACHE_DURATION)
            {
                return _cachedItemDisplays;
            }
            
            // 캐시 갱신
            _cachedItemDisplays = UnityEngine.Object.FindObjectsOfType<ItemDisplay>(true);
            _lastItemDisplayCacheTime = currentTime;
            
            // 빈 배열이면 캐시하지 않음 (다음 호출 시 다시 찾기)
            if (_cachedItemDisplays.Length == 0)
            {
                _cachedItemDisplays = null;
                _lastItemDisplayCacheTime = 0f;
            }
            
            return _cachedItemDisplays ?? Array.Empty<ItemDisplay>();
        }
        
        /// <summary>
        /// uniqueId에서 위치 정보를 추출합니다.
        /// 형식: "TypeID_Hash_Location_Stats..." 또는 "TypeID_Hash_Location"
        /// Location 형식: "Slot_X", "Inv_X", "Storage_X", "Container_TypeName_X"
        /// </summary>
        private string ExtractLocationFromUniqueId(string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return "Unknown";
            
            try
            {
                // uniqueId 형식: "TypeID_Hash_Location_Stats..."
                // 예: "407_-903260344_Slot_2_-2024040277:50.00_..."
                // 예: "407_-903260344_Storage_5_-2024040277:50.00_..."
                // 예: "407_-903260344_Container_InteractableLootbox_3_-2024040277:50.00_..."
                var parts = uniqueId.Split('_');
                if (parts.Length >= 3)
                {
                    string locationPrefix = parts[2];
                    
                    // "Slot" 또는 "Inv" 형식: parts[2] = "Slot"/"Inv", parts[3] = 숫자
                    if (parts.Length >= 4 && (locationPrefix == "Slot" || locationPrefix == "Inv"))
                    {
                        return $"{locationPrefix}_{parts[3]}";
                    }
                    // "Storage" 형식: parts[2] = "Storage", parts[3] = 숫자
                    else if (parts.Length >= 4 && locationPrefix == "Storage")
                    {
                        return $"{locationPrefix}_{parts[3]}";
                    }
                    // "Container" 형식: parts[2] = "Container", parts[3] = 타입명, parts[4] = 숫자
                    else if (parts.Length >= 5 && locationPrefix == "Container")
                    {
                        return $"{locationPrefix}_{parts[3]}_{parts[4]}";
                    }
                    // 단일 위치 문자열인 경우 (예: "Slot_1", "Storage_5", "Container_TypeName_3")
                    else if (locationPrefix.StartsWith("Slot_") || locationPrefix.StartsWith("Inv_") || 
                             locationPrefix.StartsWith("Storage_") || locationPrefix.StartsWith("Container_"))
                    {
                        return locationPrefix;
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] InventoryLevelBadgeSystem.ExtractLocationFromUniqueId 오류: {ex.Message}, uniqueId: {uniqueId}");
#endif
            }
            
            return "Unknown";
        }
        
        /// <summary>
        /// 모든 배지 새로고침 (저장된 데이터 기반 최적화)
        /// </summary>
        public void RefreshAllBadges(bool forceRefresh = false)
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] InventoryLevelBadgeSystem.RefreshAllBadges 시작 (forceRefresh: {forceRefresh})");
#endif
                
                // 모든 ItemDisplay 찾기
                var allItemDisplays = GetItemDisplays(forceRefresh);
                
                if (allItemDisplays.Length == 0)
                {
                    CleanupInvalidBadges(null);
                    return;
                }
                
                // 기존 배지 캐시 정리 (유효하지 않은 ItemDisplay 제거)
                CleanupInvalidBadges(allItemDisplays);
                
                // Item.variables에서 직접 데이터를 가져와서 배지 업데이트
                var processedDisplays = new HashSet<ItemDisplay>();
                var dataManager = WeaponProficiencyDataManager.Instance;
                var allSavedData = dataManager.GetAllProficiencyData();
                
                foreach (var display in allItemDisplays)
                {
                    if (display == null)
                        continue;
                    
                    try
                    {
                        Item? item = GetItemFromDisplay(display);
                        if (item == null || !GunHelper.IsWeapon(item))
                        {
                            // 무기가 아니면 배지 제거
                            if (_badgeCache.ContainsKey(display))
                            {
                                RemoveBadge(display);
                                _displayItemMapping.Remove(display);
                            }
                            continue;
                        }
                        
                        // Item.variables에서 직접 데이터 가져와서 배지 업데이트
                        UpdateLevelBadge(display, item, allSavedData, dataManager);
                        processedDisplays.Add(display);
                    }
                    catch (Exception ex)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] InventoryLevelBadgeSystem.RefreshAllBadges: 배지 업데이트 오류: {ex.Message}");
#endif
                    }
                }
                
                // 모든 총기 ItemDisplay 확인 및 배지 정리
                // 1. 처리되지 않은 총기 ItemDisplay의 배지 제거 (데이터가 없는 경우)
                // 2. 아이템이 없는 ItemDisplay의 배지 제거 (스왑으로 인해 다른 아이템으로 교체된 경우)
                // 3. 총기가 아닌 ItemDisplay의 배지 제거
                foreach (var display in allItemDisplays)
                {
                    if (display == null)
                        continue;
                    
                    try
                    {
                        Item? item = GetItemFromDisplay(display);
                        
                        // 아이템이 없거나 무기가 아니면 배지 제거
                        if (item == null || !GunHelper.IsWeapon(item))
                        {
                            if (_badgeCache.ContainsKey(display))
                            {
                                RemoveBadge(display);
                                _displayItemMapping.Remove(display);
                            }
                            continue;
                        }
                        
                        // 처리되지 않은 무기 ItemDisplay의 배지 제거
                        if (!processedDisplays.Contains(display))
                        {
                            // 저장된 데이터에 없는 무기는 배지 제거
                            RemoveBadge(display);
                            _displayItemMapping.Remove(display);
                        }
                    }
                    catch
                    {
                        // 무시
                    }
                }
                
                // 배지 캐시에 있지만 더 이상 존재하지 않거나 총기가 아닌 ItemDisplay의 배지 제거
                var displaysToCleanup = new List<MonoBehaviour>();
                foreach (var kvp in _badgeCache)
                {
                    if (kvp.Key == null || kvp.Value == null)
                    {
                        displaysToCleanup.Add(kvp.Key);
                        continue;
                    }
                    
                    var display = kvp.Key as ItemDisplay;
                    if (display == null)
                    {
                        displaysToCleanup.Add(kvp.Key);
                        continue;
                    }
                    
                    try
                    {
                        Item? item = GetItemFromDisplay(display);
                        
                        // 아이템이 없거나 무기가 아니면 배지 제거
                        if (item == null || !GunHelper.IsWeapon(item))
                        {
                            displaysToCleanup.Add(kvp.Key);
                            continue;
                        }
                        
                        // 처리되지 않은 무기는 배지 제거
                        if (!processedDisplays.Contains(display))
                        {
                            displaysToCleanup.Add(kvp.Key);
                        }
                    }
                    catch
                    {
                        displaysToCleanup.Add(kvp.Key);
                    }
                }
                
                // 정리할 배지 제거
                foreach (var displayKey in displaysToCleanup)
                {
                    var display = displayKey as ItemDisplay;
                    if (display != null)
                    {
                        RemoveBadge(display);
                    }
                    _displayItemMapping.Remove(displayKey);
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] InventoryLevelBadgeSystem.RefreshAllBadges 완료 - 배지 캐시: {_badgeCache.Count}개, 처리된 ItemDisplay: {processedDisplays.Count}개");
#endif
                
                // 배치 업데이트 완료 후 Canvas 한 번만 업데이트 (프레임드랍 방지)
                Canvas.ForceUpdateCanvases();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.RefreshAllBadges 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 유효하지 않은 배지 정리
        /// </summary>
        private void CleanupInvalidBadges(ItemDisplay[]? allItemDisplays = null)
        {
            try
            {
                // ItemDisplay 목록이 제공되지 않으면 가져오기
                if (allItemDisplays == null)
                {
                    allItemDisplays = GetItemDisplays(forceRefresh: false);
                }
                
                var validDisplays = new Dictionary<MonoBehaviour, GameObject>();
                var displaysToRemove = new List<MonoBehaviour>();
                var displaySet = new HashSet<ItemDisplay>(allItemDisplays);
                
                foreach (var kvp in _badgeCache)
                {
                    if (kvp.Key == null || kvp.Value == null)
                    {
                        displaysToRemove.Add(kvp.Key);
                        continue;
                    }
                    
                    // ItemDisplay가 여전히 존재하는지 확인
                    if (displaySet.Contains(kvp.Key as ItemDisplay))
                    {
                        validDisplays[kvp.Key] = kvp.Value;
                    }
                    else
                    {
                        // ItemDisplay가 더 이상 존재하지 않으면 배지 제거
                        if (kvp.Value != null)
                        {
                            UnityEngine.Object.Destroy(kvp.Value);
                        }
                        displaysToRemove.Add(kvp.Key);
                    }
                }
                
                // 제거할 항목 정리
                foreach (var key in displaysToRemove)
                {
                    _badgeCache.Remove(key);
                    _displayItemMapping.Remove(key);
                }
                _badgeCache = validDisplays;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.CleanupInvalidBadges 오류: {ex.Message}");
#endif
            }
        }

        /// <summary>
        /// 특정 ItemDisplay의 배지 업데이트 (Harmony 패치에서 호출 가능하도록 public)
        /// </summary>
        public void UpdateBadgeForDisplay(ItemDisplay display)
        {
            if (display == null)
                return;
            
            try
            {
                // ItemDisplay의 Target 속성 가져오기
                Item? item = GetItemFromDisplay(display);
                
                if (item == null)
                {
                    // 아이템이 없으면 배지 제거
                    if (_badgeCache.ContainsKey(display))
                    {
                        RemoveBadge(display);
                        _displayItemMapping.Remove(display);
                    }
                    return;
                }
                
                // 무기가 아니면 배지 제거
                if (!GunHelper.IsWeapon(item))
                {
                    if (_badgeCache.ContainsKey(display))
                    {
                        RemoveBadge(display);
                        _displayItemMapping.Remove(display);
                    }
                    return;
                }
                
                // 배지 업데이트 (Item.variables에서 직접 데이터 가져오기)
                var dataManager = WeaponProficiencyDataManager.Instance;
                var allSavedData = dataManager.GetAllProficiencyData();
                UpdateLevelBadge(display, item, allSavedData, dataManager);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] InventoryLevelBadgeSystem.UpdateBadgeForDisplay 오류: {ex.Message}");
#endif
            }
        }

        /// <summary>
        /// 레벨 배지 추가/업데이트 (Item.variables에서 직접 데이터 가져오기)
        /// </summary>
        private void UpdateLevelBadge(ItemDisplay display, Item item, 
            Dictionary<string, WeaponProficiencyFullData> allSavedData, 
            WeaponProficiencyDataManager dataManager)
        {
            if (display == null || item == null)
                return;

            try
            {
                // Item.variables에서 직접 데이터 가져오기
                var fullData = ItemVariablesHelper.LoadProficiencyData(item);
                
                if (fullData == null || fullData.proficiencyCount <= 0)
                {
                    // 레벨이 없으면 배지 제거
                    RemoveBadge(display);
                    return;
                }

                // 배지 생성 또는 업데이트
                CreateOrUpdateBadge(display, fullData.proficiencyCount);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.UpdateLevelBadge 오류: {ex.Message}");
            }
        }

        /// <summary>
        /// 배지 생성 또는 업데이트
        /// </summary>
        private void CreateOrUpdateBadge(ItemDisplay display, int level)
        {
            if (display == null)
                return;

            try
            {
                // Transform 가져오기
                var transformProp = typeof(ItemDisplay).GetProperty("transform");
                if (transformProp == null)
                    return;

                Transform? displayTransform = transformProp.GetValue(display) as Transform;
                if (displayTransform == null)
                    return;

                // 기존 배지 찾기 또는 생성
                GameObject badge;
                if (_badgeCache.TryGetValue(display, out var existingBadge) && existingBadge != null)
                {
                    badge = existingBadge;
                }
                else
                {
                    // 배지 GameObject 생성
                    badge = new GameObject("GunMasterLevelBadge");
                    badge.transform.SetParent(displayTransform, false);
                    
                    // RectTransform 설정 (우측 상단에 배치, 위치를 살짝 아래로)
                    RectTransform rect = badge.AddComponent<RectTransform>();
                    rect.anchorMin = new Vector2(1, 1);
                    rect.anchorMax = new Vector2(1, 1);
                    rect.pivot = new Vector2(1, 1);
                    rect.sizeDelta = new Vector2(40, 20);
                    rect.anchoredPosition = new Vector2(-5, -15); // Y 위치를 -5에서 -15로 조정 (아래로 이동)

                    // 배경 이미지 추가
                    Image bg = badge.AddComponent<Image>();
                    bg.color = new Color(0, 0, 0, 0.7f); // 반투명 검은색 배경

                    // 텍스트 추가
                    GameObject textObj = new GameObject("LevelText");
                    textObj.transform.SetParent(badge.transform, false);
                    RectTransform textRect = textObj.AddComponent<RectTransform>();
                    textRect.anchorMin = Vector2.zero;
                    textRect.anchorMax = Vector2.one;
                    textRect.sizeDelta = Vector2.zero;
                    textRect.anchoredPosition = Vector2.zero;

                    TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
                    text.fontSize = 12;
                    text.color = Color.white;
                    text.alignment = TextAlignmentOptions.Center;
                    text.fontStyle = FontStyles.Bold;

                    _badgeCache[display] = badge;
                }

                // 레벨에 따른 색상 결정
                string levelColor = GetLevelColor(level);
                
                // 텍스트 업데이트
                TextMeshProUGUI? textComponent = badge.GetComponentInChildren<TextMeshProUGUI>();
                if (textComponent != null)
                {
                    textComponent.text = $"<color={levelColor}>Lv.{level}</color>";
                }

                // 배지 활성화
                badge.SetActive(true);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.CreateOrUpdateBadge 오류: {ex.Message}");
            }
        }

        /// <summary>
        /// 배지 제거 (Harmony 패치에서 호출 가능하도록 public)
        /// </summary>
        public void RemoveBadgeForDisplay(ItemDisplay display)
        {
            RemoveBadge(display);
        }
        
        /// <summary>
        /// 배지 제거 (내부 메서드)
        /// </summary>
        private void RemoveBadge(ItemDisplay display)
        {
            if (display == null)
                return;

            if (_badgeCache.TryGetValue(display, out var badge) && badge != null)
            {
                badge.SetActive(false);
            }
        }

        /// <summary>
        /// 레벨에 따른 색상 반환 (WeaponProficiencyUIDisplay와 동일한 로직)
        /// </summary>
        private string GetLevelColor(int level)
        {
            if (level <= 25)
            {
                return "white";
            }
            else if (level <= 50)
            {
                return "#00FF00"; // 초록색
            }
            else if (level <= 75)
            {
                return "#0080FF"; // 파란색
            }
            else if (level <= 100)
            {
                return "#8000FF"; // 보라색
            }
            else
            {
                return "#FFD700"; // 금색
            }
        }

        /// <summary>
        /// 모든 배지 정리
        /// </summary>
        public void Cleanup()
        {
            foreach (var badge in _badgeCache.Values)
            {
                if (badge != null)
                {
                    UnityEngine.Object.Destroy(badge);
                }
            }
            _badgeCache.Clear();
        }

        /// <summary>
        /// 시스템 정리
        /// </summary>
        public void Dispose()
        {
            // 인벤토리 아이템 호버링 이벤트 구독 해제
            ItemHoveringUI.onSetupItem -= OnItemHoveringUI;
            
            // 씬 초기화 이벤트 구독 해제
            SceneLoader.onAfterSceneInitialize -= OnSceneInitialize;
            
            // 인벤토리/슬롯 변경 이벤트 구독 해제
            try
            {
                var inventoryChangedEventField = typeof(CharacterMainControl).GetField("OnMainCharacterInventoryChangedEvent",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (inventoryChangedEventField != null)
                {
                    var currentHandler = inventoryChangedEventField.GetValue(null) as System.Action<CharacterMainControl, Inventory, int>;
                    if (currentHandler != null)
                    {
                        var newHandler = (System.Action<CharacterMainControl, Inventory, int>)System.Delegate.Remove(currentHandler, OnInventoryChanged);
                        inventoryChangedEventField.SetValue(null, newHandler);
                    }
                }
                
                var slotChangedEventField = typeof(CharacterMainControl).GetField("OnMainCharacterSlotContentChangedEvent",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (slotChangedEventField != null)
                {
                    // 이벤트 필드 타입에서 Slot 타입 추출
                    var eventFieldType = slotChangedEventField.FieldType;
                    if (eventFieldType.IsGenericType && eventFieldType.GetGenericTypeDefinition() == typeof(System.Action<,>))
                    {
                        var genericArgs = eventFieldType.GetGenericArguments();
                        if (genericArgs.Length == 2 && genericArgs[0] == typeof(CharacterMainControl))
                        {
                            var slotType = genericArgs[1];
                            var actionType = typeof(System.Action<,>).MakeGenericType(typeof(CharacterMainControl), slotType);
                            
                            var currentHandler = slotChangedEventField.GetValue(null) as System.Delegate;
                            if (currentHandler != null)
                            {
                                // OnSlotContentChangedWrapper 메서드로 델리게이트 생성
                                var wrapperMethod = typeof(InventoryLevelBadgeSystem).GetMethod("OnSlotContentChangedWrapper",
                                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                
                                if (wrapperMethod != null)
                                {
                                    var handlerToRemove = System.Delegate.CreateDelegate(actionType, this, wrapperMethod);
                                    var newHandler = System.Delegate.Remove(currentHandler, handlerToRemove);
                                    slotChangedEventField.SetValue(null, newHandler);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryLevelBadgeSystem.Dispose: 이벤트 구독 해제 오류: {ex.Message}");
            }
            
            Cleanup();
        }
    }
}

