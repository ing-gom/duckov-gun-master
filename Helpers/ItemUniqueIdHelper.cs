using System;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using ItemStatsSystem;
using GunMaster.Systems;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 아이템 고유 식별자 생성 헬퍼
    /// 같은 TypeID라도 다른 아이템 인스턴스를 구분하기 위한 고유 키를 생성합니다.
    /// 위치 정보를 포함하여 같은 위치의 아이템을 구분합니다.
    /// </summary>
    public static class ItemUniqueIdHelper
    {
        // 아이템별 고유 인스턴스 ID 관리
        // 키: Item 객체, 값: (고유 ID, 위치 정보) 튜플
        private static System.Collections.Generic.Dictionary<Item, (string uniqueId, string location)> _itemUniqueIdCache = 
            new System.Collections.Generic.Dictionary<Item, (string, string)>();
        private static readonly object _lockObject = new object();

        /// <summary>
        /// 아이템의 고유 식별자를 생성합니다.
        /// TypeID, 위치 정보, 그리고 아이템의 초기 스탯 값들을 조합하여 고유 키를 만듭니다.
        /// 같은 TypeID라도 위치나 스탯이 다른 아이템은 다른 uniqueId를 가집니다.
        /// 위치가 변경되면 uniqueId가 재생성됩니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <param name="forceRegenerate">강제로 재생성할지 여부 (위치 변경 시 사용)</param>
        /// <returns>고유 식별자 (문자열)</returns>
        public static string GetUniqueId(Item item, bool forceRegenerate = false)
        {
            if (item == null)
                return "0";

            try
            {
                // 현재 위치 정보 가져오기
                string currentLocation = ItemLocationHelper.GetItemLocation(item);
                
                // 캐시 확인 (Item 객체 기반)
                // 주의: GetUniqueId는 위치 변경을 감지하지 않고 캐시만 확인합니다.
                // 위치 변경 감지 및 마이그레이션은 GetUniqueIdWithLocationCheck에서 수행해야 합니다.
                lock (_lockObject)
                {
                    if (!forceRegenerate && _itemUniqueIdCache.TryGetValue(item, out var cached))
                    {
                        // 위치가 변경되었는지 확인
                        if (cached.location == currentLocation)
                        {
                            // 위치가 같으면 캐시된 ID 반환
                            return cached.uniqueId;
                        }
                        else
                        {
                            // 위치가 변경되었으면 캐시에서 제거하고 재생성
                            _itemUniqueIdCache.Remove(item);
                        }
                    }
                }

                // TypeID를 기본으로 사용
                int typeId = item.TypeID;
                
                // Item 객체의 고유 주소값 추가 (런타임 구분용)
                int itemAddress = RuntimeHelpers.GetHashCode(item);
                
                // 위치 정보 추가 (같은 위치의 아이템 구분)
                string locationKey = currentLocation;
                
                // 주요 스탯 값들을 조합하여 고유성 보장
                var sb = new StringBuilder();
                sb.Append(typeId);
                sb.Append("_");
                sb.Append(itemAddress); // 객체 주소값 사용
                sb.Append("_");
                sb.Append(locationKey);
                
                // 주요 스탯 해시 목록
                int[] keyStats = new[]
                {
                    "Damage".GetHashCode(),
                    "Capacity".GetHashCode(),
                    "ShootSpeed".GetHashCode(),
                    "ReloadTime".GetHashCode(),
                    "BulletSpeed".GetHashCode(),
                    "BulletDistance".GetHashCode()
                };
                
                // 스탯 값들을 조합하여 고유성 보장
                foreach (int statHash in keyStats)
                {
                    var stat = item.GetStat(statHash);
                    if (stat != null)
                    {
                        float statValue = stat.BaseValue;
                        sb.Append("_");
                        sb.Append(statHash);
                        sb.Append(":");
                        sb.Append(statValue.ToString("F2"));
                    }
                }
                
                string uniqueId = sb.ToString();
                
                // Item 객체 캐시에 저장 (위치 정보 포함)
                lock (_lockObject)
                {
                    _itemUniqueIdCache[item] = (uniqueId, currentLocation);
                }
                
                return uniqueId;
            }
            catch (Exception)
            {
                // 오류 발생 시 TypeID와 타임스탬프 조합
                return $"{item.TypeID}_{System.DateTime.Now.Ticks}";
            }
        }
        
        /// <summary>
        /// 아이템의 위치 변경을 감지하고 uniqueId를 재생성합니다.
        /// 위치가 변경되었으면 기존 데이터를 새 uniqueId로 마이그레이션합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <param name="dataManager">데이터 매니저 (마이그레이션용)</param>
        /// <returns>새로운 uniqueId (위치가 변경되지 않았으면 기존 uniqueId)</returns>
        public static string GetUniqueIdWithLocationCheck(Item item, WeaponProficiencyDataManager? dataManager = null)
        {
            if (item == null)
                return "0";

            try
            {
                string currentLocation = ItemLocationHelper.GetItemLocation(item);
                string? oldUniqueId = null;
                bool locationChanged = false;
                
                // 캐시에서 이전 정보 확인
                lock (_lockObject)
                {
                    if (_itemUniqueIdCache.TryGetValue(item, out var cached))
                    {
                        if (cached.location != currentLocation)
                        {
                            // 위치가 변경됨
                            // "Unknown" 위치는 임시 상태이므로 마이그레이션하지 않음
                            // "Unknown"에서 다른 위치로 변경될 때만 마이그레이션 수행
                            if (currentLocation == "Unknown")
                            {
                                // "Unknown" 위치로 변경되는 경우는 마이그레이션하지 않고 기존 ID 유지
                                _itemUniqueIdCache[item] = (cached.uniqueId, currentLocation);
                                return cached.uniqueId;
                            }
                            else if (cached.location == "Unknown")
                            {
                                // "Unknown"에서 실제 위치로 변경되는 경우는 마이그레이션 수행
                                oldUniqueId = cached.uniqueId;
                                locationChanged = true;
                            }
                            else
                            {
                                // 실제 위치 간 변경
                                oldUniqueId = cached.uniqueId;
                                locationChanged = true;
                            }
                        }
                        else
                        {
                            // 위치가 같으면 기존 ID 반환
                            return cached.uniqueId;
                        }
                    }
                }
                
                // 새 uniqueId 생성
                string newUniqueId = GetUniqueId(item, forceRegenerate: true);
                
                // 캐시에 이전 위치가 없어도 현재 위치가 아닌 다른 위치의 데이터를 찾아서 마이그레이션 시도
                // (아이템이 이동했는데 캐시가 초기화되었거나 다른 Item 객체 인스턴스인 경우)
                if (!locationChanged && oldUniqueId == null && dataManager != null && currentLocation != "Unknown")
                {
                    // 현재 위치의 데이터가 있는지 먼저 확인
                    int itemTypeId = item.TypeID;
                    // Item 객체의 고유 주소값 사용
                    int currentItemAddress = RuntimeHelpers.GetHashCode(item);
                    var allData = dataManager.GetAllProficiencyData();
                    string? foundUniqueIdAtCurrentLocation = null;
                    string? foundUniqueIdAtOtherLocation = null;
                    
                    foreach (var kvp in allData)
                    {
                        if (kvp.Value.itemId == itemTypeId)
                        {
                            string savedLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(kvp.Key);
                            
                            // 객체 주소값으로만 매칭 (스탯 값은 사용하지 않음)
                            string[] parts = kvp.Key.Split('_');
                            if (parts.Length >= 2 && int.TryParse(parts[1], out int savedAddress))
                            {
                                // 객체 주소값이 일치하는 경우만 같은 아이템으로 인식
                                if (savedAddress == currentItemAddress)
                                {
                                    if (savedLocation == currentLocation)
                                    {
                                        // 현재 위치에 데이터가 있으면 uniqueId만 업데이트 (마이그레이션 불필요)
                                        foundUniqueIdAtCurrentLocation = kvp.Key;
                                        break; // 일치하는 것을 찾으면 즉시 종료
                                    }
                                    else if (savedLocation != "Unknown")
                                    {
                                        // 다른 위치에 데이터가 있으면 마이그레이션 수행
                                        foundUniqueIdAtOtherLocation = kvp.Key;
                                        break; // 일치하는 것을 찾으면 즉시 종료
                                    }
                                }
                            }
                        }
                    }
                    
                    if (foundUniqueIdAtCurrentLocation != null)
                    {
                        // 현재 위치에 데이터가 있으면 uniqueId만 업데이트 (마이그레이션 불필요)
                        if (foundUniqueIdAtCurrentLocation != newUniqueId)
                        {
                            // uniqueId가 다르면 마이그레이션 수행
                            oldUniqueId = foundUniqueIdAtCurrentLocation;
                            locationChanged = true;
                        }
                    }
                    else if (foundUniqueIdAtOtherLocation != null)
                    {
                        // 현재 위치에 데이터가 없고 다른 위치에 데이터가 있으면 마이그레이션 수행
                        oldUniqueId = foundUniqueIdAtOtherLocation;
                        locationChanged = true;
                    }
                    // 객체 주소값 매칭 실패 시, 창고에서 인벤토리로 이동한 경우 TypeID와 위치로 매칭 시도
                    else if (foundUniqueIdAtCurrentLocation == null && foundUniqueIdAtOtherLocation == null)
                    {
                        // 인벤토리나 슬롯 위치로 변경된 경우 (창고에서 가져온 아이템)
                        if (currentLocation.StartsWith("Inv_") || currentLocation.StartsWith("Slot_"))
                        {
                            // 창고 위치(Storage_* 또는 Container_*)에서 인벤토리/슬롯으로 이동한 데이터 찾기
                            string? bestMatchUniqueId = null;
                            double bestMatchTime = 0;
                            
                            foreach (var kvp in allData)
                            {
                                if (kvp.Value.itemId == itemTypeId)
                                {
                                    string savedLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(kvp.Key);
                                    
                                    // 창고 위치에서 인벤토리/슬롯으로 이동한 경우
                                    if (savedLocation.StartsWith("Storage_") || savedLocation.StartsWith("Container_"))
                                    {
                                        // 가장 최근에 업데이트된 데이터 사용 (lastLocationUpdateTime 기준)
                                        if (bestMatchUniqueId == null || kvp.Value.lastLocationUpdateTime > bestMatchTime)
                                        {
                                            bestMatchUniqueId = kvp.Key;
                                            bestMatchTime = kvp.Value.lastLocationUpdateTime;
                                        }
                                    }
                                }
                            }
                            
                            if (bestMatchUniqueId != null)
                            {
                                oldUniqueId = bestMatchUniqueId;
                                locationChanged = true;
                            }
                        }
                    }
                }
                
                // 위치가 변경되었고 기존 데이터가 있으면 즉시 마이그레이션 (동기 처리)
                if (locationChanged && oldUniqueId != null && dataManager != null)
                {
                    // 캐시에서 가져온 oldUniqueId로 직접 찾기 시도
                    var oldData = dataManager.GetWeaponProficiencyFullData(oldUniqueId);
                    
                    // 직접 찾지 못했으면 TypeID와 이전 위치로 찾기
                    if (oldData == null)
                    {
                        string oldLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(oldUniqueId);
                        int itemTypeId = ExtractTypeId(oldUniqueId);
                        
                        // "Unknown" 위치에서 실제 위치로 변경되는 경우, 모든 저장된 데이터에서 TypeID로 매칭 시도
                        if (oldLocation == "Unknown")
                        {
                            // "Unknown" 위치의 데이터는 저장되지 않았을 수 있으므로, 
                            // 모든 저장된 데이터에서 TypeID로 매칭 시도 (위치 무시)
                            var allData = dataManager.GetAllProficiencyData();
                            foreach (var kvp in allData)
                            {
                                if (kvp.Value.itemId == itemTypeId)
                                {
                                    // TypeID가 일치하는 첫 번째 데이터 사용
                                    oldData = kvp.Value;
                                    oldUniqueId = kvp.Key;
                                    break;
                                }
                            }
                        }
                        else
                        {
                            // 실제 위치 간 변경인 경우, TypeID와 이전 위치로 찾기
                            // 위치 변경 시 객체 주소값이 달라질 수 있으므로, 캐시된 이전 객체 주소값 사용
                            var allData = dataManager.GetAllProficiencyData();
                            string? bestMatchUniqueId = null;
                            
                            // 캐시에서 이전 객체 주소값 가져오기
                            int? cachedOldAddress = null;
                            lock (_lockObject)
                            {
                                if (_itemUniqueIdCache.TryGetValue(item, out var cached))
                                {
                                    // 캐시된 uniqueId에서 객체 주소값 추출
                                    string[] cachedParts = cached.uniqueId.Split('_');
                                    if (cachedParts.Length >= 2 && int.TryParse(cachedParts[1], out int cachedAddress))
                                    {
                                        cachedOldAddress = cachedAddress;
                                    }
                                }
                            }
                            
                            // 현재 객체 주소값 (위치 변경 후 새로운 객체일 수 있음)
                            int currentItemAddress = RuntimeHelpers.GetHashCode(item);
                            
                            foreach (var kvp in allData)
                            {
                                if (kvp.Value.itemId == itemTypeId)
                                {
                                    string savedLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(kvp.Key);
                                    if (savedLocation == oldLocation)
                                    {
                                        // uniqueId에서 저장된 객체 주소값 추출
                                        string[] parts = kvp.Key.Split('_');
                                        if (parts.Length >= 2 && int.TryParse(parts[1], out int savedAddress))
                                        {
                                            // 캐시된 이전 객체 주소값과 일치하는 경우 (위치 변경 전 같은 객체)
                                            if (cachedOldAddress.HasValue && savedAddress == cachedOldAddress.Value)
                                            {
                                                bestMatchUniqueId = kvp.Key;
                                                oldData = kvp.Value;
                                                break; // 일치하는 것을 찾으면 즉시 종료
                                            }
                                            // 현재 객체 주소값과 일치하는 경우 (같은 객체가 위치만 변경)
                                            else if (savedAddress == currentItemAddress)
                                            {
                                                bestMatchUniqueId = kvp.Key;
                                                oldData = kvp.Value;
                                                break; // 일치하는 것을 찾으면 즉시 종료
                                            }
                                        }
                                    }
                                }
                            }
                            
                            // 객체 주소값 매칭 실패 시, 같은 TypeID와 이전 위치의 첫 번째 데이터 사용
                            // (위치 변경 시 객체가 교체되었을 가능성)
                            if (bestMatchUniqueId == null)
                            {
                                foreach (var kvp in allData)
                                {
                                    if (kvp.Value.itemId == itemTypeId)
                                    {
                                        string savedLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(kvp.Key);
                                        if (savedLocation == oldLocation)
                                        {
                                            bestMatchUniqueId = kvp.Key;
                                            oldData = kvp.Value;
                                            break;
                                        }
                                    }
                                }
                            }
                            
                            if (bestMatchUniqueId != null)
                            {
                                oldUniqueId = bestMatchUniqueId;
                            }
                        }
                    }
                    
                    if (oldData != null)
                    {
                        // 중요: 기존 위치의 데이터를 먼저 삭제하여 다른 아이템이 잘못 매칭되는 것을 방지
                        dataManager.RemoveWeaponProficiencyData(oldUniqueId);
                        
                        // 기존 데이터를 새 uniqueId로 복사
                        oldData.uniqueId = newUniqueId;
                        // 위치 변경 시간 업데이트 (같은 총기 스왑 이슈 해결용)
                        oldData.lastLocationUpdateTime = Time.timeAsDouble;
                        dataManager.SaveWeaponProficiencyFullData(oldData, immediateSave: true);
                        
#if DEBUG
                        // Container_ 위치로 마이그레이션되는 경우 로그 출력
                        if (currentLocation.StartsWith("Container_"))
                        {
                            string oldLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(oldUniqueId);
                            UnityEngine.Debug.Log($"[GunMaster] GetUniqueIdWithLocationCheck: Container_ 위치로 마이그레이션 - {oldLocation} -> {currentLocation}, uniqueId: {oldUniqueId} -> {newUniqueId}");
                        }
#endif
                        
                        // 캐시 즉시 업데이트
                        lock (_lockObject)
                        {
                            _itemUniqueIdCache[item] = (newUniqueId, currentLocation);
                        }
                    }
                    else
                    {
                        // 데이터를 찾지 못했어도 캐시는 업데이트
                        lock (_lockObject)
                        {
                            _itemUniqueIdCache[item] = (newUniqueId, currentLocation);
                        }
                    }
                }
                else
                {
                    // 위치가 변경되지 않았거나 데이터 매니저가 없으면 캐시만 업데이트
                    lock (_lockObject)
                    {
                        _itemUniqueIdCache[item] = (newUniqueId, currentLocation);
                    }
                }
                
                return newUniqueId;
            }
            catch (Exception)
            {
                return GetUniqueId(item);
            }
        }
        
        /// <summary>
        /// 캐시 초기화
        /// </summary>
        public static void ClearCache()
        {
            lock (_lockObject)
            {
                _itemUniqueIdCache.Clear();
            }
        }
        
        /// <summary>
        /// 아이템의 현재 위치 정보를 가져옵니다.
        /// </summary>
        public static string GetItemLocation(Item item)
        {
            return ItemLocationHelper.GetItemLocation(item);
        }
        
        /// <summary>
        /// 고유 식별자에서 TypeID를 추출합니다.
        /// </summary>
        /// <param name="uniqueId">고유 식별자</param>
        /// <returns>TypeID (추출 실패 시 0)</returns>
        public static int ExtractTypeId(string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return 0;
            
            try
            {
                // "TypeID_Hash_..." 형식에서 TypeID 추출
                int underscoreIndex = uniqueId.IndexOf('_');
                if (underscoreIndex > 0)
                {
                    string typeIdStr = uniqueId.Substring(0, underscoreIndex);
                    if (int.TryParse(typeIdStr, out int typeId))
                    {
                        return typeId;
                    }
                }
                
                // 형식이 다르면 전체를 TypeID로 간주
                if (int.TryParse(uniqueId, out int directTypeId))
                {
                    return directTypeId;
                }
            }
            catch (Exception)
            {
            }
            
            return 0;
        }
    }
}


