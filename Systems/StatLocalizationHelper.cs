using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using SodaCraft.Localizations;
using ItemStatsSystem;

namespace GunMaster.Systems
{
    /// <summary>
    /// 게임의 LocalizationManager를 사용하여 스탯 이름을 가져오는 헬퍼 클래스
    /// </summary>
    public static class StatLocalizationHelper
    {
        private static Type _localizationManagerType = null;
        private static MethodInfo _getTextMethod = null;
        private static PropertyInfo _instanceProperty = null;
        private static bool _reflectionInitialized = false;
        
        // CSV 파일 캐시 (성능 개선)
        private static Dictionary<string, string> _csvCache = new Dictionary<string, string>();
        private static bool _csvCacheLoaded = false;
        private static string _currentLanguage = "Korean"; // 기본값
        
        // 스탯 해시 -> 로컬라이즈된 이름 매핑 (초기화 시 미리 로드)
        private static Dictionary<int, string> _statHashToLocalizedName = new Dictionary<int, string>();
        
        // Stat_* 키 -> 스탯 해시 매핑 (게임 로컬라이제이션에서 로드)
        private static Dictionary<string, int> _statKeyToHashMap = new Dictionary<string, int>();
        
        // Stat_* 키 -> 로컬라이즈된 이름 매핑 (게임 로컬라이제이션에서 로드)
        private static Dictionary<string, string> _statKeyToLocalizedName = new Dictionary<string, string>();
        
        // 로컬라이즈된 이름 -> 스탯 해시 매핑 (게임 로컬라이제이션에서 로드)
        private static Dictionary<string, int> _localizedStatNameToHashMap = new Dictionary<string, int>();

        /// <summary>
        /// 모드 초기화 시 호출: 현재 언어 설정에 따라 로컬라이제이션 로드
        /// </summary>
        public static void Initialize()
        {
            try
            {
                // 1. 게임의 현재 언어 감지
                _currentLanguage = DetectGameLanguage();
                
                // 2. LocalizationManager 리플렉션 초기화
                InitializeReflection();
                
                // 3. CSV 캐시 로드
                LoadCSVCache();
                
                // 4. 게임 로컬라이제이션에서 Stat_* 키 매핑 로드
                LoadGameLocalizationStatMapping();
                
                // 5. 주요 스탯들의 로컬라이즈된 이름 미리 로드
                PreloadStatLocalizations();
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] StatLocalizationHelper 초기화 완료: 언어={_currentLanguage}, 스탯 매핑={_statHashToLocalizedName.Count}개");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] StatLocalizationHelper 초기화 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 게임의 현재 언어 감지
        /// DuckBlessingCurse의 LocalizationHelper 방식을 벤치마킹합니다.
        /// SodaCraft.Localizations.LocalizationManager를 직접 사용합니다.
        /// </summary>
        private static string DetectGameLanguage()
        {
            try
            {
                // LocalizationManager.CurrentLanguage 직접 사용 (DuckBlessingCurse 방식)
                SystemLanguage currentLanguage = LocalizationManager.CurrentLanguage;
                string detectedLanguageCode = ConvertSystemLanguageToLanguageCode(currentLanguage);
                string detectedFileName = ConvertLanguageCodeToFileName(detectedLanguageCode);
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] DetectGameLanguage: LocalizationManager에서 감지 - {currentLanguage} -> {detectedFileName}");
#endif
                return detectedFileName;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] DetectGameLanguage: LocalizationManager 접근 실패: {ex.Message}, Application.systemLanguage 사용");
#endif
                
                // 폴백: Application.systemLanguage 사용 (시스템 언어이지 게임 언어가 아님)
                SystemLanguage systemLang = Application.systemLanguage;
                string languageCode = ConvertSystemLanguageToLanguageCode(systemLang);
                string langName = ConvertLanguageCodeToFileName(languageCode);
                
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] DetectGameLanguage: Application.systemLanguage 사용 (부정확할 수 있음) - {systemLang} -> {langName}");
#endif
                return langName;
            }
        }
        
        /// <summary>
        /// SystemLanguage를 언어 코드로 변환
        /// </summary>
        private static string ConvertSystemLanguageToLanguageCode(SystemLanguage systemLanguage)
        {
            return systemLanguage switch
            {
                SystemLanguage.Korean => "ko",
                SystemLanguage.English => "en",
                SystemLanguage.ChineseSimplified => "zh",
                SystemLanguage.ChineseTraditional => "zh-hant",
                SystemLanguage.Japanese => "ja",
                _ => "en" // 기본값: 영어
            };
        }
        
        /// <summary>
        /// 언어 코드를 파일명으로 변환
        /// </summary>
        private static string ConvertLanguageCodeToFileName(string langCode)
        {
            // 언어 코드를 파일명으로 변환
            return langCode.ToLower() switch
            {
                "ko" or "korean" => "Korean",
                "en" or "english" => "English",
                "zh" or "zh-cn" or "chinesesimplified" => "ChineseSimplified",
                "zh-hant" or "zh-tw" or "chinesetraditional" => "ChineseTraditional",
                "ja" or "japanese" => "Japanese",
                _ => "English" // 기본값: 영어
            };
        }
        
        /// <summary>
        /// 주요 스탯들의 로컬라이즈된 이름을 미리 로드
        /// 문서 기준: 강화 가능한 13개 스탯 모두 로드
        /// </summary>
        private static void PreloadStatLocalizations()
        {
            _statHashToLocalizedName.Clear();
            
            // _statKeyToHashMap에서 실제 해시 값을 사용하여 로컬라이즈된 이름 로드
            // GetHashCode()는 실행마다 다를 수 있으므로 실제 매핑된 해시 값을 사용
            if (_statKeyToHashMap != null && _statKeyToHashMap.Count > 0)
            {
                foreach (var kvp in _statKeyToHashMap)
                {
                    string statKey = kvp.Key;
                    int statHash = kvp.Value;
                    
                    // Stat_* 키에서 로컬라이즈된 이름 가져오기
                    if (_statKeyToLocalizedName.TryGetValue(statKey, out string mappedName))
                    {
                        _statHashToLocalizedName[statHash] = mappedName;
                        continue;
                    }
                    
                    // LocalizationManager에서 가져오기 시도
                    string localizedName = GetTextFromLocalizationManager(statKey);
                    
                    // 실패하면 CSV에서 가져오기
                    if (string.IsNullOrEmpty(localizedName) || localizedName == statKey)
                    {
                        localizedName = GetTextFromCSV(statKey);
                    }
                    
                    if (!string.IsNullOrEmpty(localizedName) && localizedName != statKey)
                    {
                        _statHashToLocalizedName[statHash] = localizedName;
                    }
                }
            }
            
            // 폴백: GetHashCode() 사용 (호환성 유지)
            var statNames = new[] 
            { 
                // 증가 스탯
                "Damage", "ShootSpeed", "Capacity", "BulletSpeed", "BulletDistance", "CritDamageFactor",
                "MoveSpeedMultiplier", "AdsWalkSpeedMultiplier", // 이동 관련 스탯
                // 감소 스탯
                "ReloadTime", "ADSTime", "ScatterFactor", "ScatterFactorADS", "RecoilScaleV", "RecoilScaleH", "SoundRange"
            };
            
            foreach (string statName in statNames)
            {
                int statHash = statName.GetHashCode();
                
                // 이미 로드된 경우 건너뛰기
                if (_statHashToLocalizedName.ContainsKey(statHash))
                    continue;
                
                string localizationKey = $"Stat_{statName}";
                
                // 게임 로컬라이제이션 매핑에서 가져오기
                if (_statKeyToLocalizedName.TryGetValue(localizationKey, out string mappedName))
                {
                    _statHashToLocalizedName[statHash] = mappedName;
                    continue;
                }
                
                // LocalizationManager에서 가져오기 시도
                string localizedName = GetTextFromLocalizationManager(localizationKey);
                
                // 실패하면 CSV에서 가져오기
                if (string.IsNullOrEmpty(localizedName) || localizedName == localizationKey)
                {
                    localizedName = GetTextFromCSV(localizationKey);
                }
                
                if (!string.IsNullOrEmpty(localizedName) && localizedName != localizationKey)
                {
                    _statHashToLocalizedName[statHash] = localizedName;
                }
            }
            
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] PreloadStatLocalizations: {_statHashToLocalizedName.Count}개 스탯 로드 완료");
#endif
        }
        
        /// <summary>
        /// 스탯 해시값을 스탯 이름 문자열로 변환
        /// </summary>
        private static string GetStatNameFromHash(int statHash)
        {
            // 주요 스탯 해시값 매핑
            var statHashMap = new Dictionary<int, string>
            {
                { "ADSTime".GetHashCode(), "ADSTime" },
                { "RecoilScaleV".GetHashCode(), "RecoilScaleV" },
                { "RecoilScaleH".GetHashCode(), "RecoilScaleH" },
                { "Damage".GetHashCode(), "Damage" },
                { "ReloadTime".GetHashCode(), "ReloadTime" },
                { "ScatterFactor".GetHashCode(), "ScatterFactor" },
                { "ScatterFactorADS".GetHashCode(), "ScatterFactorADS" },
                { "MoveSpeedMultiplier".GetHashCode(), "MoveSpeedMultiplier" },
                { "AdsWalkSpeedMultiplier".GetHashCode(), "AdsWalkSpeedMultiplier" },
                // 근접 무기 스탯
                { "AttackSpeed".GetHashCode(), "AttackSpeed" },
                { "AttackRange".GetHashCode(), "AttackRange" },
                { "CritRate".GetHashCode(), "CritRate" },
                { "CritDamageFactor".GetHashCode(), "CritDamageFactor" },
                { "ArmorPiercing".GetHashCode(), "ArmorPiercing" },
                { "BleedChance".GetHashCode(), "BleedChance" },
                { "StaminaCost".GetHashCode(), "StaminaCost" }
            };

            if (statHashMap.TryGetValue(statHash, out string statName))
            {
                return statName;
            }

            return null;
        }

        /// <summary>
        /// 게임의 LocalizationManager 리플렉션 초기화 (더 이상 사용하지 않음, 호환성 유지)
        /// </summary>
        private static void InitializeReflection()
        {
            // SodaCraft.Localizations 네임스페이스를 직접 사용하므로 리플렉션이 필요 없음
            _reflectionInitialized = true;
        }

        /// <summary>
        /// 게임의 LocalizationManager를 통해 로컬라이즈된 텍스트 가져오기
        /// DuckBlessingCurse의 LocalizationHelper 방식을 벤치마킹합니다.
        /// </summary>
        private static string GetTextFromLocalizationManager(string key)
        {
            try
            {
                // LocalizationDatabase를 통해 현재 언어의 LanguageSettings 가져오기
                SystemLanguage currentLanguage = LocalizationManager.CurrentLanguage;
                var languageSettings = LocalizationDatabase.Instance?.GetEntry(currentLanguage);
                
                if (languageSettings == null)
                {
                    return null;
                }
                
                // LanguageSettings에서 GetText 메서드 찾기
                var getTextMethod = languageSettings.GetType().GetMethod("GetText", 
                    BindingFlags.Public | BindingFlags.Instance);
                
                if (getTextMethod == null)
                {
                    // GetText가 없으면 TryGetValue 시도
                    getTextMethod = languageSettings.GetType().GetMethod("TryGetValue", 
                        BindingFlags.Public | BindingFlags.Instance);
                }
                
                if (getTextMethod != null)
                {
                    var parameters = getTextMethod.GetParameters();
                    if (parameters.Length == 1 && parameters[0].ParameterType == typeof(string))
                    {
                        // GetText(string key) 형태
                        var result = getTextMethod.Invoke(languageSettings, new object[] { key });
                        if (result != null)
                        {
                            string localizedText = result.ToString();
                            // CSV 이스케이프 처리 (\ 제거)
                            localizedText = localizedText.Replace("\\", "");
                            return localizedText;
                        }
                    }
                    else if (parameters.Length == 2)
                    {
                        // TryGetValue(string key, out string value) 형태
                        var outParam = new object[] { key, null };
                        var success = (bool)getTextMethod.Invoke(languageSettings, outParam);
                        if (success && outParam[1] != null)
                        {
                            string localizedText = outParam[1].ToString();
                            // CSV 이스케이프 처리 (\ 제거)
                            localizedText = localizedText.Replace("\\", "");
                            return localizedText;
                        }
                    }
                }
                
                // GetText가 실패하면 딕셔너리 필드에서 직접 가져오기 시도
                var dictionaryField = languageSettings.GetType().GetField("_dictionary", 
                    BindingFlags.NonPublic | BindingFlags.Instance);
                if (dictionaryField == null)
                {
                    dictionaryField = languageSettings.GetType().GetField("dictionary", 
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                }
                
                if (dictionaryField != null)
                {
                    var dictionary = dictionaryField.GetValue(languageSettings) as System.Collections.IDictionary;
                    if (dictionary != null && dictionary.Contains(key))
                    {
                        string localizedText = dictionary[key]?.ToString();
                        if (!string.IsNullOrEmpty(localizedText))
                        {
                            // CSV 이스케이프 처리 (\ 제거)
                            localizedText = localizedText.Replace("\\", "");
                            return localizedText;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] LocalizationManager.GetText 오류: {ex.Message}");
#endif
            }
            
            return null;
        }

        /// <summary>
        /// 스탯 해시값으로 로컬라이즈된 스탯 이름 가져오기
        /// 미리 로드된 캐시에서 가져오거나, 없으면 동적으로 로드
        /// 근접 무기인 경우 근접 무기 전용 스탯 로컬라이징 사용
        /// </summary>
        public static string? GetLocalizedStatName(int statHash, Item? item = null)
        {
            try
            {
                // 근접 무기인지 확인
                bool isMeleeWeapon = item != null && GunMaster.Helpers.GunHelper.IsMeleeWeapon(item);
                
                // 1. 미리 로드된 캐시에서 찾기
                if (_statHashToLocalizedName.TryGetValue(statHash, out string cachedName))
                {
                    // 근접 무기 스탯인 경우 근접 무기 전용 로컬라이징 확인
                    if (isMeleeWeapon)
                    {
                        string? meleeLocalizedName = GetMeleeWeaponStatLocalizedName(statHash);
                        if (!string.IsNullOrEmpty(meleeLocalizedName))
                            return meleeLocalizedName;
                    }
                    return cachedName;
                }
                
                // 2. 근접 무기인 경우 근접 무기 전용 스탯 로컬라이징 시도
                if (isMeleeWeapon)
                {
                    string? meleeLocalizedName = GetMeleeWeaponStatLocalizedName(statHash);
                    if (!string.IsNullOrEmpty(meleeLocalizedName))
                    {
                        // 캐시에 저장
                        _statHashToLocalizedName[statHash] = meleeLocalizedName;
                        return meleeLocalizedName;
                    }
                }
                
                // 3. 캐시에 없으면 동적으로 로드
                string statName = GetStatNameFromHash(statHash);
                if (string.IsNullOrEmpty(statName))
                    return null;

                // 로컬라이제이션 키: "Stat_" + 스탯 이름
                string localizationKey = $"Stat_{statName}";

                // LocalizationManager 사용 시도
                string localizedName = GetTextFromLocalizationManager(localizationKey);
                if (!string.IsNullOrEmpty(localizedName) && localizedName != localizationKey)
                {
                    // 캐시에 저장
                    _statHashToLocalizedName[statHash] = localizedName;
                    return localizedName;
                }

                // CSV에서 가져오기
                localizedName = GetTextFromCSV(localizationKey);
                if (!string.IsNullOrEmpty(localizedName))
                {
                    // 캐시에 저장
                    _statHashToLocalizedName[statHash] = localizedName;
                }
                
                return localizedName;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] GetLocalizedStatName 오류: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 근접 무기 전용 스탯 로컬라이즈된 이름 가져오기
        /// </summary>
        private static string? GetMeleeWeaponStatLocalizedName(int statHash)
        {
            try
            {
                // 근접 무기 전용 스탯 매핑
                var meleeStatMapping = new Dictionary<int, string>
                {
                    { "Damage".GetHashCode(), "Stat_Damage" },
                    { "AttackSpeed".GetHashCode(), "Stat_AttackSpeed" },
                    { "AttackRange".GetHashCode(), "Stat_AttackRange" },
                    { "CritRate".GetHashCode(), "Stat_CritRate" },
                    { "CritDamageFactor".GetHashCode(), "Stat_CritDamageFactor" },
                    { "StaminaCost".GetHashCode(), "Stat_StaminaCost" },
                    { "BleedChance".GetHashCode(), "Stat_BleedChance" },
                    { "ArmorPiercing".GetHashCode(), "Stat_ArmorPiercing" }
                };

                if (!meleeStatMapping.TryGetValue(statHash, out string? statKey))
                    return null;

                // LocalizationManager에서 가져오기 시도
                string localizedName = GetTextFromLocalizationManager(statKey);
                if (!string.IsNullOrEmpty(localizedName) && localizedName != statKey)
                {
                    return localizedName;
                }

                // CSV에서 가져오기
                localizedName = GetTextFromCSV(statKey);
                if (!string.IsNullOrEmpty(localizedName))
                {
                    return localizedName;
                }

                return null;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] GetMeleeWeaponStatLocalizedName 오류: {ex.Message}");
#endif
                return null;
            }
        }
        
        /// <summary>
        /// UI 텍스트가 특정 스탯의 로컬라이즈된 이름과 일치하는지 확인
        /// </summary>
        public static bool IsTextMatchingStat(int statHash, string uiText)
        {
            if (string.IsNullOrEmpty(uiText))
                return false;
                
            string localizedName = GetLocalizedStatName(statHash);
            if (string.IsNullOrEmpty(localizedName))
                return false;
            
            // UI 텍스트에서 공백, 콜론 등 제거 후 비교
            string cleanUIText = uiText.Trim().Replace(" ", "").Replace(":", "").Replace("：", "");
            string cleanLocalizedName = localizedName.Replace("\\ ", "").Replace("\\n", "").Trim();
            
            // 정확히 일치하거나 포함되어 있는지 확인
            return cleanUIText.Contains(cleanLocalizedName) || cleanLocalizedName.Contains(cleanUIText);
        }

        /// <summary>
        /// CSV 파일 로드 및 캐싱
        /// </summary>
        private static void LoadCSVCache()
        {
            if (_csvCacheLoaded)
                return;

            try
            {
                // 게임의 로컬라이제이션 파일 경로
                string dataPath = Application.dataPath;
                if (string.IsNullOrEmpty(dataPath))
                    return;

                // 현재 언어 사용 (Initialize에서 설정됨)
                string csvPath = Path.Combine(dataPath, "StreamingAssets", "Localization", $"{_currentLanguage}.csv");

                if (!File.Exists(csvPath))
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 로컬라이제이션 파일을 찾을 수 없습니다: {csvPath}");
#endif
                    return;
                }

                // CSV 파일 읽기
                string[] lines = File.ReadAllLines(csvPath);
                foreach (string line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                        continue;

                    // CSV 형식: Key,"Value",#Timestamp,Default 또는 Key,Value,#Timestamp,Default
                    int firstComma = line.IndexOf(',');
                    if (firstComma <= 0 || firstComma >= line.Length - 1)
                        continue;

                    string csvKey = line.Substring(0, firstComma).Trim();
                    
                    // 값 부분 추출 (첫 번째 쉼표 이후)
                    int valueStartIndex = firstComma + 1;
                    if (valueStartIndex >= line.Length)
                        continue;

                    string valuePart = line.Substring(valueStartIndex).Trim();
                    if (string.IsNullOrEmpty(valuePart))
                        continue;

                    string csvValue = valuePart;

                    // 쌍따옴표로 시작하는 경우
                    if (valuePart.StartsWith("\""))
                    {
                        // "\", 형태로 끝나는 경우 찾기
                        int endQuoteIndex = valuePart.IndexOf("\",", 1);
                        if (endQuoteIndex > 1 && endQuoteIndex < valuePart.Length)
                        {
                            // Substring(1, endQuoteIndex - 1) - 첫 번째 따옴표 제거, 마지막 따옴표 전까지
                            csvValue = valuePart.Substring(1, endQuoteIndex - 1);
                            csvValue = csvValue.Replace("\"\"", "\""); // 이스케이프 처리
                        }
                        else
                        {
                            // 단순히 따옴표로 끝나는 경우 (다음 쉼표가 없는 경우)
                            int lastQuoteIndex = valuePart.LastIndexOf("\"");
                            if (lastQuoteIndex > 0 && lastQuoteIndex < valuePart.Length)
                            {
                                csvValue = valuePart.Substring(1, lastQuoteIndex - 1);
                                csvValue = csvValue.Replace("\"\"", "\"");
                            }
                        }
                    }
                    else
                    {
                        // 쌍따옴표가 없는 경우 - 다음 쉼표까지 또는 끝까지
                        int nextComma = valuePart.IndexOf(',');
                        if (nextComma > 0 && nextComma < valuePart.Length)
                        {
                            csvValue = valuePart.Substring(0, nextComma).Trim();
                        }
                        else
                        {
                            csvValue = valuePart.Trim();
                        }
                    }

                    // \n을 실제 줄바꿈 문자로 변환
                    csvValue = csvValue.Replace("\\n", "\n");
                    
                    // 캐시에 저장
                    _csvCache[csvKey] = csvValue;
                }

                _csvCacheLoaded = true;
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] CSV 캐시 로드 완료: {_csvCache.Count}개 키 ({_currentLanguage})");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] CSV 파일 로드 오류: {ex.Message}");
            }
        }

        /// <summary>
        /// CSV 파일에서 직접 텍스트 읽기 (폴백 방법, 캐시 사용)
        /// </summary>
        private static string GetTextFromCSV(string key)
        {
            try
            {
                if (!_csvCacheLoaded)
                {
                    LoadCSVCache();
                }

                if (_csvCache.TryGetValue(key, out string value))
                {
                    return value;
                }

                return null;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] CSV 캐시 읽기 오류: {ex.Message}");
#endif
                return null;
            }
        }

        /// <summary>
        /// 게임의 StreamingAssets/Localization CSV 파일에서 Stat_* 키값들을 로드하여 스탯 해시로 매핑합니다.
        /// DuckBlessingCurse의 LocalizationManager.LoadGameLocalizationStatMapping 방식을 벤치마킹합니다.
        /// </summary>
        private static void LoadGameLocalizationStatMapping()
        {
            try
            {
                // 현재 언어 가져오기 (DetectGameLanguage로 이미 감지된 언어 사용)
                string fileName = _currentLanguage; // 이미 파일명 형식으로 변환됨
                
                // StreamingAssets/Localization 경로
                string streamingAssetsPath = Application.streamingAssetsPath;
                string csvPath = Path.Combine(streamingAssetsPath, "Localization", $"{fileName}.csv");
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] LoadGameLocalizationStatMapping: 언어={fileName}, CSV 경로={csvPath}");
#endif
                
                if (!File.Exists(csvPath))
                {
                    // 기본 매핑 생성
                    CreateDefaultStatMapping();
                    return;
                }
                
                // Stat_* 키값을 스탯 해시로 매핑하는 딕셔너리 초기화
                _statKeyToHashMap = new Dictionary<string, int>();
                _localizedStatNameToHashMap = new Dictionary<string, int>();
                _statKeyToLocalizedName = new Dictionary<string, string>();
                
                // Stat_* 키값과 스탯 해시 매핑 정의
                var statKeyMapping = new Dictionary<string, int>
                {
                    // 총기 스탯
                    { "Stat_Damage", "Damage".GetHashCode() },
                    { "Stat_CritDamageFactor", "CritDamageFactor".GetHashCode() },
                    { "Stat_CritRate", "CritRate".GetHashCode() },
                    { "Stat_ReloadTime", "ReloadTime".GetHashCode() },
                    { "Stat_BulletDistance", "BulletDistance".GetHashCode() },
                    { "Stat_BulletSpeed", "BulletSpeed".GetHashCode() },
                    { "Stat_ArmorPiercing", "ArmorPiercing".GetHashCode() },
                    { "Stat_MoveSpeedMultiplier", "MoveSpeedMultiplier".GetHashCode() },
                    { "Stat_AdsWalkSpeedMultiplier", "AdsWalkSpeedMultiplier".GetHashCode() },
                    { "Stat_ShootSpeed", "ShootSpeed".GetHashCode() },
                    { "Stat_Capacity", "Capacity".GetHashCode() },
                    { "Stat_SoundRange", "SoundRange".GetHashCode() },
                    { "Stat_ADSTime", "ADSTime".GetHashCode() },
                    { "Stat_ScatterFactor", "ScatterFactor".GetHashCode() },
                    { "Stat_ScatterFactorADS", "ScatterFactorADS".GetHashCode() },
                    { "Stat_RecoilScaleV", "RecoilScaleV".GetHashCode() },
                    { "Stat_RecoilScaleH", "RecoilScaleH".GetHashCode() },
                    // 근접 무기 스탯
                    { "Stat_AttackSpeed", "AttackSpeed".GetHashCode() },
                    { "Stat_AttackRange", "AttackRange".GetHashCode() },
                    { "Stat_StaminaCost", "StaminaCost".GetHashCode() },
                    { "Stat_BleedChance", "BleedChance".GetHashCode() }
                };
                
                // CSV 파일 읽기
                string[] lines = File.ReadAllLines(csvPath);
                
                foreach (string line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                        continue;
                    
                    // CSV 파싱 (DuckBlessingCurse 방식: 첫 번째 쉼표까지가 키, 나머지가 값)
                    int firstComma = line.IndexOf(',');
                    if (firstComma <= 0 || firstComma >= line.Length - 1)
                        continue;
                    
                    string csvKey = line.Substring(0, firstComma).Trim();
                    string valuePart = line.Substring(firstComma + 1).Trim();
                    string csvValue = valuePart;
                    
                    // 쌍따옴표 처리 (DuckBlessingCurse 방식)
                    if (valuePart.StartsWith("\""))
                    {
                        int endQuoteIndex = valuePart.IndexOf("\",", 1);
                        if (endQuoteIndex > 1)
                        {
                            csvValue = valuePart.Substring(1, endQuoteIndex - 1);
                            csvValue = csvValue.Replace("\"\"", "\"");
                        }
                        else
                        {
                            int lastQuoteIndex = valuePart.LastIndexOf("\"");
                            if (lastQuoteIndex > 0)
                            {
                                csvValue = valuePart.Substring(1, lastQuoteIndex - 1);
                                csvValue = csvValue.Replace("\"\"", "\"");
                            }
                        }
                    }
                    else
                    {
                        // 쌍따옴표가 없으면 다음 쉼표까지 또는 끝까지
                        int nextComma = valuePart.IndexOf(',');
                        if (nextComma > 0)
                        {
                            csvValue = valuePart.Substring(0, nextComma).Trim();
                        }
                    }
                    
                    // \n을 실제 줄바꿈 문자로 변환
                    csvValue = csvValue.Replace("\\n", "\n");
                    // \를 제거 (예: "보행\ 속도" -> "보행 속도")
                    csvValue = csvValue.Replace("\\", "");
                    
                    // Stat_* 키값인 경우 매핑
                    if (statKeyMapping.ContainsKey(csvKey))
                    {
                        int statHash = statKeyMapping[csvKey];
                        _statKeyToHashMap[csvKey] = statHash;
                        
                        // 로컬라이즈된 이름도 매핑
                        string normalizedName = csvValue.Trim();
                        if (!string.IsNullOrEmpty(normalizedName))
                        {
                            _statKeyToLocalizedName[csvKey] = normalizedName;
                            _localizedStatNameToHashMap[normalizedName] = statHash;
                            
                            // 공백 제거 버전도 추가
                            string noSpaceName = normalizedName.Replace(" ", "");
                            if (noSpaceName != normalizedName)
                            {
                                _localizedStatNameToHashMap[noSpaceName] = statHash;
                            }
                            
                            // 스탯 해시 -> 로컬라이즈된 이름 매핑도 저장
                            _statHashToLocalizedName[statHash] = normalizedName;
                            
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] LoadGameLocalizationStatMapping: '{csvKey}' -> '{normalizedName}' (statHash: {statHash})");
#endif
                        }
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] LoadGameLocalizationStatMapping: {_statKeyToHashMap.Count}개 Stat_* 키 매핑 로드 완료");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] LoadGameLocalizationStatMapping 오류: {ex.Message}");
#endif
                // 오류 발생 시 기본 매핑 생성
                CreateDefaultStatMapping();
            }
        }
        
        /// <summary>
        /// 기본 Stat_* 매핑을 생성합니다 (하드코딩된 매핑).
        /// </summary>
        private static void CreateDefaultStatMapping()
        {
            _statKeyToHashMap = new Dictionary<string, int>();
            _localizedStatNameToHashMap = new Dictionary<string, int>();
            _statKeyToLocalizedName = new Dictionary<string, string>();
            
            // 기본 매핑 (한국어)
            var defaultMappings = new Dictionary<string, (string key, int hash)>
            {
                { "대미지", ("Stat_Damage", "Damage".GetHashCode()) },
                { "치명타 대미지 배율", ("Stat_CritDamageFactor", "CritDamageFactor".GetHashCode()) },
                { "치명타율", ("Stat_CritRate", "CritRate".GetHashCode()) },
                { "재장전 시간", ("Stat_ReloadTime", "ReloadTime".GetHashCode()) },
                { "사거리", ("Stat_BulletDistance", "BulletDistance".GetHashCode()) },
                { "탄환 속도", ("Stat_BulletSpeed", "BulletSpeed".GetHashCode()) },
                { "방어구 관통 레벨", ("Stat_ArmorPiercing", "ArmorPiercing".GetHashCode()) },
                { "이동 속도 계수", ("Stat_MoveSpeedMultiplier", "MoveSpeedMultiplier".GetHashCode()) },
                { "이동 속도 배율", ("Stat_MoveSpeedMultiplier", "MoveSpeedMultiplier".GetHashCode()) },
                { "조준 이동 배율", ("Stat_AdsWalkSpeedMultiplier", "AdsWalkSpeedMultiplier".GetHashCode()) },
                { "조준 이동 계수", ("Stat_AdsWalkSpeedMultiplier", "AdsWalkSpeedMultiplier".GetHashCode()) },
                { "발사 속도", ("Stat_ShootSpeed", "ShootSpeed".GetHashCode()) },
                { "탄창 용량", ("Stat_Capacity", "Capacity".GetHashCode()) },
                { "소리 범위", ("Stat_SoundRange", "SoundRange".GetHashCode()) },
                { "조준 시간", ("Stat_ADSTime", "ADSTime".GetHashCode()) },
                { "지향사격 탄퍼짐", ("Stat_ScatterFactor", "ScatterFactor".GetHashCode()) },
                { "조준 탄퍼짐", ("Stat_ScatterFactorADS", "ScatterFactorADS".GetHashCode()) },
                { "수직 반동", ("Stat_RecoilScaleV", "RecoilScaleV".GetHashCode()) },
                { "수평 반동", ("Stat_RecoilScaleH", "RecoilScaleH".GetHashCode()) }
            };
            
            foreach (var mapping in defaultMappings)
            {
                _statKeyToHashMap[mapping.Value.key] = mapping.Value.hash;
                _localizedStatNameToHashMap[mapping.Key] = mapping.Value.hash;
                _statKeyToLocalizedName[mapping.Value.key] = mapping.Key;
                _statHashToLocalizedName[mapping.Value.hash] = mapping.Key;
            }
        }
        
        /// <summary>
        /// Stat_* 키값으로 스탯 해시를 가져옵니다.
        /// </summary>
        public static int? GetStatHashFromStatKey(string statKey)
        {
            if (_statKeyToHashMap == null || _statKeyToHashMap.Count == 0)
            {
                LoadGameLocalizationStatMapping();
            }
            
            if (_statKeyToHashMap != null && _statKeyToHashMap.TryGetValue(statKey, out int hash))
            {
                return hash;
            }
            
            return null;
        }
        
        /// <summary>
        /// 해시 코드로부터 Stat_* 키를 찾기 (역 매핑)
        /// </summary>
        public static string? GetStatKeyFromHash(int statHash)
        {
            if (_statKeyToHashMap == null || _statKeyToHashMap.Count == 0)
            {
                LoadGameLocalizationStatMapping();
            }
            
            if (_statKeyToHashMap != null)
            {
                foreach (var kvp in _statKeyToHashMap)
                {
                    if (kvp.Value == statHash)
                    {
                        return kvp.Key;
                    }
                }
            }
            
            return null;
        }
        
        /// <summary>
        /// Stat_* 키값으로 게임 로컬라이제이션에서 로컬라이즈된 스탯 이름을 가져옵니다.
        /// </summary>
        public static string? GetGameLocalizedText(string key)
        {
            if (key.StartsWith("Stat_"))
            {
                if (_statKeyToLocalizedName == null || _statKeyToLocalizedName.Count == 0)
                {
                    LoadGameLocalizationStatMapping();
                }
                
                if (_statKeyToLocalizedName != null && _statKeyToLocalizedName.TryGetValue(key, out string? localizedName))
                {
                    return localizedName;
                }
            }
            
            // LocalizationManager 또는 CSV에서 가져오기
            string? text = GetTextFromLocalizationManager(key);
            if (string.IsNullOrEmpty(text) || text == key)
            {
                text = GetTextFromCSV(key);
            }
            
            return text;
        }
        
        /// <summary>
        /// 리플렉션 및 CSV 캐시 초기화 (언어 변경 시)
        /// </summary>
        public static void ResetCache()
        {
            _reflectionInitialized = false;
            _csvCacheLoaded = false;
            _csvCache.Clear();
            _statHashToLocalizedName.Clear();
        }
    }
}

