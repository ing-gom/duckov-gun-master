using System;
using System.Collections.Generic;
using Duckov.UI;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;
using GunMaster.Systems;
using GunMaster.Helpers;

namespace GunMaster.Patches
{
    /// <summary>
    /// Harmony Patch - ItemDisplay.Setup 후킹
    /// ItemDisplay가 설정될 때 레벨 배지를 표시
    /// 참조: https://github.com/dzj0821/ItemLevelAndSearchSoundMod
    /// </summary>
    [HarmonyPatch(typeof(ItemDisplay), "Setup")]
    public class PatchItemDisplaySetup
    {
        /// <summary>
        /// Item과 ItemDisplay의 매핑 (참조 코드 패턴 적용)
        /// </summary>
        public static Dictionary<Item, ItemDisplay> ItemDisplayMap = new Dictionary<Item, ItemDisplay>();

        /// <summary>
        /// Postfix 메서드 - ItemDisplay.Setup 실행 후 호출
        /// 인벤토리와 창고/컨테이너 모두에서 작동
        /// </summary>
        /// <param name="__instance">ItemDisplay 인스턴스</param>
        /// <param name="target">아이템 인스턴스</param>
        static void Postfix(ItemDisplay __instance, Item target)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                // 아이템이 없으면 배지 제거
                if (target == null)
                {
                    InventoryLevelBadgeSystem.Instance?.RemoveBadgeForDisplay(__instance);
                    return;
                }

                // ItemDisplayMap 업데이트 (참조 코드 패턴)
                // 인벤토리와 창고 모두에서 동일한 Item 객체가 사용되므로 매핑 가능
                ItemDisplayMap[target] = __instance;

                // 아이템 검사 상태 변경 이벤트 등록 (참조 코드 패턴)
                RegisterInspectionStateChangedEvent(target);

                // 아이템이 검사 중이면 배지 표시하지 않음
                if (target.NeedInspection)
                {
                    InventoryLevelBadgeSystem.Instance?.RemoveBadgeForDisplay(__instance);
                    return;
                }

                // 배지 업데이트 (인벤토리와 창고 모두 처리)
                // Harmony 패치는 ItemDisplay.Setup을 후킹하므로 인벤토리와 창고 모두에서 호출됨
                InventoryLevelBadgeSystem.Instance?.UpdateBadgeForDisplay(__instance);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] PatchItemDisplaySetup.Postfix 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 아이템 검사 상태 변경 이벤트 등록 (참조 코드 패턴)
        /// </summary>
        private static void RegisterInspectionStateChangedEvent(Item target)
        {
            if (target == null)
                return;

            try
            {
                // 기존 이벤트 제거 후 재등록 (중복 방지)
                target.onInspectionStateChanged -= OnInspectionStateChanged;
                target.onInspectionStateChanged += OnInspectionStateChanged;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] PatchItemDisplaySetup.RegisterInspectionStateChangedEvent 오류: {ex.Message}");
            }
        }

        /// <summary>
        /// 아이템 검사 상태 변경 시 호출 (참조 코드 패턴)
        /// </summary>
        public static void OnInspectionStateChanged(Item item)
        {
            try
            {
                if (item == null)
                    return;

                // 검사가 완료되면 배지 업데이트
                if (!item.NeedInspection && item.Inspected)
                {
                    // ItemDisplayMap에서 해당 ItemDisplay 찾기
                    if (ItemDisplayMap.TryGetValue(item, out ItemDisplay itemDisplay) && itemDisplay != null)
                    {
                        // ItemDisplay의 Target이 여전히 같은 아이템인지 확인
                        if (itemDisplay.Target == item)
                        {
                            // 배지 업데이트
                            InventoryLevelBadgeSystem.Instance?.UpdateBadgeForDisplay(itemDisplay);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] PatchItemDisplaySetup.OnInspectionStateChanged 오류: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Harmony Patch - ItemDisplay.Refresh 후킹
    /// ItemDisplay가 새로고침될 때 레벨 배지를 업데이트
    /// </summary>
    [HarmonyPatch(typeof(ItemDisplay), "Refresh")]
    public class PatchItemDisplayRefresh
    {
        /// <summary>
        /// Postfix 메서드 - ItemDisplay.Refresh 실행 후 호출
        /// </summary>
        /// <param name="__instance">ItemDisplay 인스턴스</param>
        static void Postfix(ItemDisplay __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                // 배지 업데이트 (인벤토리와 창고 모두 처리)
                InventoryLevelBadgeSystem.Instance?.UpdateBadgeForDisplay(__instance);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] PatchItemDisplayRefresh.Postfix 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
    
    /// <summary>
    /// Harmony 패치 관리 클래스 (참조 코드 패턴 적용)
    /// </summary>
    public static class InventoryBadgePatches
    {
        private static Harmony? _harmony = null;
        private static bool _patchesApplied = false;
        private const string HarmonyId = "com.gunmaster.inventorybadge";

        /// <summary>
        /// Harmony 패치 적용 (참조 코드 패턴: harmony.PatchAll(Assembly.GetExecutingAssembly()))
        /// </summary>
        public static void ApplyPatches()
        {
            if (_patchesApplied)
                return;

            try
            {
                _harmony = new Harmony(HarmonyId);
                _harmony.PatchAll(System.Reflection.Assembly.GetExecutingAssembly());
                _patchesApplied = true;

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] InventoryBadgePatches: Harmony 패치 적용 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryBadgePatches.ApplyPatches 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// Harmony 패치 제거 (참조 코드 패턴: harmony.UnpatchAll(Id))
        /// </summary>
        public static void RemovePatches()
        {
            if (!_patchesApplied || _harmony == null)
                return;

            try
            {
                _harmony.UnpatchAll(HarmonyId);
                _patchesApplied = false;

                // ItemDisplayMap 정리 (참조 코드 패턴)
                PatchItemDisplaySetup.ItemDisplayMap.Clear();

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] InventoryBadgePatches: Harmony 패치 제거 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] InventoryBadgePatches.RemovePatches 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
}
