using System.Collections.Generic;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using Duckov.UI;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 탄약별 DurabilityCost 값을 확인하는 디버그 유틸리티
    /// </summary>
    public static class BulletDurabilityCostLogger
    {
        private static int _durabilityCostHash = "DurabilityCost".GetHashCode();
        
        /// <summary>
        /// 현재 장착된 총기의 탄약 DurabilityCost를 로그로 출력
        /// </summary>
        public static void LogCurrentBulletDurabilityCost()
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                {
                    Debug.LogWarning("[GunMaster] BulletDurabilityCostLogger: 플레이어를 찾을 수 없습니다.");
                    return;
                }

                // 주무기 슬롯 확인
                var primaryWeapon = player.PrimWeaponSlot()?.Content;
                if (primaryWeapon == null)
                {
                    Debug.LogWarning("[GunMaster] BulletDurabilityCostLogger: 장착된 총기를 찾을 수 없습니다.");
                    return;
                }

                // ItemAgent_Gun 컴포넌트 확인
                var gunAgent = primaryWeapon.GetComponent<ItemAgent_Gun>();
                if (gunAgent == null)
                {
                    Debug.LogWarning("[GunMaster] BulletDurabilityCostLogger: ItemAgent_Gun 컴포넌트를 찾을 수 없습니다.");
                    return;
                }

                // 탄약 아이템 확인
                var bulletItem = gunAgent.BulletItem;
                if (bulletItem == null)
                {
                    Debug.LogWarning("[GunMaster] BulletDurabilityCostLogger: 탄약이 장착되지 않았습니다.");
                    return;
                }

                // DurabilityCost 값 가져오기
                float durabilityCost = bulletItem.Constants.GetFloat(_durabilityCostHash);
                
                Debug.Log($"[GunMaster] BulletDurabilityCostLogger:");
                Debug.Log($"  총기: {primaryWeapon.DisplayName} (TypeID: {primaryWeapon.TypeID})");
                Debug.Log($"  탄약: {bulletItem.DisplayName} (TypeID: {bulletItem.TypeID})");
                Debug.Log($"  DurabilityCost: {durabilityCost}");
                Debug.Log($"  내구도 100→50 소모 발사 횟수: {(durabilityCost > 0 ? (50f / durabilityCost).ToString("F1") : "N/A")}발");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[GunMaster] BulletDurabilityCostLogger 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 인벤토리의 모든 탄약 아이템의 DurabilityCost를 로그로 출력
        /// </summary>
        public static void LogAllBulletDurabilityCosts()
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem?.Inventory == null)
                {
                    Debug.LogWarning("[GunMaster] BulletDurabilityCostLogger: 인벤토리를 찾을 수 없습니다.");
                    return;
                }

                Dictionary<int, (string name, float cost)> bulletCosts = new Dictionary<int, (string, float)>();
                
                foreach (Item item in player.CharacterItem.Inventory)
                {
                    if (item == null)
                        continue;
                    
                    // 탄약 아이템인지 확인 (ItemSetting_Bullet 컴포넌트 확인)
                    var bulletComponent = item.GetComponent<ItemSetting_Bullet>();
                    if (bulletComponent != null)
                    {
                        float cost = item.Constants.GetFloat(_durabilityCostHash);
                        if (!bulletCosts.ContainsKey(item.TypeID))
                        {
                            bulletCosts[item.TypeID] = (item.DisplayName, cost);
                        }
                    }
                }
                
                if (bulletCosts.Count == 0)
                {
                    Debug.LogWarning("[GunMaster] BulletDurabilityCostLogger: 인벤토리에 탄약이 없습니다.");
                    return;
                }
                
                Debug.Log($"[GunMaster] BulletDurabilityCostLogger: 인벤토리 탄약 목록 ({bulletCosts.Count}개)");
                Debug.Log("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                
                foreach (var kvp in bulletCosts)
                {
                    var (name, cost) = kvp.Value;
                    string shotsTo50 = cost > 0 ? (50f / cost).ToString("F1") : "N/A";
                    Debug.Log($"  [{kvp.Key}] {name}");
                    Debug.Log($"    DurabilityCost: {cost}");
                    Debug.Log($"    내구도 100→50 소모 발사 횟수: {shotsTo50}발");
                }
                
                Debug.Log("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[GunMaster] BulletDurabilityCostLogger 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 특정 탄약 아이템의 DurabilityCost를 확인
        /// </summary>
        public static float GetBulletDurabilityCost(Item bulletItem)
        {
            if (bulletItem == null)
                return 0f;
            
            return bulletItem.Constants.GetFloat(_durabilityCostHash);
        }
    }
}

