using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;
using GunMaster.Systems;
using GunMaster.Systems.PlayerProficiency;

namespace GunMaster.UI
{
    /// <summary>
    /// 플레이어 귀속 숙련도 UI 헬퍼 클래스
    /// UI 관련 유틸리티 메서드를 제공합니다.
    /// </summary>
    public static class PlayerProficiencyUIHelper
    {
        /// <summary>
        /// 총기 타입별 무기 목록 필터링
        /// </summary>
        public static List<Item> FilterWeaponsByType(List<Item> weapons, string weaponType)
        {
            if (weapons == null)
                return new List<Item>();

            if (weaponType == "All")
                return weapons;

            // 알려진 무기 타입 목록 (ETC 필터링용)
            var knownTypes = new HashSet<string>
            {
                "PST", "SMG", "AR", "BR", "SNP", "SHT", "MAG", "PWS", "ARR", "Rocket", "Melee"
            };

            if (weaponType == "ETC")
            {
                // ETC 탭: 알려진 타입에 포함되지 않는 무기들
                var etcWeapons = weapons.Where(w => 
                {
                    if (w == null)
                        return false;
                    
                    string? type = GunHelper.GetWeaponType(w);
                    if (string.IsNullOrEmpty(type))
                        return true; // 타입이 없으면 ETC에 포함
                    
                    return !knownTypes.Contains(type);
                }).ToList();
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] FilterWeaponsByType: ETC 탭 - {etcWeapons.Count}개 무기 필터링됨");
                foreach (var w in etcWeapons)
                {
                    if (w != null)
                    {
                        string? type = GunHelper.GetWeaponType(w);
                        Debug.Log($"[PlayerProficiency]   - TypeID: {w.TypeID}, 타입: {type ?? "null"}");
                    }
                }
#endif
                
                return etcWeapons;
            }

            var filtered = weapons.Where(w => 
            {
                if (w == null)
                    return false;
                
                string? type = GunHelper.GetWeaponType(w);
                return type == weaponType;
            }).ToList();
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] FilterWeaponsByType: {weaponType} 탭 - {filtered.Count}개 무기 필터링됨");
            foreach (var w in filtered)
            {
                if (w != null)
                {
                    string? type = GunHelper.GetWeaponType(w);
                    Debug.Log($"[PlayerProficiency]   - TypeID: {w.TypeID}, 타입: {type ?? "null"}");
                }
            }
            
            // 필터링되지 않은 무기들도 로그로 확인
            var notFiltered = weapons.Where(w => 
            {
                if (w == null)
                    return false;
                
                string? type = GunHelper.GetWeaponType(w);
                return type != weaponType;
            }).ToList();
            
            if (notFiltered.Count > 0)
            {
                Debug.Log($"[PlayerProficiency] FilterWeaponsByType: {weaponType} 탭에서 제외된 무기 {notFiltered.Count}개:");
                foreach (var w in notFiltered)
                {
                    if (w != null)
                    {
                        string? type = GunHelper.GetWeaponType(w);
                        Debug.Log($"[PlayerProficiency]   - TypeID: {w.TypeID}, 타입: {type ?? "null"} (제외됨)");
                    }
                }
            }
#endif
            
            return filtered;
        }

        /// <summary>
        /// 검색어로 무기 필터링
        /// </summary>
        public static List<Item> FilterWeaponsBySearch(List<Item> weapons, string searchText)
        {
            if (weapons == null || string.IsNullOrEmpty(searchText))
                return weapons ?? new List<Item>();

            string lowerSearch = searchText.ToLower();
            
            return weapons.Where(w =>
            {
                if (w == null)
                    return false;

                try
                {
                    var metaData = ItemAssetsCollection.GetMetaData(w.TypeID);
                    if (metaData.id > 0)
                    {
                        string displayName = metaData.DisplayName ?? "";
                        return displayName.ToLower().Contains(lowerSearch);
                    }
                }
                catch
                {
                    // 무시
                }

                return false;
            }).ToList();
        }

        /// <summary>
        /// 무기의 현재 레벨 가져오기
        /// </summary>
        public static int GetWeaponLevel(Item weapon)
        {
            if (weapon == null)
                return 0;

            try
            {
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager == null)
                    return 0;

                string weaponId = GetWeaponIdentifier(weapon);
                var fullData = dataManager.GetWeaponProficiencyFullData(weaponId);
                if (fullData == null)
                    return 0;

                return fullData.proficiencyCount;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// 무기의 최고 레벨 가져오기
        /// </summary>
        public static int GetWeaponMaxLevel(Item weapon)
        {
            if (weapon == null)
                return 0;

            try
            {
                var system = PlayerProficiencySystem.Instance;
                if (system == null)
                    return 0;

                var data = PlayerProficiencyDataManager.Instance.GetData();
                string weaponId = GetWeaponIdentifier(weapon);

                // milestoneStats.itemStats에서 maxLevel 확인
                if (data.milestoneStats?.itemStats != null && data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    var itemStats = data.milestoneStats.itemStats[weaponId];
                    if (itemStats.maxLevel > 0)
                    {
                        return itemStats.maxLevel;
                    }
                }

                return GetWeaponLevel(weapon);
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// 무기 식별자 가져오기
        /// </summary>
        private static string GetWeaponIdentifier(Item weapon)
        {
            if (weapon == null)
                return "";

            string? uniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(weapon);
            if (!string.IsNullOrEmpty(uniqueId))
            {
                return uniqueId;
            }

            return weapon.TypeID.ToString();
        }

        /// <summary>
        /// 100레벨 달성 여부 확인
        /// </summary>
        public static bool HasReachedLevel100(Item weapon)
        {
            return GetWeaponMaxLevel(weapon) >= 100;
        }

        /// <summary>
        /// 101레벨 달성 여부 확인
        /// </summary>
        public static bool HasReachedLevel101(Item weapon)
        {
            return GetWeaponMaxLevel(weapon) >= 101;
        }

        /// <summary>
        /// 경험치 보너스 적용 여부 확인
        /// </summary>
        public static bool IsXPBonusActive(Item weapon)
        {
            if (weapon == null)
                return false;

            try
            {
                var system = PlayerProficiencySystem.Instance;
                if (system == null)
                    return false;

                int currentLevel = GetWeaponLevel(weapon);
                var xpBonusSystem = new PlayerProficiencyXPBonusSystem(PlayerProficiencyDataManager.Instance);
                return xpBonusSystem.IsXPBonusActive(weapon, currentLevel);
            }
            catch
            {
                return false;
            }
        }
    }
}
