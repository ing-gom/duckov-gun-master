using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 모드의 Locales 폴더에서 다국어 텍스트를 가져오는 헬퍼 클래스
    /// </summary>
    public static class LocalizationHelper
    {
        private static Dictionary<string, string> _localizationCache = new Dictionary<string, string>();
        private static bool _cacheLoaded = false;
        private static string _currentLanguage = "ko";
        
        /// <summary>
        /// 현재 게임 언어 감지
        /// </summary>
        private static string DetectCurrentLanguage()
        {
            try
            {
                SystemLanguage lang = Application.systemLanguage;
                return lang switch
                {
                    SystemLanguage.Korean => "ko",
                    SystemLanguage.English => "en",
                    SystemLanguage.ChineseSimplified => "zh",
                    SystemLanguage.ChineseTraditional => "zh-hant",
                    _ => "en"
                };
            }
            catch
            {
                return "en";
            }
        }
        
        /// <summary>
        /// 로컬라이제이션 캐시 로드
        /// </summary>
        private static void LoadLocalizationCache()
        {
            if (_cacheLoaded)
                return;
                
            try
            {
                _currentLanguage = DetectCurrentLanguage();
                _localizationCache.Clear();
                
                // 모드의 Locales 폴더 경로 찾기
                string modPath = GetModPath();
                if (string.IsNullOrEmpty(modPath))
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] LocalizationHelper: 모드 경로를 찾을 수 없습니다.");
#endif
                    return;
                }
                
                string localesPath = Path.Combine(modPath, "assets", "Locales", $"{_currentLanguage}.csv");
                
                if (!File.Exists(localesPath))
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] LocalizationHelper: 로컬라이제이션 파일을 찾을 수 없습니다: {localesPath}");
#endif
                    // 폴백: 영어 파일 시도
                    localesPath = Path.Combine(modPath, "assets", "Locales", "en.csv");
                    if (!File.Exists(localesPath))
                    {
                        return;
                    }
                }
                
                // CSV 파일 읽기
                string[] lines = File.ReadAllLines(localesPath);
                foreach (string line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line) || line.Trim().StartsWith("#"))
                        continue;
                    
                    int commaIndex = line.IndexOf(',');
                    if (commaIndex < 0)
                        continue;
                    
                    string key = line.Substring(0, commaIndex).Trim();
                    string value = line.Substring(commaIndex + 1).Trim();
                    
                    // 따옴표 제거
                    if (value.StartsWith("\"") && value.EndsWith("\""))
                    {
                        value = value.Substring(1, value.Length - 2);
                    }
                    
                    // \n을 실제 줄바꿈으로 변환
                    value = value.Replace("\\n", "\n");
                    
                    _localizationCache[key] = value;
                }
                
                _cacheLoaded = true;
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] LocalizationHelper: 로컬라이제이션 캐시 로드 완료 ({_currentLanguage}, {_localizationCache.Count}개 키)");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] LocalizationHelper: 로컬라이제이션 로드 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 모드 경로 찾기
        /// </summary>
        private static string GetModPath()
        {
            try
            {
                // 현재 어셈블리 위치에서 모드 경로 추론
                string assemblyPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(assemblyPath))
                    return null;
                
                // assemblyPath는 보통 .../Mods/GunMaster/bin/... 형태
                // assets/Locales는 .../Mods/GunMaster/assets/Locales 형태
                DirectoryInfo dir = new DirectoryInfo(assemblyPath);
                
                // bin 폴더를 찾아서 상위로 이동
                while (dir != null && dir.Name != "GunMaster")
                {
                    dir = dir.Parent;
                }
                
                if (dir != null && dir.Exists)
                {
                    return dir.FullName;
                }
                
                // 대안: 현재 디렉토리에서 찾기
                string currentDir = Directory.GetCurrentDirectory();
                string[] possiblePaths = {
                    Path.Combine(currentDir, "Mods", "GunMaster"),
                    Path.Combine(currentDir, "GunMaster"),
                    currentDir
                };
                
                foreach (string path in possiblePaths)
                {
                    string localesPath = Path.Combine(path, "assets", "Locales");
                    if (Directory.Exists(localesPath))
                    {
                        return path;
                    }
                }
                
                return null;
            }
            catch
            {
                return null;
            }
        }
        
        /// <summary>
        /// 로컬라이즈된 텍스트 가져오기
        /// </summary>
        /// <param name="key">로컬라이제이션 키</param>
        /// <param name="defaultValue">기본값 (키를 찾지 못할 경우)</param>
        /// <returns>로컬라이즈된 텍스트</returns>
        public static string GetText(string key, string defaultValue = null)
        {
            if (!_cacheLoaded)
            {
                LoadLocalizationCache();
            }
            
            if (_localizationCache.TryGetValue(key, out string value))
            {
                return value;
            }
            
            return defaultValue ?? key;
        }
        
        /// <summary>
        /// 캐시 무효화 (언어 변경 시 호출)
        /// </summary>
        public static void InvalidateCache()
        {
            _cacheLoaded = false;
            _localizationCache.Clear();
        }
    }
}

