using System;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 최고 데미지 기록 시스템
    /// 총기 타입별로 최고 데미지를 기록합니다.
    /// </summary>
    public class PlayerProficiencyMaxDamageTracker
    {
        private PlayerProficiencyDataManager _dataManager;

        public PlayerProficiencyMaxDamageTracker(PlayerProficiencyDataManager dataManager)
        {
            _dataManager = dataManager;
        }

        /// <summary>
        /// 최고 데미지 기록 업데이트
        /// </summary>
        /// <param name="weapon">무기 아이템</param>
        /// <param name="damage">데미지 값</param>
        /// <param name="targetName">타격한 몹의 이름</param>
        /// <param name="targetId">타격한 몹의 ID (선택적)</param>
        public void UpdateMaxDamageRecord(Item weapon, float damage, string targetName = "", int targetId = 0)
        {
            if (weapon == null || damage <= 0)
                return;

            string weaponType = GunHelper.GetWeaponType(weapon);
            if (string.IsNullOrEmpty(weaponType))
                return;

            var data = _dataManager.GetData();

            // 최고 데미지 기록이 없으면 생성
            if (!data.maxDamageRecords.ContainsKey(weaponType))
            {
                data.maxDamageRecords[weaponType] = new MaxDamageRecord
                {
                    weaponType = weaponType,
                    weaponUniqueId = GetWeaponUniqueId(weapon),
                    weaponName = GetWeaponName(weapon),
                    maxDamage = damage, // float로 저장 (소수점 포함)
                    targetName = targetName,
                    targetId = targetId
                };
                _dataManager.MarkDataModified();
                _dataManager.SaveData();
                return;
            }

            // 기존 기록과 비교
            var record = data.maxDamageRecords[weaponType];
            if (damage > record.maxDamage)
            {
                record.weaponUniqueId = GetWeaponUniqueId(weapon);
                record.weaponName = GetWeaponName(weapon);
                record.maxDamage = damage; // float로 저장 (소수점 포함)
                record.targetName = targetName;
                record.targetId = targetId;
                
                _dataManager.MarkDataModified();
                _dataManager.SaveData();

                // UI 업데이트 알림 (나중에 구현)
                Debug.Log($"[PlayerProficiency] 최고 데미지 기록 갱신: {weaponType} - {damage:F1} 데미지 ({record.weaponName})");
            }
        }

        /// <summary>
        /// 무기 고유 ID 가져오기
        /// ItemUniqueIdHelper를 사용하여 마일스톤과 동일한 키를 생성
        /// </summary>
        private string GetWeaponUniqueId(Item weapon)
        {
            if (weapon == null)
                return "";

            // ItemUniqueIdHelper를 사용하여 런타임 uniqueId 생성
            // 이렇게 하면 마일스톤 통계와 weaponMaxLevels가 같은 키를 사용하게 됨
            try
            {
                string uniqueId = GunMaster.Helpers.ItemUniqueIdHelper.GetUniqueId(weapon);
                if (!string.IsNullOrEmpty(uniqueId))
                {
                    return uniqueId;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] ItemUniqueIdHelper.GetUniqueId 실패: {ex.Message}");
            }

            // ItemUniqueIdHelper 실패 시 ItemVariablesHelper 사용
            string? variablesUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(weapon);
            if (!string.IsNullOrEmpty(variablesUniqueId))
            {
                return variablesUniqueId;
            }

            // 없으면 TypeID 사용
            return weapon.TypeID.ToString();
        }

        /// <summary>
        /// 무기 이름 가져오기
        /// </summary>
        private string GetWeaponName(Item weapon)
        {
            if (weapon == null)
                return "";

            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(weapon.TypeID);
                if (metaData.id > 0)
                {
                    return metaData.DisplayName ?? "";
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] 무기 이름 가져오기 실패: {ex.Message}");
            }

            return "";
        }

        /// <summary>
        /// 총기 타입별 최고 데미지 기록 가져오기
        /// </summary>
        public MaxDamageRecord? GetMaxDamageRecord(string weaponType)
        {
            if (string.IsNullOrEmpty(weaponType))
                return null;

            var data = _dataManager.GetData();
            if (data.maxDamageRecords.ContainsKey(weaponType))
            {
                return data.maxDamageRecords[weaponType];
            }

            return null;
        }

        /// <summary>
        /// 모든 최고 데미지 기록 가져오기
        /// </summary>
        public System.Collections.Generic.Dictionary<string, MaxDamageRecord> GetAllMaxDamageRecords()
        {
            var data = _dataManager.GetData();
            return new System.Collections.Generic.Dictionary<string, MaxDamageRecord>(data.maxDamageRecords);
        }
    }
}
