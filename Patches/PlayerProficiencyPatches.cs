using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Systems;
using GunMaster.Systems.PlayerProficiency;
using GunMaster.Helpers;
using GunMaster.UI;

namespace GunMaster.Patches
{
    /// <summary>
    /// 플레이어 귀속 숙련도 시스템을 위한 Harmony 패치
    /// WeaponProficiencySystem의 메서드를 후킹하여 통합합니다.
    /// </summary>
    public static class PlayerProficiencyPatches
    {
        private static bool _patchesApplied = false;

        /// <summary>
        /// 패치 적용
        /// </summary>
        public static void ApplyPatches()
        {
            if (_patchesApplied)
                return;

            try
            {
                var harmony = new Harmony("GunMaster.PlayerProficiency");
                
                // WeaponProficiencySystem.AddExperience 패치
                var addExperienceMethod = typeof(WeaponProficiencySystem).GetMethod(
                    "AddExperience",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public
                );
                
                if (addExperienceMethod != null)
                {
                    var prefix = typeof(PlayerProficiencyPatches).GetMethod(
                        nameof(AddExperiencePrefix),
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static
                    );
                    var postfix = typeof(PlayerProficiencyPatches).GetMethod(
                        nameof(AddExperiencePostfix),
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static
                    );
                    
                    if (prefix != null)
                    {
                        harmony.Patch(addExperienceMethod, prefix: new HarmonyMethod(prefix));
#if DEBUG
                        Debug.Log($"[PlayerProficiency] AddExperience 패치 적용 완료 - 메서드: {addExperienceMethod.Name}, 시그니처: {addExperienceMethod}");
#endif
                    }
                    else
                    {
#if DEBUG
                        Debug.LogError("[PlayerProficiency] AddExperiencePrefix 메서드를 찾을 수 없습니다.");
#endif
                    }
                    if (postfix != null)
                    {
                        harmony.Patch(addExperienceMethod, postfix: new HarmonyMethod(postfix));
                    }
                }
                else
                {
#if DEBUG
                    Debug.LogError("[PlayerProficiency] WeaponProficiencySystem.AddExperience 메서드를 찾을 수 없습니다.");
#endif
                }

                // WeaponProficiencySystem.InvestStatPoint 패치
                var investStatPointMethod = typeof(WeaponProficiencySystem).GetMethod(
                    "InvestStatPoint",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public
                );
                
                if (investStatPointMethod != null)
                {
                    var postfix = typeof(PlayerProficiencyPatches).GetMethod(nameof(InvestStatPointPostfix));
                    
                    if (postfix != null)
                    {
                        harmony.Patch(investStatPointMethod, postfix: new HarmonyMethod(postfix));
                    }
                }
                
                // CharacterMainControl.SetAimPoint 패치 (어트리뷰트 기반 자동 패치)
                // [HarmonyPatch] 어트리뷰트를 사용하는 패치들을 자동으로 적용
                harmony.PatchAll(typeof(PlayerProficiencyPatches).Assembly);

                _patchesApplied = true;

#if DEBUG
                Debug.Log("[PlayerProficiency] Harmony 패치 적용 완료");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 패치 적용 오류: {ex}");
            }
        }

        /// <summary>
        /// 패치 제거
        /// </summary>
        public static void RemovePatches()
        {
            if (!_patchesApplied)
                return;

            try
            {
                var harmony = new Harmony("GunMaster.PlayerProficiency");
                harmony.UnpatchAll("GunMaster.PlayerProficiency");

                _patchesApplied = false;

#if DEBUG
                Debug.Log("[PlayerProficiency] Harmony 패치 제거 완료");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 패치 제거 오류: {ex}");
            }
        }

        // 경험치 보너스 추적을 위한 임시 저장소
        private static Dictionary<Item, (bool isHeadshot, bool isKill)> _xpContext = 
            new Dictionary<Item, (bool, bool)>();
        
        // 레벨 추적을 위한 저장소 (레벨업 감지용)
        private static Dictionary<Item, int> _weaponLevels = 
            new Dictionary<Item, int>();
        
        /// <summary>
        /// AddExperience Prefix - 경험치 보너스 적용
        /// </summary>
        private static void AddExperiencePrefix(Item item, ref int xpAmount)
        {
            try
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] AddExperiencePrefix 호출됨 - item={item?.TypeID}, xpAmount={xpAmount}");
#endif
                
                if (item == null || xpAmount <= 0)
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] AddExperiencePrefix: 조건 불만족 - item={item?.TypeID}, xpAmount={xpAmount}");
#endif
                    return;
                }

                var system = PlayerProficiencySystem.Instance;
                if (system == null)
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] AddExperiencePrefix: PlayerProficiencySystem.Instance가 null");
#endif
                    return;
                }

                // 현재 레벨 가져오기
                int currentLevel = GetWeaponCurrentLevel(item);
                
                // 컨텍스트에서 isHeadshot와 isKill 정보 가져오기
                bool isHeadshot = false;
                bool isKill = false;
                if (_xpContext.TryGetValue(item, out var context))
                {
                    isHeadshot = context.isHeadshot;
                    isKill = context.isKill;
                    _xpContext.Remove(item); // 사용 후 제거
#if DEBUG
                    Debug.Log($"[PlayerProficiency] AddExperiencePrefix: 컨텍스트에서 정보 가져옴 - isHeadshot={isHeadshot}, isKill={isKill}, baseXP={xpAmount}, currentLevel={currentLevel}");
#endif
                }
                else
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] AddExperiencePrefix: 컨텍스트 없음 - baseXP={xpAmount}, currentLevel={currentLevel}");
#endif
                }
                
                // 경험치 보너스 적용
                int bonusXP = system.ApplyXPBonus(item, xpAmount, currentLevel, isHeadshot, isKill);
                
#if DEBUG
                var xpBonusSystem = system.GetXPBonusSystem();
                string weaponId = GetWeaponIdentifier(item);
                var data = PlayerProficiencyDataManager.Instance.GetData();
                int maxLevel = xpBonusSystem.GetWeaponMaxLevel(data, weaponId, currentLevel);
                int bonusLevel = Mathf.Min(maxLevel / 2, 60);
                
                if (bonusXP > xpAmount)
                {
                    Debug.Log($"[PlayerProficiency] 경험치 보너스 적용: {xpAmount} -> {bonusXP} (+{bonusXP - xpAmount}) (레벨: {currentLevel}, 최고 레벨: {maxLevel}, 보너스 레벨: {bonusLevel}, 헤드샷: {isHeadshot}, 킬: {isKill})");
                }
                else
                {
                    Debug.Log($"[PlayerProficiency] 경험치 보너스 미적용: {xpAmount} (레벨: {currentLevel}, 최고 레벨: {maxLevel}, 보너스 레벨: {bonusLevel}, 헤드샷: {isHeadshot}, 킬: {isKill})");
                }
#endif
                
                xpAmount = bonusXP;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] AddExperiencePrefix 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 경험치 컨텍스트 설정 (OnEnemyHurt/OnEnemyKilled에서 호출)
        /// </summary>
        public static void SetXPContext(Item item, bool isHeadshot, bool isKill)
        {
            if (item == null)
                return;
            
            _xpContext[item] = (isHeadshot, isKill);
        }

        /// <summary>
        /// AddExperience Postfix - 레벨업 감지는 AddExperience 내부에서 처리됨
        /// (AddExperience 메서드 내부에서 레벨업이 감지되면 바로 OnWeaponLevelUp을 호출하므로,
        ///  Postfix에서 중복 호출을 방지하기 위해 레벨업 감지 로직을 제거함)
        /// </summary>
        private static void AddExperiencePostfix(Item item, int xpAmount)
        {
            // 레벨업 감지는 AddExperience 메서드 내부에서 처리되므로
            // Postfix에서는 추가 작업이 필요 없음
            // (필요한 경우 다른 후처리 작업을 여기에 추가할 수 있음)
        }

        /// <summary>
        /// InvestStatPoint Postfix - 스탯 투자 감지
        /// </summary>
        private static void InvestStatPointPostfix(Item item, int statHash, bool __result)
        {
            try
            {
                if (item == null || !__result)
                    return;

                var system = PlayerProficiencySystem.Instance;
                if (system == null)
                    return;

                // 현재 스탯 강화량 계산
                float currentBoostPercent = GetStatBoostPercent(item, statHash);
                
                // 스탯 강화 목표 확인
                system.OnStatInvested(item, statHash, currentBoostPercent);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] InvestStatPointPostfix 오류: {ex}");
            }
        }

        /// <summary>
        /// 무기의 현재 레벨 가져오기 (리플렉션 사용)
        /// </summary>
        private static int GetWeaponCurrentLevel(Item item)
        {
            try
            {
                var proficiencySystem = WeaponProficiencySystem.Instance;
                if (proficiencySystem == null)
                    return 0;

                // WeaponProficiencyDataManager를 통해 런타임 데이터 가져오기 (최신 데이터)
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager == null)
                    return 0;

                // GetRuntimeProficiencyData를 사용하여 최신 데이터 가져오기
                var fullData = dataManager.GetRuntimeProficiencyData(item);
                if (fullData == null)
                {
                    // 런타임 데이터가 없으면 저장된 데이터에서 가져오기
                    string weaponId = GetWeaponIdentifier(item);
                    fullData = dataManager.GetWeaponProficiencyFullData(weaponId);
                    if (fullData == null)
                        return 0;
                }

                // proficiencyCount가 0이면 currentXP에서 레벨 계산
                if (fullData.proficiencyCount == 0 && fullData.currentXP > 0)
                {
                    // 로켓 타입인지 확인
                    bool isRocket = GunMaster.Helpers.GunHelper.IsRocketWeapon(item);
                    // GetLevelFromXP를 사용하여 레벨 계산
                    int calculatedLevel = WeaponProficiencySystem.GetLevelFromXP(fullData.currentXP, isRocket);
                    return calculatedLevel;
                }

                return fullData.proficiencyCount;
            }
            catch
            {
                return 0;
            }
        }


        /// <summary>
        /// 무기 식별자 가져오기
        /// </summary>
        private static string GetWeaponIdentifier(Item item)
        {
            if (item == null)
                return "";

            string? uniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(item);
            if (!string.IsNullOrEmpty(uniqueId))
            {
                return uniqueId;
            }

            return item.TypeID.ToString();
        }

        /// <summary>
        /// 스탯 강화 비율 가져오기
        /// </summary>
        private static float GetStatBoostPercent(Item item, int statHash)
        {
            try
            {
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager == null)
                    return 0f;

                string weaponId = GetWeaponIdentifier(item);
                var fullData = dataManager.GetWeaponProficiencyFullData(weaponId);
                if (fullData == null || fullData.statBoosts == null)
                    return 0f;

                if (!fullData.statBoosts.ContainsKey(statHash))
                    return 0f;

                float boostValue = fullData.statBoosts[statHash];
                
                // 정수 스탯인지 확인 (Capacity 등)
                bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
                
                if (isIntegerStat)
                {
                    // 정수 스탯: statBoosts에는 절대값이 저장되어 있음
                    // 절대값을 그대로 반환 (비율 계산하지 않음)
                    return boostValue;
                }

                // 원본 값 가져오기
                float originalValue = 0f;
                if (fullData.originalStats != null && fullData.originalStats.ContainsKey(statHash))
                {
                    originalValue = fullData.originalStats[statHash];
                }
                else
                {
                    var stat = item.GetStat(statHash);
                    if (stat != null)
                    {
                        originalValue = stat.BaseValue;
                    }
                }

                if (originalValue <= 0f)
                    return 0f;

                // 고정 증가량 스탯인지 확인 (이동속도 계수, 조준 이동 계수)
                bool isFixedIncrementStat = StatBoostSystem.FixedIncrementStats.Contains(statHash);
                
                if (isFixedIncrementStat)
                {
                    // 고정 증가량 스탯: statBoosts에는 절대값 증가량이 저장되어 있음
                    // 하지만 목표 달성 체크는 비율(%)로 해야 하므로 원본값과 현재값을 비교하여 비율 계산
                    var currentStat = item.GetStat(statHash);
                    float currentValue = currentStat?.BaseValue ?? originalValue;
                    
                    // 증가 비율 계산: (현재 - 원본) / 원본 * 100
                    // 예: 원본 0.5, 현재 0.75이면 (0.75 - 0.5) / 0.5 * 100 = 50%
                    float increasePercent = ((currentValue - originalValue) / originalValue) * 100f;
                    return increasePercent;
                }

                // 일반 스탯: 강화 비율 계산 (퍼센트)
                // statBoosts에는 이미 비율(%)이 저장되어 있으므로 그대로 반환
                return boostValue;
            }
            catch
            {
                return 0f;
            }
        }
    }
    
    /// <summary>
    /// CharacterMainControl.SetAimPoint 패치 - UI가 열려있을 때 마우스 입력 차단
    /// </summary>
    [HarmonyPatch(typeof(CharacterMainControl), "SetAimPoint")]
    public class CharacterMainControlSetAimPointPatch
    {
        static bool Prefix(CharacterMainControl __instance, Vector3 _aimPoint)
        {
            // PlayerProficiencyWindowCanvas가 열려있으면 마우스 입력 무시
            if (PlayerProficiencyWindowCanvas.Instance != null && PlayerProficiencyWindowCanvas.Instance.IsOpen)
            {
                return false; // 원본 메서드 실행 차단
            }
            
            // ExperienceInheritanceWindowCanvas가 열려있으면 마우스 입력 무시
            if (ExperienceInheritanceWindowCanvas.Instance != null && ExperienceInheritanceWindowCanvas.Instance.IsOpen)
            {
                return false; // 원본 메서드 실행 차단
            }
            
            return true; // 원본 메서드 실행 허용
        }
    }
    
    /// <summary>
    /// PauseMenu.Shown getter 패치 - PlayerProficiencyWindowCanvas가 열려있을 때도 true 반환
    /// </summary>
    [HarmonyPatch(typeof(PauseMenu), "get_Shown")]
    public class PauseMenuShownPatch
    {
        static void Postfix(ref bool __result)
        {
            // PlayerProficiencyWindowCanvas가 열려있으면 정지 상태로 간주
            if (PlayerProficiencyWindowCanvas.Instance != null && PlayerProficiencyWindowCanvas.Instance.IsOpen)
            {
                __result = true;
            }
            
            // ExperienceInheritanceWindowCanvas가 열려있으면 정지 상태로 간주
            if (ExperienceInheritanceWindowCanvas.Instance != null && ExperienceInheritanceWindowCanvas.Instance.IsOpen)
            {
                __result = true;
            }
        }
    }
    
    /// <summary>
    /// GameManager.Paused getter 패치 - PlayerProficiencyWindowCanvas가 열려있을 때도 true 반환
    /// </summary>
    [HarmonyPatch(typeof(GameManager), "get_Paused")]
    public class GameManagerPausedPatch
    {
        static void Postfix(ref bool __result)
        {
            // PlayerProficiencyWindowCanvas가 열려있으면 정지 상태로 간주
            if (PlayerProficiencyWindowCanvas.Instance != null && PlayerProficiencyWindowCanvas.Instance.IsOpen)
            {
                __result = true;
            }
            
            // ExperienceInheritanceWindowCanvas가 열려있으면 정지 상태로 간주
            if (ExperienceInheritanceWindowCanvas.Instance != null && ExperienceInheritanceWindowCanvas.Instance.IsOpen)
            {
                __result = true;
            }
        }
    }
}
