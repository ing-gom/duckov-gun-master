using System.Reflection;
using Duckov.Modding;
using HarmonyLib;
using GunMaster.Settings;

namespace GunMaster.Patches
{
    /// <summary>
    /// ModBehaviour.Setup 메서드를 후킹하여 ModInfo를 저장
    /// </summary>
    public static class ModBehaviourSetupPatch
    {
        private const string HarmonyId = "GunMaster.ModBehaviourSetup";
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
                
                // Duckov.Modding.ModBehaviour.Setup 메서드 패치
                var setupMethod = typeof(Duckov.Modding.ModBehaviour).GetMethod("Setup", BindingFlags.Public | BindingFlags.Instance);
                if (setupMethod != null)
                {
                    var setupPatchType = typeof(PatchModBehaviourSetup);
                    var setupPostfixMethod = setupPatchType.GetMethod("Postfix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    if (setupPostfixMethod != null)
                    {
                        _harmony.Patch(setupMethod, postfix: new HarmonyMethod(setupPostfixMethod));
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] ModBehaviourSetupPatch: 패치 적용 완료");
#endif
                    }
                    else
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning("[GunMaster] ModBehaviourSetupPatch: Postfix 메서드를 찾을 수 없습니다");
#endif
                    }
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] ModBehaviourSetupPatch: Setup 메서드를 찾을 수 없습니다");
#endif
                }
                
                _patchesApplied = true;
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ModBehaviourSetupPatch: 패치 적용 실패: {ex.Message}\n{ex.StackTrace}");
#endif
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
                _harmony = null;
                _patchesApplied = false;
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ModBehaviourSetupPatch: 패치 제거 완료");
#endif
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ModBehaviourSetupPatch: 패치 제거 실패: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
    }

    /// <summary>
    /// Harmony Patch - Duckov.Modding.ModBehaviour.Setup 후킹
    /// </summary>
    [HarmonyPatch(typeof(Duckov.Modding.ModBehaviour), "Setup")]
    public class PatchModBehaviourSetup
    {
        /// <summary>
        /// Postfix 메서드 - Setup 실행 후 호출
        /// </summary>
        static void Postfix(Duckov.Modding.ModBehaviour __instance, ModManager master, ModInfo info)
        {
            try
            {
                // GunMaster의 ModBehaviour 인스턴스인지 확인
                if (__instance is ModBehaviour)
                {
                    // ModInfo를 ProficiencySettings에 저장
                    ProficiencySettings.SetModInfo(info);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] PatchModBehaviourSetup: ModInfo 저장 완료");
#endif
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] PatchModBehaviourSetup.Postfix 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
    }
}
