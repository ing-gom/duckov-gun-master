using System;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 마일스톤 통계 추적 시스템
    /// 개별 아이템별로 통계를 추적하고, 총기 타입별로 집계합니다.
    /// </summary>
    public class PlayerProficiencyMilestoneTracker
    {
        private PlayerProficiencyDataManager _dataManager;

        public PlayerProficiencyMilestoneTracker(PlayerProficiencyDataManager dataManager)
        {
            _dataManager = dataManager;
        }

        /// <summary>
        /// 킬 수 추적
        /// </summary>
        public void TrackKill(Item weapon, int weaponItemId)
        {
            if (weapon == null)
                return;

            var data = _dataManager.GetData();
            string uniqueId = GetWeaponUniqueId(weapon, weaponItemId);
            string weaponType = GunHelper.GetWeaponType(weapon) ?? "";

#if DEBUG
            Debug.Log($"[PlayerProficiency] TrackKill: TypeID={weapon.TypeID}, uniqueId={uniqueId}, weaponType={weaponType}");
#endif

            // 아이템별 통계 가져오기 또는 생성
            ItemMilestoneStats itemStats = GetOrCreateItemStats(data, uniqueId, weaponItemId, weaponType);
            
            // 킬 수 증가
            itemStats.kills++;
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] TrackKill: kills={itemStats.kills} (uniqueId={uniqueId})");
#endif
            
            // 데이터가 수정되었음을 표시 (새로 생성된 빈 데이터가 아님)
            // MarkDataModified()는 _isNewlyCreated가 true일 때만 SaveData()를 호출하므로,
            // 항상 SaveData()를 명시적으로 호출하여 저장 보장
            _dataManager.MarkDataModified();
            
            // 데이터 저장 (실시간 저장) - 항상 호출하여 저장 보장
            // SaveData() 내부에서 _isNewlyCreated && !HasValidData 조건이 있어도
            // itemStats에 데이터가 있으면 저장하도록 수정됨
            _dataManager.SaveData();
        }

        /// <summary>
        /// 헤드샷 수 추적 (총기만)
        /// </summary>
        public void TrackHeadshot(Item weapon, int weaponItemId)
        {
            if (weapon == null || !GunHelper.IsGun(weapon))
                return;

            var data = _dataManager.GetData();
            string uniqueId = GetWeaponUniqueId(weapon, weaponItemId);
            string weaponType = GunHelper.GetWeaponType(weapon) ?? "";

            // 아이템별 통계 가져오기 또는 생성
            ItemMilestoneStats itemStats = GetOrCreateItemStats(data, uniqueId, weaponItemId, weaponType);
            
            // 헤드샷 수 증가
            itemStats.headshots++;
            
            // 데이터가 수정되었음을 표시 (새로 생성된 빈 데이터가 아님)
            // MarkDataModified()는 _isNewlyCreated가 true일 때만 SaveData()를 호출하므로,
            // 항상 SaveData()를 명시적으로 호출하여 저장 보장
            _dataManager.MarkDataModified();
            
            // 데이터 저장 (실시간 저장) - 항상 호출하여 저장 보장
            _dataManager.SaveData();
        }

        /// <summary>
        /// 근접 공격 횟수 추적 (근접무기만)
        /// </summary>
        public void TrackMeleeAttack(Item weapon, int weaponItemId)
        {
            if (weapon == null || !GunHelper.IsMeleeWeapon(weapon))
                return;

            var data = _dataManager.GetData();
            string uniqueId = GetWeaponUniqueId(weapon, weaponItemId);
            string weaponType = GunHelper.GetWeaponType(weapon) ?? "";

            // 아이템별 통계 가져오기 또는 생성
            ItemMilestoneStats itemStats = GetOrCreateItemStats(data, uniqueId, weaponItemId, weaponType);
            
            // 근접 공격 횟수 증가
            itemStats.meleeAttacks++;
            
            // 데이터가 수정되었음을 표시 (새로 생성된 빈 데이터가 아님)
            _dataManager.MarkDataModified();
            
            // 데이터 저장 (실시간 저장)
            _dataManager.SaveData();
        }

        /// <summary>
        /// 데미지 추적
        /// </summary>
        public void TrackDamage(Item weapon, int weaponItemId, float damageAmount)
        {
            if (weapon == null || damageAmount <= 0)
                return;

            var data = _dataManager.GetData();
            string uniqueId = GetWeaponUniqueId(weapon, weaponItemId);
            string weaponType = GunHelper.GetWeaponType(weapon) ?? "";

            // 아이템별 통계 가져오기 또는 생성
            ItemMilestoneStats itemStats = GetOrCreateItemStats(data, uniqueId, weaponItemId, weaponType);
            
            // 데미지 누적 (정수로 변환)
            itemStats.damage += Mathf.RoundToInt(damageAmount);
            
            // 데이터가 수정되었음을 표시 (새로 생성된 빈 데이터가 아님)
            // MarkDataModified()는 _isNewlyCreated가 true일 때만 SaveData()를 호출하므로,
            // 항상 SaveData()를 명시적으로 호출하여 저장 보장
            _dataManager.MarkDataModified();
            
            // 데이터 저장 (실시간 저장) - 항상 호출하여 저장 보장
            _dataManager.SaveData();
        }

        /// <summary>
        /// 로켓 공격 횟수 추적 (로켓만)
        /// </summary>
        public void TrackRocketAttack(Item weapon, int weaponItemId)
        {
            if (weapon == null || !GunHelper.IsRocketWeapon(weapon))
                return;

            var data = _dataManager.GetData();
            string uniqueId = GetWeaponUniqueId(weapon, weaponItemId);
            string weaponType = GunHelper.GetWeaponType(weapon) ?? "";

            // 아이템별 통계 가져오기 또는 생성
            ItemMilestoneStats itemStats = GetOrCreateItemStats(data, uniqueId, weaponItemId, weaponType);
            
            // 로켓 공격 횟수 증가
            itemStats.rocketAttacks++;
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] TrackRocketAttack: rocketAttacks={itemStats.rocketAttacks} (uniqueId={uniqueId})");
#endif
            
            // 데이터가 수정되었음을 표시 (새로 생성된 빈 데이터가 아님)
            _dataManager.MarkDataModified();
            
            // 데이터 저장 (실시간 저장)
            _dataManager.SaveData();
        }

        /// <summary>
        /// 아이템별 통계 가져오기 또는 생성
        /// 주의: 기존 통계가 있으면 절대 덮어쓰지 않고 보존합니다.
        /// </summary>
        private ItemMilestoneStats GetOrCreateItemStats(PlayerProficiencyData data, string uniqueId, int itemId, string weaponType)
        {
            if (data.milestoneStats.itemStats == null)
            {
                data.milestoneStats.itemStats = new System.Collections.Generic.Dictionary<string, ItemMilestoneStats>();
            }

            if (!data.milestoneStats.itemStats.ContainsKey(uniqueId))
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] GetOrCreateItemStats: 새 항목 생성 - uniqueId={uniqueId}, itemId={itemId}, weaponType={weaponType}");
#endif
                // 새 항목 생성 (kills, headshots, damage는 기본값 0으로 초기화)
                data.milestoneStats.itemStats[uniqueId] = new ItemMilestoneStats
                {
                    uniqueId = uniqueId,
                    itemId = itemId,
                    weaponType = weaponType,
                    maxLevel = 0,
                    maxStatBoosts = new Dictionary<int, float>()
                    // kills, headshots, damage는 기본값 0으로 초기화됨
                };
            }
            else
            {
                // 기존 통계가 있으면 보존 (절대 덮어쓰지 않음)
#if DEBUG
                var existingStats = data.milestoneStats.itemStats[uniqueId];
                Debug.Log($"[PlayerProficiency] GetOrCreateItemStats: 기존 항목 사용 - uniqueId={uniqueId}, kills={existingStats.kills}, headshots={existingStats.headshots}, damage={existingStats.damage}");
#endif
            }

            return data.milestoneStats.itemStats[uniqueId];
        }

        // 집계 통계는 필요 시 계산하므로 별도 업데이트 메서드 불필요

        /// <summary>
        /// 무기 식별자 가져오기 (마일스톤 통계용)
        /// 마일스톤 통계는 총기별로 집계되므로 TypeID만 사용
        /// 같은 TypeID를 가진 모든 무기는 하나의 통계를 공유
        /// </summary>
        private string GetWeaponUniqueId(Item weapon, int weaponItemId)
        {
            if (weapon == null)
                return weaponItemId.ToString();

            // 마일스톤 통계는 총기별로 집계되므로 TypeID만 사용
            return weapon.TypeID.ToString();
        }

        /// <summary>
        /// 총기 타입별 통계 집계
        /// </summary>
        public int GetTotalKillsByWeaponType(string weaponType)
        {
            var data = _dataManager.GetData();
            int total = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.kills;
                }
            }

            return total;
        }

        /// <summary>
        /// 총기 타입별 헤드샷 수 집계
        /// </summary>
        public int GetTotalHeadshotsByWeaponType(string weaponType)
        {
            var data = _dataManager.GetData();
            int total = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.headshots;
                }
            }

            return total;
        }

        /// <summary>
        /// 총기 타입별 근접 공격 횟수 집계
        /// </summary>
        public int GetTotalMeleeAttacksByWeaponType(string weaponType)
        {
            var data = _dataManager.GetData();
            int total = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.meleeAttacks;
                }
            }

            return total;
        }

        /// <summary>
        /// 총기 타입별 데미지 집계
        /// </summary>
        public int GetTotalDamageByWeaponType(string weaponType)
        {
            var data = _dataManager.GetData();
            int total = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.damage;
                }
            }

            return total;
        }
    }
}
