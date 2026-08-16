using System;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 경험치 보너스 시스템
    /// 총기별 최고 레벨의 절반까지 경험치 보너스를 적용합니다.
    /// </summary>
    public class PlayerProficiencyXPBonusSystem
    {
        private PlayerProficiencyDataManager _dataManager;

        public PlayerProficiencyXPBonusSystem(PlayerProficiencyDataManager dataManager)
        {
            _dataManager = dataManager;
        }

        /// <summary>
        /// 경험치 보너스 계산
        /// </summary>
        /// <param name="weapon">무기 아이템</param>
        /// <param name="baseXP">기본 경험치</param>
        /// <param name="currentLevel">현재 레벨</param>
        /// <param name="isHeadshot">헤드샷 여부 (총기만)</param>
        /// <param name="isKill">킬 여부</param>
        /// <returns>보너스가 적용된 총 경험치</returns>
        public int CalculateXPWithBonus(Item weapon, int baseXP, int currentLevel, bool isHeadshot, bool isKill)
        {
            if (weapon == null)
                return baseXP;

            var data = _dataManager.GetData();
            string weaponId = GetWeaponIdentifier(weapon);

            // 최고 레벨 가져오기
            int maxLevel = GetWeaponMaxLevel(data, weaponId, currentLevel);
            
            // 보너스 레벨 계산 (최고 레벨의 절반, 최대 60레벨까지)
            int bonusLevel = Mathf.Min(maxLevel / 2, 60);

            // 현재 레벨이 보너스 레벨 이하인 경우에만 보너스 적용
            if (currentLevel > bonusLevel)
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] 경험치 보너스 비활성: 현재 레벨({currentLevel}) > 보너스 레벨({bonusLevel}), 최고 레벨={maxLevel}");
#endif
                return baseXP; // 보너스 없음
            }
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] 경험치 보너스 활성: 현재 레벨({currentLevel}) <= 보너스 레벨({bonusLevel}), 최고 레벨={maxLevel}");
#endif

            int bonusXP = 0;

            // 킬 보너스 +50%
            if (isKill)
            {
                bonusXP += Mathf.RoundToInt(baseXP * 0.5f);
            }

            // 헤드샷 보너스 (총기만)
            if (isHeadshot && GunHelper.IsGun(weapon))
            {
                bonusXP += 1;
            }

            // 일반 공격 보너스 (근접무기만, 킬이 아닌 경우)
            if (!isKill && GunHelper.IsMeleeWeapon(weapon))
            {
                bonusXP += 1;
            }

            return baseXP + bonusXP;
        }

        /// <summary>
        /// 최고 레벨 업데이트
        /// </summary>
        public void UpdateMaxLevel(Item weapon, int newLevel)
        {
            if (weapon == null)
                return;

            var data = _dataManager.GetData();
            string weaponId = GetWeaponIdentifier(weapon);

            // 최고 레벨 업데이트 (milestoneStats에 저장)
            bool maxLevelUpdated = false;
            if (!data.milestoneStats.itemStats.ContainsKey(weaponId))
            {
                // 통계가 없으면 새로 생성
                var newItemStats = new ItemMilestoneStats
                {
                    uniqueId = weaponId,
                    itemId = weapon.TypeID,
                    weaponType = GunHelper.GetWeaponType(weapon) ?? "",
                    maxLevel = newLevel,
                    maxStatBoosts = new Dictionary<int, float>()
                };
                data.milestoneStats.itemStats[weaponId] = newItemStats;
                maxLevelUpdated = true;
#if DEBUG
                Debug.Log($"[PlayerProficiency] maxLevel 생성 (XPBonusSystem): weaponId={weaponId}, TypeID={weapon.TypeID}, newLevel={newLevel}");
#endif
            }
            else
            {
                // 기존 통계가 있으면 maxLevel 업데이트
                var itemStats = data.milestoneStats.itemStats[weaponId];
                int oldMaxLevel = itemStats.maxLevel;
                if (itemStats.maxLevel < newLevel)
                {
                    itemStats.maxLevel = newLevel;
                    maxLevelUpdated = true;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] maxLevel 업데이트 (XPBonusSystem): weaponId={weaponId}, TypeID={weapon.TypeID}, oldLevel={oldMaxLevel}, newLevel={newLevel}");
#endif
                }
            }
            
            // maxLevel이 업데이트되었으면 저장 (OnWeaponLevelUp에서도 저장하지만, 여기서도 저장하여 확실히 함)
            if (maxLevelUpdated)
            {
                _dataManager.MarkDataModified();
                _dataManager.SaveData();
#if DEBUG
                Debug.Log($"[PlayerProficiency] UpdateMaxLevel: maxLevel 업데이트 후 저장 완료 - weaponId={weaponId}, newLevel={newLevel}");
#endif
            }
        }

        /// <summary>
        /// 무기의 최고 레벨 가져오기
        /// </summary>
        public int GetWeaponMaxLevel(PlayerProficiencyData data, string weaponId, int currentLevel)
        {
            // milestoneStats에서 최고 레벨 가져오기
            if (data.milestoneStats.itemStats.ContainsKey(weaponId))
            {
                var itemStats = data.milestoneStats.itemStats[weaponId];
                // 저장된 최고 레벨과 현재 레벨 중 더 큰 값을 반환
                // 하지만 경험치 보너스 계산을 위해 저장된 최고 레벨을 우선 사용
                int savedMaxLevel = itemStats.maxLevel;
                
                // 현재 레벨이 저장된 최고 레벨보다 높으면 업데이트
                if (currentLevel > savedMaxLevel)
                {
                    itemStats.maxLevel = currentLevel;
                    _dataManager.MarkDataModified();
                    // 즉시 저장하지 않고 나중에 일괄 저장 (성능 최적화)
                    return currentLevel;
                }
                
                return savedMaxLevel;
            }

            // 없으면 현재 레벨을 최고 레벨로 초기화하고 반환
            // (이 경우 경험치 보너스는 적용되지 않음 - 최고 레벨이 현재 레벨과 같으므로)
            return currentLevel;
        }

        /// <summary>
        /// 무기 식별자 가져오기
        /// 마일스톤 통계와 동일하게 TypeID만 사용하여 같은 타입의 무기들이 하나의 통계를 공유
        /// </summary>
        private string GetWeaponIdentifier(Item weapon)
        {
            if (weapon == null)
                return "";

            // 마일스톤 통계와 동일하게 TypeID만 사용
            return weapon.TypeID.ToString();
        }

        /// <summary>
        /// 경험치 보너스 적용 여부 확인
        /// </summary>
        public bool IsXPBonusActive(Item weapon, int currentLevel)
        {
            if (weapon == null)
                return false;

            var data = _dataManager.GetData();
            string weaponId = GetWeaponIdentifier(weapon);

            // 최고 레벨 가져오기
            int maxLevel = GetWeaponMaxLevel(data, weaponId, currentLevel);
            
            // 보너스 레벨 계산 (최고 레벨의 절반, 최대 60레벨까지)
            int bonusLevel = Mathf.Min(maxLevel / 2, 60);

            // 현재 레벨이 보너스 레벨 이하인 경우에만 보너스 적용
            return currentLevel <= bonusLevel;
        }
    }
}
