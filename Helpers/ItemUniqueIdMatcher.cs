using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using ItemStatsSystem;
using GunMaster.Systems;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 아이템과 저장된 uniqueId를 매칭하는 헬퍼 클래스
    /// 게임 재시작 후에도 같은 아이템을 찾을 수 있도록 매칭 로직 제공
    /// </summary>
    public static class ItemUniqueIdMatcher
    {
        /// <summary>
        /// 저장된 uniqueId 목록에서 현재 아이템과 가장 일치하는 uniqueId를 찾습니다.
        /// 스왑 시에도 올바르게 매칭하기 위해 위치가 다를 때도 매칭을 시도합니다.
        /// </summary>
        /// <param name="item">매칭할 아이템</param>
        /// <param name="savedUniqueIds">저장된 uniqueId 목록</param>
        /// <param name="dataManager">데이터 매니저 (원본 스탯 값 조회용)</param>
        /// <returns>일치하는 uniqueId, 없으면 null</returns>
        public static string? FindMatchingUniqueId(Item item, IEnumerable<string> savedUniqueIds, WeaponProficiencyDataManager dataManager)
        {
            if (item == null || savedUniqueIds == null || dataManager == null)
                return null;

            try
            {
                int itemTypeId = item.TypeID;
                
                // 현재 아이템의 위치 가져오기
                string currentLocation = ItemLocationHelper.GetItemLocation(item);
                
                // 저장된 uniqueId들 중에서 매칭 시도
                // Item 객체의 고유 주소값을 사용하여 매칭 (스왑 시에도 올바르게 매칭하기 위해 위치가 다를 때도 시도)
                // 같은 위치에 여러 데이터가 있을 수 있으므로 객체 주소값으로 구분
                string? bestMatchUniqueId = null;
                int bestMatchScore = -1;
                
                // Item 객체의 고유 주소값 (런타임 해시코드)
                // RuntimeHelpers.GetHashCode는 객체의 실제 메모리 주소 기반 고유 해시코드를 반환
                int currentItemAddress = RuntimeHelpers.GetHashCode(item);
                
                // 현재 아이템의 주요 스탯 값들 (스왑 시 객체 주소값이 달라질 수 있으므로 스탯으로 추가 확인)
                var currentItemStats = GetItemKeyStats(item);
                
                foreach (string savedUniqueId in savedUniqueIds)
                {
                    // TypeID가 일치하는지 확인
                    int savedTypeId = ItemUniqueIdHelper.ExtractTypeId(savedUniqueId);
                    if (savedTypeId != itemTypeId)
                        continue;
                    
                    // uniqueId에서 위치 추출
                    string savedLocation = ExtractLocationFromUniqueId(savedUniqueId);
                    
                    // 객체 주소값으로 매칭 점수 계산
                    int matchScore = 0;
                    
                    // uniqueId에서 해시코드 추출 (저장된 객체 주소값)
                    string[] parts = savedUniqueId.Split('_');
                    if (parts.Length >= 2 && int.TryParse(parts[1], out int savedAddress))
                    {
                        // 객체 주소값이 일치하면 같은 아이템 (가장 중요)
                        if (savedAddress == currentItemAddress)
                        {
                            // 위치가 같으면 최고 점수, 다르면 높은 점수 (스왑 가능성)
                            if (savedLocation == currentLocation)
                            {
                                matchScore = 100; // 객체 주소값 + 위치 일치 시 최고 점수
                            }
                            else
                            {
                                matchScore = 90; // 객체 주소값 일치하지만 위치가 다름 (스왑 중)
                            }
                        }
                        else
                        {
                            // 주소값이 다르면 스탯 값으로 추가 확인 (스왑 시 객체 주소값이 달라질 수 있음)
                            var savedStats = ExtractStatsFromUniqueId(savedUniqueId);
                            if (CompareStats(currentItemStats, savedStats))
                            {
                                // 스탯 값이 일치하면 같은 아이템 (스왑 가능성)
                                if (savedLocation == currentLocation)
                                {
                                    matchScore = 50; // 스탯 일치 + 위치 일치
                                }
                                else
                                {
                                    matchScore = 40; // 스탯 일치하지만 위치가 다름 (스왑 가능성)
                                }
                            }
                            else
                            {
                                // 주소값도 다르고 스탯도 다르면 다른 아이템
                                if (savedLocation == currentLocation)
                                {
                                    matchScore = 10; // 위치만 일치 (낮은 점수)
                                }
                                else
                                {
                                    continue; // 위치도 다르면 매칭 실패
                                }
                            }
                        }
                    }
                    else
                    {
                        // 주소값을 추출할 수 없으면 스탯 값으로 확인
                        var savedStats = ExtractStatsFromUniqueId(savedUniqueId);
                        if (CompareStats(currentItemStats, savedStats))
                        {
                            if (savedLocation == currentLocation)
                            {
                                matchScore = 50; // 스탯 일치 + 위치 일치
                            }
                            else
                            {
                                matchScore = 40; // 스탯 일치하지만 위치가 다름
                            }
                        }
                        else
                        {
                            if (savedLocation == currentLocation)
                            {
                                matchScore = 10; // 위치만 일치
                            }
                            else
                            {
                                continue; // 위치도 다르면 매칭 실패
                            }
                        }
                    }
                    
                    // 가장 높은 점수의 매칭 선택 (객체 주소값 일치 우선)
                    if (bestMatchUniqueId == null || matchScore > bestMatchScore)
                    {
                        bestMatchUniqueId = savedUniqueId;
                        bestMatchScore = matchScore;
                    }
                }
                
                return bestMatchUniqueId;
            }
            catch (Exception)
            {
                return null;
            }
        }
        
        /// <summary>
        /// 아이템의 주요 스탯 값들을 가져옵니다.
        /// </summary>
        public static Dictionary<int, float> GetItemKeyStats(Item item)
        {
            var stats = new Dictionary<int, float>();
            if (item == null)
                return stats;
            
            // 주요 스탯 해시 목록 (uniqueId 생성 시 사용한 것과 동일)
            int[] keyStats = new[]
            {
                "Damage".GetHashCode(),
                "Capacity".GetHashCode(),
                "ShootSpeed".GetHashCode(),
                "ReloadTime".GetHashCode(),
                "BulletSpeed".GetHashCode(),
                "BulletDistance".GetHashCode()
            };
            
            foreach (int statHash in keyStats)
            {
                var stat = item.GetStat(statHash);
                if (stat != null)
                {
                    stats[statHash] = stat.BaseValue;
                }
            }
            
            return stats;
        }
        
        /// <summary>
        /// uniqueId에서 스탯 값들을 추출합니다.
        /// </summary>
        public static Dictionary<int, float> ExtractStatsFromUniqueId(string uniqueId)
        {
            var stats = new Dictionary<int, float>();
            
            try
            {
                // 형식: TypeID_Hash_Location_StatHash1:Value1_StatHash2:Value2_...
                string[] parts = uniqueId.Split('_');
                
                // Location 이후부터 스탯 정보가 시작됨
                // Location 형식에 따라 시작 인덱스가 다름
                int statStartIndex = 3; // 기본값 (TypeID_Hash_Location)
                
                if (parts.Length >= 3)
                {
                    string locationPrefix = parts[2];
                    // "Container" 형식: TypeID_Hash_Container_TypeName_Index_StatHash:Value...
                    if (locationPrefix == "Container" && parts.Length >= 5)
                    {
                        statStartIndex = 5;
                    }
                    // "Slot" 또는 "Inv" 또는 "Storage" 형식: TypeID_Hash_Location_Index_StatHash:Value...
                    else if (parts.Length >= 4)
                    {
                        statStartIndex = 4;
                    }
                }
                
                // 스탯 정보 파싱
                for (int i = statStartIndex; i < parts.Length; i++)
                {
                    string part = parts[i];
                    if (part.Contains(":"))
                    {
                        string[] statParts = part.Split(':');
                        if (statParts.Length == 2)
                        {
                            if (int.TryParse(statParts[0], out int statHash) &&
                                float.TryParse(statParts[1], out float value))
                            {
                                stats[statHash] = value;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                // 파싱 실패 시 빈 딕셔너리 반환
            }
            
            return stats;
        }
        
        /// <summary>
        /// 두 스탯 딕셔너리를 비교합니다 (소수점 오차 허용).
        /// </summary>
        public static bool CompareStats(Dictionary<int, float> stats1, Dictionary<int, float> stats2)
        {
            if (stats1.Count != stats2.Count)
                return false;
            
            const float epsilon = 0.01f; // 소수점 오차 허용 범위
            
            foreach (var kvp in stats1)
            {
                if (!stats2.TryGetValue(kvp.Key, out float value2))
                    return false;
                
                if (Math.Abs(kvp.Value - value2) > epsilon)
                    return false;
            }
            
            return true;
        }
        
        /// <summary>
        /// uniqueId에서 위치 정보를 추출합니다.
        /// Location 형식: "Slot_X", "Inv_X", "Storage_X", "Container_TypeName_X"
        /// </summary>
        public static string ExtractLocationFromUniqueId(string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return "Unknown";
            
            try
            {
                // uniqueId가 이미 위치 형식인지 먼저 확인
                // 위치 형식: "Slot_X", "Inv_X", "Storage_X", "Container_XXX_X"
                if (uniqueId.StartsWith("Slot_") || uniqueId.StartsWith("Inv_") || 
                    uniqueId.StartsWith("Storage_") || uniqueId.StartsWith("Container_"))
                {
                    // 이미 위치 형식이면 그대로 반환
                    return uniqueId;
                }
                
                // 형식: TypeID_Hash_Location_StatHash1:Value1_StatHash2:Value2_...
                // 또는 잘못된 형식: TypeID_Hash_TypeID_Hash_Location (중복된 형식)
                // Location은 "Slot_1", "Slot_2", "Inv_5", "Storage_3", "Container_InteractableLootbox_2" 형식
                
                string[] parts = uniqueId.Split('_');
                if (parts.Length >= 3)
                {
                    // 잘못된 형식 처리: "itemId_address_itemId_address_location" 형식
                    // parts[2]가 숫자이고 parts[3]도 숫자(음수 포함)이면 잘못된 형식
                    // 이 경우 "Slot", "Inv", "Storage", "Container"를 찾아야 함
                    int locationStartIndex = -1;
                    
                    // "Slot", "Inv", "Storage", "Container"를 찾기
                    for (int i = 2; i < parts.Length; i++)
                    {
                        if (parts[i] == "Slot" || parts[i] == "Inv" || 
                            parts[i] == "Storage" || parts[i] == "Container")
                        {
                            locationStartIndex = i;
                            break;
                        }
                    }
                    
                    // 위치를 찾았으면 해당 위치부터 파싱
                    if (locationStartIndex >= 0)
                    {
                        string locationPrefix = parts[locationStartIndex];
                        
                        // "Slot" 또는 "Inv" 형식
                        if (locationPrefix == "Slot" || locationPrefix == "Inv")
                        {
                            if (locationStartIndex + 1 < parts.Length)
                            {
                                // parts[locationStartIndex + 1]에 ":"가 있는지 확인 (StatHash:Value 형식)
                                if (parts[locationStartIndex + 1].Contains(":"))
                                {
                                    // StatHash:Value 형식이면 parts[locationStartIndex]만 Location (구형 형식)
                                    return locationPrefix;
                                }
                                else
                                {
                                    // 숫자면 parts[locationStartIndex]_parts[locationStartIndex + 1]이 Location 전체
                                    return $"{locationPrefix}_{parts[locationStartIndex + 1]}";
                                }
                            }
                            else
                            {
                                return locationPrefix;
                            }
                        }
                        // "Storage" 형식
                        else if (locationPrefix == "Storage")
                        {
                            if (locationStartIndex + 1 < parts.Length)
                            {
                                // parts[locationStartIndex + 1]에 ":"가 있는지 확인 (StatHash:Value 형식)
                                if (parts[locationStartIndex + 1].Contains(":"))
                                {
                                    return locationPrefix;
                                }
                                else
                                {
                                    return $"{locationPrefix}_{parts[locationStartIndex + 1]}";
                                }
                            }
                            else
                            {
                                return locationPrefix;
                            }
                        }
                        // "Container" 형식
                        else if (locationPrefix == "Container")
                        {
                            if (locationStartIndex + 2 < parts.Length)
                            {
                                // parts[locationStartIndex + 2]에 ":"가 있는지 확인 (StatHash:Value 형식)
                                if (parts[locationStartIndex + 2].Contains(":"))
                                {
                                    return $"{locationPrefix}_{parts[locationStartIndex + 1]}";
                                }
                                else
                                {
                                    return $"{locationPrefix}_{parts[locationStartIndex + 1]}_{parts[locationStartIndex + 2]}";
                                }
                            }
                            else if (locationStartIndex + 1 < parts.Length)
                            {
                                return $"{locationPrefix}_{parts[locationStartIndex + 1]}";
                            }
                            else
                            {
                                return locationPrefix;
                            }
                        }
                    }
                    
                    // 위치를 찾지 못했으면 기존 로직 사용 (정상 형식)
                    string locationPrefixOld = parts[2];
                    
                    // "Slot" 또는 "Inv" 형식: parts[2] = "Slot"/"Inv", parts[3] = 숫자
                    if (parts.Length >= 4 && (locationPrefixOld == "Slot" || locationPrefixOld == "Inv"))
                    {
                        // parts[3]에 ":"가 있는지 확인 (StatHash:Value 형식)
                        if (parts[3].Contains(":"))
                        {
                            // parts[3]이 StatHash:Value 형식이면 parts[2]만 Location (구형 형식)
                            return locationPrefixOld;
                        }
                        else
                        {
                            // parts[3]이 숫자면 parts[2]_parts[3]이 Location 전체
                            // 예: "Slot_1", "Slot_2", "Inv_23"
                            return $"{locationPrefixOld}_{parts[3]}";
                        }
                    }
                    // "Storage" 형식: parts[2] = "Storage", parts[3] = 숫자
                    else if (parts.Length >= 4 && locationPrefixOld == "Storage")
                    {
                        // parts[3]에 ":"가 있는지 확인 (StatHash:Value 형식)
                        if (parts[3].Contains(":"))
                        {
                            // parts[3]이 StatHash:Value 형식이면 parts[2]만 Location
                            return locationPrefixOld;
                        }
                        else
                        {
                            // parts[3]이 숫자면 parts[2]_parts[3]이 Location 전체
                            return $"{locationPrefixOld}_{parts[3]}";
                        }
                    }
                    // "Container" 형식: parts[2] = "Container", parts[3] = 타입명, parts[4] = 숫자
                    else if (parts.Length >= 5 && locationPrefixOld == "Container")
                    {
                        // parts[4]에 ":"가 있는지 확인 (StatHash:Value 형식)
                        if (parts[4].Contains(":"))
                        {
                            // parts[4]이 StatHash:Value 형식이면 parts[2]_parts[3]이 Location
                            return $"{locationPrefixOld}_{parts[3]}";
                        }
                        else
                        {
                            // parts[4]이 숫자면 parts[2]_parts[3]_parts[4]이 Location 전체
                            return $"{locationPrefixOld}_{parts[3]}_{parts[4]}";
                        }
                    }
                    else
                    {
                        // parts[2]가 숫자면 잘못된 형식이거나 위치 정보가 없음
                        if (int.TryParse(locationPrefixOld, out int _))
                        {
                            // 숫자면 위치 정보가 없는 것으로 간주
                            return "Unknown";
                        }
                        // Location이 "Slot" 또는 "Inv"만 있는 경우 (구형 형식)
                        return locationPrefixOld;
                    }
                }
            }
            catch (Exception)
            {
            }
            
            return "Unknown";
        }
        
    }
}

