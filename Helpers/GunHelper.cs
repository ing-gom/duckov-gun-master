using System;
using UnityEngine;
using ItemStatsSystem;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 총기 및 근접 무기 감지 헬퍼 클래스 (모든 무기 타입 지원)
    /// </summary>
    public static class GunHelper
    {
        /// <summary>
        /// '총기'로 인정할 때 필수 태그. 이 중 하나라도 있어야 실제 장비 가능한 총기로 간주함.
        /// 무기 부품(머즐/소음기/스톡 등)은 Tag_GunType_XXX만 있고 아래 태그는 없음.
        /// 런타임에 따라 tag.name이 "Tag_Gun" 또는 "Gun"으로 올 수 있음.
        /// </summary>
        private static readonly string[] TagGunCandidates = new string[] { "Tag_Gun", "Gun" };

        // 총기 타입 태그 목록 (GunType_XXX 또는 Tag_GunType_XXX 형식 지원)
        private static readonly string[] GunTypeTags = new string[]
        {
            "GunType_PST",  "Tag_GunType_PST",  // 권총
            "GunType_SMG",  "Tag_GunType_SMG",  // 기관단총
            "GunType_AR",   "Tag_GunType_AR",   // 돌격소총
            "GunType_SR",   "Tag_GunType_SR",   // 저격총
            "GunType_SNP",  "Tag_GunType_SNP",  // 스나이퍼
            "GunType_SG",   "Tag_GunType_SG",   // 산탄총
            "GunType_SHT",  "Tag_GunType_SHT",  // 샷건 (Shotgun)
            "GunType_LMG",  "Tag_GunType_LMG",  // 경기관총
            "GunType_DMR",  "Tag_GunType_DMR",  // 지정사수소총
            "GunType_BR",   "Tag_GunType_BR",   // 전투 소총 (Battle Rifle)
            "GunType_PWS",  "Tag_GunType_PWS",  // 소형 에너지 건
            "GunType_ARR",  "Tag_GunType_ARR",  // 활 (Bow)
            "GunType_MAG",  "Tag_GunType_MAG",  // 매그넘 (Magnum)
            "GunType_Rocket", "Tag_GunType_Rocket" // 로켓 발사기
        };

        /// <summary>
        /// 무기 부착물(머즐, 소음기, 스톡 등) 태그 목록.
        /// 이 태그가 있으면 '장비 가능한 무기'가 아닌 부착물로 간주하여 경험치 이전 목록에서 제외.
        /// </summary>
        private static readonly string[] WeaponAttachmentTags = new string[]
        {
            "WeaponMod",
            "Attachment",
            "GunMod",
            "WeaponAttachment"
        };

        /// <summary>
        /// 아이템이 총기인지 확인
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        /// <returns>총기이면 true, 아니면 false</returns>
        public static bool IsGun(Item? item)
        {
            if (item == null)
                return false;

            try
            {
                // ItemMetaData를 통해 확인 (더 안전한 방법)
                var metaData = ItemAssetsCollection.GetMetaData(item.TypeID);
                if (metaData.id <= 0)
                    return false;

                var tags = metaData.tags;
                if (tags == null)
                    return false;

                // 총기로 인정: (1) GunType_XXX 또는 Tag_GunType_XXX 중 하나 + (2) Tag_Gun 필수
                // 무기 부품(머즐/소음기/스톡 등)은 GunType 태그만 있고 Tag_Gun이 없음
                bool hasGunType = false;
                bool hasTagGun = false;
                foreach (var tag in tags)
                {
                    if (tag == null)
                        continue;
                    if (Array.Exists(GunTypeTags, t => t == tag.name))
                        hasGunType = true;
                    if (Array.Exists(TagGunCandidates, t => t == tag.name))
                        hasTagGun = true;
                }
                return hasGunType && hasTagGun;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 무기 아이템 ID가 총기인지 확인
        /// </summary>
        /// <param name="weaponItemId">무기 아이템 ID</param>
        /// <returns>총기이면 true, 아니면 false</returns>
        public static bool IsGun(int weaponItemId)
        {
            if (weaponItemId <= 0)
                return false;

            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(weaponItemId);
                if (metaData.id <= 0)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] IsGun: 메타데이터 없음 - weaponItemId: {weaponItemId}");
#endif
                    return false;
                }

                var tags = metaData.tags;
                if (tags == null)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] IsGun: 태그 없음 - weaponItemId: {weaponItemId}");
#endif
                    return false;
                }

                // 총기로 인정: (1) GunType_XXX 또는 Tag_GunType_XXX 중 하나 + (2) Tag_Gun 필수
                bool hasGunType = false;
                bool hasTagGun = false;
                foreach (var tag in tags)
                {
                    if (tag == null)
                        continue;
                    if (Array.Exists(GunTypeTags, t => t == tag.name))
                        hasGunType = true;
                    if (Array.Exists(TagGunCandidates, t => t == tag.name))
                        hasTagGun = true;
                }
                bool result = hasGunType && hasTagGun;
#if DEBUG
                if (result)
                    UnityEngine.Debug.Log($"[GunMaster] IsGun: 총기 확인됨 - weaponItemId: {weaponItemId}");
                else
                    UnityEngine.Debug.Log($"[GunMaster] IsGun: 총기 아님 - weaponItemId: {weaponItemId}, hasGunType: {hasGunType}, hasTagGun: {hasTagGun}");
#endif
                return result;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] IsGun 오류: {ex}");
#endif
                return false;
            }
        }

        /// <summary>
        /// 총기 타입 가져오기
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        /// <returns>총기 타입 (PST, SMG, AR 등), 총기가 아니면 null</returns>
        public static string? GetGunType(Item? item)
        {
            if (item == null)
                return null;

            return GetGunType(item.TypeID);
        }

        /// <summary>
        /// 총기 타입 가져오기 (아이템 ID로)
        /// </summary>
        /// <param name="itemId">아이템 ID</param>
        /// <returns>총기 타입 (PST, SMG, AR 등), 총기가 아니면 null</returns>
        public static string? GetGunType(int itemId)
        {
            if (itemId <= 0)
                return null;

            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(itemId);
                if (metaData.id <= 0 || metaData.tags == null)
                    return null;

                foreach (var tag in metaData.tags)
                {
                    if (tag == null)
                        continue;
                    if (!Array.Exists(GunTypeTags, t => t == tag.name))
                        continue;
                    // Tag_GunType_AR -> AR, GunType_AR -> AR
                    if (tag.name.StartsWith("Tag_GunType_", StringComparison.Ordinal))
                        return tag.name.Substring("Tag_GunType_".Length);
                    if (tag.name.StartsWith("GunType_", StringComparison.Ordinal))
                        return tag.name.Substring("GunType_".Length);
                }

                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 아이템이 근접 무기인지 확인 (MeleeWeapon 태그 확인)
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        /// <returns>근접 무기이면 true, 아니면 false</returns>
        public static bool IsMeleeWeapon(Item? item)
        {
            if (item == null)
                return false;

            return IsMeleeWeapon(item.TypeID);
        }

        /// <summary>
        /// 무기 아이템 ID가 근접 무기인지 확인 (MeleeWeapon 태그 확인)
        /// </summary>
        /// <param name="weaponItemId">무기 아이템 ID</param>
        /// <returns>근접 무기이면 true, 아니면 false</returns>
        public static bool IsMeleeWeapon(int weaponItemId)
        {
            if (weaponItemId <= 0)
                return false;

            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(weaponItemId);
                if (metaData.id <= 0 || metaData.tags == null)
                    return false;

                // MeleeWeapon 또는 Tag_MeleeWeapon 태그 확인
                foreach (var tag in metaData.tags)
                {
                    if (tag != null && (tag.name == "MeleeWeapon" || tag.name == "Tag_MeleeWeapon"))
                    {
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] IsMeleeWeapon: 근접 무기 확인됨 - weaponItemId: {weaponItemId}");
#endif
                        return true;
                    }
                }

                return false;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] IsMeleeWeapon 오류: {ex}");
#endif
                return false;
            }
        }

        /// <summary>
        /// 아이템이 무기 부착물(머즐, 소음기, 스톡 등)인지 확인.
        /// 경험치 이전 창에서는 부착물을 목록에서 제외하기 위해 사용.
        /// </summary>
        public static bool IsWeaponAttachment(Item? item)
        {
            if (item == null)
                return false;
            return IsWeaponAttachment(item.TypeID);
        }

        /// <summary>
        /// 무기 부착물 여부를 아이템 ID로 확인.
        /// </summary>
        public static bool IsWeaponAttachment(int itemId)
        {
            if (itemId <= 0)
                return false;
            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(itemId);
                if (metaData.id <= 0 || metaData.tags == null)
                    return false;
                foreach (var tag in metaData.tags)
                {
                    if (tag != null && Array.Exists(WeaponAttachmentTags, t => t == tag.name))
                        return true;
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 아이템이 무기인지 확인 (총기 또는 근접 무기)
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        /// <returns>무기이면 true, 아니면 false</returns>
        public static bool IsWeapon(Item? item)
        {
            return IsGun(item) || IsMeleeWeapon(item);
        }

        /// <summary>
        /// 무기 아이템 ID가 무기인지 확인 (총기 또는 근접 무기)
        /// </summary>
        /// <param name="weaponItemId">무기 아이템 ID</param>
        /// <returns>무기이면 true, 아니면 false</returns>
        public static bool IsWeapon(int weaponItemId)
        {
            return IsGun(weaponItemId) || IsMeleeWeapon(weaponItemId);
        }

        /// <summary>
        /// 경험치 이전 등 '장비 가능한 무기'만 필요할 때 사용.
        /// 무기이면서 부착물(머즐/소음기/스톡 등)이 아닌지 확인.
        /// </summary>
        public static bool IsEquippableWeapon(Item? item)
        {
            if (item == null)
                return false;
            return IsWeapon(item) && !IsWeaponAttachment(item);
        }

        /// <summary>
        /// 무기 타입 가져오기 (총기 타입 또는 "Melee" 반환)
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        /// <returns>총기 타입 (PST, SMG, AR 등) 또는 "Melee", 무기가 아니면 null</returns>
        public static string? GetWeaponType(Item? item)
        {
            if (item == null)
                return null;

            // 근접 무기인 경우
            if (IsMeleeWeapon(item))
                return "Melee";

            // 총기인 경우
            return GetGunType(item);
        }

        /// <summary>
        /// 무기 타입 가져오기 (아이템 ID로, 총기 타입 또는 "Melee" 반환)
        /// </summary>
        /// <param name="itemId">아이템 ID</param>
        /// <returns>총기 타입 (PST, SMG, AR 등) 또는 "Melee", 무기가 아니면 null</returns>
        public static string? GetWeaponType(int itemId)
        {
            if (itemId <= 0)
                return null;

            // 근접 무기인 경우
            if (IsMeleeWeapon(itemId))
                return "Melee";

            // 총기인 경우
            return GetGunType(itemId);
        }

        /// <summary>
        /// 아이템이 Rocket 타입 무기인지 확인
        /// </summary>
        /// <param name="item">확인할 아이템</param>
        /// <returns>Rocket 타입이면 true, 아니면 false</returns>
        public static bool IsRocketWeapon(Item? item)
        {
            if (item == null)
                return false;

            return IsRocketWeapon(item.TypeID);
        }

        /// <summary>
        /// 무기 아이템 ID가 Rocket 타입인지 확인
        /// </summary>
        /// <param name="weaponItemId">무기 아이템 ID</param>
        /// <returns>Rocket 타입이면 true, 아니면 false</returns>
        public static bool IsRocketWeapon(int weaponItemId)
        {
            if (weaponItemId <= 0)
                return false;

            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(weaponItemId);
                if (metaData.id <= 0 || metaData.tags == null)
                    return false;

                // GunType_Rocket 태그 확인
                foreach (var tag in metaData.tags)
                {
                    if (tag != null && tag.name == "GunType_Rocket")
                    {
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] IsRocketWeapon: Rocket 타입 확인됨 - weaponItemId: {weaponItemId}");
#endif
                        return true;
                    }
                }

                return false;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] IsRocketWeapon 오류: {ex}");
#endif
                return false;
            }
        }
    }
}

