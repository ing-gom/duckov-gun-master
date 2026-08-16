using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ItemStatsSystem;
using GunMaster.Systems;

namespace GunMaster.Helpers
{
    /// <summary>
    /// Item.variables에 WeaponProficiencyFullData를 여러 키로 나눠서 저장/로드하는 헬퍼 클래스
    /// 세이브 파일의 variables 필드에 데이터가 저장되어 게임 재시작 후에도 유지됩니다.
    /// </summary>
    public static class ItemVariablesHelper
    {
        /// <summary>
        /// variables에 저장할 키 이름 (GunMaster 모드 전용)
        /// </summary>
        public static readonly string PROFICIENCY_DATA_KEY = "GunMaster_ProficiencyData";
        
        // 여러 키로 나눠서 저장
        public static readonly string PROFICIENCY_LEVEL_KEY = "GunMaster_ProficiencyLevel"; // level, 경험치
        public static readonly string PROFICIENCY_STATPOINTS_KEY = "GunMaster_ProficiencyStatPoints"; // 잔여스텟포인트
        public static readonly string PROFICIENCY_FREEPOINTSUSED_KEY = "GunMaster_ProficiencyFreePointsUsed"; // 사용한 자유 포인트
        public static readonly string PROFICIENCY_RANDOMBOOSTS_KEY = "GunMaster_ProficiencyRandomBoosts"; // 랜덤으로 얻은 스텟 강화
        public static readonly string PROFICIENCY_INVESTEDBOOSTS_KEY = "GunMaster_ProficiencyInvestedBoosts"; // 포인트로 강화한 스텟
        public static readonly string PROFICIENCY_ORIGINALSTATS_KEY = "GunMaster_ProficiencyOriginalStats"; // 원본 스텟 값
        public static readonly string PROFICIENCY_UNIQUEID_KEY = "GunMaster_ProficiencyUniqueId"; // 복원을 위한 유니크 ID
        public static readonly string PROFICIENCY_MILESTONE_STATS_KEY = "GunMaster_ProficiencyMilestoneStats"; // 마일스톤 통계 (kills, headshots, meleeAttacks, damage)
        public static readonly string PROFICIENCY_ALLOCATION_MODE_KEY = "GunMaster_ProficiencyAllocationMode"; // 개별 무기별 분배 모드 설정
        
        /// <summary>
        /// 레벨 데이터 구조 (간단한 구조)
        /// </summary>
        [Serializable]
        public class LevelData
        {
            public int proficiencyCount;
            public int currentXP;
            public float proficiency;
            public int maxProficiencyCount;
            public ProficiencyStage currentStage;
            public double lastLocationUpdateTime;
            public int autoStatAllocationMode = -1; // 개별 무기별 분배 모드 설정 (-1 = 글로벌, 0 = 수동, 1 = 자동)
        }
        
        /// <summary>
        /// Item.variables에서 WeaponProficiencyFullData를 로드합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <returns>로드된 데이터, 없으면 null</returns>
        public static WeaponProficiencyFullData? LoadProficiencyData(Item item)
        {
            if (item == null)
                return null;
            
            try
            {
                // 1. 레벨 데이터 로드
                string levelDataJson = item.GetString(PROFICIENCY_LEVEL_KEY, null);
                LevelData levelData = null;
                if (!string.IsNullOrEmpty(levelDataJson))
                {
                    levelData = JsonUtility.FromJson<LevelData>(levelDataJson);
                }
                
                // 2. 잔여 스텟 포인트 로드
                int statPoints = item.GetInt(PROFICIENCY_STATPOINTS_KEY, 0);
                
                // 2-1. 사용한 자유 포인트 로드
                int freePointsUsed = item.GetInt(PROFICIENCY_FREEPOINTSUSED_KEY, 0);
                
                // 3. 랜덤 강화 스텟 로드
                string randomBoostsJson = item.GetString(PROFICIENCY_RANDOMBOOSTS_KEY, null);
                Dictionary<int, float> randomBoosts = new Dictionary<int, float>();
                if (!string.IsNullOrEmpty(randomBoostsJson) && randomBoostsJson != "{}")
                {
                    try
                    {
                        // Unity JsonUtility로 먼저 시도
                        var randomBoostsList = JsonUtility.FromJson<StatBoostsList>(randomBoostsJson);
                        if (randomBoostsList != null && randomBoostsList.entries != null && randomBoostsList.entries.Count > 0)
                        {
                            foreach (var entry in randomBoostsList.entries)
                            {
                                if (entry != null)
                                    randomBoosts[entry.statHash] = entry.value;
                            }
                        }
                        
                        // JsonUtility 파싱이 실패했으면 수동 파싱 시도
                        if (randomBoosts.Count == 0 && randomBoostsJson.Contains("\"entries\""))
                        {
                            ParseJsonEntries(randomBoostsJson, randomBoosts);
                        }
#if DEBUG
                        if (randomBoosts.Count > 0)
                        {
                            // UnityEngine.Debug.Log($"[GunMaster] LoadProficiencyData: randomBoosts 로드 성공 - itemId={item.TypeID}, 개수={randomBoosts.Count}");
                        }
                        else if (!string.IsNullOrEmpty(randomBoostsJson) && randomBoostsJson != "{}")
                        {
                            UnityEngine.Debug.LogWarning($"[GunMaster] LoadProficiencyData: randomBoosts 파싱 실패 - itemId={item.TypeID}, JSON 길이={randomBoostsJson.Length}, JSON 시작={randomBoostsJson.Substring(0, Math.Min(100, randomBoostsJson.Length))}");
                        }
#endif
                    }
                    catch (Exception ex)
                    {
#if DEBUG
                        UnityEngine.Debug.LogError($"[GunMaster] LoadProficiencyData: randomBoosts 파싱 오류 - itemId={item.TypeID}, 오류={ex.Message}");
#endif
                    }
                }
                
                // 4. 포인트로 강화한 스텟 로드
                string investedBoostsJson = item.GetString(PROFICIENCY_INVESTEDBOOSTS_KEY, null);
                Dictionary<int, float> investedBoosts = new Dictionary<int, float>();
                if (!string.IsNullOrEmpty(investedBoostsJson) && investedBoostsJson != "{}")
                {
                    try
                    {
                        // Unity JsonUtility로 먼저 시도
                        var investedBoostsList = JsonUtility.FromJson<StatBoostsList>(investedBoostsJson);
                        if (investedBoostsList != null && investedBoostsList.entries != null && investedBoostsList.entries.Count > 0)
                        {
                            foreach (var entry in investedBoostsList.entries)
                            {
                                if (entry != null)
                                    investedBoosts[entry.statHash] = entry.value;
                            }
                        }
                        
                        // JsonUtility 파싱이 실패했으면 수동 파싱 시도
                        if (investedBoosts.Count == 0 && investedBoostsJson.Contains("\"entries\""))
                        {
                            ParseJsonEntries(investedBoostsJson, investedBoosts);
                        }
                    }
                    catch (Exception ex)
                    {
                        // JSON 파싱 오류 (조용히 처리)
                    }
                }
                
                // 5. 원본 스텟 값 로드
                string originalStatsJson = item.GetString(PROFICIENCY_ORIGINALSTATS_KEY, null);
                Dictionary<int, float> originalStats = new Dictionary<int, float>();
                if (!string.IsNullOrEmpty(originalStatsJson) && originalStatsJson != "{}")
                {
                    try
                    {
                        // Unity JsonUtility로 먼저 시도
                        var originalStatsList = JsonUtility.FromJson<StatBoostsList>(originalStatsJson);
                        if (originalStatsList != null && originalStatsList.entries != null && originalStatsList.entries.Count > 0)
                        {
                            foreach (var entry in originalStatsList.entries)
                            {
                                if (entry != null)
                                    originalStats[entry.statHash] = entry.value;
                            }
                        }
                        
                        // JsonUtility 파싱이 실패했으면 수동 파싱 시도
                        if (originalStats.Count == 0 && originalStatsJson.Contains("\"entries\""))
                        {
                            ParseJsonEntries(originalStatsJson, originalStats);
                        }
                    }
                    catch (Exception ex)
                    {
                        // JSON 파싱 오류 (조용히 처리)
                    }
                }
                
                // 6. 투자된 포인트 수 로드 (포인트로 강화한 스텟의 투자 횟수)
                string investedPointsJson = item.GetString("GunMaster_ProficiencyInvestedPoints", null);
                Dictionary<int, int> investedStatPoints = new Dictionary<int, int>();
                if (!string.IsNullOrEmpty(investedPointsJson) && investedPointsJson != "{}")
                {
                    try
                    {
                        // Unity JsonUtility로 먼저 시도
                        var investedPointsList = JsonUtility.FromJson<StatPointsList>(investedPointsJson);
                        if (investedPointsList != null && investedPointsList.entries != null && investedPointsList.entries.Count > 0)
                        {
                            foreach (var entry in investedPointsList.entries)
                            {
                                if (entry != null)
                                    investedStatPoints[entry.statHash] = entry.investedPoints;
                            }
                        }
                        
                        // JsonUtility 파싱이 실패했으면 수동 파싱 시도
                        if (investedStatPoints.Count == 0 && investedPointsJson.Contains("\"entries\""))
                        {
                            ParseJsonEntriesForPoints(investedPointsJson, investedStatPoints);
                        }
                    }
                    catch (Exception ex)
                    {
                        // JSON 파싱 오류 (조용히 처리)
                    }
                }
                
                // 7. 유니크 ID 로드 (복원을 위한 매칭에 사용)
                string? uniqueId = GetUniqueId(item);
                
                // 8. 분배 모드 별도 로드 (레벨 데이터가 없어도 로드 가능)
                int allocationMode = item.GetInt(PROFICIENCY_ALLOCATION_MODE_KEY, -1);
                // 레벨 데이터에 있는 값이 있으면 우선 사용 (하위 호환성)
                if (levelData != null && levelData.autoStatAllocationMode != -1)
                {
                    allocationMode = levelData.autoStatAllocationMode;
                }
                
                // 데이터가 하나도 없으면 null 반환 (단, allocationMode는 별도로 체크)
                if (levelData == null && statPoints == 0 && randomBoosts.Count == 0 && 
                    investedBoosts.Count == 0 && originalStats.Count == 0 && investedStatPoints.Count == 0 && 
                    string.IsNullOrEmpty(uniqueId) && allocationMode == -1)
                {
                    return null;
                }
                
                // WeaponProficiencyFullData 생성
                var data = new WeaponProficiencyFullData
                {
                    itemId = item.TypeID,
                    uniqueId = uniqueId ?? $"{item.TypeID}_{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item)}",
                    proficiencyCount = levelData?.proficiencyCount ?? 0,
                    currentXP = levelData?.currentXP ?? 0,
                    proficiency = levelData?.proficiency ?? 0f,
                    maxProficiencyCount = levelData?.maxProficiencyCount ?? 100,
                    currentStage = levelData?.currentStage ?? ProficiencyStage.None,
                    lastLocationUpdateTime = levelData?.lastLocationUpdateTime ?? 0.0,
                    statPoints = statPoints,
                    freePointsUsed = freePointsUsed,
                    autoStatAllocationMode = allocationMode
                };
                
                // 랜덤 강화와 포인트 강화를 합쳐서 statBoosts에 저장
                data.statBoosts = new Dictionary<int, float>();
                data.randomBoosts = randomBoosts;
                data.investedBoosts = investedBoosts;
                
                foreach (var kvp in randomBoosts)
                {
                    data.statBoosts[kvp.Key] = kvp.Value;
                }
                foreach (var kvp in investedBoosts)
                {
                    if (data.statBoosts.ContainsKey(kvp.Key))
                        data.statBoosts[kvp.Key] += kvp.Value;
                    else
                        data.statBoosts[kvp.Key] = kvp.Value;
                }
                
                data.originalStats = originalStats;
                data.investedStatPoints = investedStatPoints;
                
                return data;
            }
            catch (Exception ex)
            {
                // 데이터 로드 실패 (조용히 처리)
            }
            
            return null;
        }
        
        /// <summary>
        /// Item.variables에 WeaponProficiencyFullData를 여러 키로 나눠서 저장합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <param name="data">저장할 데이터</param>
        /// <param name="randomBoosts">랜덤으로 얻은 스텟 강화 (null이면 data에서 추출)</param>
        /// <param name="investedBoosts">포인트로 강화한 스텟 (null이면 data에서 추출)</param>
        public static void SaveProficiencyData(Item item, WeaponProficiencyFullData data, 
            Dictionary<int, float> randomBoosts = null, Dictionary<int, float> investedBoosts = null)
        {
            if (item == null || data == null)
                return;
            
            // 강화되지 않았다면 저장할 필요 없음 (경험치 또는 레벨이 존재할 때만 저장)
            bool hasExperience = data.currentXP > 0;
            bool hasLevel = data.proficiencyCount > 0;
            bool hasStatPoints = data.statPoints > 0;
            bool hasStatBoosts = (data.statBoosts != null && data.statBoosts.Count > 0) ||
                                (data.randomBoosts != null && data.randomBoosts.Count > 0) ||
                                (data.investedBoosts != null && data.investedBoosts.Count > 0);
            bool hasInvestedStatPoints = (data.investedStatPoints != null && data.investedStatPoints.Count > 0);
            bool hasOriginalStats = (data.originalStats != null && data.originalStats.Count > 0);
            bool hasAllocationMode = data.autoStatAllocationMode != -1; // -1이 아니면 사용자가 설정한 것
            
            // 진행 데이터가 전혀 없으면 저장하지 않음 (단, allocationMode는 별도로 저장)
            if (!hasExperience && !hasLevel && !hasStatPoints && !hasStatBoosts && !hasInvestedStatPoints && !hasOriginalStats && !hasAllocationMode)
            {
                return;
            }
            
            try
            {
                // 1. 레벨 데이터 저장 (레벨 데이터가 있을 때만)
                if (hasLevel || hasExperience)
                {
                    var levelData = new LevelData
                    {
                        proficiencyCount = data.proficiencyCount,
                        currentXP = data.currentXP,
                        proficiency = data.proficiency,
                        maxProficiencyCount = data.maxProficiencyCount,
                        currentStage = data.currentStage,
                        lastLocationUpdateTime = data.lastLocationUpdateTime,
                        autoStatAllocationMode = data.autoStatAllocationMode
                    };
                    string levelDataJson = JsonUtility.ToJson(levelData);
                    SaveStringToItem(item, PROFICIENCY_LEVEL_KEY, levelDataJson);
                }
                
                // 1-1. 분배 모드 별도 저장 (레벨 데이터가 없어도 저장 가능하도록)
                if (hasAllocationMode)
                {
                    item.SetInt(PROFICIENCY_ALLOCATION_MODE_KEY, data.autoStatAllocationMode);
                }
                
                // 2. 잔여 스텟 포인트 저장
                item.SetInt(PROFICIENCY_STATPOINTS_KEY, data.statPoints);
                
                // 2-1. 사용한 자유 포인트 저장
                item.SetInt(PROFICIENCY_FREEPOINTSUSED_KEY, data.freePointsUsed);
                
                // 3. 랜덤 강화 스텟 저장
                if (randomBoosts == null)
                {
                    // data.randomBoosts를 직접 사용 (가장 정확)
                    if (data.randomBoosts != null && data.randomBoosts.Count > 0)
                    {
                        randomBoosts = new Dictionary<int, float>(data.randomBoosts);
                    }
                    else
                    {
                        // data.randomBoosts가 없으면 data.statBoosts에서 investedBoosts를 빼서 계산
                        randomBoosts = new Dictionary<int, float>();
                        if (data.statBoosts != null && data.statBoosts.Count > 0)
                        {
                            Dictionary<int, float> extractedInvestedBoosts = new Dictionary<int, float>();
                            if (data.investedBoosts != null && data.investedBoosts.Count > 0)
                            {
                                extractedInvestedBoosts = new Dictionary<int, float>(data.investedBoosts);
                            }
                            
                            
                            foreach (var kvp in data.statBoosts)
                            {
                                int statHash = kvp.Key;
                                float totalBoost = kvp.Value;
                                float investedBoost = extractedInvestedBoosts.ContainsKey(statHash) ? extractedInvestedBoosts[statHash] : 0f;
                                float randomBoost = totalBoost - investedBoost;
                                if (randomBoost > 0f || randomBoost < 0f) // 0이 아닌 경우만 저장
                                {
                                    randomBoosts[statHash] = randomBoost;
                                }
                            }
                        }
                        else
                        {
                        }
                    }
                }
                else
                {
                }
                SaveStatBoostsToItem(item, PROFICIENCY_RANDOMBOOSTS_KEY, randomBoosts);
                
                // 4. 포인트로 강화한 스텟 저장
                if (investedBoosts == null)
                {
                    // data.investedBoosts를 직접 사용 (가장 정확)
                    if (data.investedBoosts != null && data.investedBoosts.Count > 0)
                    {
                        investedBoosts = new Dictionary<int, float>(data.investedBoosts);
                    }
                    else
                    {
                        // data.investedBoosts가 없으면 data.statBoosts에서 randomBoosts를 빼서 계산
                        investedBoosts = new Dictionary<int, float>();
                        if (data.statBoosts != null && data.investedStatPoints != null && data.investedStatPoints.Count > 0)
                        {
                            // randomBoosts 추출 (이미 위에서 추출됨)
                            Dictionary<int, float> extractedRandomBoosts = randomBoosts ?? new Dictionary<int, float>();
                            
                            
                            foreach (var kvp in data.investedStatPoints)
                            {
                                int statHash = kvp.Key;
                                if (data.statBoosts.ContainsKey(statHash))
                                {
                                    // statBoosts에서 randomBoosts를 빼서 investedBoosts 계산
                                    float totalBoost = data.statBoosts[statHash];
                                    float randomBoost = extractedRandomBoosts.ContainsKey(statHash) ? extractedRandomBoosts[statHash] : 0f;
                                    float investedBoost = totalBoost - randomBoost;
                                    if (investedBoost > 0f || investedBoost < 0f) // 0이 아닌 경우만 저장
                                    {
                                        investedBoosts[statHash] = investedBoost;
                                    }
                                }
                            }
                        }
                        else
                        {
                        }
                    }
                }
                else
                {
                }
                SaveStatBoostsToItem(item, PROFICIENCY_INVESTEDBOOSTS_KEY, investedBoosts);
                
                // 5. 원본 스텟 값 저장
                SaveStatBoostsToItem(item, PROFICIENCY_ORIGINALSTATS_KEY, data.originalStats);
                
                // 6. 투자된 포인트 수 저장
                SaveStatPointsToItem(item, "GunMaster_ProficiencyInvestedPoints", data.investedStatPoints);
                
                // 7. 유니크 ID 저장 (없으면 생성하지 않음 - 강화 시 생성)
                if (!string.IsNullOrEmpty(data.uniqueId))
                {
                    SetUniqueId(item, data.uniqueId);
                }
                
            }
            catch (Exception ex)
            {
                // 데이터 저장 실패 (조용히 처리)
            }
        }
        
        /// <summary>
        /// 스텟 강화를 Item.variables에 저장
        /// </summary>
        private static void SaveStatBoostsToItem(Item item, string key, Dictionary<int, float> statBoosts)
        {
            if (statBoosts == null || statBoosts.Count == 0)
            {
                // 빈 데이터는 빈 문자열로 저장
                SaveStringToItem(item, key, "");
                return;
            }
            
            // Unity JsonUtility는 List를 직접 직렬화할 수 없으므로 수동으로 JSON 생성
            var entriesList = statBoosts.Select(kvp => new StatBoostEntry(kvp.Key, kvp.Value)).ToList();
            
            // 수동 JSON 생성
            var jsonParts = new System.Text.StringBuilder();
            jsonParts.Append("{\"entries\":[");
            
            for (int i = 0; i < entriesList.Count; i++)
            {
                var entry = entriesList[i];
                jsonParts.Append($"{{\"statHash\":{entry.statHash},\"value\":{entry.value.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}");
                if (i < entriesList.Count - 1)
                {
                    jsonParts.Append(",");
                }
            }
            
            jsonParts.Append("]}");
            string json = jsonParts.ToString();
            
            SaveStringToItem(item, key, json);
        }
        
        /// <summary>
        /// 투자된 포인트 수를 Item.variables에 저장
        /// </summary>
        private static void SaveStatPointsToItem(Item item, string key, Dictionary<int, int> investedStatPoints)
        {
            if (investedStatPoints == null || investedStatPoints.Count == 0)
            {
                // 빈 데이터는 빈 문자열로 저장
                SaveStringToItem(item, key, "");
                return;
            }
            
            // Unity JsonUtility는 List를 직접 직렬화할 수 없으므로 수동으로 JSON 생성
            var entriesList = investedStatPoints.Select(kvp => new StatPointEntry(kvp.Key, kvp.Value)).ToList();
            
            // 수동 JSON 생성
            var jsonParts = new System.Text.StringBuilder();
            jsonParts.Append("{\"entries\":[");
            
            for (int i = 0; i < entriesList.Count; i++)
            {
                var entry = entriesList[i];
                jsonParts.Append($"{{\"statHash\":{entry.statHash},\"investedPoints\":{entry.investedPoints}}}");
                if (i < entriesList.Count - 1)
                {
                    jsonParts.Append(",");
                }
            }
            
            jsonParts.Append("]}");
            string json = jsonParts.ToString();
            
            SaveStringToItem(item, key, json);
        }
        
        /// <summary>
        /// 문자열을 Item.variables에 저장 (데이터 엔트리 생성 보장)
        /// </summary>
        private static void SaveStringToItem(Item item, string key, string value)
        {
            try
            {
                // SetString은 기존 데이터만 업데이트하므로, 먼저 데이터가 있는지 확인
                string existingData = item.GetString(key, null);
                
                if (existingData == null)
                {
                    // 데이터가 없으면 먼저 빈 문자열로 초기화 (데이터 엔트리 생성)
                    try
                    {
                        item.SetString(key, "");
                        // 초기화 후 즉시 다시 읽어서 엔트리가 생성되었는지 확인
                        string checkData = item.GetString(key, null);
                        if (checkData == null)
                        {
                            return;
                        }
                    }
                    catch
                    {
                        return;
                    }
                }
                
                // 이제 데이터가 있으므로 SetString으로 업데이트
                item.SetString(key, value);
            }
            catch (Exception ex)
            {
                // SaveStringToItem 오류 (조용히 처리)
            }
        }
        
        /// <summary>
        /// GunMaster 모드에서 사용하는 Item.variables 키의 값만 가져옵니다 (백업용)
        /// </summary>
        public static Dictionary<string, string> GetGunMasterItemVariables(Item item)
        {
            var result = new Dictionary<string, string>();
            if (item == null)
                return result;
            
            try
            {
                // GunMaster 모드에서 사용하는 키들만 가져오기
                string[] gunMasterKeys = {
                    PROFICIENCY_LEVEL_KEY,
                    PROFICIENCY_STATPOINTS_KEY,
                    PROFICIENCY_RANDOMBOOSTS_KEY,
                    PROFICIENCY_INVESTEDBOOSTS_KEY,
                    PROFICIENCY_ORIGINALSTATS_KEY,
                    PROFICIENCY_UNIQUEID_KEY,
                    "GunMaster_ProficiencyInvestedPoints"
                };
                
                foreach (string key in gunMasterKeys)
                {
                    // PROFICIENCY_STATPOINTS_KEY는 정수 타입
                    if (key == PROFICIENCY_STATPOINTS_KEY)
                    {
                        int intValue = item.GetInt(key, int.MinValue);
                        if (intValue != int.MinValue)
                        {
                            result[key] = intValue.ToString();
                        }
                    }
                    else
                    {
                        // 나머지 키들은 문자열 타입
                        string stringValue = item.GetString(key, null);
                        if (!string.IsNullOrEmpty(stringValue))
                        {
                            result[key] = stringValue;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // 데이터 가져오기 실패 (조용히 처리)
            }
            
            return result;
        }
        
        /// <summary>
        /// GunMaster 모드에서 사용하는 Item.variables 키의 값만 복원합니다 (복원용)
        /// </summary>
        public static void RestoreGunMasterItemVariables(Item item, Dictionary<string, string> variables)
        {
            if (item == null || variables == null)
                return;
            
            try
            {
                foreach (var kvp in variables)
                {
                    if (string.IsNullOrEmpty(kvp.Key) || string.IsNullOrEmpty(kvp.Value))
                        continue;
                    
                    // PROFICIENCY_STATPOINTS_KEY는 정수 타입
                    if (kvp.Key == PROFICIENCY_STATPOINTS_KEY)
                    {
                        if (int.TryParse(kvp.Value, out int intValue))
                        {
                            item.SetInt(kvp.Key, intValue);
                        }
                    }
                    else
                    {
                        // 나머지 키들은 문자열 타입
                        item.SetString(kvp.Key, kvp.Value);
                    }
                }
            }
            catch (Exception ex)
            {
                // 데이터 복원 실패 (조용히 처리)
            }
        }
        
        /// <summary>
        /// JSON 문자열에서 entries 배열을 수동으로 파싱하여 Dictionary에 추가
        /// </summary>
        private static void ParseJsonEntries(string json, Dictionary<int, float> result)
        {
            try
            {
                int entriesStart = json.IndexOf("\"entries\":[");
                if (entriesStart < 0) return;
                
                entriesStart += "\"entries\":[".Length;
                int entriesEnd = json.LastIndexOf("]");
                if (entriesEnd <= entriesStart) return;
                
                string entriesContent = json.Substring(entriesStart, entriesEnd - entriesStart);
                if (string.IsNullOrEmpty(entriesContent)) return;
                
                // 각 entry 파싱: {"statHash":...,"value":...}
                // 정규식 대신 간단한 문자열 파싱 사용
                int pos = 0;
                while (pos < entriesContent.Length)
                {
                    // 다음 entry 찾기: {로 시작
                    int entryStart = entriesContent.IndexOf('{', pos);
                    if (entryStart < 0) break;
                    
                    // 다음 } 찾기 (중첩된 객체는 없으므로 첫 번째 }가 entry의 끝)
                    int entryEnd = entriesContent.IndexOf('}', entryStart);
                    if (entryEnd < 0) break;
                    
                    string entryStr = entriesContent.Substring(entryStart + 1, entryEnd - entryStart - 1);
                    
                    // "statHash":value,"value":value 형식 파싱
                    int statHashStart = entryStr.IndexOf("\"statHash\":");
                    int valueStart = entryStr.IndexOf("\"value\":");
                    if (statHashStart >= 0 && valueStart > statHashStart)
                    {
                        statHashStart += "\"statHash\":".Length;
                        string statHashStr = entryStr.Substring(statHashStart, valueStart - statHashStart).Trim().TrimEnd(',');
                        valueStart += "\"value\":".Length;
                        string valueStr = entryStr.Substring(valueStart).Trim();
                        
                        if (int.TryParse(statHashStr, out int statHash) && 
                            float.TryParse(valueStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value))
                        {
                            result[statHash] = value;
                        }
                    }
                    
                    pos = entryEnd + 1;
                }
            }
            catch (Exception ex)
            {
                // JSON 파싱 오류 (조용히 처리)
            }
        }
        
        /// <summary>
        /// JSON 문자열에서 entries 배열을 수동으로 파싱하여 Dictionary<int, int>에 추가 (investedPoints용)
        /// </summary>
        private static void ParseJsonEntriesForPoints(string json, Dictionary<int, int> result)
        {
            try
            {
                int entriesStart = json.IndexOf("\"entries\":[");
                if (entriesStart < 0) return;
                
                entriesStart += "\"entries\":[".Length;
                int entriesEnd = json.LastIndexOf("]");
                if (entriesEnd <= entriesStart) return;
                
                string entriesContent = json.Substring(entriesStart, entriesEnd - entriesStart);
                if (string.IsNullOrEmpty(entriesContent)) return;
                
                // 각 entry 파싱: {"statHash":...,"investedPoints":...}
                int pos = 0;
                while (pos < entriesContent.Length)
                {
                    // 다음 entry 찾기: {로 시작
                    int entryStart = entriesContent.IndexOf('{', pos);
                    if (entryStart < 0) break;
                    
                    // 다음 } 찾기 (중첩된 객체는 없으므로 첫 번째 }가 entry의 끝)
                    int entryEnd = entriesContent.IndexOf('}', entryStart);
                    if (entryEnd < 0) break;
                    
                    string entryStr = entriesContent.Substring(entryStart + 1, entryEnd - entryStart - 1);
                    
                    // "statHash":value,"investedPoints":value 형식 파싱
                    int statHashStart = entryStr.IndexOf("\"statHash\":");
                    int pointsStart = entryStr.IndexOf("\"investedPoints\":");
                    if (statHashStart >= 0 && pointsStart > statHashStart)
                    {
                        statHashStart += "\"statHash\":".Length;
                        string statHashStr = entryStr.Substring(statHashStart, pointsStart - statHashStart).Trim().TrimEnd(',');
                        pointsStart += "\"investedPoints\":".Length;
                        string pointsStr = entryStr.Substring(pointsStart).Trim();
                        
                        if (int.TryParse(statHashStr, out int statHash) && 
                            int.TryParse(pointsStr, out int points))
                        {
                            result[statHash] = points;
                        }
                    }
                    
                    pos = entryEnd + 1;
                }
            }
            catch (Exception ex)
            {
                // JSON 파싱 오류 (조용히 처리)
            }
        }
        
        /// <summary>
        /// Item.variables에서 데이터를 삭제합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        public static void RemoveProficiencyData(Item item)
        {
            if (item == null)
                return;
            
            try
            {
                // 모든 키 삭제
                item.SetString(PROFICIENCY_LEVEL_KEY, "");
                item.SetInt(PROFICIENCY_STATPOINTS_KEY, 0);
                item.SetString(PROFICIENCY_RANDOMBOOSTS_KEY, "");
                item.SetString(PROFICIENCY_INVESTEDBOOSTS_KEY, "");
                item.SetString(PROFICIENCY_ORIGINALSTATS_KEY, "");
                item.SetString("GunMaster_ProficiencyInvestedPoints", "");
                item.SetString(PROFICIENCY_UNIQUEID_KEY, "");
            }
            catch (Exception ex)
            {
                // 데이터 삭제 실패 (조용히 처리)
            }
        }
        
        /// <summary>
        /// Item.variables에 데이터가 있는지 확인합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <returns>데이터가 있으면 true</returns>
        public static bool HasProficiencyData(Item item)
        {
            if (item == null)
                return false;
            
            try
            {
                // 하나라도 데이터가 있으면 true
                string levelData = item.GetString(PROFICIENCY_LEVEL_KEY, null);
                int statPoints = item.GetInt(PROFICIENCY_STATPOINTS_KEY, 0);
                string randomBoosts = item.GetString(PROFICIENCY_RANDOMBOOSTS_KEY, null);
                string investedBoosts = item.GetString(PROFICIENCY_INVESTEDBOOSTS_KEY, null);
                string originalStats = item.GetString(PROFICIENCY_ORIGINALSTATS_KEY, null);
                
                return !string.IsNullOrEmpty(levelData) || statPoints > 0 || 
                       !string.IsNullOrEmpty(randomBoosts) || !string.IsNullOrEmpty(investedBoosts) || 
                       !string.IsNullOrEmpty(originalStats);
            }
            catch
            {
                return false;
            }
        }
        
        /// <summary>
        /// 마일스톤 통계 데이터 구조
        /// </summary>
        [Serializable]
        public class MilestoneStatsData
        {
            public int kills = 0;
            public int headshots = 0;
            public int meleeAttacks = 0;
            public int damage = 0;
        }

        /// <summary>
        /// Item.variables에서 마일스톤 통계를 로드합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <returns>로드된 마일스톤 통계, 없으면 null</returns>
        public static MilestoneStatsData? LoadMilestoneStats(Item item)
        {
            if (item == null)
                return null;

            try
            {
                string milestoneStatsJson = item.GetString(PROFICIENCY_MILESTONE_STATS_KEY, null);
                if (string.IsNullOrEmpty(milestoneStatsJson))
                    return null;

                MilestoneStatsData milestoneStats = JsonUtility.FromJson<MilestoneStatsData>(milestoneStatsJson);
                return milestoneStats;
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.LogWarning($"[ItemVariablesHelper] LoadMilestoneStats 오류: {ex.Message}");
#endif
                return null;
            }
        }

        /// <summary>
        /// Item.variables에 마일스톤 통계를 저장합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <param name="milestoneStats">저장할 마일스톤 통계</param>
        public static void SaveMilestoneStats(Item item, MilestoneStatsData milestoneStats)
        {
            if (item == null || milestoneStats == null)
                return;

            try
            {
                string milestoneStatsJson = JsonUtility.ToJson(milestoneStats);
                SaveStringToItem(item, PROFICIENCY_MILESTONE_STATS_KEY, milestoneStatsJson);
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.LogWarning($"[ItemVariablesHelper] SaveMilestoneStats 오류: {ex.Message}");
#endif
            }
        }

        /// <summary>
        /// 유니크 ID를 생성합니다.
        /// </summary>
        /// <returns>생성된 유니크 ID</returns>
        public static string GenerateUniqueId()
        {
            return Guid.NewGuid().ToString();
        }
        
        /// <summary>
        /// Item.variables에 유니크 ID를 저장합니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <param name="uniqueId">저장할 유니크 ID</param>
        public static void SetUniqueId(Item item, string uniqueId)
        {
            if (item == null || string.IsNullOrEmpty(uniqueId))
                return;
            
            SaveStringToItem(item, PROFICIENCY_UNIQUEID_KEY, uniqueId);
        }
        
        /// <summary>
        /// Item.variables에서 유니크 ID를 가져옵니다.
        /// </summary>
        /// <param name="item">아이템 객체</param>
        /// <returns>유니크 ID (없으면 null)</returns>
        public static string? GetUniqueId(Item item)
        {
            if (item == null)
                return null;
            
            return item.GetString(PROFICIENCY_UNIQUEID_KEY, null);
        }
    }
    
    /// <summary>
    /// 스텟 강화 엔트리 (ItemVariablesHelper 전용)
    /// </summary>
    [Serializable]
    public class StatBoostEntry
    {
        public int statHash;
        public float value;
        
        public StatBoostEntry() { }
        
        public StatBoostEntry(int hash, float val)
        {
            statHash = hash;
            value = val;
        }
    }
    
    /// <summary>
    /// 스텟 포인트 투자 정보 엔트리 (ItemVariablesHelper 전용)
    /// </summary>
    [Serializable]
    public class StatPointEntry
    {
        public int statHash;
        public int investedPoints;
        
        public StatPointEntry() { }
        
        public StatPointEntry(int hash, int points)
        {
            statHash = hash;
            investedPoints = points;
        }
    }
    
    /// <summary>
    /// 스텟 강화 리스트 직렬화용
    /// </summary>
    [Serializable]
    public class StatBoostsList
    {
        public List<StatBoostEntry> entries = new List<StatBoostEntry>();
    }
    
    /// <summary>
    /// 투자된 포인트 리스트 직렬화용
    /// </summary>
    [Serializable]
    public class StatPointsList
    {
        public List<StatPointEntry> entries = new List<StatPointEntry>();
    }
}

