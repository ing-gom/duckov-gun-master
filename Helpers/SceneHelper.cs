using System;
using UnityEngine.SceneManagement;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 씬(기지 / 메인메뉴 / 전투맵) 판별 공통 헬퍼.
    ///
    /// [중요] 씬 이름을 Contains()로 부분 매칭하면 전투맵을 기지로 오판한다.
    /// - "Level_SnowMilitaryBase"(= 37번 실험 구역), "Level_SnowMilitaryBase_ColdStorage" 는 "Base" 를 포함한다.
    /// - 모든 전투맵의 메인 씬 이름이 "Level_XXX_Main" 이므로 "_Main" 부분 매칭은 메인메뉴로 오판한다.
    /// 따라서 게임이 레벨에 직접 지정한 플래그(LevelConfig.isBaseLevel)를 1순위로 사용하고,
    /// LevelManager 가 없는 상황(메인메뉴/씬 전환 중)에서만 정확한 씬 이름 규칙으로 폴백한다.
    /// </summary>
    public static class SceneHelper
    {
        /// <summary>
        /// 현재 레벨이 기지(벙커)인지 여부.
        /// </summary>
        public static bool IsBaseScene()
        {
            try
            {
                // 1순위: 게임이 레벨 자체에 지정한 플래그 (씬 이름과 무관하게 정확)
                if (LevelManager.Instance != null && LevelManager.Instance.IsBaseLevel)
                    return true;
            }
            catch
            {
                // LevelManager 접근 실패 시 씬 이름 폴백 사용
            }

            // 2순위: 정확한 씬 이름 규칙 (기지 씬만 "Base"/"Base_" 로 시작)
            return IsBaseSceneName(GetActiveSceneName());
        }

        /// <summary>
        /// 현재 씬이 메인메뉴(또는 게임 시작 씬)인지 여부.
        /// </summary>
        public static bool IsMainMenuScene()
        {
            return IsMainMenuSceneName(GetActiveSceneName());
        }

        /// <summary>
        /// 현재 씬이 전투맵인지 여부 (기지도 메인메뉴도 아닌 경우).
        /// </summary>
        public static bool IsCombatScene()
        {
            return !IsBaseScene() && !IsMainMenuScene();
        }

        /// <summary>
        /// 씬 이름 기반 기지 판별 (폴백 전용).
        /// 기지 씬만 "Base" 로 시작한다. 전투맵은 모두 "Level_" 접두사를 가진다.
        /// </summary>
        public static bool IsBaseSceneName(string? sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return false;

            return sceneName!.Equals("Base", StringComparison.OrdinalIgnoreCase) ||
                   sceneName.StartsWith("Base_", StringComparison.OrdinalIgnoreCase) ||
                   sceneName.StartsWith("Hub", StringComparison.OrdinalIgnoreCase) ||
                   sceneName.StartsWith("Lobby", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 씬 이름 기반 메인메뉴 판별 (폴백 전용).
        /// "_Main" 부분 매칭은 전투맵 메인 씬(Level_XXX_Main)을 오판하므로 사용하지 않는다.
        /// </summary>
        public static bool IsMainMenuSceneName(string? sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return false;

            return sceneName!.StartsWith("MainMenu", StringComparison.OrdinalIgnoreCase) ||
                   sceneName.Equals("Startup", StringComparison.OrdinalIgnoreCase) ||
                   sceneName.Equals("PREPARE", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 현재 활성 씬 이름 (실패 시 빈 문자열).
        /// </summary>
        public static string GetActiveSceneName()
        {
            try
            {
                var scene = SceneManager.GetActiveScene();
                if (!scene.IsValid())
                    return string.Empty;
                return scene.name ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
