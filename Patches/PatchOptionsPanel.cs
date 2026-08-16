using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Duckov.Options.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using GunMaster.Settings;

namespace GunMaster.Patches
{
    /// <summary>
    /// OptionsPanel 관련 Harmony 패치 관리 클래스
    /// </summary>
    public static class OptionsPanelPatches
    {
        private const string HarmonyId = "GunMaster.OptionsPanel";
        private static Harmony? _harmony = null;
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
                _harmony = new Harmony(HarmonyId);
                
                // OptionsPanel.Setup 메서드 패치
                var setupMethod = typeof(OptionsPanel).GetMethod("Setup", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                if (setupMethod != null)
                {
                    var setupPatchType = typeof(PatchOptionsPanelSetup);
                    var setupPostfixMethod = setupPatchType.GetMethod("Postfix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    if (setupPostfixMethod != null)
                    {
                        _harmony.Patch(setupMethod, postfix: new HarmonyMethod(setupPostfixMethod));
                    }
                }
                
                // OptionsPanel.OnOpen 메서드 패치 (패널이 열릴 때마다 호출됨)
                var onOpenMethod = typeof(OptionsPanel).GetMethod("OnOpen", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                if (onOpenMethod != null)
                {
                    var onOpenPatchType = typeof(PatchOptionsPanelOnOpen);
                    var onOpenPostfixMethod = onOpenPatchType.GetMethod("Postfix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    if (onOpenPostfixMethod != null)
                    {
                        _harmony.Patch(onOpenMethod, postfix: new HarmonyMethod(onOpenPostfixMethod));
                    }
                }
                
                _patchesApplied = true;

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] OptionsPanelPatches: Harmony 패치 적용 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] OptionsPanelPatches.ApplyPatches 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 패치 제거
        /// </summary>
        public static void RemovePatches()
        {
            if (!_patchesApplied || _harmony == null)
                return;

            try
            {
                _harmony.UnpatchAll(HarmonyId);
                _patchesApplied = false;

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] OptionsPanelPatches: Harmony 패치 제거 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] OptionsPanelPatches.RemovePatches 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }

    /// <summary>
    /// Harmony Patch - OptionsPanel.Setup 후킹
    /// 베이스 맵 진입 시 탭 추가, 메인메뉴 진입 시 탭 제거, 전투맵에서는 유지
    /// </summary>
    [HarmonyPatch(typeof(OptionsPanel), "Setup")]
    public class PatchOptionsPanelSetup
    {
        /// <summary>
        /// Postfix 메서드 - OptionsPanel.Setup 실행 후 호출
        /// </summary>
        static void Postfix(OptionsPanel __instance)
        {
            try
            {
#if DEBUG
                string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                UnityEngine.Debug.Log($"[GunMaster] PatchOptionsPanelSetup.Postfix 호출됨 - 현재 씬: {sceneName}");
#endif
                
                // 메인메뉴 여부 확인
                bool isMainMenu = ProficiencySettings.IsMainMenuScene();
                
                if (isMainMenu)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] PatchOptionsPanelSetup: 메인메뉴이므로 GunMaster 탭 제거");
#endif
                    // 메인메뉴에서는 탭 제거
                    ProficiencySettings.RemoveSettingsTab(__instance);
                    return;
                }
                
                // 베이스 맵 또는 전투맵에서는 탭 추가 (전투맵에서도 설정 접근 가능)
#if DEBUG
                bool isBaseScene = ProficiencySettings.IsBaseScene();
                bool isCombatScene = ProficiencySettings.IsCombatScene();
                UnityEngine.Debug.Log($"[GunMaster] PatchOptionsPanelSetup: 베이스 맵 또는 전투맵이므로 GunMaster 탭 추가 (Base: {isBaseScene}, Combat: {isCombatScene})");
#endif
                ProficiencySettings.AddSettingsTab(__instance);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] PatchOptionsPanelSetup.Postfix 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }

    /// <summary>
    /// Harmony Patch - OptionsPanel.OnOpen 후킹
    /// OptionsPanel이 열릴 때마다 호출되어 메인메뉴에서는 탭 제거, 그 외에는 탭 추가 확인
    /// </summary>
    [HarmonyPatch(typeof(OptionsPanel), "OnOpen")]
    public class PatchOptionsPanelOnOpen
    {
        /// <summary>
        /// Postfix 메서드 - OptionsPanel.OnOpen 실행 후 호출
        /// </summary>
        static void Postfix(OptionsPanel __instance)
        {
            try
            {
#if DEBUG
                string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                UnityEngine.Debug.Log($"[GunMaster] PatchOptionsPanelOnOpen.Postfix 호출됨 - 현재 씬: {sceneName}");
#endif
                
                // 메인메뉴 여부 확인
                bool isMainMenu = ProficiencySettings.IsMainMenuScene();
                
                if (isMainMenu)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] PatchOptionsPanelOnOpen: 메인메뉴이므로 GunMaster 탭 제거");
#endif
                    // 메인메뉴에서는 탭 제거
                    ProficiencySettings.RemoveSettingsTab(__instance);
                }
                else
                {
#if DEBUG
                    bool isBaseScene = ProficiencySettings.IsBaseScene();
                    bool isCombatScene = ProficiencySettings.IsCombatScene();
                    UnityEngine.Debug.Log($"[GunMaster] PatchOptionsPanelOnOpen: 베이스 맵 또는 전투맵이므로 GunMaster 탭 추가 확인 (Base: {isBaseScene}, Combat: {isCombatScene})");
#endif
                    // 베이스 맵 또는 전투맵에서는 탭이 있는지 확인하고 없으면 추가
                    ProficiencySettings.AddSettingsTab(__instance);
                    
                    // 탭이 추가된 후 백업 파일 목록 새로고침 (슬롯 변경 후에도 올바른 목록 표시)
                    // AddSettingsTab 내부에서도 RefreshBackupFileList를 호출하지만, 
                    // 탭이 이미 존재하는 경우에는 호출되지 않을 수 있으므로 여기서도 호출
                    try
                    {
                        GunMaster.Settings.ProficiencySettings.RefreshBackupFileList();
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] PatchOptionsPanelOnOpen: 옵션 패널 열림 시 백업 파일 목록 새로고침 완료");
#endif
                    }
                    catch (Exception ex)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] PatchOptionsPanelOnOpen: 백업 파일 목록 새로고침 오류 (무시됨): {ex.Message}");
#endif
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] PatchOptionsPanelOnOpen.Postfix 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
}

