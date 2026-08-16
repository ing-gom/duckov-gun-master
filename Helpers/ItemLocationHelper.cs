using System;
using UnityEngine;
using ItemStatsSystem;
using Duckov;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 아이템 위치 정보를 가져오는 헬퍼 클래스
    /// </summary>
    public static class ItemLocationHelper
    {
        /// <summary>
        /// 아이템의 현재 위치 정보를 가져옵니다.
        /// 상자 아이템 내부에 있는 경우 중첩된 위치 정보를 반환합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <returns>위치 정보 문자열 (예: "Slot_1", "Inv_5", "Inv_5/Container_Item_0")</returns>
        public static string GetItemLocation(Item item)
        {
            if (item == null)
                return "Unknown";

            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return "Unknown";

                string location = "Unknown";
                string itemName = item.DisplayName ?? "이름 없음";
                
                // 먼저 일반적인 위치 확인 (슬롯, 인벤토리)
                // 슬롯에 있는지 확인
                if (player.CharacterItem.Slots != null)
                {
                    // PrimaryWeapon 슬롯 확인
                    var primSlot = player.PrimWeaponSlot();
                    if (primSlot?.Content == item)
                    {
                        location = "Slot_1";
                    }
                    // SecondaryWeapon 슬롯 확인
                    else
                    {
                        var secSlot = player.SecWeaponSlot();
                        if (secSlot?.Content == item)
                        {
                            location = "Slot_2";
                        }
                        // MeleeWeapon 슬롯 확인 (참고용)
                        else
                        {
                            var meleeSlot = player.MeleeWeaponSlot();
                            if (meleeSlot?.Content == item)
                            {
                                location = "Slot_0"; // 근접 무기
                            }
                            // 다른 슬롯에 있는 경우 (fallback)
                            else
                            {
                                foreach (var slot in player.CharacterItem.Slots)
                                {
                                    if (slot?.Content == item)
                                    {
                                        // 슬롯 해시코드 사용 (임시)
                                        int slotHash = slot.GetHashCode();
                                        location = $"Slot_{slotHash}";
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }

                // 인벤토리에 있는지 확인
                if (location == "Unknown" && player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                {
                    for (int i = 0; i < player.CharacterItem.Inventory.Content.Count; i++)
                    {
                        if (player.CharacterItem.Inventory.Content[i] == item)
                        {
                            location = $"Inv_{i}";
                            break;
                        }
                    }
                }

                // 창고/컨테이너에 있는지 확인
                if (location == "Unknown")
                {
                    location = GetStorageLocation(item);
                }

                // 일반적인 위치를 찾지 못한 경우, 중첩된 위치 확인 (상자 아이템 내부)
                if (location == "Unknown")
                {
                    location = GetNestedItemLocation(item);
                }

                // 여전히 위치를 찾지 못한 경우, 상자 탐색 로직 사용
                if (location == "Unknown")
                {
                    location = FindItemInContainers(item);
                }


                return location;
            }
            catch (Exception ex)
            {
                return "Unknown";
            }
        }

        /// <summary>
        /// 아이템이 다른 아이템의 인벤토리 내부에 있는지 확인하고 중첩된 위치 정보를 반환합니다.
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        /// <param name="visitedItems">순환 참조 방지를 위한 방문한 아이템 집합</param>
        /// <param name="maxDepth">최대 중첩 깊이 (기본값: 10)</param>
        /// <returns>중첩된 위치 정보 문자열 (예: "Inv_5/Extra_0") 또는 "Unknown"</returns>
        private static string GetNestedItemLocation(Item item, HashSet<Item>? visitedItems = null, int maxDepth = 10)
        {
            if (item == null || maxDepth <= 0)
                return "Unknown";

            // 순환 참조 방지
            if (visitedItems == null)
                visitedItems = new HashSet<Item>();
            
            if (visitedItems.Contains(item))
                return "Unknown";
            
            visitedItems.Add(item);

            // FindItemByInventory 로직 제거됨 (상자는 인벤토리 정보를 추가하지 않음)
            
            visitedItems.Remove(item);

            return "Unknown";
        }

        // FindItemByInventory 메서드 제거됨 (상자는 인벤토리 정보를 추가하지 않음)

        /// <summary>
        /// 인벤토리에서 아이템의 인덱스를 찾습니다.
        /// </summary>
        /// <param name="item">찾을 아이템</param>
        /// <param name="inventory">인벤토리 객체</param>
        /// <returns>아이템의 인덱스 또는 -1</returns>
        private static int GetItemIndexInInventory(Item item, object inventory)
        {
            if (item == null || inventory == null)
                return -1;

            try
            {
                // inventory.Content 속성 접근 시도
                var contentProp = inventory.GetType().GetProperty("Content");
                if (contentProp != null)
                {
                    var content = contentProp.GetValue(inventory);
                    if (content is System.Collections.IList contentList)
                    {
                        for (int i = 0; i < contentList.Count; i++)
                        {
                            if (contentList[i] == item)
                            {
                                return i;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ItemLocationHelper.GetItemIndexInInventory 오류: {ex.Message}");
#endif
            }

            return -1;
        }

        /// <summary>
        /// 아이템의 위치를 재귀적으로 찾습니다 (중첩된 위치 확인 제외).
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <param name="visitedItems">방문한 아이템 집합</param>
        /// <param name="maxDepth">최대 깊이</param>
        /// <returns>위치 정보 문자열</returns>
        private static string GetItemLocationRecursive(Item item, HashSet<Item> visitedItems, int maxDepth)
        {
            if (item == null || maxDepth <= 0 || visitedItems.Contains(item))
                return "Unknown";

            visitedItems.Add(item);

            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return "Unknown";

                // 슬롯 확인
                if (player.CharacterItem.Slots != null)
                {
                    var primSlot = player.PrimWeaponSlot();
                    if (primSlot?.Content == item)
                    {
                        return "Slot_1";
                    }
                    
                    var secSlot = player.SecWeaponSlot();
                    if (secSlot?.Content == item)
                    {
                        return "Slot_2";
                    }
                    
                    var meleeSlot = player.MeleeWeaponSlot();
                    if (meleeSlot?.Content == item)
                    {
                        return "Slot_0";
                    }
                    
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content == item)
                        {
                            int slotHash = slot.GetHashCode();
                            return $"Slot_{slotHash}";
                        }
                    }
                }

                // 인벤토리 확인
                if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                {
                    for (int i = 0; i < player.CharacterItem.Inventory.Content.Count; i++)
                    {
                        if (player.CharacterItem.Inventory.Content[i] == item)
                        {
                            return $"Inv_{i}";
                        }
                    }
                }

                // 창고/컨테이너에 있는지 확인 (순환 호출 방지를 위해 GetStorageLocation만 사용)
                string storageLocation = GetStorageLocation(item);
                if (storageLocation != "Unknown")
                {
                    return storageLocation;
                }
            }
            catch (Exception ex)
            {
            }
            finally
            {
                visitedItems.Remove(item);
            }

            return "Unknown";
        }

        /// <summary>
        /// 창고/컨테이너에서 아이템 위치 확인
        /// 상자 아이템 내부의 아이템은 제외 (상자 아이템 내부는 GetNestedItemLocation이나 FindItemInContainers에서 처리)
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <returns>위치 정보 문자열 (예: "Storage_0" 또는 "Container_5")</returns>
        private static string GetStorageLocation(Item item)
        {
            if (item == null)
                return "Unknown";

            try
            {
                // item.InInventory를 통해 컨테이너 확인
                if (item.InInventory != null)
                {
                    // 플레이어 인벤토리가 아니면 창고/컨테이너
                    var player = CharacterMainControl.Main;
                    if (player?.CharacterItem?.Inventory != null && item.InInventory != player.CharacterItem.Inventory)
                    {
                        // 상자 아이템 내부인지 확인 (상자 아이템의 Inventory인 경우 제외)
                        // 플레이어 인벤토리나 슬롯에 있는 아이템 중 상자 아이템인지 확인
                        if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                        {
                            foreach (var invItem in player.CharacterItem.Inventory.Content)
                            {
                                if (invItem != null && invItem.Inventory == item.InInventory)
                                {
                                    // 이 인벤토리는 상자 아이템의 인벤토리이므로 GetStorageLocation에서 제외
                                    return "Unknown";
                                }
                            }
                        }
                        
                        // 슬롯에 있는 상자 아이템 확인
                        if (player.CharacterItem.Slots != null)
                        {
                            foreach (var slot in player.CharacterItem.Slots)
                            {
                                if (slot?.Content != null && slot.Content.Inventory == item.InInventory)
                                {
                                    // 이 인벤토리는 슬롯에 있는 상자 아이템의 인벤토리이므로 GetStorageLocation에서 제외
                                    return "Unknown";
                                }
                            }
                        }
                        
                        // 컨테이너 인벤토리에서 아이템 인덱스 찾기
                        if (item.InInventory.Content != null)
                        {
                            for (int i = 0; i < item.InInventory.Content.Count; i++)
                            {
                                if (item.InInventory.Content[i] == item)
                                {
                                    // 컨테이너 타입 확인 (InteractableLootbox 등)
                                    var container = item.InInventory.GetComponentInParent<MonoBehaviour>();
                                    if (container != null)
                                    {
                                        string containerType = container.GetType().Name;
                                        return $"Container_{containerType}_{i}";
                                    }
                                    return $"Storage_{i}";
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
            }

            return "Unknown";
        }

        /// <summary>
        /// 아이템의 위치가 변경되었는지 확인합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <param name="previousLocation">이전 위치 정보</param>
        /// <returns>위치가 변경되었으면 true</returns>
        public static bool HasLocationChanged(Item item, string previousLocation)
        {
            if (item == null || string.IsNullOrEmpty(previousLocation))
                return false;

            string currentLocation = GetItemLocation(item);
            return currentLocation != previousLocation && currentLocation != "Unknown" && previousLocation != "Unknown";
        }

        /// <summary>
        /// 저장용 상자 탐색 (공개 메서드)
        /// </summary>
        /// <param name="item">찾을 아이템</param>
        /// <returns>상자 위치 정보 또는 "Unknown"</returns>
        public static string FindItemInContainers(Item item)
        {
            return FindItemInContainersInternal(item);
        }

        /// <summary>
        /// 상자 아이템 내부에서 아이템을 찾아 위치를 반환합니다 (내부 구현).
        /// </summary>
        /// <param name="item">찾을 아이템</param>
        /// <returns>위치 정보 문자열 (예: "Inv_5/Extra_0") 또는 "Unknown"</returns>
        private static string FindItemInContainersInternal(Item item)
        {
            if (item == null)
                return "Unknown";

            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return "Unknown";

                // 최적화: item.InInventory를 우선 활용하여 부모 컨테이너를 직접 찾기
                // 전체 순회 없이 O(1)에 가까운 성능으로 부모 컨테이너 찾기
                if (item.InInventory != null)
                {
                    // 1. 플레이어 인벤토리에서 부모 컨테이너 찾기
                    if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                    {
                        for (int i = 0; i < player.CharacterItem.Inventory.Content.Count; i++)
                        {
                            var containerItem = player.CharacterItem.Inventory.Content[i];
                            if (containerItem != null && containerItem.Inventory == item.InInventory)
                            {
                                // 부모 컨테이너를 찾았으므로 위치 확인
                                if (IsContainerItem(containerItem))
                                {
                                    // 아이템이 부모 컨테이너의 인벤토리에서 몇 번째 인덱스인지 찾기
                                    if (containerItem.Inventory != null && containerItem.Inventory.Content != null)
                                    {
                                        for (int j = 0; j < containerItem.Inventory.Content.Count; j++)
                                        {
                                            if (containerItem.Inventory.Content[j] == item)
                                            {
                                                // 부모 컨테이너의 위치를 찾기 (순환 호출 방지를 위해 GetItemLocationRecursive 사용)
                                                string containerItemLocation = GetItemLocationRecursive(containerItem, new HashSet<Item>(), 10);
                                                if (containerItemLocation != "Unknown")
                                                {
                                                    return $"{containerItemLocation}/Extra_{j}";
                                                }
                                                // 부모 컨테이너의 위치를 찾지 못하면 인벤토리 인덱스 사용
                                                return $"Inv_{i}/Extra_{j}";
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }

                    // 2. 플레이어 슬롯에서 부모 컨테이너 찾기
                    if (player.CharacterItem.Slots != null)
                    {
                        foreach (var slot in player.CharacterItem.Slots)
                        {
                            if (slot?.Content != null)
                            {
                                var containerItem = slot.Content;
                                if (containerItem.Inventory == item.InInventory && IsContainerItem(containerItem))
                                {
                                    // 슬롯 위치 찾기
                                    string slotLocation = "Unknown";
                                    var primSlot = player.PrimWeaponSlot();
                                    if (primSlot?.Content == containerItem)
                                    {
                                        slotLocation = "Slot_1";
                                    }
                                    else
                                    {
                                        var secSlot = player.SecWeaponSlot();
                                        if (secSlot?.Content == containerItem)
                                        {
                                            slotLocation = "Slot_2";
                                        }
                                        else
                                        {
                                            var meleeSlot = player.MeleeWeaponSlot();
                                            if (meleeSlot?.Content == containerItem)
                                            {
                                                slotLocation = "Slot_0";
                                            }
                                            else
                                            {
                                                // 슬롯 해시코드 사용
                                                int slotHash = slot.GetHashCode();
                                                slotLocation = $"Slot_{slotHash}";
                                            }
                                        }
                                    }

                                    // 아이템이 부모 컨테이너의 인벤토리에서 몇 번째 인덱스인지 찾기
                                    if (containerItem.Inventory != null && containerItem.Inventory.Content != null)
                                    {
                                        for (int j = 0; j < containerItem.Inventory.Content.Count; j++)
                                        {
                                            if (containerItem.Inventory.Content[j] == item)
                                            {
                                                return $"{slotLocation}/Extra_{j}";
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                // item.InInventory가 null이거나 부모를 찾지 못한 경우에만 전체 순회 방식 사용 (fallback)
                // 이 경우는 매우 드물지만, 호환성을 위해 유지

                // 1. 플레이어 인벤토리의 모든 아이템 확인
                if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                {
                    for (int i = 0; i < player.CharacterItem.Inventory.Content.Count; i++)
                    {
                        var containerItem = player.CharacterItem.Inventory.Content[i];
                        if (containerItem != null && IsContainerItem(containerItem))
                        {
                            // 상자 아이템의 Inventory.Content 확인
                            if (containerItem.Inventory != null && containerItem.Inventory.Content != null)
                            {
                                for (int j = 0; j < containerItem.Inventory.Content.Count; j++)
                                {
                                    if (containerItem.Inventory.Content[j] == item)
                                    {
                                        // 상자 아이템의 위치를 먼저 찾기 (순환 호출 방지를 위해 GetItemLocationRecursive 사용)
                                        string containerItemLocation = GetItemLocationRecursive(containerItem, new HashSet<Item>(), 10);
                                        if (containerItemLocation != "Unknown")
                                        {
                                            return $"{containerItemLocation}/Extra_{j}";
                                        }
                                        // 상자 아이템의 위치를 찾지 못하면 인벤토리 인덱스 사용
                                        return $"Inv_{i}/Extra_{j}";
                                    }
                                }
                            }
                        }
                    }
                }

                // 2. 플레이어 슬롯의 아이템 확인
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null)
                        {
                            var containerItem = slot.Content;
                            if (IsContainerItem(containerItem))
                            {
                                // 슬롯 위치 찾기
                                string slotLocation = "Unknown";
                                var primSlot = player.PrimWeaponSlot();
                                if (primSlot?.Content == containerItem)
                                {
                                    slotLocation = "Slot_1";
                                }
                                else
                                {
                                    var secSlot = player.SecWeaponSlot();
                                    if (secSlot?.Content == containerItem)
                                    {
                                        slotLocation = "Slot_2";
                                    }
                                    else
                                    {
                                        var meleeSlot = player.MeleeWeaponSlot();
                                        if (meleeSlot?.Content == containerItem)
                                        {
                                            slotLocation = "Slot_0";
                                        }
                                        else
                                        {
                                            // 슬롯 해시코드 사용
                                            int slotHash = slot.GetHashCode();
                                            slotLocation = $"Slot_{slotHash}";
                                        }
                                    }
                                }

                                // 상자 아이템의 Inventory.Content 확인
                                if (containerItem.Inventory != null && containerItem.Inventory.Content != null)
                                {
                                    for (int j = 0; j < containerItem.Inventory.Content.Count; j++)
                                    {
                                        if (containerItem.Inventory.Content[j] == item)
                                        {
                                            // 상자 아이템의 위치를 먼저 찾기 (슬롯 위치는 이미 찾았으므로 그대로 사용)
                                            return $"{slotLocation}/Extra_{j}";
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                // 3. 재귀적으로 상자 내부의 상자도 확인
                if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                {
                    for (int i = 0; i < player.CharacterItem.Inventory.Content.Count; i++)
                    {
                        var containerItem = player.CharacterItem.Inventory.Content[i];
                        if (containerItem != null && IsContainerItem(containerItem))
                        {
                            // 상자 아이템의 실제 위치를 찾기 (순환 호출 방지를 위해 GetItemLocationRecursive 사용)
                            string containerItemLocation = GetItemLocationRecursive(containerItem, new HashSet<Item>(), 10);
                            if (containerItemLocation != "Unknown")
                            {
                                string nestedLocation = FindItemInNestedContainers(item, containerItem, containerItemLocation, new HashSet<Item>());
                                if (nestedLocation != "Unknown")
                                {
                                    return nestedLocation;
                                }
                            }
                            else
                            {
                                // 상자 아이템의 위치를 찾지 못하면 인벤토리 인덱스 사용
                                string nestedLocation = FindItemInNestedContainers(item, containerItem, $"Inv_{i}", new HashSet<Item>());
                                if (nestedLocation != "Unknown")
                                {
                                    return nestedLocation;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ItemLocationHelper.FindItemInContainersInternal 오류: {ex.Message}");
#endif
            }

            return "Unknown";
        }

        /// <summary>
        /// 아이템이 내부 공간(인벤토리)을 가진 상자 아이템인지 확인합니다.
        /// Slots의 개수가 1개 이상이면 상자로 판정합니다.
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        /// <returns>상자 아이템이면 true</returns>
        public static bool IsContainerItem(Item item)
        {
            if (item == null)
                return false;

            try
            {
                // Slots의 개수가 1개 이상이면 상자로 판정
                if (item.Slots != null)
                {
                    int slotCount = 0;
                    foreach (var slot in item.Slots)
                    {
                        if (slot != null)
                        {
                            slotCount++;
                        }
                    }
                    
                    if (slotCount >= 1)
                    {
                        return true;
                    }
                }

                // 추가 확인: Inventory 속성이 있고 Capacity > 0인지 확인
                if (item.Inventory != null)
                {
                    var capacityProp = item.Inventory.GetType().GetProperty("Capacity");
                    if (capacityProp != null)
                    {
                        var capacity = capacityProp.GetValue(item.Inventory);
                        if (capacity is int cap && cap > 0)
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ItemLocationHelper.IsContainerItem 오류: {ex.Message}");
#endif
            }

            return false;
        }

        /// <summary>
        /// 상자 아이템의 상세 정보를 로그로 출력합니다 (슬롯, 인벤토리 정보 포함).
        /// </summary>
        /// <param name="item">상자 아이템</param>
        /// <param name="itemName">아이템 이름</param>
        /// <param name="location">아이템 위치</param>
        private static void LogContainerItemInfo(Item item, string itemName, string location)
        {
            if (item == null)
                return;

#if DEBUG
            try
            {
                UnityEngine.Debug.Log($"[GunMaster] === 상자 아이템 정보: {itemName} (itemId={item.TypeID}, 위치={location}) ===");
                
                // 기본 정보
                UnityEngine.Debug.Log($"[GunMaster] - 기본 정보:");
                UnityEngine.Debug.Log($"[GunMaster]   - TypeID: {item.TypeID}");
                UnityEngine.Debug.Log($"[GunMaster]   - DisplayName: {itemName}");
                UnityEngine.Debug.Log($"[GunMaster]   - DisplayNameRaw: {item.DisplayNameRaw ?? "null"}");
                UnityEngine.Debug.Log($"[GunMaster]   - Description: {item.Description ?? "null"}");
                UnityEngine.Debug.Log($"[GunMaster]   - Order: {item.Order}");
                UnityEngine.Debug.Log($"[GunMaster]   - Value: {item.Value}");
                UnityEngine.Debug.Log($"[GunMaster]   - Quality: {item.Quality}");
                UnityEngine.Debug.Log($"[GunMaster]   - Weight: {item.UnitSelfWeight}");
                UnityEngine.Debug.Log($"[GunMaster]   - TotalWeight: {item.TotalWeight}");
                UnityEngine.Debug.Log($"[GunMaster]   - MaxStackCount: {item.MaxStackCount}");
                UnityEngine.Debug.Log($"[GunMaster]   - StackCount: {item.StackCount}");
                UnityEngine.Debug.Log($"[GunMaster]   - Stackable: {item.Stackable}");
                
                // Tags 정보 (상자 구분에 중요)
                UnityEngine.Debug.Log($"[GunMaster] - Tags:");
                if (item.Tags != null)
                {
                    var tagsList = new System.Collections.Generic.List<string>();
                    foreach (var tag in item.Tags)
                    {
                        if (tag != null)
                        {
                            string tagName = tag.name ?? "null";
                            string tagDisplayName = tag.DisplayName ?? "null";
                            tagsList.Add($"{tagName} ({tagDisplayName})");
                        }
                    }
                    if (tagsList.Count > 0)
                    {
                        UnityEngine.Debug.Log($"[GunMaster]   - Tags: {string.Join(", ", tagsList)}");
                    }
                    else
                    {
                        UnityEngine.Debug.Log($"[GunMaster]   - Tags: 없음");
                    }
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - Tags: null");
                }
                
                // Inventory 정보
                UnityEngine.Debug.Log($"[GunMaster] - Inventory:");
                if (item.Inventory != null)
                {
                    var capacityProp = item.Inventory.GetType().GetProperty("Capacity");
                    var contentProp = item.Inventory.GetType().GetProperty("Content");
                    
                    int capacity = 0;
                    int contentCount = 0;
                    
                    if (capacityProp != null)
                    {
                        var capacityValue = capacityProp.GetValue(item.Inventory);
                        if (capacityValue is int cap)
                        {
                            capacity = cap;
                        }
                    }
                    
                    if (contentProp != null)
                    {
                        var content = contentProp.GetValue(item.Inventory);
                        if (content is System.Collections.IList contentList)
                        {
                            contentCount = contentList.Count;
                            
                            UnityEngine.Debug.Log($"[GunMaster]   - Capacity: {capacity}");
                            UnityEngine.Debug.Log($"[GunMaster]   - Content.Count: {contentCount}");
                            
                            // 내부 아이템 목록
                            if (contentCount > 0)
                            {
                                UnityEngine.Debug.Log($"[GunMaster]   - 내부 아이템 목록:");
                                for (int i = 0; i < contentList.Count; i++)
                                {
                                    var innerItem = contentList[i] as Item;
                                    if (innerItem != null)
                                    {
                                        string innerItemName = innerItem.DisplayName ?? "이름 없음";
                                        UnityEngine.Debug.Log($"[GunMaster]     - [{i}]: 이름={innerItemName}, itemId={innerItem.TypeID}");
                                    }
                                }
                            }
                        }
                        else
                        {
                            UnityEngine.Debug.Log($"[GunMaster]   - Capacity: {capacity}, Content=null");
                        }
                    }
                    else
                    {
                        UnityEngine.Debug.Log($"[GunMaster]   - Capacity: {capacity}, Content 속성 없음");
                    }
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - null");
                }
                
                // Slots 정보
                UnityEngine.Debug.Log($"[GunMaster] - Slots:");
                if (item.Slots != null)
                {
                    int slotCount = 0;
                    bool hasSlotContent = false;
                    
                    foreach (var slot in item.Slots)
                    {
                        if (slot != null)
                        {
                            slotCount++;
                            
                            var contentProp = slot.GetType().GetProperty("Content");
                            if (contentProp != null)
                            {
                                var slotContent = contentProp.GetValue(slot) as Item;
                                if (slotContent != null)
                                {
                                    if (!hasSlotContent)
                                    {
                                        hasSlotContent = true;
                                        UnityEngine.Debug.Log($"[GunMaster]   - 슬롯 목록:");
                                    }
                                    
                                    string slotContentName = slotContent.DisplayName ?? "이름 없음";
                                    
                                    // 슬롯 이름/해시 가져오기 시도
                                    string slotName = "Unknown";
                                    var nameProp = slot.GetType().GetProperty("Name");
                                    var keyProp = slot.GetType().GetProperty("Key");
                                    var hashProp = slot.GetType().GetProperty("Hash");
                                    
                                    if (nameProp != null)
                                    {
                                        var nameValue = nameProp.GetValue(slot);
                                        if (nameValue != null)
                                        {
                                            slotName = nameValue.ToString() ?? "Unknown";
                                        }
                                    }
                                    else if (keyProp != null)
                                    {
                                        var keyValue = keyProp.GetValue(slot);
                                        if (keyValue != null)
                                        {
                                            slotName = keyValue.ToString() ?? "Unknown";
                                        }
                                    }
                                    else if (hashProp != null)
                                    {
                                        var hashValue = hashProp.GetValue(slot);
                                        if (hashValue != null)
                                        {
                                            slotName = $"Hash_{hashValue}";
                                        }
                                    }
                                    
                                    UnityEngine.Debug.Log($"[GunMaster]     - 슬롯[{slotCount - 1}] ({slotName}): 이름={slotContentName}, itemId={slotContent.TypeID}");
                                }
                            }
                        }
                    }
                    
                    if (!hasSlotContent)
                    {
                        UnityEngine.Debug.Log($"[GunMaster]   - 모두 비어있음 (총 {slotCount}개)");
                    }
                    else
                    {
                        UnityEngine.Debug.Log($"[GunMaster]   - 총 슬롯 개수: {slotCount}");
                    }
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - null");
                }
                
                // PluggedIntoSlot 정보
                UnityEngine.Debug.Log($"[GunMaster] - PluggedIntoSlot:");
                if (item.PluggedIntoSlot != null)
                {
                    var slot = item.PluggedIntoSlot;
                    
                    try
                    {
                        string slotInfo = "Unknown";
                        var nameProp = slot.GetType().GetProperty("Name");
                        var keyProp = slot.GetType().GetProperty("Key");
                        var hashProp = slot.GetType().GetProperty("Hash");
                        
                        if (nameProp != null)
                        {
                            var nameValue = nameProp.GetValue(slot);
                            if (nameValue != null)
                            {
                                slotInfo = nameValue.ToString() ?? "Unknown";
                            }
                        }
                        else if (keyProp != null)
                        {
                            var keyValue = keyProp.GetValue(slot);
                            if (keyValue != null)
                            {
                                slotInfo = keyValue.ToString() ?? "Unknown";
                            }
                        }
                        else if (hashProp != null)
                        {
                            var hashValue = hashProp.GetValue(slot);
                            if (hashValue != null)
                            {
                                slotInfo = $"Hash_{hashValue}";
                            }
                        }
                        
                        // 슬롯의 Master 확인
                        var masterProp = slot.GetType().GetProperty("Master");
                        string masterInfo = "Unknown";
                        if (masterProp != null)
                        {
                            var master = masterProp.GetValue(slot) as Item;
                            if (master != null)
                            {
                                masterInfo = $"{master.DisplayName} (itemId={master.TypeID})";
                            }
                        }
                        
                        UnityEngine.Debug.Log($"[GunMaster]   - 슬롯 이름/키: {slotInfo}");
                        UnityEngine.Debug.Log($"[GunMaster]   - 슬롯 Master: {masterInfo}");
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.Log($"[GunMaster]   - 상세 정보 확인 실패: {ex.Message}");
                    }
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - null");
                }
                
                // ParentItem 정보
                UnityEngine.Debug.Log($"[GunMaster] - ParentItem:");
                if (item.ParentItem != null)
                {
                    var parent = item.ParentItem;
                    string parentName = parent.DisplayName ?? "이름 없음";
                    UnityEngine.Debug.Log($"[GunMaster]   - 이름: {parentName}, itemId={parent.TypeID}");
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - null");
                }
                
                // InInventory 정보
                UnityEngine.Debug.Log($"[GunMaster] - InInventory:");
                if (item.InInventory != null)
                {
                    var inInventory = item.InInventory;
                    var attachedToItemProp = inInventory.GetType().GetProperty("AttachedToItem");
                    if (attachedToItemProp != null)
                    {
                        var attachedItem = attachedToItemProp.GetValue(inInventory) as Item;
                        if (attachedItem != null)
                        {
                            string attachedName = attachedItem.DisplayName ?? "이름 없음";
                            UnityEngine.Debug.Log($"[GunMaster]   - AttachedToItem: {attachedName} (itemId={attachedItem.TypeID})");
                        }
                        else
                        {
                            UnityEngine.Debug.Log($"[GunMaster]   - AttachedToItem: null");
                        }
                    }
                    else
                    {
                        UnityEngine.Debug.Log($"[GunMaster]   - 타입: {inInventory.GetType().Name}");
                    }
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - null");
                }
                
                // Stats 정보
                UnityEngine.Debug.Log($"[GunMaster] - Stats:");
                if (item.Stats != null)
                {
                    int statCount = 0;
                    foreach (var stat in item.Stats)
                    {
                        if (stat != null)
                        {
                            statCount++;
                        }
                    }
                    UnityEngine.Debug.Log($"[GunMaster]   - Stats 개수: {statCount}");
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - null");
                }
                
                // Modifiers 정보
                UnityEngine.Debug.Log($"[GunMaster] - Modifiers:");
                if (item.Modifiers != null)
                {
                    int modifierCount = 0;
                    foreach (var modifier in item.Modifiers)
                    {
                        if (modifier != null)
                        {
                            modifierCount++;
                        }
                    }
                    UnityEngine.Debug.Log($"[GunMaster]   - Modifiers 개수: {modifierCount}");
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - null");
                }
                
                // UsageUtilities 정보
                UnityEngine.Debug.Log($"[GunMaster] - UsageUtilities:");
                if (item.UsageUtilities != null)
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - 존재함, UseTime: {item.UseTime}");
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster]   - null");
                }
                
                UnityEngine.Debug.Log($"[GunMaster] === 상자 아이템 정보 종료 ===");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ItemLocationHelper.LogContainerItemInfo 오류: {ex.Message}\n{ex.StackTrace}");
            }
#endif
        }

        /// <summary>
        /// 디버그용: 인벤토리 내부의 모든 아이템 정보를 로그로 출력합니다.
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        public static void DebugLogItemInfo(Item item)
        {
            if (item == null)
                return;

#if DEBUG
            try
            {
                UnityEngine.Debug.Log($"[GunMaster] === 아이템 정보 디버그 시작: itemId={item.TypeID} ===");
                
                // 기본 정보
                UnityEngine.Debug.Log($"[GunMaster] - 아이템 ID: {item.TypeID}");
                UnityEngine.Debug.Log($"[GunMaster] - 아이템 타입: {item.GetType().Name}");
                
                // Inventory 정보
                if (item.Inventory != null)
                {
                    var capacityProp = item.Inventory.GetType().GetProperty("Capacity");
                    var contentProp = item.Inventory.GetType().GetProperty("Content");
                    
                    if (capacityProp != null)
                    {
                        var capacity = capacityProp.GetValue(item.Inventory);
                        UnityEngine.Debug.Log($"[GunMaster] - Inventory.Capacity: {capacity}");
                    }
                    
                    if (contentProp != null)
                    {
                        var content = contentProp.GetValue(item.Inventory);
                        if (content is System.Collections.IList contentList)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] - Inventory.Content.Count: {contentList.Count}");
                            
                            for (int i = 0; i < contentList.Count; i++)
                            {
                                var innerItem = contentList[i] as Item;
                                if (innerItem != null)
                                {
                                    UnityEngine.Debug.Log($"[GunMaster]   - 내부 아이템[{i}]: itemId={innerItem.TypeID}, 타입={innerItem.GetType().Name}");
                                }
                            }
                        }
                    }
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster] - Inventory: null");
                }
                
                // Slots 정보
                var slotsProp = item.GetType().GetProperty("Slots");
                if (slotsProp != null)
                {
                    var slots = slotsProp.GetValue(item);
                    if (slots != null)
                    {
                        UnityEngine.Debug.Log($"[GunMaster] - Slots: 존재함");
                        
                        // Slots의 내용 확인
                        if (slots is System.Collections.IEnumerable slotsEnumerable)
                        {
                            int slotIndex = 0;
                            foreach (var slot in slotsEnumerable)
                            {
                                if (slot != null)
                                {
                                    var contentProp = slot.GetType().GetProperty("Content");
                                    if (contentProp != null)
                                    {
                                        var slotContent = contentProp.GetValue(slot) as Item;
                                        if (slotContent != null)
                                        {
                                            UnityEngine.Debug.Log($"[GunMaster]   - Slot[{slotIndex}]: itemId={slotContent.TypeID}, 타입={slotContent.GetType().Name}");
                                        }
                                    }
                                }
                                slotIndex++;
                            }
                        }
                    }
                    else
                    {
                        UnityEngine.Debug.Log($"[GunMaster] - Slots: null");
                    }
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster] - Slots 속성: 없음");
                }
                
                // pluggedIntoSlot 정보
                var pluggedIntoSlotProp = item.GetType().GetProperty("PluggedIntoSlot");
                if (pluggedIntoSlotProp != null)
                {
                    var pluggedIntoSlot = pluggedIntoSlotProp.GetValue(item);
                    UnityEngine.Debug.Log($"[GunMaster] - PluggedIntoSlot: {pluggedIntoSlot}");
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster] - PluggedIntoSlot 속성: 없음");
                }
                
                // InInventory 정보
                if (item.InInventory != null)
                {
                    UnityEngine.Debug.Log($"[GunMaster] - InInventory: 존재함");
                }
                else
                {
                    UnityEngine.Debug.Log($"[GunMaster] - InInventory: null");
                }
                
                // 상자 아이템 여부 확인
                bool isContainer = IsContainerItem(item);
                UnityEngine.Debug.Log($"[GunMaster] - 상자 아이템 여부: {isContainer}");
                
                UnityEngine.Debug.Log($"[GunMaster] === 아이템 정보 디버그 종료 ===");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ItemLocationHelper.DebugLogItemInfo 오류: {ex.Message}\n{ex.StackTrace}");
            }
#endif
        }


        /// <summary>
        /// 중첩된 상자 내부에서 아이템을 재귀적으로 찾습니다.
        /// </summary>
        /// <param name="targetItem">찾을 아이템</param>
        /// <param name="containerItem">상자 아이템</param>
        /// <param name="containerLocation">상자 아이템의 위치</param>
        /// <param name="visitedItems">방문한 아이템 집합 (순환 참조 방지)</param>
        /// <returns>위치 정보 문자열 또는 "Unknown"</returns>
        private static string FindItemInNestedContainers(Item targetItem, Item containerItem, string containerLocation, HashSet<Item> visitedItems)
        {
            if (targetItem == null || containerItem == null || visitedItems.Contains(containerItem))
                return "Unknown";

            visitedItems.Add(containerItem);

            try
            {
                // 상자 아이템의 Inventory.Content 확인
                if (containerItem.Inventory != null && containerItem.Inventory.Content != null)
                {
                    for (int i = 0; i < containerItem.Inventory.Content.Count; i++)
                    {
                        var innerItem = containerItem.Inventory.Content[i];
                        if (innerItem == targetItem)
                        {
                            // 상자 아이템의 위치를 사용하고, 상자 내부 인덱스만 추가
                            return $"{containerLocation}/Extra_{i}";
                        }

                        // 내부 아이템이 상자인 경우 재귀적으로 확인
                        if (innerItem != null && IsContainerItem(innerItem))
                        {
                            // 중첩된 상자 위치: 상자 아이템의 위치/Extra_인덱스
                            string innerContainerLocation = $"{containerLocation}/Extra_{i}";
                            string nestedLocation = FindItemInNestedContainers(targetItem, innerItem, innerContainerLocation, visitedItems);
                            if (nestedLocation != "Unknown")
                            {
                                return nestedLocation;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ItemLocationHelper.FindItemInNestedContainers 오류: {ex.Message}");
#endif
            }
            finally
            {
                visitedItems.Remove(containerItem);
            }

            return "Unknown";
        }

        /// <summary>
        /// 디버그용: 플레이어 인벤토리 내의 모든 아이템 정보를 로그로 출력합니다.
        /// </summary>
        public static void DebugLogAllInventoryItems()
        {
#if DEBUG
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                {
                    UnityEngine.Debug.Log("[GunMaster] 플레이어를 찾을 수 없습니다.");
                    return;
                }

                UnityEngine.Debug.Log($"[GunMaster] === 플레이어 인벤토리 전체 아이템 정보 디버그 시작 ===");
                
                if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                {
                    UnityEngine.Debug.Log($"[GunMaster] 인벤토리 아이템 개수: {player.CharacterItem.Inventory.Content.Count}");
                    
                    for (int i = 0; i < player.CharacterItem.Inventory.Content.Count; i++)
                    {
                        var item = player.CharacterItem.Inventory.Content[i];
                        if (item != null)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] --- 인벤토리 슬롯[{i}] ---");
                            DebugLogItemInfo(item);
                        }
                    }
                }
                else
                {
                    UnityEngine.Debug.Log("[GunMaster] 플레이어 인벤토리가 없습니다.");
                }
                
                UnityEngine.Debug.Log($"[GunMaster] === 플레이어 인벤토리 전체 아이템 정보 디버그 종료 ===");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ItemLocationHelper.DebugLogAllInventoryItems 오류: {ex.Message}\n{ex.StackTrace}");
            }
#endif
        }
    }
}

