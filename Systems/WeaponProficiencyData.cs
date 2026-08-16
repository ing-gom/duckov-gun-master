using System;
using System.Collections.Generic;
using System.Linq;

namespace GunMaster.Systems
{
    /// <summary>
    /// 백업용 아이템 데이터 (유니크 ID와 Item.variables 전체 포함)
    /// </summary>
    [Serializable]
    public class BackupItemData
    {
        public string uniqueId = ""; // 복원을 위한 유니크 ID
        public int itemId; // 아이템 타입 ID (유니크 ID가 없을 때 매칭용)
        public WeaponProficiencyFullData proficiencyData; // 숙련도 데이터
        
        // Item.variables 전체 데이터 (Dictionary는 직렬화되지 않으므로 List로 변환)
        [Serializable]
        public class VariableEntry
        {
            public string key;
            public string value;
        }
        public List<VariableEntry> itemVariables = new List<VariableEntry>();
    }
    
    /// <summary>
    /// Dictionary 직렬화를 위한 헬퍼 클래스 (JsonUtility는 Dictionary를 지원하지 않음)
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
    /// 스텟 포인트 투자 정보 직렬화를 위한 헬퍼 클래스
    /// </summary>
    [Serializable]
    public class StatPointEntry
    {
        public int statHash;
        public int investedPoints; // 해당 스탯에 투자된 총 포인트 수 (투자 횟수)
        
        public StatPointEntry() { }
        
        public StatPointEntry(int hash, int points)
        {
            statHash = hash;
            investedPoints = points;
        }
    }
    
    /// <summary>
    /// 총기 숙련도 데이터 구조 (경험치 시스템 기반)
    /// </summary>
    [Serializable]
    public class WeaponProficiencyFullData
    {
        public int itemId;                          // 총기 아이템 ID (호환성 유지)
        public string uniqueId = "";                // 아이템 고유 식별자 (TypeID + Hash + Stats)
        public float proficiency;                   // 숙련도 (0.0 ~ 1.0, 계산된 비율, UI 표시용)
        public int proficiencyCount;                // 숙련도 카운터 (레벨, 0부터 무한대)
        public int maxProficiencyCount = 100;       // 최대 숙련도 카운터 (UI 표시용, 100 고정)
        
        // 경험치 시스템 (무한 레벨업 지원)
        public int currentXP;                      // 현재 경험치 (0부터 무한대, 100레벨 이후 지수적 증가)
        [System.Obsolete("무한 레벨업 지원을 위해 더 이상 사용되지 않습니다. 호환성을 위해 필드만 유지됩니다.")]
        public int maxXP = int.MaxValue;           // 최대 경험치 (사용하지 않음, 호환성 유지용)
        
        public ProficiencyStage currentStage;       // 현재 단계
        
        // 위치 변경 추적 (같은 총기 스왑 이슈 해결용)
        public double lastLocationUpdateTime = 0.0; // 마지막 위치 변경 시간 (Time.timeAsDouble)
        
        // 스텟 포인트 분배 시스템 관련 필드
        public bool isStatPointSystemEnabled = false; // 스텟 포인트 분배 시스템 활성화 여부
        public int statPoints = 0; // 잔여 스텟 포인트
        public int freePointsUsed = 0; // 사용한 자유 포인트 (재계산 시 사용)
        
        // 개별 무기별 분배 모드 설정 (-1 = 글로벌 설정 사용, 0 = 수동 분배, 1 = 자동 분배)
        public int autoStatAllocationMode = -1; // 기본값 -1은 글로벌 설정 사용을 의미
        
        // JsonUtility 직렬화를 위한 리스트 (Dictionary는 직렬화되지 않음)
        public List<StatBoostEntry> statBoostsList = new List<StatBoostEntry>();
        public List<StatBoostEntry> originalStatsList = new List<StatBoostEntry>();
        public List<StatPointEntry> investedStatPointsList = new List<StatPointEntry>(); // 투자된 포인트 수 (직렬화용)
        
        // 랜덤 강화와 포인트 강화를 분리하여 저장 (Item.variables에 저장 시 사용)
        [System.NonSerialized]
        public Dictionary<int, float> randomBoosts = new Dictionary<int, float>(); // 랜덤으로 얻은 스텟 강화
        [System.NonSerialized]
        public Dictionary<int, float> investedBoosts = new Dictionary<int, float>(); // 포인트로 강화한 스텟
        
        // Dictionary는 직렬화되지 않으므로 속성으로 접근
        [System.NonSerialized]
        private Dictionary<int, float> _statBoosts;
        [System.NonSerialized]
        private Dictionary<int, float> _originalStats;
        [System.NonSerialized]
        private Dictionary<int, int> _investedStatPoints; // Key: statHash, Value: 투자된 포인트 수 (투자 횟수)
        
        public Dictionary<int, float> statBoosts
        {
            get
            {
                if (_statBoosts == null)
                {
                    _statBoosts = new Dictionary<int, float>();
                    if (statBoostsList != null)
                    {
                        foreach (var entry in statBoostsList)
                        {
                            if (entry != null)
                                _statBoosts[entry.statHash] = entry.value;
                        }
                    }
                }
                return _statBoosts;
            }
            set
            {
                _statBoosts = value ?? new Dictionary<int, float>();
                statBoostsList = _statBoosts.Select(kvp => new StatBoostEntry(kvp.Key, kvp.Value)).ToList();
            }
        }
        
        public Dictionary<int, float> originalStats
        {
            get
            {
                if (_originalStats == null)
                {
                    _originalStats = new Dictionary<int, float>();
                    if (originalStatsList != null)
                    {
                        foreach (var entry in originalStatsList)
                        {
                            if (entry != null)
                                _originalStats[entry.statHash] = entry.value;
                        }
                    }
                }
                return _originalStats;
            }
            set
            {
                _originalStats = value ?? new Dictionary<int, float>();
                originalStatsList = _originalStats.Select(kvp => new StatBoostEntry(kvp.Key, kvp.Value)).ToList();
            }
        }
        
        public Dictionary<int, int> investedStatPoints
        {
            get
            {
                if (_investedStatPoints == null)
                {
                    _investedStatPoints = new Dictionary<int, int>();
                    if (investedStatPointsList != null)
                    {
                        foreach (var entry in investedStatPointsList)
                        {
                            if (entry != null)
                                _investedStatPoints[entry.statHash] = entry.investedPoints;
                        }
                    }
                }
                return _investedStatPoints;
            }
            set
            {
                _investedStatPoints = value ?? new Dictionary<int, int>();
                investedStatPointsList = _investedStatPoints.Select(kvp => new StatPointEntry(kvp.Key, kvp.Value)).ToList();
            }
        }
        
        public WeaponProficiencyFullData()
        {
            statBoosts = new Dictionary<int, float>();
            originalStats = new Dictionary<int, float>();
            investedStatPoints = new Dictionary<int, int>();
            randomBoosts = new Dictionary<int, float>();
            investedBoosts = new Dictionary<int, float>();
            currentStage = ProficiencyStage.None;
            isStatPointSystemEnabled = false;
            statPoints = 0;
        }
        
        /// <summary>
        /// 직렬화 후 Dictionary를 리스트로 변환 (저장 전 호출)
        /// </summary>
        public void PrepareForSerialization()
        {
            // Dictionary가 null이면 먼저 속성 접근으로 초기화 (statBoostsList에서 복원)
            // 그 다음 실제 Dictionary 값을 사용하여 리스트 업데이트
            var currentStatBoosts = statBoosts; // getter 호출로 Dictionary 초기화
            var currentOriginalStats = originalStats; // getter 호출로 Dictionary 초기화
            var currentInvestedStatPoints = investedStatPoints; // getter 호출로 Dictionary 초기화
            
            // 실제 Dictionary 값으로 리스트 업데이트
            // _statBoosts가 null이 아니면 직접 사용, null이면 statBoosts 속성에서 가져온 값 사용
            if (_statBoosts != null && _statBoosts.Count > 0)
            {
                statBoostsList = _statBoosts.Select(kvp => new StatBoostEntry(kvp.Key, kvp.Value)).ToList();
            }
            else if (currentStatBoosts != null && currentStatBoosts.Count > 0)
            {
                statBoostsList = currentStatBoosts.Select(kvp => new StatBoostEntry(kvp.Key, kvp.Value)).ToList();
            }
            else
            {
                statBoostsList = new List<StatBoostEntry>();
            }
            
            if (_originalStats != null && _originalStats.Count > 0)
            {
                originalStatsList = _originalStats.Select(kvp => new StatBoostEntry(kvp.Key, kvp.Value)).ToList();
            }
            else if (currentOriginalStats != null && currentOriginalStats.Count > 0)
            {
                originalStatsList = currentOriginalStats.Select(kvp => new StatBoostEntry(kvp.Key, kvp.Value)).ToList();
            }
            else
            {
                originalStatsList = new List<StatBoostEntry>();
            }
            
            // investedStatPoints 처리 (DEBUG 블록 밖으로 이동 - 저장에 필수)
            if (_investedStatPoints != null && _investedStatPoints.Count > 0)
            {
                investedStatPointsList = _investedStatPoints.Select(kvp => new StatPointEntry(kvp.Key, kvp.Value)).ToList();
            }
            else if (currentInvestedStatPoints != null && currentInvestedStatPoints.Count > 0)
            {
                investedStatPointsList = currentInvestedStatPoints.Select(kvp => new StatPointEntry(kvp.Key, kvp.Value)).ToList();
            }
            else
            {
                investedStatPointsList = new List<StatPointEntry>();
            }
            
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] PrepareForSerialization: itemId={itemId}, _statBoosts={(_statBoosts?.Count ?? 0)}개, statBoosts={currentStatBoosts.Count}개, statBoostsList={statBoostsList.Count}개");
            if (currentStatBoosts.Count > 0)
            {
                var statDetails = new List<string>();
                foreach (var kvp in currentStatBoosts)
                {
                    statDetails.Add($"Stat_{kvp.Key}:{kvp.Value:F2}%");
                }
                UnityEngine.Debug.Log($"[GunMaster] PrepareForSerialization: statBoosts 상세: {string.Join(", ", statDetails)}");
            }
            if (statBoostsList.Count == 0 && currentStatBoosts.Count > 0)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] PrepareForSerialization: 경고 - statBoosts는 {currentStatBoosts.Count}개인데 statBoostsList는 비어있음!");
            }
            UnityEngine.Debug.Log($"[GunMaster] PrepareForSerialization: statPoints={statPoints}, investedStatPoints={(_investedStatPoints?.Count ?? 0)}개, investedStatPointsList={investedStatPointsList.Count}개");
#endif
        }
        
        /// <summary>
        /// 역직렬화 후 리스트를 Dictionary로 변환 (로드 후 호출)
        /// </summary>
        public void RestoreFromSerialization()
        {
            _statBoosts = null;
            _originalStats = null;
            _investedStatPoints = null;
            // 속성 접근 시 자동으로 Dictionary 생성됨
            _ = statBoosts;
            _ = originalStats;
            _ = investedStatPoints;
        }
    }
}

