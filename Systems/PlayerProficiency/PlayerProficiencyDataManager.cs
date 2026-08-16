using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Saves;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;
using GunMaster.Systems;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 데이터 저장/로드 관리자
    /// SavesSystem을 사용하여 저장 슬롯별로 데이터를 관리합니다.
    /// </summary>
    public class PlayerProficiencyDataManager
    {
        private static PlayerProficiencyDataManager? _instance;
        public static PlayerProficiencyDataManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new PlayerProficiencyDataManager();
                }
                return _instance;
            }
        }

        private const string SAVE_KEY = "PlayerProficiencyData";
        private const int CURRENT_DATA_VERSION = 4; // achievedGoals 구조화로 버전 증가
        
        // 배치 저장 관련
        private const float SAVE_DELAY = 2f; // 2초 후 저장 (여러 업데이트를 배치로 처리)
        private float _lastSaveRequestTime = 0f;
        private bool _saveScheduled = false;

        private PlayerProficiencyData? _cachedData;
        private bool _isInitialized = false;
        private int _cachedSlot = -1; // 캐시된 슬롯 번호 (슬롯 변경 감지용)
        private bool _isNewlyCreated = false; // 새로 생성된 빈 데이터인지 여부
        private bool _isLoading = false; // 로딩 중 플래그 (중복 호출 방지)

        private PlayerProficiencyDataManager()
        {
        }

        /// <summary>
        /// 데이터 초기화 및 로드
        /// 실제 로드는 GetData()에서 자동으로 처리되므로, 여기서는 플래그만 설정합니다.
        /// </summary>
        public void Initialize()
        {
            if (_isInitialized)
                return;

            // GetData()를 호출하여 초기 로드를 트리거
            GetData();
            _isInitialized = true;
        }

        /// <summary>
        /// 현재 데이터 가져오기 (캐시된 데이터 반환)
        /// 슬롯이 변경되었으면 자동으로 재로드합니다.
        /// </summary>
        public PlayerProficiencyData GetData()
        {
            try
            {
                // 슬롯 변경 감지: 캐시된 슬롯과 현재 슬롯이 다르면 캐시 무효화
                int currentSlot = SavesSystem.CurrentSlot;
                if (_cachedSlot != currentSlot && currentSlot >= 0)
                {
                    _cachedData = null;
                    _cachedSlot = currentSlot;
                }
            }
            catch
            {
                // SavesSystem 접근 실패 시 무시 (기존 로직 유지)
            }
            
            // 캐시가 없으면 로드
            if (_cachedData == null)
            {
                // 이미 로딩 중이면 기존 캐시나 임시 데이터 반환 (중복 호출 방지)
                if (_isLoading)
                {
#if DEBUG
                    Debug.LogWarning("[PlayerProficiency] GetData: 이미 로딩 중이므로 기존 캐시 또는 대기");
#endif
                    // 로딩 중일 때는 기존 캐시가 있으면 반환, 없으면 로딩 완료까지 대기
                    // 주의: 임시 빈 데이터를 반환하면 다른 총기의 기록이 초기화될 수 있음
                    // 따라서 기존 캐시가 있으면 반환하고, 없으면 null을 반환하여 호출자가 재시도하도록 함
                    if (_cachedData != null)
                    {
                        return _cachedData;
                    }
                    // 캐시가 없으면 null 반환 (호출자가 재시도하거나 대기하도록 함)
                    // 하지만 이 경우 예외가 발생할 수 있으므로, 최소한의 빈 데이터를 반환하되
                    // SaveData()에서 이 빈 데이터가 저장되지 않도록 보장해야 함
                    // 임시 빈 데이터를 반환하되, _isNewlyCreated 플래그를 true로 설정하여 저장 방지
                    var tempData = new PlayerProficiencyData
                    {
                        playerId = SavesSystem.CurrentSlot >= 0 ? SavesSystem.CurrentSlot.ToString() : "0",
                        dataVersion = CURRENT_DATA_VERSION
                    };
                    // 임시 데이터는 캐시하지 않음 (다음 호출 시 정상 로드)
                    return tempData;
                }
                
                var loadedData = LoadData();
                // LoadData가 null을 반환하면 빈 데이터 반환 (LoadData 내부에서 이미 처리됨)
                if (loadedData == null)
                {
#if DEBUG
                    Debug.LogWarning("[PlayerProficiency] GetData: LoadData가 null을 반환했습니다.");
#endif
                    // LoadData가 null을 반환한 경우, 임시 빈 데이터 반환 (캐시하지 않음)
                    // 주의: 이 빈 데이터로 작업하면 다른 총기의 기록이 초기화될 수 있음
                    // 하지만 _isNewlyCreated 플래그가 true이므로 SaveData()에서 저장되지 않음
                    var tempData = new PlayerProficiencyData
                    {
                        playerId = SavesSystem.CurrentSlot >= 0 ? SavesSystem.CurrentSlot.ToString() : "0",
                        dataVersion = CURRENT_DATA_VERSION
                    };
                    return tempData;
                }
                // LoadData가 성공하면 _cachedData가 설정됨
            }
            
            return _cachedData;
        }

        /// <summary>
        /// 데이터 로드
        /// 기존 데이터가 있으면 절대 초기화하지 않고 보존합니다.
        /// 게임을 껐다 키면 캐시는 초기화되므로, 저장된 데이터에서 로드하는 것이 필수입니다.
        /// </summary>
        public PlayerProficiencyData LoadData()
        {
            // 이미 로딩 중이면 null 반환 (중복 호출 방지)
            if (_isLoading)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] LoadData: 이미 로딩 중이므로 중복 호출 무시");
#endif
                return _cachedData ?? new PlayerProficiencyData
                {
                    playerId = SavesSystem.CurrentSlot >= 0 ? SavesSystem.CurrentSlot.ToString() : "0",
                    dataVersion = CURRENT_DATA_VERSION
                };
            }
            
            _isLoading = true;
            
            try
            {
                // SavesSystem이 준비되었는지 확인 (CurrentSlot이 유효한지 확인)
                int currentSlot = -1;
                bool savesSystemReady = false;
                try
                {
                    currentSlot = SavesSystem.CurrentSlot;
                    if (currentSlot >= 0)
                    {
                        savesSystemReady = true;
                    }
                }
                catch (Exception ex)
                {
                    // SavesSystem.CurrentSlot 접근 실패
#if DEBUG
                    Debug.LogWarning($"[PlayerProficiency] SavesSystem 접근 실패: {ex.Message}");
#endif
                }
                
                // SavesSystem이 준비되지 않았을 때
                if (!savesSystemReady)
                {
                    // 기존 캐시가 있으면 반환 (게임 실행 중 캐시가 있는 경우)
                    if (_cachedData != null)
                    {
#if DEBUG
                        Debug.LogWarning("[PlayerProficiency] SavesSystem이 아직 준비되지 않음, 기존 캐시 반환");
#endif
                        _isLoading = false;
                        return _cachedData;
                    }
                    // 캐시가 없으면 null 반환 (게임을 껐다 키면 캐시는 null이므로, 저장된 데이터를 로드할 수 없음)
                    // 하지만 SavesSystem이 준비되지 않았으므로 로드를 시도하지 않음
#if DEBUG
                    Debug.LogWarning("[PlayerProficiency] SavesSystem이 아직 준비되지 않음, 캐시도 없음. 나중에 다시 시도해야 합니다.");
#endif
                    _isLoading = false;
                    return null;
                }
                
                // SavesSystem이 준비되었으므로 저장된 데이터 로드 시도
                // 게임을 껐다 키면 캐시는 null이므로, 저장된 데이터에서 로드하는 것이 필수입니다.
                PlayerProficiencyData? data = null;
                try
                {
                    // SavesSystem.KeyExisits가 제대로 작동하지 않을 수 있으므로,
                    // 파일 내용을 직접 확인하고 로드를 시도합니다.
                    bool keyExistsInFile = false;
                    bool keyExistsInSystem = false;
                    
                    // 디버그: 저장 파일의 모든 키 확인 (PlayerProficiencyData 관련 키 찾기)
                    try
                    {
                        string fullPath = Path.Combine(Application.persistentDataPath, SavesSystem.CurrentFilePath);
                        if (File.Exists(fullPath))
                        {
#if DEBUG
                            Debug.Log($"[PlayerProficiency] 저장 파일 존재 확인: {fullPath}, 파일 크기: {new FileInfo(fullPath).Length} bytes");
#endif
                            
                            // 파일 내용에서 PlayerProficiencyData 키 검색 시도
                            string fileContent = File.ReadAllText(fullPath);
                            if (fileContent.Contains(SAVE_KEY))
                            {
                                keyExistsInFile = true;
#if DEBUG
                                Debug.Log($"[PlayerProficiency] 저장 파일에 '{SAVE_KEY}' 키가 포함되어 있습니다!");
                                int keyIndex = fileContent.IndexOf(SAVE_KEY);
                                int contextStart = Math.Max(0, keyIndex - 100);
                                int contextEnd = Math.Min(fileContent.Length, keyIndex + 200);
                                string context = fileContent.Substring(contextStart, contextEnd - contextStart);
                                Debug.Log($"[PlayerProficiency] 키 주변 컨텍스트: ...{context}...");
#endif
                            }
#if DEBUG
                            else
                            {
                                Debug.LogWarning($"[PlayerProficiency] 저장 파일에 '{SAVE_KEY}' 키가 포함되어 있지 않습니다!");
                            }
#endif
                        }
#if DEBUG
                        else
                        {
                            Debug.LogWarning($"[PlayerProficiency] 저장 파일이 존재하지 않습니다: {fullPath}");
                        }
#endif
                    }
                    catch (Exception debugEx)
                    {
#if DEBUG
                        Debug.LogWarning($"[PlayerProficiency] 저장 파일 디버그 확인 실패: {debugEx.Message}");
#endif
                    }
                    
                    // SavesSystem.KeyExisits도 확인 (비교용)
                    keyExistsInSystem = SavesSystem.KeyExisits(SAVE_KEY);
#if DEBUG
                    Debug.Log($"[PlayerProficiency] 저장된 데이터 키 존재 여부 확인 - 파일 확인: {keyExistsInFile}, 시스템 확인: {keyExistsInSystem}, 키: {SAVE_KEY}, 슬롯: {currentSlot}, 파일 경로: {SavesSystem.CurrentFilePath}");
#endif
                    
                    // 파일에 키가 존재하거나 시스템에서 키가 존재하면 로드 시도
                    // SavesSystem.KeyExisits가 False를 반환하더라도 파일에 키가 있으면 로드 시도
                    if (keyExistsInFile || keyExistsInSystem)
                    {
                        // SavesSystem.Load는 ES3.KeyExists를 먼저 확인하므로,
                        // 파일에 키가 있지만 ES3.KeyExists가 False를 반환하는 경우를 대비하여
                        // ES3.Load를 직접 사용합니다.
                        try
                        {
                            // 먼저 SavesSystem.Load를 시도
                            data = SavesSystem.Load<PlayerProficiencyData>(SAVE_KEY);
                            
                            // SavesSystem.Load가 null을 반환하고 파일에 키가 있으면 ES3.Load를 직접 시도
                            if (data == null && keyExistsInFile)
                            {
#if DEBUG
                                Debug.LogWarning("[PlayerProficiency] SavesSystem.Load가 null을 반환했지만 파일에 키가 있으므로 ES3.Load를 직접 시도합니다.");
#endif
                                // ES3.Load를 직접 사용 (SavesSystem.CurrentFilePath 사용)
                                // SavesSystem.CurrentFilePath는 "Saves\Save_2.sav" 같은 상대 경로일 수 있음
                                string filePath = SavesSystem.CurrentFilePath;
                                
                                // 상대 경로인 경우 절대 경로로 변환
                                if (!Path.IsPathRooted(filePath))
                                {
                                    filePath = Path.Combine(Application.persistentDataPath, filePath);
                                }
                                
                                if (File.Exists(filePath))
                                {
                                    try
                                    {
                                        // ES3 파일을 먼저 캐시해야 함
                                        ES3.CacheFile(filePath);
                                        
                                        // ES3.KeyExists로 키 존재 확인
                                        if (ES3.KeyExists(SAVE_KEY, filePath))
                                        {
                                            data = ES3.Load<PlayerProficiencyData>(SAVE_KEY, filePath);
#if DEBUG
                                            if (data != null)
                                            {
                                                Debug.Log($"[PlayerProficiency] ES3.Load 직접 호출로 데이터 로드 성공!");
                                                var freePointSystemDebug = PlayerProficiencySystem.Instance?.GetFreePointSystem();
                                                int freePointsDebug = freePointSystemDebug != null ? freePointSystemDebug.GetFreePoints() : 0;
                                                Debug.Log($"[PlayerProficiency] 로드된 데이터 - 달성 목표: {GetAchievedGoalsCount(data)}개, 마일스톤 통계: {data.milestoneStats?.itemStats?.Count ?? 0}개, 자유 포인트: {freePointsDebug}");
                                            }
                                            else
                                            {
                                                Debug.LogError("[PlayerProficiency] ES3.Load 직접 호출도 null을 반환했습니다 - 직렬화 오류 가능성");
                                            }
#endif
                                        }
                                        else
                                        {
#if DEBUG
                                            Debug.LogWarning($"[PlayerProficiency] ES3.KeyExists가 False를 반환했습니다. 파일 경로: {filePath}");
#endif
                                        }
                                    }
                                    catch (Exception es3Ex)
                                    {
#if DEBUG
                                        Debug.LogError($"[PlayerProficiency] ES3.Load 직접 호출 실패: {es3Ex.Message}\n{es3Ex.StackTrace}");
#endif
                                        data = null;
                                    }
                                }
                                else
                                {
#if DEBUG
                                    Debug.LogWarning($"[PlayerProficiency] 파일이 존재하지 않습니다: {filePath}");
#endif
                                }
                            }
                        }
                        catch (Exception loadEx)
                        {
#if DEBUG
                            Debug.LogError($"[PlayerProficiency] 로드 시도 중 예외 발생: {loadEx.Message}\n{loadEx.StackTrace}");
#endif
                            data = null;
                        }
                        
#if DEBUG
                        if (data != null)
                        {
                            Debug.Log($"[PlayerProficiency] 저장된 데이터 로드 성공: 달성 목표 {GetAchievedGoalsCount(data)}개, 마일스톤 통계 {data.milestoneStats?.itemStats?.Count ?? 0}개");
                            
                            // 로드된 데이터 상세 확인
                            Debug.Log($"[PlayerProficiency] 로드된 데이터 상세 - achievedGoals: {GetAchievedGoalsCount(data)}, " +
                                     $"maxDamageRecords: {data.maxDamageRecords?.Count ?? 0}, " +
                                     $"milestoneStats.itemStats: {data.milestoneStats?.itemStats?.Count ?? 0}, " +
                                     $"playerId: {data.playerId}, " +
                                     $"dataVersion: {data.dataVersion}");
                        }
                        else
                        {
                            Debug.LogError("[PlayerProficiency] 키는 존재하지만 데이터 로드 실패 (null 반환) - 직렬화 오류 가능성");
                            Debug.LogError($"[PlayerProficiency] 로드 실패 상세 - 키: {SAVE_KEY}, 파일 경로: {SavesSystem.CurrentFilePath}");
                        }
#endif
                    }
                    else
                    {
#if DEBUG
                        Debug.Log($"[PlayerProficiency] 저장된 데이터가 없습니다 (키가 존재하지 않음): {SAVE_KEY}");
#endif
                        data = null;
                    }
                }
                catch (Exception loadEx)
                {
                    // 로드 실패 (예: 직렬화 오류 등)
                    Debug.LogError($"[PlayerProficiency] 저장된 데이터 로드 실패: {loadEx.Message}\n{loadEx.StackTrace}");
                    Debug.LogError($"[PlayerProficiency] 로드 실패 상세 - 키: {SAVE_KEY}, 파일 경로: {SavesSystem.CurrentFilePath}, 슬롯: {currentSlot}");
                    data = null;
                }
                
                if (data == null)
                {
                    // 저장된 데이터가 없으면 기존 캐시 확인
                    // 기존 캐시에 실제 데이터가 있으면 절대 덮어쓰지 않고 보존
                    if (_cachedData != null && HasData(_cachedData))
                    {
#if DEBUG
                        Debug.LogWarning("[PlayerProficiency] 저장된 데이터가 없지만 기존 캐시에 데이터가 있어서 보존합니다. 절대 초기화하지 않습니다.");
#endif
                        // 기존 캐시를 반환 (저장된 데이터가 없어도 기존 데이터는 보존)
                        _isLoading = false;
                        return _cachedData;
                    }
                    
                    // 기존 캐시도 없거나 빈 데이터인 경우에만 새로 생성
                    // 주의: 기존 데이터가 있다면 절대 빈 데이터로 초기화하지 않음
                    data = new PlayerProficiencyData
                    {
                        playerId = SavesSystem.CurrentSlot.ToString(),
                        dataVersion = CURRENT_DATA_VERSION
                    };
                    // 빈 데이터도 캐시에 저장 (다음 GetData() 호출 시 재사용)
                    _cachedData = data;
                    // 빈 데이터는 _isNewlyCreated = true로 설정 (저장하지 않음)
                    // 실제 데이터가 추가되면 MarkDataModified()를 호출하여 _isNewlyCreated = false로 변경하고 저장됨
                    _isNewlyCreated = true; // 새로 생성된 빈 데이터로 표시
                    
                    // 현재 슬롯 번호 캐시
                    try
                    {
                        _cachedSlot = SavesSystem.CurrentSlot;
                    }
                    catch
                    {
                        _cachedSlot = -1;
                    }
                    
                    // 인벤토리의 무기들로부터 초기값 설정
#if DEBUG
                    Debug.Log($"[PlayerProficiency] InitializeDataFromInventory 호출 전 - 데이터 상태: playerId={data.playerId}, milestoneStats.itemStats.Count={data.milestoneStats?.itemStats?.Count ?? 0}, achievedGoals.Count={GetAchievedGoalsCount(data)}");
#endif
                    InitializeDataFromInventory(data);
                    
#if DEBUG
                    // 초기화 후 데이터 상태 확인
                    int itemStatsCount = data.milestoneStats?.itemStats?.Count ?? 0;
                    int achievedGoalsCount = GetAchievedGoalsCount(data);
                    Debug.Log($"[PlayerProficiency] InitializeDataFromInventory 호출 후 - 데이터 상태: milestoneStats.itemStats.Count={itemStatsCount}, achievedGoals.Count={achievedGoalsCount}");
                    
                    // 초기화된 데이터 상세 확인
                    if (itemStatsCount > 0)
                    {
                        int detailCount = 0;
                        foreach (var kvp in data.milestoneStats.itemStats)
                        {
                            if (detailCount < 5)
                            {
                                Debug.Log($"[PlayerProficiency] 초기화된 아이템 통계 - {kvp.Key}: 레벨={kvp.Value.maxLevel}, 킬={kvp.Value.kills}, 데미지={kvp.Value.damage}");
                                detailCount++;
                            }
                        }
                        if (itemStatsCount > 5)
                        {
                            Debug.Log($"[PlayerProficiency] ... 외 {itemStatsCount - 5}개 아이템 통계 생략");
                        }
                    }
                    else
                    {
                        Debug.LogWarning("[PlayerProficiency] InitializeDataFromInventory 호출 후에도 아이템 통계가 비어있습니다!");
                    }
#endif
                    
                    // 빈 데이터는 저장하지 않음 (실제 데이터가 추가된 후에만 저장됨)
                    // 하지만 캐시에는 저장하여 다음 호출 시 재사용
#if DEBUG
                    Debug.Log("[PlayerProficiency] 저장된 데이터가 없고 기존 캐시도 없어서 빈 데이터를 생성했습니다. 인벤토리에서 초기값을 읽어왔습니다.");
#endif
                    _isLoading = false;
                    return data;
                }
                
                // 로드된 데이터가 있으면 새로 생성된 것이 아님
                // 저장된 데이터에서 로드했으므로 _isNewlyCreated = false로 설정
                // 이렇게 하면 나중에 SaveData()가 호출될 때 저장됨
                _isNewlyCreated = false;
                
                // 주의: 저장된 데이터를 로드했으므로 이것을 사용합니다.
                // 기존 캐시에 데이터가 있어도 저장된 데이터가 더 정확하므로 저장된 데이터를 사용합니다.
                // 하지만 저장된 데이터가 없을 때만 기존 캐시를 보존합니다.
                
                // 로드된 데이터는 이미 저장되어 있으므로, 변경사항이 없으면 저장할 필요가 없음
                // 하지만 데이터가 수정되면 자동으로 저장됨 (MarkDataModified() 호출 시)
                // 로드된 데이터는 _isNewlyCreated = false이므로, SaveData()가 호출되면 저장됨
                
                // ES3 역직렬화 후 Dictionary 복원 확인
                // ES3가 Dictionary를 역직렬화할 때 null로 변환될 수 있으므로 확인
                bool needsRestore = false;
                int loadedItemStatsCount = 0;
                int loadedKillsTotal = 0;
                int loadedHeadshotsTotal = 0;
                int loadedDamageTotal = 0;
                
                // 로드된 데이터의 마일스톤 통계 백업 (데이터 손실 확인용)
                if (data.milestoneStats?.itemStats != null)
                {
                    loadedItemStatsCount = data.milestoneStats.itemStats.Count;
                    foreach (var itemStat in data.milestoneStats.itemStats.Values)
                    {
                        loadedKillsTotal += itemStat.kills;
                        loadedHeadshotsTotal += itemStat.headshots;
                        loadedDamageTotal += itemStat.damage;
                    }
#if DEBUG
                    Debug.Log($"[PlayerProficiency] 로드된 마일스톤 통계 백업 - itemStatsCount={loadedItemStatsCount}, kills={loadedKillsTotal}, headshots={loadedHeadshotsTotal}, damage={loadedDamageTotal}");
#endif
                }
                
                if (data.achievedGoals == null || 
                    data.milestoneStats == null ||
                    (data.milestoneStats != null && data.milestoneStats.itemStats == null))
                {
                    needsRestore = true;
#if DEBUG
                    Debug.LogWarning("[PlayerProficiency] 로드된 데이터에 null Dictionary가 있습니다. 복원이 필요합니다.");
#endif
                }

                // 데이터 버전 확인 및 마이그레이션
                if (data.dataVersion < CURRENT_DATA_VERSION)
                {
                    data = MigrateData(data);
                }

                // playerId가 비어있으면 현재 슬롯으로 설정
                if (string.IsNullOrEmpty(data.playerId))
                {
                    data.playerId = SavesSystem.CurrentSlot.ToString();
                }
                
                // 로드 직후 데이터 백업 (검증 전)
#if DEBUG
                int beforeValidationAchievedGoals = GetAchievedGoalsCount(data);
                int beforeValidationMilestoneStats = data.milestoneStats?.itemStats?.Count ?? 0;
                int beforeValidationMaxDamageRecords = data.maxDamageRecords?.Count ?? 0;
                Debug.Log($"[PlayerProficiency] 검증 전 데이터 - 달성 목표: {beforeValidationAchievedGoals}개, " +
                         $"마일스톤 통계: {beforeValidationMilestoneStats}개, " +
                         $"최고 데미지 기록: {beforeValidationMaxDamageRecords}개");
#endif
                
                // 데이터 검증 및 초기화 (null인 경우에만 새로 생성, 기존 데이터는 절대 덮어쓰지 않음)
                // 주의: ValidateAndInitializeData는 null인 경우에만 새로 생성하고, 기존 데이터는 유지합니다.
                ValidateAndInitializeData(data);
                
                // 검증 후 데이터 확인 및 비교
#if DEBUG
                int afterValidationAchievedGoals = GetAchievedGoalsCount(data);
                int afterValidationMilestoneStats = data.milestoneStats?.itemStats?.Count ?? 0;
                int afterValidationMaxDamageRecords = data.maxDamageRecords?.Count ?? 0;
                var freePointSystem = PlayerProficiencySystem.Instance?.GetFreePointSystem();
                int afterValidationFreePoints = freePointSystem != null ? freePointSystem.GetFreePoints() : 0;
                
                // 검증 후 마일스톤 통계 합계 계산 (데이터 손실 확인용)
                int afterValidationKillsTotal = 0;
                int afterValidationHeadshotsTotal = 0;
                int afterValidationDamageTotal = 0;
                if (data.milestoneStats?.itemStats != null)
                {
                    foreach (var itemStat in data.milestoneStats.itemStats.Values)
                    {
                        afterValidationKillsTotal += itemStat.kills;
                        afterValidationHeadshotsTotal += itemStat.headshots;
                        afterValidationDamageTotal += itemStat.damage;
                    }
                }
                
                Debug.Log($"[PlayerProficiency] 검증 후 데이터 - 달성 목표: {afterValidationAchievedGoals}개, " +
                         $"마일스톤 통계: {afterValidationMilestoneStats}개, " +
                         $"최고 데미지 기록: {afterValidationMaxDamageRecords}개, " +
                         $"자유 포인트: {afterValidationFreePoints}, " +
                         $"킬 합계: {afterValidationKillsTotal}, 헤드샷 합계: {afterValidationHeadshotsTotal}, 데미지 합계: {afterValidationDamageTotal}");
                
                // 검증 전후 데이터 비교
                if (beforeValidationAchievedGoals != afterValidationAchievedGoals ||
                    beforeValidationMilestoneStats != afterValidationMilestoneStats ||
                    beforeValidationMaxDamageRecords != afterValidationMaxDamageRecords)
                {
                    Debug.LogWarning($"[PlayerProficiency] 검증 과정에서 데이터가 변경되었습니다! " +
                                   $"달성 목표: {beforeValidationAchievedGoals} -> {afterValidationAchievedGoals}, " +
                                   $"마일스톤 통계: {beforeValidationMilestoneStats} -> {afterValidationMilestoneStats}, " +
                                   $"최고 데미지 기록: {beforeValidationMaxDamageRecords} -> {afterValidationMaxDamageRecords}");
                }
                
                // 마일스톤 통계 손실 확인 (검증 전후 비교)
                if (loadedItemStatsCount > 0 && (afterValidationKillsTotal != loadedKillsTotal || 
                    afterValidationHeadshotsTotal != loadedHeadshotsTotal || 
                    afterValidationDamageTotal != loadedDamageTotal))
                {
                    Debug.LogError($"[PlayerProficiency] 검증 과정에서 마일스톤 통계가 손실되었습니다! " +
                                 $"킬: {loadedKillsTotal} -> {afterValidationKillsTotal}, " +
                                 $"헤드샷: {loadedHeadshotsTotal} -> {afterValidationHeadshotsTotal}, " +
                                 $"데미지: {loadedDamageTotal} -> {afterValidationDamageTotal}");
                }
                else if (loadedItemStatsCount > 0)
                {
                    Debug.Log($"[PlayerProficiency] 검증 후 마일스톤 통계 보존 확인 - 킬: {afterValidationKillsTotal}, 헤드샷: {afterValidationHeadshotsTotal}, 데미지: {afterValidationDamageTotal}");
                }
#endif
                
                // 로드된 데이터 상세 확인 (디버그)
                if (data.milestoneStats?.itemStats != null && data.milestoneStats.itemStats.Count > 0)
                {
                    int itemCount = 0;
                    foreach (var kvp in data.milestoneStats.itemStats)
                    {
                        if (itemCount < 5) // 처음 5개만 출력
                        {
#if DEBUG
                            Debug.Log($"[PlayerProficiency] 아이템 통계 - {kvp.Key}: 킬={kvp.Value.kills}, 데미지={kvp.Value.damage}");
#endif
                        }
                        itemCount++;
                    }
#if DEBUG
                    if (itemCount > 5)
                    {
                        Debug.Log($"[PlayerProficiency] ... 외 {itemCount - 5}개 아이템 통계 생략");
                    }
#endif
                }
#if DEBUG
                else if (needsRestore)
                {
                    Debug.LogWarning("[PlayerProficiency] Dictionary 복원이 필요했지만 데이터가 비어있습니다. 저장 파일에 데이터가 없을 수 있습니다.");
                }
#endif

                // 캐시에 저장하기 전 데이터 최종 확인
#if DEBUG
                int beforeCacheAchievedGoals = GetAchievedGoalsCount(data);
                int beforeCacheMilestoneStats = data.milestoneStats?.itemStats?.Count ?? 0;
                int beforeCacheMaxDamageRecords = data.maxDamageRecords?.Count ?? 0;
                Debug.Log($"[PlayerProficiency] 캐시 저장 전 데이터 - 달성 목표: {beforeCacheAchievedGoals}개, " +
                         $"마일스톤 통계: {beforeCacheMilestoneStats}개, " +
                         $"최고 데미지 기록: {beforeCacheMaxDamageRecords}개");
#endif
                
                _cachedData = data;
                
                // 캐시에 저장한 후 데이터 확인
#if DEBUG
                if (_cachedData != null)
                {
                    int afterCacheAchievedGoals = GetAchievedGoalsCount(_cachedData);
                    int afterCacheMilestoneStats = _cachedData.milestoneStats?.itemStats?.Count ?? 0;
                    int afterCacheMaxDamageRecords = _cachedData.maxDamageRecords?.Count ?? 0;
                    
                    Debug.Log($"[PlayerProficiency] 캐시 저장 후 데이터 - 달성 목표: {afterCacheAchievedGoals}개, " +
                             $"마일스톤 통계: {afterCacheMilestoneStats}개, " +
                             $"최고 데미지 기록: {afterCacheMaxDamageRecords}개");
                    
                    // 캐시 저장 전후 데이터 비교
                    if (beforeCacheAchievedGoals != afterCacheAchievedGoals ||
                        beforeCacheMilestoneStats != afterCacheMilestoneStats ||
                        beforeCacheMaxDamageRecords != afterCacheMaxDamageRecords)
                    {
                        Debug.LogError($"[PlayerProficiency] 캐시 저장 과정에서 데이터가 변경되었습니다! " +
                                     $"달성 목표: {beforeCacheAchievedGoals} -> {afterCacheAchievedGoals}, " +
                                     $"마일스톤 통계: {beforeCacheMilestoneStats} -> {afterCacheMilestoneStats}, " +
                                     $"최고 데미지 기록: {beforeCacheMaxDamageRecords} -> {afterCacheMaxDamageRecords}");
                    }
                }
                else
                {
                    Debug.LogError("[PlayerProficiency] 캐시에 저장한 후 _cachedData가 null입니다!");
                }
#endif
                
                // 현재 슬롯 번호 캐시
                try
                {
                    _cachedSlot = SavesSystem.CurrentSlot;
                }
                catch
                {
                    _cachedSlot = -1;
                }
                
#if DEBUG
                var freePointSystemLoad = PlayerProficiencySystem.Instance?.GetFreePointSystem();
                int freePointsLoad = freePointSystemLoad != null ? freePointSystemLoad.GetFreePoints() : 0;
                int maxFreePointsLoad = freePointSystemLoad != null ? freePointSystemLoad.GetMaxFreePoints() : 20;
                Debug.Log($"[PlayerProficiency] 데이터 로드 완료: 자유 포인트 {freePointsLoad}/{maxFreePointsLoad}, 달성 목표 {GetAchievedGoalsCount(data)}개, 마일스톤 통계 {data.milestoneStats?.itemStats?.Count ?? 0}개");
#endif
                
                // 로드된 데이터는 이미 저장되어 있으므로, 변경사항이 없으면 저장할 필요가 없음
                // 하지만 데이터가 수정되면 자동으로 저장됨 (MarkDataModified() 호출 시)
                // 로드된 데이터는 _isNewlyCreated = false이므로, SaveData()가 호출되면 저장됨
                // 게임 종료 시나 씬 변경 시 SaveData()가 호출되므로 데이터가 보존됨
                
                _isLoading = false;
                return data;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 데이터 로드 실패: {ex}");
                // 로드 실패 시 기존 캐시 유지 (기존 데이터 보존)
                if (_cachedData != null)
                {
#if DEBUG
                    Debug.LogWarning("[PlayerProficiency] 로드 실패했지만 기존 캐시 데이터를 반환합니다.");
#endif
                    _isLoading = false;
                    return _cachedData;
                }
                // 캐시도 없으면 null 반환 (빈 데이터 생성하지 않음)
                _isLoading = false;
                return null;
            }
            finally
            {
                // 모든 경로에서 플래그 해제 보장
                _isLoading = false;
            }
        }

        /// <summary>
        /// 데이터 저장
        /// </summary>
        /// <param name="createBackup">백업 파일 생성 여부</param>
        public void SaveData(bool createBackup = false)
        {
            if (_cachedData == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] SaveData: 캐시된 데이터가 없어서 저장하지 않습니다.");
#endif
                return;
            }

            try
            {
                // 주의: GetData()가 임시 빈 데이터를 반환한 경우, 이 데이터는 _cachedData가 아니므로
                // SaveData()는 _cachedData를 저장하므로 임시 빈 데이터의 변경사항은 저장되지 않음
                // 하지만 이는 의도된 동작이며, 다음 GetData() 호출 시 정상적인 데이터를 반환하므로 문제 없음
                
                // 새로 생성된 빈 데이터는 저장하지 않음 (실제 데이터가 추가된 후에만 저장)
                // 하지만 로드된 데이터가 있으면 무조건 저장 (기존 데이터 보존)
                // 주의: TrackKill, TrackHeadshot, TrackDamage 등이 호출되면 itemStats에 데이터가 추가되므로
                // HasValidData()가 true를 반환해야 하지만, 타이밍 이슈로 false를 반환할 수 있음
                // 따라서 _isNewlyCreated가 true이더라도 milestoneStats.itemStats에 데이터가 있으면 저장
                if (_isNewlyCreated && !HasValidData(_cachedData))
                {
                    // milestoneStats.itemStats에 데이터가 있는지 확인 (타이밍 이슈 대응)
                    if (_cachedData.milestoneStats?.itemStats != null && _cachedData.milestoneStats.itemStats.Count > 0)
                    {
                        // itemStats에 데이터가 있으면 유효한 데이터로 간주하여 저장
#if DEBUG
                        Debug.Log("[PlayerProficiency] SaveData: 새로 생성된 데이터이지만 itemStats에 데이터가 있어서 저장합니다.");
#endif
                        // _isNewlyCreated를 false로 설정하여 다음 저장 시 정상 처리
                        _isNewlyCreated = false;
                    }
                    else
                    {
#if DEBUG
                        Debug.Log("[PlayerProficiency] SaveData: 새로 생성된 빈 데이터이므로 저장하지 않습니다.");
#endif
                        return;
                    }
                }
                
                // 추가 검증: 다른 총기의 기록이 초기화되지 않았는지 확인
                // (이미 위에서 처리되지만, 추가 안전장치)
                if (_cachedData.milestoneStats?.itemStats != null)
                {
                    // itemStats에 데이터가 있으면 저장 (다른 총기의 기록 보존)
#if DEBUG
                    int totalItemStats = _cachedData.milestoneStats.itemStats.Count;
                    int totalKills = 0;
                    int totalHeadshots = 0;
                    int totalDamage = 0;
                    foreach (var itemStat in _cachedData.milestoneStats.itemStats.Values)
                    {
                        totalKills += itemStat.kills;
                        totalHeadshots += itemStat.headshots;
                        totalDamage += itemStat.damage;
                    }
                    Debug.Log($"[PlayerProficiency] SaveData: 저장 전 마일스톤 통계 확인 - itemStatsCount={totalItemStats}, kills={totalKills}, headshots={totalHeadshots}, damage={totalDamage}");
#endif
                }
                
                // playerId 업데이트
                try
                {
                    int currentSlot = SavesSystem.CurrentSlot;
                    _cachedData.playerId = currentSlot.ToString();
#if DEBUG
                    Debug.Log($"[PlayerProficiency] SaveData: 현재 슬롯 {currentSlot}로 playerId 업데이트");
#endif
                }
                catch (Exception slotEx)
                {
                    Debug.LogError($"[PlayerProficiency] SaveData: 슬롯 번호 가져오기 실패: {slotEx.Message}");
                    // 슬롯 번호를 가져오지 못해도 저장은 시도
                }
                
                // 저장 전 데이터 확인 (디버그)
#if DEBUG
                var freePointSystem = PlayerProficiencySystem.Instance?.GetFreePointSystem();
                int freePoints = freePointSystem != null ? freePointSystem.GetFreePoints() : 0;
                Debug.Log($"[PlayerProficiency] 저장 전 데이터 확인 - 달성 목표: {GetAchievedGoalsCount(_cachedData)}개, " +
                         $"마일스톤 통계: {_cachedData.milestoneStats?.itemStats?.Count ?? 0}개, " +
                         $"최고 데미지 기록: {_cachedData.maxDamageRecords?.Count ?? 0}개, " +
                         $"자유 포인트: {freePoints}, " +
                         $"슬롯: {SavesSystem.CurrentSlot}, " +
                         $"파일 경로: {SavesSystem.CurrentFilePath}, " +
                         $"키: {SAVE_KEY}");
#endif
                
                // SavesSystem을 사용하여 데이터 저장
                try
                {
                    SavesSystem.Save(SAVE_KEY, _cachedData);
#if DEBUG
                    Debug.Log($"[PlayerProficiency] SavesSystem.Save 호출 완료 - 키: {SAVE_KEY}");
#endif
                }
                catch (Exception saveEx)
                {
                    Debug.LogError($"[PlayerProficiency] SavesSystem.Save 호출 실패: {saveEx.Message}\n{saveEx.StackTrace}");
                    throw; // 예외를 다시 던져서 상위에서 처리
                }
                
                // 저장 후에는 더 이상 새로 생성된 데이터가 아님
                _isNewlyCreated = false;
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] 데이터 저장 완료: 달성 목표 {GetAchievedGoalsCount(_cachedData)}개, 마일스톤 통계 {_cachedData.milestoneStats?.itemStats?.Count ?? 0}개");
                
                // 저장 후 즉시 다시 로드해서 확인 (디버그용)
                try
                {
                    var verifyData = SavesSystem.Load<PlayerProficiencyData>(SAVE_KEY);
                    if (verifyData != null)
                    {
                        Debug.Log($"[PlayerProficiency] 저장 후 검증 로드 - 달성 목표: {GetAchievedGoalsCount(verifyData)}개, " +
                                 $"마일스톤 통계: {verifyData.milestoneStats?.itemStats?.Count ?? 0}개");
                        if (GetAchievedGoalsCount(_cachedData) != GetAchievedGoalsCount(verifyData) ||
                            (_cachedData.milestoneStats?.itemStats?.Count ?? 0) != (verifyData.milestoneStats?.itemStats?.Count ?? 0))
                        {
                            Debug.LogError("[PlayerProficiency] 저장 후 검증 실패! 저장된 데이터와 로드된 데이터가 일치하지 않습니다!");
                        }
                    }
                    else
                    {
                        Debug.LogError("[PlayerProficiency] 저장 후 검증 실패! 데이터를 로드할 수 없습니다!");
                    }
                }
                catch (Exception verifyEx)
                {
                    Debug.LogError($"[PlayerProficiency] 저장 후 검증 중 오류: {verifyEx.Message}");
                }
#endif
                
                // 배치 저장 플래그 리셋
                _saveScheduled = false;
                _lastSaveRequestTime = 0f;
                
                // 백업 생성 (요청된 경우)
                if (createBackup)
                {
                    CreateBackup();
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 데이터 저장 실패: {ex}");
            }
        }
        
        /// <summary>
        /// 배치 저장 예약 (지연 저장)
        /// 여러 업데이트를 배치로 처리하여 성능 최적화
        /// </summary>
        public void ScheduleSave()
        {
            _saveScheduled = true;
            _lastSaveRequestTime = Time.time;
            
            // 코루틴을 사용하여 지연 저장 (MonoBehaviour가 필요하므로 대신 Update에서 처리)
            // 여기서는 즉시 저장하지 않고, 다음 Update에서 처리하도록 플래그만 설정
        }
        
        /// <summary>
        /// 배치 저장 처리 (Update에서 호출)
        /// </summary>
        public void ProcessScheduledSave()
        {
            if (!_saveScheduled || _cachedData == null)
                return;
            
            // 마지막 저장 요청 후 일정 시간이 지났으면 저장
            if (Time.time - _lastSaveRequestTime >= SAVE_DELAY)
            {
                SaveData();
            }
        }

        /// <summary>
        /// 데이터 마이그레이션
        /// 버전 1 -> 2: 구조 개선 (weaponMaxLevels를 milestoneStats로 이동, achievedGoals 형식 변경)
        /// 버전 2 -> 3: statBoostGoals 구조화 (아이템 타입별로 구조화)
        /// </summary>
        private PlayerProficiencyData MigrateData(PlayerProficiencyData oldData)
        {
            if (oldData == null)
                return oldData;

#if DEBUG
            Debug.Log($"[PlayerProficiency] 데이터 마이그레이션 시작: 버전 {oldData.dataVersion} -> {CURRENT_DATA_VERSION}");
#endif

            // 버전 1 -> 2 마이그레이션
            if (oldData.dataVersion == 1)
            {
                // 리플렉션을 사용하여 제거된 필드에 접근
                var dataType = typeof(PlayerProficiencyData);
                
                // 1. weaponMaxLevels의 데이터를 milestoneStats.itemStats에 maxLevel로 이동
                var weaponMaxLevelsField = dataType.GetField("weaponMaxLevels", 
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (weaponMaxLevelsField != null)
                {
                    var weaponMaxLevels = weaponMaxLevelsField.GetValue(oldData) as Dictionary<string, int>;
                    if (weaponMaxLevels != null)
                    {
                        foreach (var kvp in weaponMaxLevels)
                        {
                            string weaponId = kvp.Key; // TypeID (문자열)
                            int maxLevel = kvp.Value;

                            // milestoneStats.itemStats에 해당 TypeID의 통계가 있는지 확인
                            if (oldData.milestoneStats != null && oldData.milestoneStats.itemStats != null)
                            {
                                if (oldData.milestoneStats.itemStats.ContainsKey(weaponId))
                                {
                                    // 기존 통계가 있으면 maxLevel 업데이트
                                    var itemStats = oldData.milestoneStats.itemStats[weaponId];
                                    if (itemStats.maxLevel < maxLevel)
                                    {
                                        itemStats.maxLevel = maxLevel;
                                    }
                                }
                                else
                                {
                                    // 통계가 없으면 새로 생성
                                    var newItemStats = new ItemMilestoneStats
                                    {
                                        uniqueId = weaponId,
                                        itemId = int.TryParse(weaponId, out int parsedId) ? parsedId : 0,
                                        weaponType = "", // 나중에 무기에서 가져올 수 있으면 업데이트
                                        maxLevel = maxLevel,
                                        maxStatBoosts = new Dictionary<int, float>()
                                    };
                                    oldData.milestoneStats.itemStats[weaponId] = newItemStats;
                                }
                            }
                        }
#if DEBUG
                        Debug.Log($"[PlayerProficiency] weaponMaxLevels {weaponMaxLevels.Count}개 항목을 milestoneStats로 이동");
#endif
                    }
                }

                // 2. weaponLevel101Achievements의 데이터를 achievedGoals로 이동
                var weaponLevel101AchievementsField = dataType.GetField("weaponLevel101Achievements", 
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (weaponLevel101AchievementsField != null)
                {
                    var weaponLevel101Achievements = weaponLevel101AchievementsField.GetValue(oldData) as Dictionary<string, int>;
                    if (weaponLevel101Achievements != null)
                    {
                        foreach (var kvp in weaponLevel101Achievements)
                        {
                            string weaponId = kvp.Key;
                            int lastLevel = kvp.Value;
                            
                            // 101레벨 달성 기록을 achievedGoals에 추가
                            // 리플렉션을 사용하여 Dictionary<string, bool> 타입의 achievedGoals 확인
                            string goalId101 = $"weapon_101_level_{weaponId}";
                            var achievedGoalsField = dataType.GetField("achievedGoals", 
                                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                            if (achievedGoalsField != null)
                            {
                                var oldAchievedGoals = achievedGoalsField.GetValue(oldData) as Dictionary<string, bool>;
                                if (oldAchievedGoals != null && !oldAchievedGoals.ContainsKey(goalId101))
                                {
                                    oldAchievedGoals[goalId101] = true;
                                }
                            }
                        }
#if DEBUG
                        Debug.Log($"[PlayerProficiency] weaponLevel101Achievements {weaponLevel101Achievements.Count}개 항목을 achievedGoals로 이동");
#endif
                    }
                }

                // 3. ItemMilestoneStats의 maxStatBoosts 초기화
                if (oldData.milestoneStats != null && oldData.milestoneStats.itemStats != null)
                {
                    foreach (var itemStat in oldData.milestoneStats.itemStats.Values)
                    {
                        if (itemStat.maxStatBoosts == null)
                        {
                            itemStat.maxStatBoosts = new Dictionary<int, float>();
                        }
                    }
                }

#if DEBUG
                Debug.Log($"[PlayerProficiency] 데이터 마이그레이션 완료 (버전 1 -> 2)");
#endif
            }

            // 버전 2 -> 3 마이그레이션: statBoostGoals 구조화
            if (oldData.dataVersion == 2)
            {
                // 리플렉션을 사용하여 Dictionary<string, bool> 타입의 achievedGoals 확인
                var dataType = typeof(PlayerProficiencyData);
                var achievedGoalsField = dataType.GetField("achievedGoals", 
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                
                if (achievedGoalsField != null)
                {
                    var oldAchievedGoals = achievedGoalsField.GetValue(oldData) as Dictionary<string, bool>;
                    if (oldAchievedGoals != null && oldAchievedGoals.Count > 0)
                    {
                        // statBoostGoals 필드 확인
                        var statBoostGoalsField = dataType.GetField("statBoostGoals", 
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                        
                        if (statBoostGoalsField != null)
                        {
                            var statBoostGoals = statBoostGoalsField.GetValue(oldData) as Dictionary<string, Dictionary<string, Dictionary<string, bool>>>;
                            if (statBoostGoals == null)
                            {
                                statBoostGoals = new Dictionary<string, Dictionary<string, Dictionary<string, bool>>>();
                                statBoostGoalsField.SetValue(oldData, statBoostGoals);
                            }
                            
                            int migratedCount = 0;
                            
                            foreach (var kvp in oldAchievedGoals)
                            {
                                string goalId = kvp.Key;
                                bool achieved = kvp.Value;
                                
                                // stat_boost로 시작하는 키만 처리
                                if (goalId.StartsWith("stat_boost_") && achieved)
                                {
                                    // 형식: "stat_boost_{statHash}_{percentage}_{weaponId}"
                                    string[] parts = goalId.Split('_');
                                    if (parts.Length >= 5)
                                    {
                                        try
                                        {
                                            string statHashStr = parts[2];
                                            string percentage = parts[3];
                                            string weaponId = parts[4];
                                            
                                            if (!statBoostGoals.ContainsKey(weaponId))
                                            {
                                                statBoostGoals[weaponId] = new Dictionary<string, Dictionary<string, bool>>();
                                            }
                                            
                                            if (!statBoostGoals[weaponId].ContainsKey(statHashStr))
                                            {
                                                statBoostGoals[weaponId][statHashStr] = new Dictionary<string, bool>();
                                            }
                                            
                                            statBoostGoals[weaponId][statHashStr][percentage] = true;
                                            migratedCount++;
                                        }
                                        catch (Exception ex)
                                        {
#if DEBUG
                                            Debug.LogWarning($"[PlayerProficiency] 마이그레이션 중 오류 (goalId: {goalId}): {ex.Message}");
#endif
                                        }
                                    }
                                }
                            }
                            
#if DEBUG
                            Debug.Log($"[PlayerProficiency] statBoostGoals 마이그레이션 완료: {migratedCount}개 항목 변환");
#endif
                        }
                    }
                }
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] 데이터 마이그레이션 완료 (버전 2 -> 3)");
#endif
            }
            
            // 버전 3 -> 4 마이그레이션: achievedGoals 구조화 (statBoostGoals를 achievedGoals.statBoost로 통합)
            if (oldData.dataVersion == 3)
            {
                // 리플렉션을 사용하여 statBoostGoals 필드 확인
                var dataType = typeof(PlayerProficiencyData);
                var statBoostGoalsField = dataType.GetField("statBoostGoals", 
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                
                if (statBoostGoalsField != null)
                {
                    var oldStatBoostGoals = statBoostGoalsField.GetValue(oldData) as Dictionary<string, Dictionary<string, Dictionary<string, bool>>>;
                    
                    // 리플렉션을 사용하여 achievedGoals 필드 확인
                    var achievedGoalsField = dataType.GetField("achievedGoals", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                    var oldAchievedGoals = achievedGoalsField?.GetValue(oldData) as Dictionary<string, bool>;
                    
                    // 새로운 구조로 변환
                    var newAchievedGoals = new AchievedGoalsData();
                    
                    // statBoostGoals를 achievedGoals.statBoost로 이동
                    if (oldStatBoostGoals != null)
                    {
                        newAchievedGoals.statBoost = oldStatBoostGoals;
                    }
                    else
                    {
                        newAchievedGoals.statBoost = new Dictionary<string, Dictionary<string, Dictionary<string, bool>>>();
                    }
                    
                    // 기존 achievedGoals에서 stat_boost가 아닌 항목들을 otherGoals로 이동
                    // 새로운 구조: otherGoals[weaponId][goalType] = true
                    if (oldAchievedGoals != null)
                    {
                        newAchievedGoals.otherGoals = new Dictionary<string, Dictionary<string, bool>>();
                        foreach (var kvp in oldAchievedGoals)
                        {
                            if (!kvp.Key.StartsWith("stat_boost_"))
                            {
                                // goalId에서 weaponId와 goalType 추출
                                string weaponId = "";
                                string goalType = "";
                                
                                // 레벨 목표: "weapon_100_level_783"
                                if (kvp.Key.StartsWith("weapon_") && kvp.Key.Contains("_level_"))
                                {
                                    string[] parts = kvp.Key.Split('_');
                                    if (parts.Length >= 4)
                                    {
                                        weaponId = parts[3];
                                        goalType = $"{parts[0]}_{parts[1]}_{parts[2]}";
                                    }
                                }
                                // 마일스톤 목표: "total_kills_pst" -> weaponType을 weaponId로 변환
                                else if (kvp.Key.StartsWith("total_"))
                                {
                                    string[] parts = kvp.Key.Split('_');
                                    if (parts.Length >= 3)
                                    {
                                        string weaponType = parts[2]; // "pst"
                                        goalType = $"{parts[0]}_{parts[1]}"; // "total_kills"
                                        
                                        // weaponType에 해당하는 첫 번째 무기의 TypeID 찾기
                                        weaponId = weaponType; // 기본값: weaponType 그대로 사용
                                        
                                        // milestoneStats에서 weaponType에 해당하는 첫 번째 무기 찾기
                                        if (oldData.milestoneStats?.itemStats != null)
                                        {
                                            foreach (var itemStats in oldData.milestoneStats.itemStats.Values)
                                            {
                                                if (itemStats.weaponType == weaponType)
                                                {
                                                    weaponId = itemStats.uniqueId; // TypeID 문자열
                                                    break;
                                                }
                                            }
                                        }
                                    }
                                }
                                
                                // 파싱 실패 시 기존 goalId를 그대로 사용 (마이그레이션 호환성)
                                if (string.IsNullOrEmpty(weaponId) || string.IsNullOrEmpty(goalType))
                                {
                                    weaponId = kvp.Key;
                                    goalType = kvp.Key;
                                }
                                
                                if (!newAchievedGoals.otherGoals.ContainsKey(weaponId))
                                {
                                    newAchievedGoals.otherGoals[weaponId] = new Dictionary<string, bool>();
                                }
                                
                                newAchievedGoals.otherGoals[weaponId][goalType] = kvp.Value;
                            }
                        }
                    }
                    else
                    {
                        newAchievedGoals.otherGoals = new Dictionary<string, Dictionary<string, bool>>();
                    }
                    
                    // achievedGoals 필드 업데이트
                    if (achievedGoalsField != null)
                    {
                        achievedGoalsField.SetValue(oldData, newAchievedGoals);
                    }
                    
#if DEBUG
                    int statBoostCount = newAchievedGoals.statBoost != null ? 
                        newAchievedGoals.statBoost.Sum(w => w.Value.Sum(s => s.Value.Count)) : 0;
                    Debug.Log($"[PlayerProficiency] achievedGoals 구조화 마이그레이션 완료: statBoost {statBoostCount}개, otherGoals {newAchievedGoals.otherGoals.Count}개");
#endif
                }
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] 데이터 마이그레이션 완료 (버전 3 -> 4)");
#endif
            }

            // 버전 업데이트
            oldData.dataVersion = CURRENT_DATA_VERSION;
            return oldData;
        }
        
        /// <summary>
        /// 데이터 검증 및 초기화
        /// </summary>
        private void ValidateAndInitializeData(PlayerProficiencyData data)
        {
            if (data == null)
                return;
            
            // Dictionary 초기화 확인 (null인 경우에만 새로 생성, 기존 데이터는 유지)
            if (data.achievedGoals == null)
            {
                data.achievedGoals = new AchievedGoalsData();
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] achievedGoals가 null이어서 새로 생성했습니다.");
#endif
            }
            
            if (data.achievedGoals.statBoost == null)
            {
                data.achievedGoals.statBoost = new Dictionary<string, Dictionary<string, Dictionary<string, bool>>>();
            }
            
            if (data.achievedGoals.otherGoals == null)
            {
                data.achievedGoals.otherGoals = new Dictionary<string, Dictionary<string, bool>>();
            }
            
            if (data.maxDamageRecords == null)
            {
                data.maxDamageRecords = new System.Collections.Generic.Dictionary<string, MaxDamageRecord>();
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] maxDamageRecords가 null이어서 새로 생성했습니다.");
#endif
            }
            
            if (data.milestoneStats == null)
            {
                data.milestoneStats = new PlayerMilestoneStats();
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] milestoneStats가 null이어서 새로 생성했습니다.");
#endif
            }
            
            // achievedGoals.statBoost 초기화 확인 (이미 위에서 처리됨)
            
            if (data.milestoneStats.itemStats == null)
            {
                data.milestoneStats.itemStats = new System.Collections.Generic.Dictionary<string, ItemMilestoneStats>();
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] milestoneStats.itemStats가 null이어서 새로 생성했습니다.");
#endif
            }
            
            // ItemMilestoneStats의 maxStatBoosts 초기화 확인
            foreach (var itemStat in data.milestoneStats.itemStats.Values)
            {
                if (itemStat.maxStatBoosts == null)
                {
                    itemStat.maxStatBoosts = new System.Collections.Generic.Dictionary<int, float>();
                }
            }
            
            // 모든 등록된 아이템 타입별로 마일스톤 목표 키를 미리 생성 (false로 초기화)
            InitializeMilestoneGoalsForAllWeapons(data);
        }
        
        /// <summary>
        /// 모든 등록된 아이템 타입별로 마일스톤 목표 키를 미리 생성
        /// 각 총기별로 동일한 마일스톤 목표를 가지도록 함
        /// </summary>
        private void InitializeMilestoneGoalsForAllWeapons(PlayerProficiencyData data)
        {
            if (data == null || data.milestoneStats?.itemStats == null)
                return;
            
            // GoalSystem에서 목표 정의 가져오기
            var goalSystem = PlayerProficiencySystem.Instance?.GetGoalSystem();
            if (goalSystem == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] InitializeMilestoneGoalsForAllWeapons: GoalSystem이 null입니다. 나중에 다시 시도합니다.");
#endif
                return;
            }
            
            // 모든 마일스톤 목표 정의 가져오기
            var allGoals = goalSystem.GetAllGoalDefinitions();
            if (allGoals == null || allGoals.Count == 0)
                return;
            
            // weaponType별로 그룹화
            var goalsByWeaponType = new Dictionary<string, List<GoalDefinition>>();
            foreach (var goal in allGoals)
            {
                // 마일스톤 목표만 처리 (TotalKills, TotalHeadshots, TotalMeleeAttacks, TotalDamage)
                if (goal.goalType == GoalType.TotalKills || 
                    goal.goalType == GoalType.TotalHeadshots || 
                    goal.goalType == GoalType.TotalMeleeAttacks || 
                    goal.goalType == GoalType.TotalDamage)
                {
                    if (!string.IsNullOrEmpty(goal.targetGunType))
                    {
                        if (!goalsByWeaponType.ContainsKey(goal.targetGunType))
                        {
                            goalsByWeaponType[goal.targetGunType] = new List<GoalDefinition>();
                        }
                        goalsByWeaponType[goal.targetGunType].Add(goal);
                    }
                }
            }
            
            // 각 weaponId에 대해 마일스톤 목표 키 생성
            int initializedCount = 0;
            int initializedStatBoostCount = 0;
            foreach (var itemStat in data.milestoneStats.itemStats.Values)
            {
                if (string.IsNullOrEmpty(itemStat.weaponType) || string.IsNullOrEmpty(itemStat.uniqueId))
                    continue;
                
                string weaponId = itemStat.uniqueId;
                
                // 해당 weaponType에 대한 마일스톤 목표 가져오기
                if (goalsByWeaponType.ContainsKey(itemStat.weaponType))
                {
                    foreach (var goal in goalsByWeaponType[itemStat.weaponType])
                    {
                        // goalId에서 goalType 추출
                        // 예: "total_kills_pst" -> goalType: "total_kills"
                        string goalType = "";
                        if (goal.goalId.StartsWith("total_"))
                        {
                            string[] parts = goal.goalId.Split('_');
                            if (parts.Length >= 2)
                            {
                                goalType = $"{parts[0]}_{parts[1]}";
                            }
                        }
                        
                        if (string.IsNullOrEmpty(goalType))
                            continue;
                        
                        // 키가 없으면 false로 초기화
                        if (!data.achievedGoals.otherGoals.ContainsKey(weaponId))
                        {
                            data.achievedGoals.otherGoals[weaponId] = new Dictionary<string, bool>();
                        }
                        
                        if (!data.achievedGoals.otherGoals[weaponId].ContainsKey(goalType))
                        {
                            data.achievedGoals.otherGoals[weaponId][goalType] = false;
                            initializedCount++;
#if DEBUG
                            Debug.Log($"[PlayerProficiency] 마일스톤 목표 키 초기화: weaponId={weaponId}, goalType={goalType}, weaponType={itemStat.weaponType}");
#endif
                        }
                    }
                }
                
                // 스탯 강화 목표 초기화
                // Item 객체를 찾아서 사용 가능한 스탯 목록 가져오기
                Item? weapon = FindItemByTypeId(itemStat.itemId);
                List<int>? availableStats = null;
                bool isMelee = false;
                
                if (weapon != null)
                {
                    // Item을 찾았으면 실제 스탯 목록 가져오기
                    availableStats = StatBoostSystem.GetAvailableIncreaseStats(weapon);
                    isMelee = GunHelper.IsMeleeWeapon(weapon);
                }
                else
                {
                    // Item을 찾지 못했으면 weaponType을 기반으로 일반적인 스탯 목록 사용
                    if (itemStat.weaponType == "Melee")
                    {
                        // 근접무기: MeleeWeaponStats 사용
                        availableStats = StatBoostSystem.GetMeleeWeaponStats().ToList();
                        isMelee = true;
                    }
                    else
                    {
                        // 총기: 일반적인 총기 스탯 목록 사용
                        // Item을 찾지 못한 경우이므로 일반적인 스탯 목록 사용
                        availableStats = GetDefaultGunStats();
                        isMelee = false;
                    }
                }
                
                if (availableStats != null && availableStats.Count > 0)
                {
                    // statBoost 초기화 확인
                    if (!data.achievedGoals.statBoost.ContainsKey(weaponId))
                    {
                        data.achievedGoals.statBoost[weaponId] = new Dictionary<string, Dictionary<string, bool>>();
                    }
                    
                    foreach (var statHash in availableStats)
                    {
                        string statHashStr = statHash.ToString();
                        
                        if (!data.achievedGoals.statBoost[weaponId].ContainsKey(statHashStr))
                        {
                            data.achievedGoals.statBoost[weaponId][statHashStr] = new Dictionary<string, bool>();
                        }
                        
                        // 근접무기: 40%, 50% 목표
                        // 총기: 50% 목표만
                        if (isMelee)
                        {
                            if (!data.achievedGoals.statBoost[weaponId][statHashStr].ContainsKey("40"))
                            {
                                data.achievedGoals.statBoost[weaponId][statHashStr]["40"] = false;
                                initializedStatBoostCount++;
                            }
                            if (!data.achievedGoals.statBoost[weaponId][statHashStr].ContainsKey("50"))
                            {
                                data.achievedGoals.statBoost[weaponId][statHashStr]["50"] = false;
                                initializedStatBoostCount++;
                            }
                        }
                        else
                        {
                            // 총기: 50% 목표만
                            if (!data.achievedGoals.statBoost[weaponId][statHashStr].ContainsKey("50"))
                            {
                                data.achievedGoals.statBoost[weaponId][statHashStr]["50"] = false;
                                initializedStatBoostCount++;
                            }
                        }
                    }
                }
            }
            
#if DEBUG
            if (initializedCount > 0 || initializedStatBoostCount > 0)
            {
                Debug.Log($"[PlayerProficiency] InitializeMilestoneGoalsForAllWeapons: 마일스톤 목표 {initializedCount}개, 스탯 강화 목표 {initializedStatBoostCount}개를 초기화했습니다.");
            }
#endif
        }
        
        /// <summary>
        /// 총기의 기본 스탯 목록 가져오기 (Item을 찾지 못한 경우 사용)
        /// </summary>
        private List<int> GetDefaultGunStats()
        {
            // 일반적인 총기 스탯 목록 (StatBoostSystem의 allPossibleStats 기반)
            // ExcludedStats는 제외하고, 일반적으로 사용 가능한 스탯만 포함
            return new List<int>
            {
                "Damage".GetHashCode(),
                "CritDamageFactor".GetHashCode(),
                "BulletSpeed".GetHashCode(),
                "BulletDistance".GetHashCode(),
                "MoveSpeedMultiplier".GetHashCode(),
                "AdsWalkSpeedMultiplier".GetHashCode(),
                "SoundRange".GetHashCode(),
                "ShootSpeed".GetHashCode(),
                "Capacity".GetHashCode(),
                "ReloadTime".GetHashCode(),
                "ADSTime".GetHashCode(),
                "ScatterFactor".GetHashCode(),
                "ScatterFactorADS".GetHashCode(),
                "RecoilScaleV".GetHashCode(),
                "RecoilScaleH".GetHashCode()
            };
        }
        
        /// <summary>
        /// TypeID로 Item 객체 찾기 (인벤토리 및 슬롯에서 검색)
        /// </summary>
        private Item? FindItemByTypeId(int typeId)
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return null;
                
                // 인벤토리에서 검색
                if (player.CharacterItem.Inventory != null)
                {
                    var inventoryContent = player.CharacterItem.Inventory.Content;
                    if (inventoryContent != null)
                    {
                        foreach (var item in inventoryContent)
                        {
                            if (item != null && item.TypeID == typeId)
                            {
                                return item;
                            }
                        }
                    }
                }
                
                // 슬롯에서 검색
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && slot.Content.TypeID == typeId)
                        {
                            return slot.Content;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.LogWarning($"[PlayerProficiency] FindItemByTypeId 오류: {ex.Message}");
#endif
            }
            
            return null;
        }

        /// <summary>
        /// 인벤토리의 무기들로부터 초기 데이터 설정
        /// 최초 데이터 생성 시 인벤토리에 있는 무기들의 레벨과 강화 수치를 읽어서 초기값으로 설정
        /// </summary>
        public void InitializeDataFromInventory(PlayerProficiencyData data)
        {
            if (data == null)
                return;

            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                {
#if DEBUG
                    Debug.Log("[PlayerProficiency] InitializeDataFromInventory: 플레이어 또는 CharacterItem이 null입니다.");
#endif
                    return;
                }

                var processedWeapons = new HashSet<int>(); // TypeID 기준 중복 제거
                var weapons = new List<Item>();

                // 인벤토리의 모든 무기 확인
                if (player.CharacterItem.Inventory != null)
                {
                    var inventoryContent = player.CharacterItem.Inventory.Content;
                    if (inventoryContent != null)
                    {
                        foreach (var item in inventoryContent)
                        {
                            if (item != null && GunHelper.IsWeapon(item) && !processedWeapons.Contains(item.TypeID))
                            {
                                weapons.Add(item);
                                processedWeapons.Add(item.TypeID);
                            }
                        }
                    }
                }

                // 슬롯의 아이템 확인
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && GunHelper.IsWeapon(slot.Content) && !processedWeapons.Contains(slot.Content.TypeID))
                        {
                            weapons.Add(slot.Content);
                            processedWeapons.Add(slot.Content.TypeID);
                        }
                    }
                }

                if (weapons.Count == 0)
                {
#if DEBUG
                    Debug.Log("[PlayerProficiency] InitializeDataFromInventory: 인벤토리에 무기가 없습니다.");
#endif
                    return;
                }

                var goalSystem = PlayerProficiencySystem.Instance?.GetGoalSystem();

                if (goalSystem == null)
                {
#if DEBUG
                    Debug.LogWarning("[PlayerProficiency] InitializeDataFromInventory: PlayerProficiencySystem 또는 GoalSystem이 null입니다.");
#endif
                    // goalSystem이 없어도 레벨 초기화는 가능하므로 경고만 출력하고 계속 진행
                }

                int initializedWeapons = 0;
                int initializedLevels = 0;
                int initializedStatBoosts = 0;

                foreach (var weapon in weapons)
                {
                    if (weapon == null)
                        continue;

                    string weaponId = weapon.TypeID.ToString(); // TypeID를 키로 사용

                    try
                    {
                        // 1. 무기 레벨 읽기 및 milestoneStats에 maxLevel 초기화
                        // Item.variables에서 직접 데이터 읽기 (초기화 시점에는 런타임 데이터가 아직 로드되지 않았을 수 있음)
                        var fullData = GunMaster.Helpers.ItemVariablesHelper.LoadProficiencyData(weapon);
                        if (fullData != null && fullData.proficiencyCount > 0)
                        {
                            // milestoneStats.itemStats에 레벨 저장 (TypeID를 키로 사용)
                            if (!data.milestoneStats.itemStats.ContainsKey(weaponId))
                            {
                                // 통계가 없으면 새로 생성
                                // 주의: 새로 생성할 때 kills, headshots, damage는 0으로 초기화됨 (기본값)
                                // 하지만 기존 통계가 있으면 절대 덮어쓰지 않음
                                var newItemStats = new ItemMilestoneStats
                                {
                                    uniqueId = weaponId,
                                    itemId = weapon.TypeID,
                                    weaponType = GunHelper.GetWeaponType(weapon) ?? "",
                                    maxLevel = fullData.proficiencyCount,
                                    maxStatBoosts = new Dictionary<int, float>()
                                    // kills, headshots, damage는 기본값 0으로 초기화됨
                                };
                                data.milestoneStats.itemStats[weaponId] = newItemStats;
                                initializedLevels++;
#if DEBUG
                                Debug.Log($"[PlayerProficiency] InitializeDataFromInventory: 새로 생성된 itemStats - weaponId={weaponId}, maxLevel={fullData.proficiencyCount}, kills=0, headshots=0, damage=0");
#endif
                            }
                            else
                            {
                                // 기존 통계가 있으면 maxLevel만 업데이트 (kills, headshots, damage는 절대 덮어쓰지 않음)
                                var itemStats = data.milestoneStats.itemStats[weaponId];
                                int oldKills = itemStats.kills;
                                int oldHeadshots = itemStats.headshots;
                                int oldDamage = itemStats.damage;
                                
                                if (itemStats.maxLevel < fullData.proficiencyCount)
                                {
                                    itemStats.maxLevel = fullData.proficiencyCount;
                                    initializedLevels++;
                                }
                                
#if DEBUG
                                // 기존 데이터가 보존되었는지 확인
                                if (itemStats.kills != oldKills || itemStats.headshots != oldHeadshots || itemStats.damage != oldDamage)
                                {
                                    Debug.LogError($"[PlayerProficiency] InitializeDataFromInventory: 기존 데이터가 덮어쓰여졌습니다! weaponId={weaponId}, kills: {oldKills} -> {itemStats.kills}, headshots: {oldHeadshots} -> {itemStats.headshots}, damage: {oldDamage} -> {itemStats.damage}");
                                }
                                else
                                {
                                    Debug.Log($"[PlayerProficiency] InitializeDataFromInventory: 기존 데이터 보존 확인 - weaponId={weaponId}, kills={itemStats.kills}, headshots={itemStats.headshots}, damage={itemStats.damage}, maxLevel={itemStats.maxLevel}");
                                }
#endif
                            }
                        }

                        // 2. 스탯 강화 수치 확인 및 마일스톤 초기화
                        if (fullData != null && fullData.statBoosts != null && goalSystem != null)
                        {
                            var availableStats = StatBoostSystem.GetAvailableIncreaseStats(weapon);
                            if (availableStats != null && availableStats.Count > 0)
                            {
                                bool isMelee = GunHelper.IsMeleeWeapon(weapon);
                                
                                // milestoneStats.itemStats에 통계가 없으면 생성
                                if (!data.milestoneStats.itemStats.ContainsKey(weaponId))
                                {
                                    var newItemStats = new ItemMilestoneStats
                                    {
                                        uniqueId = weaponId,
                                        itemId = weapon.TypeID,
                                        weaponType = GunHelper.GetWeaponType(weapon) ?? "",
                                        maxLevel = 0,
                                        maxStatBoosts = new Dictionary<int, float>()
                                    };
                                    data.milestoneStats.itemStats[weaponId] = newItemStats;
                                }
                                
                                var itemStats = data.milestoneStats.itemStats[weaponId];

                                foreach (var statHash in availableStats)
                                {
                                    if (fullData.statBoosts.ContainsKey(statHash))
                                    {
                                        float currentBoost = fullData.statBoosts[statHash];
                                        
                                        // maxStatBoosts에 최대 강화 수치 저장
                                        if (!itemStats.maxStatBoosts.ContainsKey(statHash) || 
                                            itemStats.maxStatBoosts[statHash] < currentBoost)
                                        {
                                            itemStats.maxStatBoosts[statHash] = currentBoost;
                                        }
                                        
                                        // 정수 스탯인지 확인 (Capacity 등)
                                        bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
                                        
                                        if (isIntegerStat)
                                        {
                                            // 정수 스탯: 절대값 기준으로 판단 (+40, +50)
                                            // 근접무기: +40, +50 확인
                                            if (isMelee)
                                            {
#if DEBUG
                                                Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 정수 스탯 (근접무기): 무기={weaponId}, 스탯={statHash}, 절대강화량={currentBoost}, +40체크={currentBoost >= 40f}, +50체크={currentBoost >= 50f}");
#endif
                                                if (currentBoost >= 40f)
                                                {
                                                    if (!IsStatBoostGoalAchieved(data, weaponId, statHash, "40"))
                                                    {
                                                        SetStatBoostGoal(data, weaponId, statHash, "40", true);
                                                        initializedStatBoosts++;
#if DEBUG
                                                        Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 정수 스탯 +40 목표 달성 설정: 무기={weaponId}, 스탯={statHash}");
#endif
                                                    }
                                                }

                                                if (currentBoost >= 50f)
                                                {
                                                    if (!IsStatBoostGoalAchieved(data, weaponId, statHash, "50"))
                                                    {
                                                        SetStatBoostGoal(data, weaponId, statHash, "50", true);
                                                        initializedStatBoosts++;
#if DEBUG
                                                        Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 정수 스탯 +50 목표 달성 설정: 무기={weaponId}, 스탯={statHash}");
#endif
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                // 총기: +50만 확인
#if DEBUG
                                                Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 정수 스탯 (총기): 무기={weaponId}, 스탯={statHash}, 절대강화량={currentBoost}, +50체크={currentBoost >= 50f}");
#endif
                                                if (currentBoost >= 50f)
                                                {
                                                    if (!IsStatBoostGoalAchieved(data, weaponId, statHash, "50"))
                                                    {
                                                        SetStatBoostGoal(data, weaponId, statHash, "50", true);
                                                        initializedStatBoosts++;
#if DEBUG
                                                        Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 정수 스탯 +50 목표 달성 설정: 무기={weaponId}, 스탯={statHash}");
#endif
                                                    }
                                                }
                                            }
                                        }
                                        else
                                        {
                                            // 일반 스탯: 비율(%) 기준으로 판단
                                            // 감소 스탯인지 확인 (조준시간, 재장전시간 등)
                                            bool isDecreaseStat = StatBoostSystem.DecreaseStats.Contains(statHash);
                                            
                                            // 원본 값 가져오기 (fullData.originalStats에서 먼저 확인)
                                            float? originalValueNullable = null;
                                            
                                            // 먼저 저장된 데이터의 originalStats에서 가져오기
                                            if (fullData.originalStats != null && fullData.originalStats.ContainsKey(statHash))
                                            {
                                                originalValueNullable = fullData.originalStats[statHash];
                                            }
                                            
                                            // 없으면 현재 Stat의 BaseValue 사용
                                            if (!originalValueNullable.HasValue)
                                            {
                                                var originalStat = weapon.GetStat(statHash);
                                                if (originalStat != null)
                                                {
                                                    originalValueNullable = originalStat.BaseValue;
                                                }
                                            }
                                            
                                            float boostPercent;
                                            
                                            if (isDecreaseStat && originalValueNullable.HasValue && originalValueNullable.Value > 0f)
                                            {
                                                // 감소 스탯: 원본 값과 현재 값을 비교하여 실제 감소 비율 계산
                                                var currentStat = weapon.GetStat(statHash);
                                                float currentValue = currentStat?.BaseValue ?? originalValueNullable.Value;
                                                
                                                // 감소 비율 계산: (원본 - 현재) / 원본 * 100
                                                // 예: 원본 0.30, 현재 0.15이면 (0.30 - 0.15) / 0.30 * 100 = 50%
                                                boostPercent = ((originalValueNullable.Value - currentValue) / originalValueNullable.Value) * 100f;
                                                
#if DEBUG
                                                Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 감소 스탯: 무기={weaponId}, 스탯={statHash}, 원본값={originalValueNullable.Value}, 현재값={currentValue}, 감소비율={boostPercent}%, statBoosts값={currentBoost}%");
#endif
                                            }
                                            else
                                            {
                                                // 일반 증가 스탯: statBoosts에는 이미 비율(%)이 저장되어 있음
                                                // currentBoost가 이미 비율(%)이므로 그대로 사용
                                                boostPercent = currentBoost;
                                                
#if DEBUG
                                                Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 일반 증가 스탯: 무기={weaponId}, 스탯={statHash}, 강화비율={boostPercent}%, 원본값={originalValueNullable?.ToString() ?? "null"}");
#endif
                                            }

                                            // 근접무기: 40%, 50% 확인
                                            if (isMelee)
                                            {
                                                if (boostPercent >= 40f)
                                                {
                                                    if (!IsStatBoostGoalAchieved(data, weaponId, statHash, "40"))
                                                    {
                                                        SetStatBoostGoal(data, weaponId, statHash, "40", true);
                                                        initializedStatBoosts++;
#if DEBUG
                                                        Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 일반 스탯 40% 목표 달성 설정: 무기={weaponId}, 스탯={statHash}");
#endif
                                                    }
                                                }

                                                if (boostPercent >= 50f)
                                                {
                                                    if (!IsStatBoostGoalAchieved(data, weaponId, statHash, "50"))
                                                    {
                                                        SetStatBoostGoal(data, weaponId, statHash, "50", true);
                                                        initializedStatBoosts++;
#if DEBUG
                                                        Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 일반 스탯 50% 목표 달성 설정: 무기={weaponId}, 스탯={statHash}");
#endif
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                // 총기: 50%만 확인
                                                if (boostPercent >= 50f)
                                                {
                                                    if (!IsStatBoostGoalAchieved(data, weaponId, statHash, "50"))
                                                    {
                                                        SetStatBoostGoal(data, weaponId, statHash, "50", true);
                                                        initializedStatBoosts++;
#if DEBUG
                                                        Debug.Log($"[PlayerProficiency] InitializeDataFromInventory - 일반 스탯 50% 목표 달성 설정: 무기={weaponId}, 스탯={statHash}");
#endif
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        initializedWeapons++;
                    }
                    catch (Exception ex)
                    {
#if DEBUG
                        Debug.LogWarning($"[PlayerProficiency] InitializeDataFromInventory: 무기 {weapon.TypeID} 초기화 중 오류: {ex.Message}");
#endif
                    }
                }

#if DEBUG
                Debug.Log($"[PlayerProficiency] InitializeDataFromInventory: {initializedWeapons}개 무기 처리 완료 - 레벨: {initializedLevels}개, 스탯 강화: {initializedStatBoosts}개");
#endif

                // 데이터가 초기화되었으므로 저장 가능하도록 표시
                // 주의: _isNewlyCreated를 false로 설정하기 전에 MarkDataModified()를 호출해야 함
                // (MarkDataModified()는 _isNewlyCreated가 true일 때만 저장을 실행함)
                if (initializedLevels > 0 || initializedStatBoosts > 0)
                {
                    // 데이터가 실제로 초기화되었으므로 저장
                    // MarkDataModified()를 먼저 호출 (이 시점에 _isNewlyCreated가 true이면 저장됨)
                    MarkDataModified();
                }
                else if (initializedWeapons > 0)
                {
                    // 무기는 처리되었지만 레벨/스탯 강화가 없는 경우에도 저장 (나중에 데이터가 추가될 수 있도록)
                    // MarkDataModified()를 먼저 호출 (이 시점에 _isNewlyCreated가 true이면 저장됨)
                    MarkDataModified();
#if DEBUG
                    Debug.Log("[PlayerProficiency] InitializeDataFromInventory: 무기 처리 완료, 저장 예약");
#endif
                }
                
                // 초기화 시도 후에는 _isNewlyCreated 플래그를 false로 설정하여 저장 가능하도록 함
                // (MarkDataModified()가 호출되지 않았거나, _isNewlyCreated가 false였던 경우를 대비)
                if (_isNewlyCreated)
                {
                    _isNewlyCreated = false;
#if DEBUG
                    Debug.Log("[PlayerProficiency] InitializeDataFromInventory: 초기화 시도 완료, 저장 가능하도록 플래그 설정");
#endif
                    // 플래그를 해제했으므로, 데이터가 있으면 저장
                    if (HasValidData(data))
                    {
                        SaveData();
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.LogError($"[PlayerProficiency] InitializeDataFromInventory 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }

        /// <summary>
        /// 데이터 초기화 (테스트용)
        /// </summary>
        public void ResetData()
        {
            _cachedData = new PlayerProficiencyData
            {
                playerId = SavesSystem.CurrentSlot.ToString(),
                dataVersion = CURRENT_DATA_VERSION
            };
            SaveData();
        }

        /// <summary>
        /// 데이터가 새로 생성되었는지 확인
        /// </summary>
        public bool IsNewlyCreated()
        {
            return _isNewlyCreated;
        }

        /// <summary>
        /// 캐시 무효화 (슬롯 변경 시 호출)
        /// 주의: 이 메서드는 캐시만 무효화하며, 저장된 데이터는 보존됩니다.
        /// 다음 LoadData() 호출 시 저장된 데이터를 다시 로드합니다.
        /// 기존 캐시에 실제 데이터가 있으면 보존합니다 (절대 초기화하지 않음).
        /// </summary>
        public void InvalidateCache()
        {
            // 기존 캐시에 실제 데이터가 있으면 보존 (절대 초기화하지 않음)
            if (_cachedData != null && HasData(_cachedData))
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] InvalidateCache: 기존 캐시에 데이터가 있어서 보존합니다. 절대 초기화하지 않습니다.");
#endif
                // 슬롯 번호만 업데이트 (캐시는 보존)
                try
                {
                    _cachedSlot = SavesSystem.CurrentSlot;
                }
                catch
                {
                    _cachedSlot = -1;
                }
                return;
            }
            
            // 캐시에 데이터가 없거나 빈 데이터인 경우에만 무효화
            _cachedData = null;
            _cachedSlot = -1;
            // _isNewlyCreated는 유지하지 않음 (다음 로드 시 결정됨)
            _isNewlyCreated = false;
        }
        
        /// <summary>
        /// 데이터가 추가되었음을 표시 (새로 생성된 빈 데이터가 아님)
        /// 실제 데이터가 추가되면 호출하여 저장 가능하도록 만듭니다.
        /// </summary>
        public void MarkDataModified()
        {
            if (_isNewlyCreated)
            {
                _isNewlyCreated = false;
#if DEBUG
                Debug.Log("[PlayerProficiency] MarkDataModified: 데이터가 수정되어 저장 가능하도록 설정했습니다.");
#endif
                // 데이터가 수정되었으므로 저장
                SaveData();
            }
        }
        
        /// <summary>
        /// 백업 파일 생성 (PlayerProficiencyData 전체 저장)
        /// </summary>
        /// <param name="backupFileName">백업 파일명 (null이면 자동 생성)</param>
        /// <returns>생성된 백업 파일 경로</returns>
        public string? CreateBackup(string? backupFileName = null)
        {
            try
            {
                var data = GetData();
                if (data == null)
                {
                    Debug.LogError("[PlayerProficiency] 백업할 데이터가 없습니다.");
                    return null;
                }
                
                string persistentPath = Application.persistentDataPath;
                string modDataFolder = Path.Combine(persistentPath, "GunMaster", "PlayerProficiency");
                
                // 폴더 생성
                if (!Directory.Exists(modDataFolder))
                {
                    Directory.CreateDirectory(modDataFolder);
                }
                
                // 백업 파일명 생성
                if (string.IsNullOrEmpty(backupFileName))
                {
                    DateTime now = DateTime.Now;
                    int slot = SavesSystem.CurrentSlot;
                    backupFileName = $"player_proficiency_slot{slot}_{now:yyyyMMdd_HHmmss}.json";
                }
                
                string backupPath = Path.Combine(modDataFolder, backupFileName);
                
                // JSON 직렬화
                string json = JsonUtility.ToJson(data, true);
                
                // 파일 저장
                File.WriteAllText(backupPath, json);
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] 백업 파일 생성 완료: {backupFileName}");
#endif
                
                return backupPath;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 백업 파일 생성 실패: {ex}");
                return null;
            }
        }
        
        /// <summary>
        /// 백업 파일 목록 가져오기
        /// </summary>
        /// <param name="saveSlot">저장 슬롯 번호 (null이면 현재 슬롯)</param>
        /// <returns>백업 파일 정보 목록</returns>
        public List<(string FileName, DateTime BackupTime, long FileSize)> GetBackupFileList(int? saveSlot = null)
        {
            try
            {
                int targetSlot = saveSlot ?? SavesSystem.CurrentSlot;
                string persistentPath = Application.persistentDataPath;
                string modDataFolder = Path.Combine(persistentPath, "GunMaster", "PlayerProficiency");
                
                if (!Directory.Exists(modDataFolder))
                {
                    return new List<(string, DateTime, long)>();
                }
                
                string prefix = $"player_proficiency_slot{targetSlot}_";
                var backupFiles = Directory.GetFiles(modDataFolder, $"{prefix}*.json")
                    .Select(f => new FileInfo(f))
                    .Where(f => f.Name.StartsWith(prefix))
                    .OrderByDescending(f => f.LastWriteTime)
                    .ToList();
                
                return backupFiles.Select(f => (
                    FileName: f.Name,
                    BackupTime: f.LastWriteTime,
                    FileSize: f.Length
                )).ToList();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 백업 파일 목록 가져오기 실패: {ex}");
                return new List<(string, DateTime, long)>();
            }
        }
        
        /// <summary>
        /// 백업 파일에서 데이터 복원
        /// </summary>
        /// <param name="backupFileName">백업 파일명</param>
        /// <param name="saveSlot">저장 슬롯 번호 (null이면 현재 슬롯)</param>
        /// <param name="forceRestore">기존 데이터가 있어도 강제 복원할지 여부</param>
        /// <returns>복원 성공 여부</returns>
        public bool RestoreFromBackup(string backupFileName, int? saveSlot = null, bool forceRestore = false)
        {
            try
            {
                // 기존 데이터 확인
                if (!forceRestore)
                {
                    var existingData = SavesSystem.Load<PlayerProficiencyData>(SAVE_KEY);
                    if (existingData != null && HasData(existingData))
                    {
                        Debug.LogWarning("[PlayerProficiency] 기존 데이터가 존재하여 복원을 건너뜁니다. 강제 복원하려면 forceRestore=true를 사용하세요.");
                        return false;
                    }
                }
                
                int targetSlot = saveSlot ?? SavesSystem.CurrentSlot;
                string persistentPath = Application.persistentDataPath;
                string modDataFolder = Path.Combine(persistentPath, "GunMaster", "PlayerProficiency");
                string backupPath = Path.Combine(modDataFolder, backupFileName);
                
                if (!File.Exists(backupPath))
                {
                    Debug.LogError($"[PlayerProficiency] 백업 파일이 존재하지 않음: {backupFileName}");
                    return false;
                }
                
                // 백업 파일 읽기
                string json = File.ReadAllText(backupPath);
                PlayerProficiencyData? backupData = JsonUtility.FromJson<PlayerProficiencyData>(json);
                
                if (backupData == null)
                {
                    Debug.LogError($"[PlayerProficiency] 백업 파일 파싱 실패: {backupFileName}");
                    return false;
                }
                
                // 데이터 검증 및 초기화
                ValidateAndInitializeData(backupData);
                
                // playerId 업데이트
                backupData.playerId = SavesSystem.CurrentSlot.ToString();
                
                // 데이터 복원
                _cachedData = backupData;
                SaveData();
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] 백업 파일에서 복원 완료: {backupFileName}");
#endif
                
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 백업 파일 복원 실패: {ex}");
                return false;
            }
        }
        
        /// <summary>
        /// achievedGoals의 총 개수 가져오기 (statBoost + otherGoals)
        /// </summary>
        private static int GetAchievedGoalsCount(PlayerProficiencyData data)
        {
            if (data?.achievedGoals == null)
                return 0;
            
            int count = 0;
            
            // statBoost 목표 개수
            if (data.achievedGoals.statBoost != null)
            {
                foreach (var weaponKvp in data.achievedGoals.statBoost)
                {
                    foreach (var statKvp in weaponKvp.Value)
                    {
                        count += statKvp.Value.Count;
                    }
                }
            }
            
            // otherGoals 개수 (새로운 구조: otherGoals[weaponId][goalType])
            if (data.achievedGoals.otherGoals != null)
            {
                foreach (var weaponKvp in data.achievedGoals.otherGoals)
                {
                    if (weaponKvp.Value != null)
                    {
                        count += weaponKvp.Value.Count;
                    }
                }
            }
            
            return count;
        }
        
        /// <summary>
        /// 데이터가 존재하는지 확인
        /// </summary>
        private bool HasData(PlayerProficiencyData data)
        {
            if (data == null)
                return false;
            
            // 달성한 목표가 있거나
            if (GetAchievedGoalsCount(data) > 0)
                return true;
            
            // 마일스톤 통계가 있거나
            if (data.milestoneStats != null && data.milestoneStats.itemStats != null && data.milestoneStats.itemStats.Count > 0)
                return true;
            
            // 최고 데미지 기록이 있거나
            if (data.maxDamageRecords != null && data.maxDamageRecords.Count > 0)
                return true;
            
            return false;
        }
        
        /// <summary>
        /// 데이터가 유효한지 확인 (저장 가능한 데이터인지)
        /// 초기 생성된 빈 데이터는 저장하지 않음
        /// </summary>
        private bool HasValidData(PlayerProficiencyData data)
        {
            if (data == null)
                return false;
            
            // 실제 데이터가 있는지 확인
            return HasData(data);
        }
        
        /// <summary>
        /// 기타 목표 달성 여부 확인 (새로운 구조: otherGoals[weaponId][goalType])
        /// </summary>
        public static bool IsOtherGoalAchieved(PlayerProficiencyData data, string weaponId, string goalType)
        {
            if (data?.achievedGoals?.otherGoals == null)
                return false;
            
            if (!data.achievedGoals.otherGoals.ContainsKey(weaponId))
                return false;
            
            if (data.achievedGoals.otherGoals[weaponId] == null)
                return false;
            
            return data.achievedGoals.otherGoals[weaponId].ContainsKey(goalType) && 
                   data.achievedGoals.otherGoals[weaponId][goalType];
        }

        /// <summary>
        /// 스탯 강화 목표 달성 여부 확인 (구조화된 형식)
        /// achievedGoals.statBoost에서 확인
        /// </summary>
        public static bool IsStatBoostGoalAchieved(PlayerProficiencyData data, string weaponId, int statHash, string percentage)
        {
            if (data?.achievedGoals == null)
                return false;
            
            if (data.achievedGoals.statBoost == null)
                return false;
            
            if (!data.achievedGoals.statBoost.ContainsKey(weaponId))
                return false;
            
            string statHashStr = statHash.ToString();
            if (!data.achievedGoals.statBoost[weaponId].ContainsKey(statHashStr))
                return false;
            
            if (!data.achievedGoals.statBoost[weaponId][statHashStr].ContainsKey(percentage))
                return false;
            
            return data.achievedGoals.statBoost[weaponId][statHashStr][percentage];
        }
        
        /// <summary>
        /// 스탯 강화 목표 설정 (구조화된 형식)
        /// achievedGoals.statBoost에 저장
        /// </summary>
        public static void SetStatBoostGoal(PlayerProficiencyData data, string weaponId, int statHash, string percentage, bool achieved)
        {
            if (data == null)
                return;
            
            if (data.achievedGoals == null)
            {
                data.achievedGoals = new AchievedGoalsData();
            }
            
            if (data.achievedGoals.statBoost == null)
            {
                data.achievedGoals.statBoost = new Dictionary<string, Dictionary<string, Dictionary<string, bool>>>();
            }
            
            if (!data.achievedGoals.statBoost.ContainsKey(weaponId))
            {
                data.achievedGoals.statBoost[weaponId] = new Dictionary<string, Dictionary<string, bool>>();
            }
            
            string statHashStr = statHash.ToString();
            if (!data.achievedGoals.statBoost[weaponId].ContainsKey(statHashStr))
            {
                data.achievedGoals.statBoost[weaponId][statHashStr] = new Dictionary<string, bool>();
            }
            
            // 구조화된 필드에 명시적으로 값 설정 (true든 false든)
            data.achievedGoals.statBoost[weaponId][statHashStr][percentage] = achieved;
        }
    }
}
