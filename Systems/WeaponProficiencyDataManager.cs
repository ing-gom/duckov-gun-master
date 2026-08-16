using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using ItemStatsSystem;
using GunMaster.Helpers;
using GunMaster.Settings;

namespace GunMaster.Systems
{
    /// <summary>
    /// 총기 숙련도 데이터 저장/로드 관리자 (경험치 시스템 기반)
    /// 바이너리 형식(.dat)으로 각 총기별 숙련도 데이터를 저장합니다.
    /// 기존 JSON 파일이 있으면 자동으로 마이그레이션합니다.
    /// </summary>
    public class WeaponProficiencyDataManager
    {
        private static WeaponProficiencyDataManager? _instance;
        public static WeaponProficiencyDataManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new WeaponProficiencyDataManager();
                }
                return _instance;
            }
        }

        /// <summary>
        /// 숙련도 데이터 저장 경로 (바이너리 형식)
        /// Application.persistentDataPath는 게임의 영구 저장 위치를 가리킵니다.
        /// Windows: C:\Users\{username}\AppData\LocalLow\TeamSoda\Duckov\GunMaster\proficiency_data_slot{slotNumber}.dat
        /// 이 경로는 모드 업데이트나 재설치와 상관없이 유지됩니다.
        /// 저장 슬롯별로 별도의 파일을 사용합니다.
        /// </summary>
        private string DataFilePath
        {
            get
            {
                // 캐싱된 저장 슬롯 번호 사용 (타이밍 문제 방지)
                // 저장/로드 시점에 UpdateCurrentSaveSlot()을 호출하여 최신 값으로 업데이트
                int saveSlot = _currentSaveSlot ?? 0;
                return GetDataFilePath(saveSlot);
            }
        }

        /// <summary>
        /// 특정 슬롯 번호에 대한 데이터 파일 경로 반환
        /// </summary>
        private string GetDataFilePath(int saveSlot)
        {
            // 영구 저장 경로 사용 (모드 업데이트와 무관)
            string persistentPath = Application.persistentDataPath;
            string modDataFolder = Path.Combine(persistentPath, "GunMaster");
            string fileName = $"proficiency_data_slot{saveSlot}.dat";
            string filePath = Path.Combine(modDataFolder, fileName);
            
            // 디렉토리가 없으면 생성
            if (!Directory.Exists(modDataFolder))
            {
                try
                {
                    Directory.CreateDirectory(modDataFolder);
                }
                catch (Exception ex)
                {
                }
            }
            
            return filePath;
        }

        /// <summary>
        /// 최대 백업 파일 개수 (오래된 백업 자동 삭제)
        /// </summary>
        private const int MAX_BACKUP_FILES = 10;

        /// <summary>
        /// 타임스탬프 기반 백업 파일 경로 생성
        /// </summary>
        /// <param name="saveSlot">저장 슬롯 번호</param>
        /// <param name="timestamp">타임스탬프 (null이면 현재 시간 사용)</param>
        /// <returns>백업 파일 경로</returns>
        public string GetBackupFilePath(int saveSlot, DateTime? timestamp = null)
        {
            DateTime backupTime = timestamp ?? DateTime.Now;
            string timestampStr = backupTime.ToString("yyyyMMdd_HHmmss");
            string persistentPath = Application.persistentDataPath;
            string modDataFolder = Path.Combine(persistentPath, "GunMaster");
            string fileName = $"proficiency_data_slot{saveSlot}_{timestampStr}.backup";
            return Path.Combine(modDataFolder, fileName);
        }

        /// <summary>
        /// 특정 슬롯의 모든 백업 파일 목록 가져오기 (maintenance 파일은 최상위, 나머지는 최신순)
        /// </summary>
        public List<FileInfo> GetBackupFiles(int saveSlot)
        {
            var backupFiles = new List<FileInfo>();
            var maintenanceFiles = new List<FileInfo>();
            try
            {
                string persistentPath = Application.persistentDataPath;
                string modDataFolder = Path.Combine(persistentPath, "GunMaster");
                
                if (!Directory.Exists(modDataFolder))
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] GetBackupFiles: 모드 데이터 폴더가 존재하지 않음: {modDataFolder}");
#endif
                    return backupFiles;
                }

                // 디렉토리 정보 새로고침 (새로 생성된 파일이 반영되도록)
                var directoryInfo = new DirectoryInfo(modDataFolder);
                directoryInfo.Refresh();
                
                // 모든 .backup 파일 검색 (패턴 매칭과 직접 검색 모두 시도)
                string pattern = $"proficiency_data_slot{saveSlot}_*.backup";
                var files = Directory.GetFiles(modDataFolder, pattern, SearchOption.TopDirectoryOnly);
                
                // 패턴으로 찾지 못한 경우, 모든 .backup 파일을 검색하여 필터링
                if (files.Length == 0)
                {
                    var allBackupFiles = Directory.GetFiles(modDataFolder, "*.backup", SearchOption.TopDirectoryOnly);
                    files = allBackupFiles.Where(f => 
                    {
                        string fileName = Path.GetFileName(f);
                        return fileName.StartsWith($"proficiency_data_slot{saveSlot}_", StringComparison.OrdinalIgnoreCase);
                    }).ToArray();
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] GetBackupFiles: 패턴 '{pattern}'으로 찾은 파일 수: {files.Length}");
#endif
                
                string maintenancePrefix = $"proficiency_data_slot{saveSlot}_maintenance";
                
                foreach (var file in files)
                {
                    try
                    {
                        var fileInfo = new FileInfo(file);
                        // 파일 시스템이 새로 생성된 파일을 인식할 수 있도록 정보 새로고침
                        // 복원 파일 생성 후 목록을 가져올 때 새로 생성된 파일이 반영되도록 함
                        fileInfo.Refresh();
                        string fileName = fileInfo.Name;
                        
                        // maintenance 파일인지 확인
                        if (fileName.StartsWith(maintenancePrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            maintenanceFiles.Add(fileInfo);
                        }
                        else
                        {
                            backupFiles.Add(fileInfo);
                        }
                    }
                    catch (Exception ex)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] GetBackupFiles: 파일 정보 가져오기 실패: {file} - {ex.Message}");
#endif
                    }
                }

                // maintenance 파일은 최신순으로 정렬
                maintenanceFiles = maintenanceFiles.OrderByDescending(f => f.LastWriteTime).ToList();
                
                // 일반 백업 파일도 최신순으로 정렬
                backupFiles = backupFiles.OrderByDescending(f => f.LastWriteTime).ToList();
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] GetBackupFiles: 최종 결과 - maintenance 파일: {maintenanceFiles.Count}개, 일반 백업 파일: {backupFiles.Count}개");
#endif
                
                // maintenance 파일을 최상위에 배치
                var result = new List<FileInfo>();
                result.AddRange(maintenanceFiles);
                result.AddRange(backupFiles);
                
                return result;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 백업 파일 목록 가져오기 실패: {ex.Message}\n{ex.StackTrace}");
#endif
            }

            // 에러 발생 시 빈 리스트 반환
            return new List<FileInfo>();
        }

        /// <summary>
        /// 오래된 백업 파일 정리 (최대 개수 초과 시, maintenance 파일은 제외)
        /// </summary>
        public void CleanupOldBackups(int saveSlot)
        {
            try
            {
                var allBackupFiles = GetBackupFiles(saveSlot);
                
                // maintenance 파일과 일반 백업 파일 분리
                string maintenancePrefix = $"proficiency_data_slot{saveSlot}_maintenance";
                var maintenanceFiles = allBackupFiles.Where(f => 
                    f.Name.StartsWith(maintenancePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
                var regularBackupFiles = allBackupFiles.Where(f => 
                    !f.Name.StartsWith(maintenancePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
                
                // maintenance 파일은 항상 유지하므로, 일반 백업 파일만 정리
                if (regularBackupFiles.Count > MAX_BACKUP_FILES)
                {
                    int filesToDelete = regularBackupFiles.Count - MAX_BACKUP_FILES;
                    var filesToRemove = regularBackupFiles.Skip(MAX_BACKUP_FILES).ToList();
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 백업 파일 정리: {filesToDelete}개 오래된 백업 삭제 (최대 {MAX_BACKUP_FILES}개 유지, maintenance 파일 {maintenanceFiles.Count}개 제외)");
#endif
                    
                    foreach (var file in filesToRemove)
                    {
                        try
                        {
                            File.Delete(file.FullName);
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] 오래된 백업 삭제: {Path.GetFileName(file.FullName)}");
#endif
                        }
                        catch (Exception ex)
                        {
#if DEBUG
                            UnityEngine.Debug.LogWarning($"[GunMaster] 백업 파일 삭제 실패: {Path.GetFileName(file.FullName)} - {ex.Message}");
#endif
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 백업 파일 정리 중 오류: {ex.Message}");
#endif
            }
        }

        /// <summary>
        /// 총기별 숙련도 데이터 (저장용 - 위치 기반)
        /// 키: location (위치 문자열, 예: "Slot_1", "Inv_5", "Container_InteractableLootbox_0")
        /// 값: WeaponProficiencyFullData (객체 주소값 제외)
        /// </summary>
        private Dictionary<string, WeaponProficiencyFullData> _proficiencyData = new Dictionary<string, WeaponProficiencyFullData>();
        
        /// <summary>
        /// 총기별 숙련도 데이터 (런타임용 - 객체 주소 기반)
        /// 키: RuntimeHelpers.GetHashCode(item) (객체 주소값)
        /// 값: WeaponProficiencyFullData (위치 정보 포함)
        /// </summary>
        private Dictionary<int, WeaponProficiencyFullData> _runtimeProficiencyData = new Dictionary<int, WeaponProficiencyFullData>();
        
        /// <summary>
        /// 런타임 데이터 락 (스레드 안전성)
        /// </summary>
        private readonly object _runtimeDataLock = new object();

        /// <summary>
        /// 저장되지 않은 변경사항이 있는지 여부
        /// </summary>
        private bool _hasUnsavedChanges = false;

        /// <summary>
        /// 저장 전 콜백 (데이터 정리 등에 사용)
        /// </summary>
        public System.Action? OnBeforeSave { get; set; }

        /// <summary>
        /// 저장 데이터 락 (스레드 안전성)
        /// </summary>
        private readonly object _saveLock = new object();
        
        /// <summary>
        /// 배치 저장 주기 (초)
        /// </summary>
        private const float BATCH_SAVE_INTERVAL = 5.0f; // 5초마다 자동 저장
        
        /// <summary>
        /// 마지막 저장 시간
        /// </summary>
        private float _lastSaveTime = 0f;
        
        /// <summary>
        /// 저장 중 플래그 (중복 저장 방지)
        /// </summary>
        private bool _isSaving = false;

        /// <summary>
        /// 현재 저장 슬롯 번호 (캐싱으로 인한 타이밍 문제 방지)
        /// 명시적으로 업데이트하지 않으면 마지막으로 확인한 슬롯 번호를 사용
        /// </summary>
        private int? _currentSaveSlot = null;

        // 바이너리 파일 버전
        private const int BINARY_FILE_VERSION = 2; // 버전 2: statPoints, investedStatPoints 추가
        private const string BINARY_FILE_MAGIC = "GUNMASTER"; // 9바이트
        
        private WeaponProficiencyDataManager()
        {
            UnityEngine.Debug.Log($"[GunMaster] ========== WeaponProficiencyDataManager 초기화 시작 ==========");
            UnityEngine.Debug.Log($"[GunMaster] 초기화 시간: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
            
            // 현재 저장 슬롯 초기화 (게임이 완전히 초기화되지 않았을 수 있으므로 지연 로드)
            UpdateCurrentSaveSlot();
            
            // 기존 JSON 파일 마이그레이션
#if DEBUG
            UnityEngine.Debug.Log("[GunMaster] JSON 파일 마이그레이션 시작");
#endif
            MigrateFromJSON();
#if DEBUG
            UnityEngine.Debug.Log("[GunMaster] JSON 파일 마이그레이션 완료");
            
            // 기존 바이너리 파일을 슬롯별 파일로 마이그레이션
            UnityEngine.Debug.Log("[GunMaster] 슬롯별 파일 마이그레이션 시작");
#endif
            MigrateToSlotBasedFiles();
#if DEBUG
            UnityEngine.Debug.Log("[GunMaster] 슬롯별 파일 마이그레이션 완료");
            
            UnityEngine.Debug.Log("[GunMaster] 데이터 로드는 베이스 씬에서만 수행됩니다");
#endif
            // 데이터 로드는 베이스 씬에서만 수행 (ModBehaviour.OnSceneInitialized에서 호출)
            // LoadData()는 여기서 호출하지 않음
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] ========== WeaponProficiencyDataManager 초기화 완료 ==========");
#endif
        }
        
        /// <summary>
        /// 현재 저장 슬롯 번호를 업데이트합니다.
        /// 저장/로드 시점에 명시적으로 호출하여 일관성 보장
        /// </summary>
        private void UpdateCurrentSaveSlot()
        {
            try
            {
                // 캐시를 먼저 클리어하여 최신 슬롯 정보를 가져오도록 함
                GunMaster.Helpers.SaveSlotHelper.ClearCache();
                int newSlot = GunMaster.Helpers.SaveSlotHelper.GetCurrentSaveSlot();
                
                // 슬롯이 변경되었는지 확인
                if (!_currentSaveSlot.HasValue || _currentSaveSlot.Value != newSlot)
                {
#if DEBUG
                    if (_currentSaveSlot.HasValue)
                    {
                        UnityEngine.Debug.Log($"[GunMaster] 저장 슬롯 변경 감지: {_currentSaveSlot.Value} -> {newSlot}");
                    }
                    else
                    {
                        UnityEngine.Debug.Log($"[GunMaster] 저장 슬롯 초기화: {newSlot}");
                    }
#endif
                    bool slotChanged = _currentSaveSlot.HasValue;
                    _currentSaveSlot = newSlot;
                    
                    // 슬롯 변경 시 옵션 패널이 열려 있으면 백업 파일 목록 새로고침
                    if (slotChanged)
                    {
                        try
                        {
                            // 백업 파일 드롭다운이 초기화되어 있는지 확인 (옵션 패널이 열려 있을 때만 초기화됨)
                            // RefreshBackupFileList 내부에서 s_backupFileDropdown null 체크를 하므로 안전하게 호출 가능
                            // 슬롯이 변경되었으므로 강제로 새로고침하여 새 슬롯의 목록을 가져오도록 함
                            GunMaster.Settings.ProficiencySettings.RefreshBackupFileList(forceRefresh: true);
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] 슬롯 변경 시 백업 파일 목록 새로고침 시도 완료 (새 슬롯: {newSlot})");
#endif
                        }
                        catch (Exception ex)
                        {
#if DEBUG
                            UnityEngine.Debug.LogWarning($"[GunMaster] 슬롯 변경 시 백업 파일 목록 새로고침 오류 (무시됨): {ex.Message}");
#endif
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] 저장 슬롯 업데이트 오류: {ex.Message}");
#endif
                // 오류 발생 시 기본값 사용
                if (!_currentSaveSlot.HasValue)
                {
                    _currentSaveSlot = 0;
                }
            }
        }
        
        /// <summary>
        /// 현재 저장 슬롯 번호 가져오기
        /// </summary>
        public int GetCurrentSaveSlot()
        {
            UpdateCurrentSaveSlot();
            return _currentSaveSlot ?? 0;
        }
        
        /// <summary>
        /// 기존 JSON 파일을 바이너리로 마이그레이션
        /// </summary>
        private void MigrateFromJSON()
        {
            try
            {
                string jsonPath = Path.Combine(Application.persistentDataPath, "GunMaster", "proficiency_data.json");
                string binaryPath = DataFilePath;
                
                // JSON 파일이 없거나 바이너리 파일이 이미 있으면 마이그레이션 불필요
                if (!File.Exists(jsonPath) || File.Exists(binaryPath))
                    return;
                
// JSON 파일 읽기 및 파싱 (기존 로직 재사용)
                string json = File.ReadAllText(jsonPath, System.Text.Encoding.UTF8);
                if (string.IsNullOrEmpty(json) || json.Trim().Length == 0 || json.Trim() == "{}")
                    return;
                
                List<WeaponProficiencyFullData> weaponProficiencies = new List<WeaponProficiencyFullData>();
                
                // JSON 파싱 (기존 LoadData 로직과 동일)
                int startIndex = json.IndexOf("\"weaponProficiencies\":[");
                if (startIndex >= 0)
                {
                    startIndex += "\"weaponProficiencies\":[".Length;
                    int endIndex = json.LastIndexOf("]}");
                    if (endIndex > startIndex && startIndex < json.Length && endIndex <= json.Length)
                    {
                        int length = Math.Min(endIndex - startIndex, json.Length - startIndex);
                        string arrayContent = json.Substring(startIndex, length);
                        int braceCount = 0;
                        int objectStart = -1;
                        
                        for (int i = 0; i < arrayContent.Length; i++)
                        {
                            char c = arrayContent[i];
                            
                            if (c == '{')
                            {
                                if (braceCount == 0)
                                    objectStart = i;
                                braceCount++;
                            }
                            else if (c == '}')
                            {
                                braceCount--;
                                if (braceCount == 0 && objectStart >= 0)
                                {
                                    string objectJson = arrayContent.Substring(objectStart, i - objectStart + 1);
                                    try
                                    {
                                        var data = JsonUtility.FromJson<WeaponProficiencyFullData>(objectJson);
                                        if (data != null)
                                        {
                                            data.RestoreFromSerialization();
                                            weaponProficiencies.Add(data);
                                        }
                                    }
                                    catch { }
                                    objectStart = -1;
                                }
                            }
                        }
                    }
                }
                
                // 바이너리로 저장
                if (weaponProficiencies.Count > 0)
                {
                    SaveDataBinary(weaponProficiencies, binaryPath);
                    
}
            }
            catch (Exception ex)
            {
}
        }

        /// <summary>
        /// 기존 바이너리 파일을 슬롯별 파일로 마이그레이션
        /// 기존 proficiency_data.dat 파일이 있으면 현재 저장 슬롯의 파일로 복사하고 기존 파일은 백업
        /// </summary>
        private void MigrateToSlotBasedFiles()
        {
            try
            {
                string persistentPath = Application.persistentDataPath;
                string modDataFolder = Path.Combine(persistentPath, "GunMaster");
                
                // 기존 파일 경로 (슬롯 구분 없음)
                string oldFilePath = Path.Combine(modDataFolder, "proficiency_data.dat");
                
                // 기존 파일이 없으면 마이그레이션 불필요
                if (!File.Exists(oldFilePath))
                    return;
                
                // 현재 저장 슬롯 번호 업데이트
                UpdateCurrentSaveSlot();
                int currentSaveSlot = _currentSaveSlot ?? 0;
                
                // 새 파일 경로 (슬롯별)
                string newFileName = $"proficiency_data_slot{currentSaveSlot}.dat";
                string newFilePath = Path.Combine(modDataFolder, newFileName);
                
                // 새 파일이 이미 있으면 마이그레이션 불필요 (이미 마이그레이션됨)
                if (File.Exists(newFilePath))
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 슬롯별 파일 마이그레이션: 이미 슬롯 {currentSaveSlot}의 파일이 존재합니다. 기존 파일을 백업합니다.");
#endif
                    // 기존 파일을 백업으로 이동
                    string backupPath = oldFilePath + ".old";
                    if (!File.Exists(backupPath))
                    {
                        File.Move(oldFilePath, backupPath);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] 기존 파일을 백업했습니다: {backupPath}");
#endif
                    }
                    return;
                }
                
                // 디렉토리가 없으면 생성
                if (!Directory.Exists(modDataFolder))
                {
                    Directory.CreateDirectory(modDataFolder);
                }
                
                // 기존 파일을 새 파일로 복사
                File.Copy(oldFilePath, newFilePath, overwrite: false);
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 슬롯별 파일 마이그레이션 완료: {oldFilePath} -> {newFilePath} (슬롯 {currentSaveSlot})");
#endif
                
                // 기존 파일을 백업으로 이동 (안전을 위해)
                string oldBackupPath = oldFilePath + ".old";
                if (!File.Exists(oldBackupPath))
                {
                    File.Move(oldFilePath, oldBackupPath);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 기존 파일을 백업했습니다: {oldBackupPath}");
#endif
                }
                else
                {
                    // 백업 파일이 이미 있으면 기존 파일 삭제
                    File.Delete(oldFilePath);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 기존 파일을 삭제했습니다 (백업 파일이 이미 존재함): {oldFilePath}");
#endif
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 슬롯별 파일 마이그레이션 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 데이터 로드
        /// 로컬과 클라우드 데이터를 모두 로드하여 병합, 겹치는 데이터는 최신 것을 사용
        /// </summary>
        public void LoadData()
        {
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] [LoadData] ========== 데이터 로드 프로세스 시작 ==========");
            UnityEngine.Debug.Log($"[GunMaster] [LoadData] 시작 시간: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
#endif
            
            // 현재 저장 슬롯 번호 업데이트 (최신 값 보장)
            UpdateCurrentSaveSlot();
            
            // 현재 저장 슬롯 번호 가져오기 (catch 블록에서도 사용)
            int currentSaveSlot = _currentSaveSlot ?? 0;
            
            try
            {
                string dataFilePath = DataFilePath;
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 저장 슬롯: {currentSaveSlot}");
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 데이터 파일 경로: {dataFilePath}");
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 파일 존재 여부: {File.Exists(dataFilePath)}");
                
                if (File.Exists(dataFilePath))
                {
                    var fileInfo = new FileInfo(dataFilePath);
                    UnityEngine.Debug.Log($"[GunMaster] [LoadData] 파일 크기: {fileInfo.Length} bytes");
                    UnityEngine.Debug.Log($"[GunMaster] [LoadData] 파일 수정 시간: {fileInfo.LastWriteTime:yyyy-MM-dd HH:mm:ss.fff}");
                }
#endif
                
List<WeaponProficiencyFullData> localData = null;
                List<WeaponProficiencyFullData> cloudData = null;
                DateTime? localFileTime = null;
                DateTime? cloudFileTime = null;
                
                // 클라우드 + 로컬 데이터 로드는 제외 (Item.variables에서 직접 로드)
                // 빈 딕셔너리로 초기화 (Item.variables에서 직접 로드하므로 파일 로드 불필요)
                _proficiencyData = new Dictionary<string, WeaponProficiencyFullData>();
                return;
                
                // 아래 코드는 사용하지 않음 (Item.variables에서 직접 로드하므로 제거됨)
                /*
                List<WeaponProficiencyFullData> weaponProficiencies = null;
                
                // 4. 로드된 데이터 처리
                if (weaponProficiencies == null || weaponProficiencies.Count == 0)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] [LoadData] 무기 숙련도 데이터가 없음 - 빈 딕셔너리로 초기화");
                    UnityEngine.Debug.Log($"[GunMaster] [LoadData] ========== 데이터 로드 프로세스 완료 (데이터 없음) ==========");
#endif
                    _proficiencyData = new Dictionary<string, WeaponProficiencyFullData>();
                    return;
                }

                // 데이터 복원 (위치 기반으로 저장)
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] [LoadData] 4단계: 데이터 복원 시작");
#endif
                _proficiencyData = new Dictionary<string, WeaponProficiencyFullData>();
                int loadedCount = 0;
                int skippedCount = 0;
                int replacedCount = 0;
                foreach (var data in weaponProficiencies)
                {
                    if (data != null)
                    {
// 바이너리 로드 시에는 이미 Dictionary가 설정되어 있으므로
                        // RestoreFromSerialization()을 호출하지 않음
                        // (바이너리 로드는 Dictionary를 직접 읽어서 설정하므로)
                        
                        // 필터링 전에 statBoostsList를 복원하여 정확한 필터링 수행
                        // statBoostsList에서 Dictionary 복원 (필터링 전에 수행)
                        if ((data.statBoosts == null || data.statBoosts.Count == 0) && 
                            data.statBoostsList != null && data.statBoostsList.Count > 0)
                        {
                            // statBoostsList에서 Dictionary 복원
                            var restoredStatBoosts = new Dictionary<int, float>();
                            foreach (var entry in data.statBoostsList)
                            {
                                if (entry != null)
                                    restoredStatBoosts[entry.statHash] = entry.value;
                            }
                            data.statBoosts = restoredStatBoosts;
                        }
                        
                        // investedStatPointsList에서 Dictionary 복원 (필터링 전에 수행)
                        if ((data.investedStatPoints == null || data.investedStatPoints.Count == 0) && 
                            data.investedStatPointsList != null && data.investedStatPointsList.Count > 0)
                        {
                            // investedStatPointsList에서 Dictionary 복원
                            var restoredInvestedStatPoints = new Dictionary<int, int>();
                            foreach (var entry in data.investedStatPointsList)
                            {
                                if (entry != null)
                                    restoredInvestedStatPoints[entry.statHash] = entry.investedPoints;
                            }
                            data.investedStatPoints = restoredInvestedStatPoints;
                        }
                        
                        // originalStatsList에서 Dictionary 복원 (필터링 전에 수행)
                        if ((data.originalStats == null || data.originalStats.Count == 0) && 
                            data.originalStatsList != null && data.originalStatsList.Count > 0)
                        {
                            // originalStatsList에서 Dictionary 복원
                            var restoredOriginalStats = new Dictionary<int, float>();
                            foreach (var entry in data.originalStatsList)
                            {
                                if (entry != null)
                                    restoredOriginalStats[entry.statHash] = entry.value;
                            }
                            data.originalStats = restoredOriginalStats;
                        }
                        
                        // Dictionary가 설정되었지만 List가 업데이트되지 않았을 수 있으므로 확인
                        // statBoosts 속성의 setter가 호출되면 자동으로 statBoostsList가 업데이트되지만,
                        // 확실하게 하기 위해 다시 설정
                        if (data.statBoosts != null && data.statBoosts.Count > 0)
                        {
                            // setter를 다시 호출하여 List 업데이트 보장
                            var statBoostsCopy = new Dictionary<int, float>(data.statBoosts);
                            data.statBoosts = statBoostsCopy;
                        }
                        if (data.originalStats != null && data.originalStats.Count > 0)
                        {
                            // setter를 다시 호출하여 List 업데이트 보장
                            var originalStatsCopy = new Dictionary<int, float>(data.originalStats);
                            data.originalStats = originalStatsCopy;
                        }
                        
                        // 경험치가 있거나 레벨이 있는 아이템만 로드 (데이터 무결성 보장)
                        // 필터링은 statBoostsList 복원 후에 수행
                        bool hasExperience = data.currentXP > 0;
                        bool hasLevel = data.proficiencyCount > 0;
                        
                        // 위치 정보 추출 (디버그 로그용)
                        string debugLocation = data.uniqueId;
                        if (!string.IsNullOrEmpty(data.uniqueId))
                        {
                            if (data.uniqueId.StartsWith("Slot_") || data.uniqueId.StartsWith("Inv_") || 
                                data.uniqueId.StartsWith("Storage_") || data.uniqueId.StartsWith("Container_"))
                            {
                                debugLocation = data.uniqueId;
                            }
                            else
                            {
                                debugLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(data.uniqueId);
                                if (string.IsNullOrEmpty(debugLocation) || debugLocation == "Unknown")
                                {
                                    debugLocation = data.uniqueId;
                                }
                            }
                        }
                        
                        if (!hasExperience && !hasLevel)
                        {
                            // 경험치, 레벨, 스탯 포인트, 강화 스탯, 원본 스탯 중 하나라도 있으면 로드
                            bool hasStatPoints = data.statPoints > 0;
                            bool hasStatBoosts = (data.statBoosts != null && data.statBoosts.Count > 0) ||
                                                (data.statBoostsList != null && data.statBoostsList.Count > 0);
                            bool hasInvestedStatPoints = (data.investedStatPoints != null && data.investedStatPoints.Count > 0) ||
                                                        (data.investedStatPointsList != null && data.investedStatPointsList.Count > 0);
                            bool hasOriginalStats = (data.originalStats != null && data.originalStats.Count > 0) ||
                                                   (data.originalStatsList != null && data.originalStatsList.Count > 0);
                            
                            if (!hasStatPoints && !hasStatBoosts && !hasInvestedStatPoints && !hasOriginalStats)
                            {
                                skippedCount++;
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 로드 스킵: itemId={data.itemId}, 위치={debugLocation}, 경험치={data.currentXP}, 레벨={data.proficiencyCount}, 스탯포인트={data.statPoints}, statBoosts={data.statBoosts?.Count ?? 0}, statBoostsList={data.statBoostsList?.Count ?? 0}, investedStatPoints={data.investedStatPoints?.Count ?? 0}, investedStatPointsList={data.investedStatPointsList?.Count ?? 0}, originalStats={data.originalStats?.Count ?? 0} (진행 데이터 없음)");
#endif
                                continue; // 진행 데이터가 전혀 없으면 로드하지 않음
                            }
                        }
                        
// uniqueId에서 위치 추출 (저장 시 위치 기반으로 저장됨)
                        // uniqueId가 이미 위치 형식인지 먼저 확인
                        string location = data.uniqueId;
                        if (!string.IsNullOrEmpty(data.uniqueId))
                        {
                            // uniqueId가 위치 형식인지 확인 (Slot_X, Inv_X, Container_XXX_X 등)
                            if (data.uniqueId.StartsWith("Slot_") || data.uniqueId.StartsWith("Inv_") || 
                                data.uniqueId.StartsWith("Storage_") || data.uniqueId.StartsWith("Container_"))
                            {
                                // 이미 위치 형식이면 그대로 사용
                                location = data.uniqueId;
                            }
                            else
                            {
                                // 위치 형식이 아니면 ExtractLocationFromUniqueId로 추출 시도
                                location = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(data.uniqueId);
                                if (string.IsNullOrEmpty(location) || location == "Unknown")
                                {
                                    // 위치를 추출할 수 없으면 uniqueId를 그대로 사용 (호환성 유지)
                                    location = data.uniqueId;
                                }
                            }
                        }
                        else
                        {
                            // uniqueId가 비어있으면 itemId를 사용
                            location = data.itemId.ToString();
                        }
                        
                        // 위치 기반으로 저장 (객체 주소값 제외)
                        data.uniqueId = location;
                        
                        // 중복 체크: 같은 위치가 이미 있으면 더 유용한 데이터를 선택
                        if (_proficiencyData.ContainsKey(location))
                        {
                            var existingData = _proficiencyData[location];
                            
                            // 새 데이터와 기존 데이터 비교
                            // 우선순위: 1) 레벨이 더 높은 것, 2) 경험치가 더 많은 것, 3) 강화 스탯이 더 많은 것
                            bool shouldReplace = false;
                            
                            if (data.proficiencyCount > existingData.proficiencyCount)
                            {
                                shouldReplace = true;
                            }
                            else if (data.proficiencyCount == existingData.proficiencyCount)
                            {
                                if (data.currentXP > existingData.currentXP)
                                {
                                    shouldReplace = true;
                                }
                                else if (data.currentXP == existingData.currentXP)
                                {
                                    int newStatBoostsCount = (data.statBoosts?.Count ?? 0) + (data.statBoostsList?.Count ?? 0);
                                    int existingStatBoostsCount = (existingData.statBoosts?.Count ?? 0) + (existingData.statBoostsList?.Count ?? 0);
                                    
                                    if (newStatBoostsCount > existingStatBoostsCount)
                                    {
                                        shouldReplace = true;
                                    }
                                }
                            }
                            
                            if (shouldReplace)
                            {
// _proficiencyData에 저장하기 전에 statBoostsList가 있는지 확인하고 복원
                                if (data != null && (data.statBoosts == null || data.statBoosts.Count == 0) && 
                                    data.statBoostsList != null && data.statBoostsList.Count > 0)
                                {
                                    // statBoostsList에서 Dictionary 복원
                                    var restoredStatBoosts = new Dictionary<int, float>();
                                    foreach (var entry in data.statBoostsList)
                                    {
                                        if (entry != null)
                                            restoredStatBoosts[entry.statHash] = entry.value;
                                    }
                                    data.statBoosts = restoredStatBoosts;
                                    
                                    // originalStats도 복원
                                    if ((data.originalStats == null || data.originalStats.Count == 0) && 
                                        data.originalStatsList != null && data.originalStatsList.Count > 0)
                                    {
                                        var restoredOriginalStats = new Dictionary<int, float>();
                                        foreach (var entry in data.originalStatsList)
                                        {
                                            if (entry != null)
                                                restoredOriginalStats[entry.statHash] = entry.value;
                                        }
                                        data.originalStats = restoredOriginalStats;
                                    }
                                }
                                
                                _proficiencyData[location] = data;
                                loadedCount++;
                                replacedCount++;
                            }
                            else
                            {
                                skippedCount++;
                            }
                            continue;
                        }
                        
                        // _proficiencyData에 저장하기 전에 statBoostsList가 있는지 확인하고 복원
                        if (data != null && (data.statBoosts == null || data.statBoosts.Count == 0) && 
                            data.statBoostsList != null && data.statBoostsList.Count > 0)
                        {
                            // statBoostsList에서 Dictionary 복원
                            var restoredStatBoosts = new Dictionary<int, float>();
                            foreach (var entry in data.statBoostsList)
                            {
                                if (entry != null)
                                    restoredStatBoosts[entry.statHash] = entry.value;
                            }
                            data.statBoosts = restoredStatBoosts;
                            
                            // originalStats도 복원
                            if ((data.originalStats == null || data.originalStats.Count == 0) && 
                                data.originalStatsList != null && data.originalStatsList.Count > 0)
                            {
                                var restoredOriginalStats = new Dictionary<int, float>();
                                foreach (var entry in data.originalStatsList)
                                {
                                    if (entry != null)
                                        restoredOriginalStats[entry.statHash] = entry.value;
                                }
                                data.originalStats = restoredOriginalStats;
                            }
                        }
                        
                        _proficiencyData[location] = data;
                        loadedCount++;
                    }
                    else
                    {
                        skippedCount++;
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 데이터 복원 완료 - 로드: {loadedCount}개, 스킵: {skippedCount}개, 교체: {replacedCount}개");
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 최종 _proficiencyData 딕셔너리 크기: {_proficiencyData.Count}");
                
                // 데이터 로드 후 중복 위치 정리 (데이터 무결성 보장)
                int duplicateRemoved = CleanupDuplicateLocations();
                if (duplicateRemoved > 0)
                {
                    UnityEngine.Debug.LogWarning($"[GunMaster] [LoadData] 중복 위치 정리: {duplicateRemoved}개 항목 제거됨");
                    UnityEngine.Debug.Log($"[GunMaster] [LoadData] 정리 후 _proficiencyData 딕셔너리 크기: {_proficiencyData.Count}");
                }
                
                // 스탯 포인트 통계 출력
                int totalStatPoints = _proficiencyData.Values.Sum(d => d.statPoints);
                int totalInvestedPoints = _proficiencyData.Values.Sum(d => d.investedStatPoints?.Values.Sum() ?? 0);
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 최종 통계 - 총 스탯 포인트: {totalStatPoints}, 총 투자 포인트: {totalInvestedPoints}");
                
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 완료 시간: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] ========== 데이터 로드 프로세스 완료 ==========");
#endif

                // 5. 데이터 로드 후 동기화 검증 및 결과 출력
                int totalLoadedItems = loadedCount;
                int totalSkippedItems = skippedCount;
                int totalReplacedItems = replacedCount;
                
                // 로드하지 못한 데이터가 있는지 확인 (스킵된 항목 = 경험치/레벨 없는 항목)
#if DEBUG
                if (totalSkippedItems > 0)
                {
                    // 실패 메시지 출력 (사라지는 시간을 더 길게 하기 위해 여러 줄로 출력)
                    UnityEngine.Debug.LogWarning("========================================");
                    UnityEngine.Debug.LogWarning($"[GunMaster] 데이터 동기화 실패 ({totalSkippedItems}건)");
                    UnityEngine.Debug.LogWarning($"[GunMaster] 로드 실패 항목: 경험치/레벨이 없는 아이템 {totalSkippedItems}개가 저장에서 제외되었습니다.");
                    UnityEngine.Debug.LogWarning($"[GunMaster] 성공적으로 로드된 항목: {totalLoadedItems}개");
                    UnityEngine.Debug.LogWarning($"[GunMaster] 교체된 항목: {totalReplacedItems}개");
                    UnityEngine.Debug.LogWarning("========================================");
                }
                else
                {
                    // 성공 메시지 출력
                    UnityEngine.Debug.Log("========================================");
                    UnityEngine.Debug.Log("[GunMaster] 데이터 동기화 성공");
                    UnityEngine.Debug.Log($"[GunMaster] 성공적으로 로드된 항목: {totalLoadedItems}개");
                    if (totalReplacedItems > 0)
                    {
                        UnityEngine.Debug.Log($"[GunMaster] 교체된 항목: {totalReplacedItems}개");
                    }
                    UnityEngine.Debug.Log("========================================");
                }
#endif
                
#if DEBUG
                // 화면에 메시지 표시 (디버그 모드일 때만)
                try
                {
                    if (totalSkippedItems > 0)
                    {
                        // 실패 메시지
                        string failureMessage = $"데이터 동기화 실패 ({totalSkippedItems}건)";
                        Duckov.UI.NotificationText.Push(failureMessage);
                    }
                    else
                    {
                        // 성공 메시지
                        string successMessage = totalReplacedItems > 0
                            ? $"데이터 동기화 성공 ({totalLoadedItems}개 로드, {totalReplacedItems}개 교체)"
                            : $"데이터 동기화 성공 ({totalLoadedItems}개 로드)";
                        Duckov.UI.NotificationText.Push(successMessage);
                    }
                }
                catch (System.Exception ex)
                {
                    // 화면 메시지 표시 실패는 무시 (로그만 남김)
                    UnityEngine.Debug.LogWarning($"[GunMaster] 화면 메시지 표시 실패: {ex.Message}");
                }
#endif

// 4. 병합된 데이터를 로컬과 클라우드에 동기화 (최신 상태 유지)
// SaveData를 호출하면 자동으로 두 곳 모두에 저장됨
// 하지만 로드 직후에는 변경사항이 없으므로 강제 저장하지 않음
// (다음 저장 시점에 자동으로 동기화됨)
                */
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] [LoadData] 데이터 로드 오류 - 슬롯 {currentSaveSlot}: {ex.Message}\n{ex.StackTrace}");
                _proficiencyData = new Dictionary<string, WeaponProficiencyFullData>();
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] 오류 발생으로 빈 딕셔너리로 초기화");
                UnityEngine.Debug.Log($"[GunMaster] [LoadData] ========== 데이터 로드 프로세스 실패 ==========");
            }
        }

        /// <summary>
        /// 데이터 저장
        /// </summary>
        /// <summary>
        /// 데이터 재로드 (저장 슬롯 변경 시 호출)
        /// 기존 데이터를 초기화하고 현재 저장 슬롯의 데이터를 다시 로드합니다.
        /// </summary>
        public void ReloadData()
        {
            try
            {
                // 현재 저장 슬롯 번호 업데이트 (최신 값 보장)
                UpdateCurrentSaveSlot();
                
#if DEBUG
                int currentSaveSlot = _currentSaveSlot ?? 0;
                UnityEngine.Debug.Log($"[GunMaster] 데이터 재로드 시작 - 저장 슬롯: {currentSaveSlot}");
#endif
                
                // 런타임 데이터 초기화
                lock (_runtimeDataLock)
                {
                    _runtimeProficiencyData.Clear();
                }
                
                // 저장 데이터 초기화
                _proficiencyData.Clear();
                _hasUnsavedChanges = false;
                
                // 현재 저장 슬롯의 데이터 로드
                LoadData();
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 데이터 재로드 완료 - 저장 슬롯: {currentSaveSlot}");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 데이터 재로드 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 데이터 로드 및 병합 (베이스 씬 복귀 시 호출)
        /// 런타임 데이터를 보존하면서 파일 데이터를 로드하여 병합합니다.
        /// 전투맵에서 얻은 경험치가 손실되지 않도록 합니다.
        /// </summary>
        public void LoadAndMergeData()
        {
            try
            {
                // 현재 저장 슬롯 번호 업데이트 (최신 값 보장)
                UpdateCurrentSaveSlot();
                
#if DEBUG
                int currentSaveSlot = _currentSaveSlot ?? 0;
                UnityEngine.Debug.Log($"[GunMaster] 데이터 로드 및 병합 시작 - 저장 슬롯: {currentSaveSlot}");
                lock (_runtimeDataLock)
                {
                    UnityEngine.Debug.Log($"[GunMaster] 현재 런타임 데이터 개수: {_runtimeProficiencyData.Count}");
                }
#endif
                
                // 런타임 데이터 백업 (전투맵에서 얻은 경험치 보존)
                Dictionary<int, WeaponProficiencyFullData> runtimeDataBackup = new Dictionary<int, WeaponProficiencyFullData>();
                lock (_runtimeDataLock)
                {
                    foreach (var kvp in _runtimeProficiencyData)
                    {
                        if (kvp.Value != null)
                        {
                            // 깊은 복사 (데이터 무결성 보장)
                            runtimeDataBackup[kvp.Key] = CloneProficiencyData(kvp.Value);
                        }
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 런타임 데이터 백업 완료 - {runtimeDataBackup.Count}개 항목");
#endif
                
                // 저장 데이터만 초기화 (런타임 데이터는 보존)
                _proficiencyData.Clear();
                _hasUnsavedChanges = false;
                
                // 현재 저장 슬롯의 데이터 로드
                LoadData();
                
                // 런타임 데이터 복원 및 병합 (런타임 데이터가 우선)
                lock (_runtimeDataLock)
                {
                    foreach (var kvp in runtimeDataBackup)
                    {
                        var runtimeData = kvp.Value;
                        if (runtimeData == null)
                            continue;
                        
                        // 런타임 데이터를 우선적으로 복원
                        _runtimeProficiencyData[kvp.Key] = runtimeData;
                        
                        // 위치 기반 데이터에도 동기화 (런타임 데이터 우선)
                        string location = GunMaster.Helpers.ItemUniqueIdMatcher.ExtractLocationFromUniqueId(runtimeData.uniqueId);
                        if (string.IsNullOrEmpty(location) || location == "Unknown")
                        {
                            // uniqueId에서 직접 위치 추출 시도
                            if (!string.IsNullOrEmpty(runtimeData.uniqueId))
                            {
                                if (runtimeData.uniqueId.StartsWith("Slot_") || runtimeData.uniqueId.StartsWith("Inv_") || 
                                    runtimeData.uniqueId.StartsWith("Storage_") || runtimeData.uniqueId.StartsWith("Container_"))
                                {
                                    location = runtimeData.uniqueId;
                                }
                            }
                        }
                        
                        if (!string.IsNullOrEmpty(location) && location != "Unknown")
                        {
                            // 파일에서 로드된 데이터와 런타임 데이터 비교 (런타임 데이터가 더 최신이면 우선)
                            if (_proficiencyData.ContainsKey(location))
                            {
                                var fileData = _proficiencyData[location];
                                // 런타임 데이터의 경험치나 레벨이 더 높으면 런타임 데이터 사용
                                if (runtimeData.currentXP > fileData.currentXP || 
                                    runtimeData.proficiencyCount > fileData.proficiencyCount ||
                                    runtimeData.statPoints > fileData.statPoints)
                                {
                                    _proficiencyData[location] = CloneProficiencyData(runtimeData);
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] 런타임 데이터로 교체: location={location}, itemId={runtimeData.itemId}, 경험치={runtimeData.currentXP} (파일: {fileData.currentXP})");
#endif
                                }
                            }
                            else
                            {
                                // 파일에 없는 데이터는 런타임 데이터 추가
                                _proficiencyData[location] = CloneProficiencyData(runtimeData);
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] 런타임 데이터 추가: location={location}, itemId={runtimeData.itemId}, 경험치={runtimeData.currentXP}");
#endif
                            }
                        }
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 데이터 로드 및 병합 완료 - 저장 슬롯: {currentSaveSlot}, 런타임 데이터: {runtimeDataBackup.Count}개, 저장 데이터: {_proficiencyData.Count}개");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 데이터 로드 및 병합 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 숙련도 데이터 깊은 복사
        /// </summary>
        private WeaponProficiencyFullData CloneProficiencyData(WeaponProficiencyFullData source)
        {
            if (source == null)
                return null;
            
            var clone = new WeaponProficiencyFullData
            {
                itemId = source.itemId,
                uniqueId = source.uniqueId,
                currentXP = source.currentXP,
                maxXP = source.maxXP,
                proficiencyCount = source.proficiencyCount,
                maxProficiencyCount = source.maxProficiencyCount,
                proficiency = source.proficiency,
                statPoints = source.statPoints,
                currentStage = source.currentStage,
                lastLocationUpdateTime = source.lastLocationUpdateTime
            };
            
            // Dictionary 복사
            if (source.statBoosts != null)
            {
                clone.statBoosts = new Dictionary<int, float>(source.statBoosts);
            }
            if (source.investedStatPoints != null)
            {
                clone.investedStatPoints = new Dictionary<int, int>(source.investedStatPoints);
            }
            if (source.originalStats != null)
            {
                clone.originalStats = new Dictionary<int, float>(source.originalStats);
            }
            
            // List 복사 (setter를 통해 자동으로 Dictionary도 업데이트됨)
            if (source.statBoostsList != null)
            {
                clone.statBoostsList = new List<StatBoostEntry>(source.statBoostsList);
            }
            if (source.investedStatPointsList != null)
            {
                clone.investedStatPointsList = new List<StatPointEntry>(source.investedStatPointsList);
            }
            if (source.originalStatsList != null)
            {
                clone.originalStatsList = new List<StatBoostEntry>(source.originalStatsList);
            }
            
            return clone;
        }
        
        /// <summary>
        /// 데이터 저장 (로컬 디스크 및 클라우드)
        /// force가 true일 경우 배치 저장 주기와 무관하게 즉시 저장 (씬 변경, 게임 종료 시 사용)
        /// </summary>
        /// <param name="force">강제 저장 여부 (true: 배치 저장 대기 항목 포함 즉시 저장, false: 변경사항이 없으면 스킵)</param>
        /// <param name="saveSlot">저장할 슬롯 번호 (null이면 현재 슬롯 사용, 슬롯 전환 시 이전 슬롯 번호 전달)</param>
        /// <param name="createBackup">백업 파일 생성 여부 (기본값: false, 씬 변경/게임 종료 시에만 true)</param>
        public void SaveData(bool force = false, int? saveSlot = null, bool createBackup = false)
        {
            // Item.variables에 저장하므로 파일 저장은 더 이상 필요 없음
            // 백업 생성만 수행 (createBackup이 true인 경우)
            if (createBackup)
            {
                try
                {
                    int targetSlot = saveSlot ?? (_currentSaveSlot ?? 0);
                    DateTime backupTime = DateTime.Now;
                    string backupPath = GetBackupFilePath(targetSlot, backupTime);
                    
                    // 백업 시 플레이어의 모든 아이템을 순회하면서 유니크 ID와 Item.variables 전체 수집
                    var backupDataList = new List<BackupItemData>();
                    CollectBackupDataFromAllItems(backupDataList);
                    
                    // 백업 데이터를 바이너리 형식으로 기록
                    SaveBackupDataBinary(backupDataList, backupPath);
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 백업 파일 생성 (유니크 ID + Item.variables 포함): {Path.GetFileName(backupPath)} (시간: {backupTime:yyyy-MM-dd HH:mm:ss}, 항목: {backupDataList.Count}개)");
#endif
                    
                    // 오래된 백업 파일 정리 (최대 개수 초과 시)
                    CleanupOldBackups(targetSlot);
                    
                    // 백업 파일 생성 후 목록 새로고침 (옵션 패널이 열려 있는 경우)
                    // 생성한 슬롯의 목록을 새로고침하도록 보장
                    try
                    {
                        // 슬롯 캐시를 클리어하여 최신 슬롯 정보를 사용하도록 함
                        GunMaster.Helpers.SaveSlotHelper.ClearCache();
                        
                        // 백업 파일 목록 새로고침 (생성한 슬롯의 목록이 표시되도록)
                        // 백업 파일 생성 후이므로 강제로 새로고침하여 새로 생성된 파일이 목록에 표시되도록 함
                        GunMaster.Settings.ProficiencySettings.RefreshBackupFileList(forceRefresh: true);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] 백업 파일 생성 후 목록 새로고침 완료 (슬롯 {targetSlot})");
#endif
                    }
                    catch (Exception refreshEx)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] 백업 파일 생성 후 목록 새로고침 오류 (무시됨): {refreshEx.Message}");
#endif
                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogError($"[GunMaster] 백업 파일 생성 실패: {ex.Message}");
                }
            }
            
            // 파일 저장은 더 이상 수행하지 않음 (Item.variables에 저장되므로)
            return;
        }
        
        /// <summary>
        /// 강제 저장 (게임 종료 시 등)
        /// </summary>
        public void ForceSave()
        {
            SaveData(force: true);
        }
        
        /// <summary>
        /// 바이너리 형식으로 데이터 저장
        /// </summary>
        private void SaveDataBinary(List<WeaponProficiencyFullData> dataList, string filePath)
        {
            using (var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(fileStream, Encoding.UTF8))
            {
                // 파일 헤더: 매직 넘버 + 버전
                writer.Write(Encoding.UTF8.GetBytes(BINARY_FILE_MAGIC));
                writer.Write(BINARY_FILE_VERSION);
                
                // 데이터 개수
                writer.Write(dataList.Count);
                
                // 각 데이터 저장
                foreach (var data in dataList)
                {
                    // uniqueId
                    string uniqueId = string.IsNullOrEmpty(data.uniqueId) ? data.itemId.ToString() : data.uniqueId;
                    byte[] uniqueIdBytes = Encoding.UTF8.GetBytes(uniqueId);
                    writer.Write(uniqueIdBytes.Length);
                    writer.Write(uniqueIdBytes);
                    
                    // 기본 데이터
                    writer.Write(data.itemId);
                    writer.Write(data.proficiency);
                    writer.Write(data.proficiencyCount);
                    writer.Write(data.maxProficiencyCount);
                    writer.Write(data.currentXP);
                    writer.Write(data.maxXP);
                    writer.Write((int)data.currentStage);
                    
                    // statBoosts
                    int statBoostsCount = data.statBoosts?.Count ?? 0;
                    writer.Write(statBoostsCount);
                    if (data.statBoosts != null)
                    {
                        foreach (var kvp in data.statBoosts)
                        {
                            writer.Write(kvp.Key);
                            writer.Write(kvp.Value);
                        }
                    }
                    
                    // originalStats
                    int originalStatsCount = data.originalStats?.Count ?? 0;
                    writer.Write(originalStatsCount);
                    if (data.originalStats != null)
                    {
                        foreach (var kvp in data.originalStats)
                        {
                            writer.Write(kvp.Key);
                            writer.Write(kvp.Value);
                        }
                    }
                    
                    // 버전 2: 스텟 포인트 시스템 관련 필드
                    writer.Write(data.isStatPointSystemEnabled);
                    writer.Write(data.statPoints);
                    int investedStatPointsCount = data.investedStatPoints?.Count ?? 0;
                    writer.Write(investedStatPointsCount);
                    if (data.investedStatPoints != null)
                    {
                        foreach (var kvp in data.investedStatPoints)
                        {
                            writer.Write(kvp.Key);
                            writer.Write(kvp.Value);
                        }
                    }
                }
                
                // 저장 완료 보장: OS 버퍼까지 강제로 플러시
                fileStream.Flush(true);
            }
        }
        
        /// <summary>
        /// 바이너리 형식으로 데이터 로드
        /// </summary>
        private List<WeaponProficiencyFullData> LoadDataBinary(string filePath)
        {
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] [LoadDataBinary] 바이너리 파일 로드 시작: {Path.GetFileName(filePath)}");
#endif
            var weaponProficiencies = new List<WeaponProficiencyFullData>();
            
            try
            {
                using (var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                using (var reader = new BinaryReader(fileStream, Encoding.UTF8))
                {
                    // 파일 헤더 확인
                    byte[] magicBytes = reader.ReadBytes(BINARY_FILE_MAGIC.Length);
                    string magic = Encoding.UTF8.GetString(magicBytes);
                    
                    if (magic != BINARY_FILE_MAGIC)
                    {
                        UnityEngine.Debug.LogError($"[GunMaster] [LoadDataBinary] 매직 넘버 불일치: {magic} (예상: {BINARY_FILE_MAGIC})");
                        return weaponProficiencies;
                    }
                    
                    int version = reader.ReadInt32();
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] [LoadDataBinary] 파일 버전: {version} (현재 버전: {BINARY_FILE_VERSION})");
#endif
                    if (version < 1 || version > BINARY_FILE_VERSION)
                    {
                        UnityEngine.Debug.LogError($"[GunMaster] [LoadDataBinary] 지원하지 않는 버전: {version}");
                        return weaponProficiencies;
                    }
                    
                    // 데이터 개수
                    int count = reader.ReadInt32();
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] [LoadDataBinary] 데이터 개수: {count}");
#endif
                    
                    // 각 데이터 로드
                    for (int i = 0; i < count; i++)
                    {
                        try
                        {
                            // uniqueId
                            int uniqueIdLength = reader.ReadInt32();
                            byte[] uniqueIdBytes = reader.ReadBytes(uniqueIdLength);
                            string uniqueId = Encoding.UTF8.GetString(uniqueIdBytes);
                            
                            // 기본 데이터
                            int itemId = reader.ReadInt32();
                            float proficiency = reader.ReadSingle();
                            int proficiencyCount = reader.ReadInt32();
                            int maxProficiencyCount = reader.ReadInt32();
                            int currentXP = reader.ReadInt32();
                            int maxXP = reader.ReadInt32();
                            int currentStage = reader.ReadInt32();
                            
                            // statBoosts
                            int statBoostsCount = reader.ReadInt32();
                            var statBoosts = new Dictionary<int, float>();
                            for (int j = 0; j < statBoostsCount; j++)
                            {
                                int statHash = reader.ReadInt32();
                                float value = reader.ReadSingle();
                                statBoosts[statHash] = value;
                            }
                            
                            // originalStats
                            int originalStatsCount = reader.ReadInt32();
                            var originalStats = new Dictionary<int, float>();
                            for (int j = 0; j < originalStatsCount; j++)
                            {
                                int statHash = reader.ReadInt32();
                                float value = reader.ReadSingle();
                                originalStats[statHash] = value;
                            }
                            
                            // 버전 2: 스텟 포인트 시스템 관련 필드 (버전 1에서는 기본값 사용)
                            bool isStatPointSystemEnabled = false;
                            int statPoints = 0;
                            var investedStatPoints = new Dictionary<int, int>();
                            
                            if (version >= 2)
                            {
                                isStatPointSystemEnabled = reader.ReadBoolean();
                                statPoints = reader.ReadInt32();
                                int investedStatPointsCount = reader.ReadInt32();
                                for (int j = 0; j < investedStatPointsCount; j++)
                                {
                                    int statHash = reader.ReadInt32();
                                    int investedPoints = reader.ReadInt32();
                                    investedStatPoints[statHash] = investedPoints;
                                }
                            }
                            
                            // WeaponProficiencyFullData 생성
                            var data = new WeaponProficiencyFullData
                            {
                                itemId = itemId,
                                uniqueId = uniqueId,
                                proficiency = proficiency,
                                proficiencyCount = proficiencyCount,
                                maxProficiencyCount = maxProficiencyCount,
                                currentXP = currentXP,
                                maxXP = maxXP,
                                currentStage = (ProficiencyStage)currentStage,
                                lastLocationUpdateTime = Time.timeAsDouble, // 초기 생성 시간 기록 (마이그레이션된 데이터는 0.0일 수 있음)
                                isStatPointSystemEnabled = isStatPointSystemEnabled,
                                statPoints = statPoints
                            };
                            
                            // 바이너리 로드 시에는 Dictionary를 직접 설정하고 List도 업데이트
                            // setter를 통해 설정하면 자동으로 List도 업데이트됨
                            data.statBoosts = statBoosts;
                            data.originalStats = originalStats;
                            data.investedStatPoints = investedStatPoints;
                            
                            // Dictionary가 설정되었지만 List가 업데이트되지 않았을 수 있으므로 확인
                            // statBoosts 속성의 setter가 호출되면 자동으로 statBoostsList가 업데이트되지만,
                            // 확실하게 하기 위해 다시 설정
                            if (statBoosts != null && statBoosts.Count > 0)
                            {
                                // setter를 다시 호출하여 List 업데이트 보장
                                data.statBoosts = new Dictionary<int, float>(statBoosts);
                            }
                            if (originalStats != null && originalStats.Count > 0)
                            {
                                // setter를 다시 호출하여 List 업데이트 보장
                                data.originalStats = new Dictionary<int, float>(originalStats);
                            }
                            if (investedStatPoints != null && investedStatPoints.Count > 0)
                            {
                                // setter를 다시 호출하여 List 업데이트 보장
                                data.investedStatPoints = new Dictionary<int, int>(investedStatPoints);
                            }
                            
                            weaponProficiencies.Add(data);
                        }
                        catch (Exception itemEx)
                        {
                            UnityEngine.Debug.LogError($"[GunMaster] [LoadDataBinary] 항목 {i+1}/{count} 로드 실패: {itemEx.Message}\n{itemEx.StackTrace}");
                        }
                    }
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] [LoadDataBinary] 바이너리 파일 로드 완료 - {weaponProficiencies.Count}개 항목 로드됨");
#endif
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] [LoadDataBinary] 바이너리 파일 로드 실패: {ex.Message}\n{ex.StackTrace}");
            }
            
            return weaponProficiencies;
        }
        
        /// <summary>
        /// 총기 숙련도 데이터 가져오기 (고유 ID로)
        /// </summary>
        public WeaponProficiencyFullData? GetWeaponProficiencyFullData(string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return null;
                
            if (_proficiencyData.TryGetValue(uniqueId, out var data))
            {
                return data;
            }
            return null;
        }
        
        /// <summary>
        /// 총기 숙련도 데이터 저장
        /// </summary>
        public void SaveWeaponProficiencyFullData(WeaponProficiencyFullData data, bool immediateSave = false)
        {
            if (data == null)
                return;

            // uniqueId가 없으면 itemId를 uniqueId로 사용 (호환성 유지)
            string uniqueId = string.IsNullOrEmpty(data.uniqueId) 
                ? data.itemId.ToString() 
                : data.uniqueId;

            // 저장 전 statBoosts와 originalStats 확인 및 statBoostsList 업데이트
            // 중요: Dictionary를 수정한 후에는 setter를 호출하여 statBoostsList도 업데이트해야 함
            if (data.statBoosts != null && data.statBoosts.Count > 0)
            {
                // setter를 호출하여 statBoostsList도 업데이트
                data.statBoosts = data.statBoosts;
            }
            if (data.originalStats != null && data.originalStats.Count > 0)
            {
                // setter를 호출하여 originalStatsList도 업데이트
                data.originalStats = data.originalStats;
            }

            // 저장 전 중복 위치 체크 및 정리
            // 같은 위치에 이미 데이터가 있으면 기존 데이터 제거 (중복 방지)
            string newLocation = ExtractLocationFromUniqueId(uniqueId);
            if (!string.IsNullOrEmpty(newLocation) && newLocation != "Unknown")
            {
                // 같은 위치의 기존 데이터 찾기
                var duplicateKeys = new List<string>();
                foreach (var kvp in _proficiencyData)
                {
                    if (kvp.Key == uniqueId)
                        continue; // 현재 저장할 데이터는 제외
                    
                    if (kvp.Value == null)
                        continue;
                    
                    // 같은 itemId이고 같은 위치인 경우
                    if (kvp.Value.itemId == data.itemId)
                    {
                        string existingLocation = ExtractLocationFromUniqueId(kvp.Key);
                        if (existingLocation == newLocation)
                        {
                            duplicateKeys.Add(kvp.Key);
                        }
                    }
                }
                
                // 중복 데이터 제거 (더 최신 데이터 유지)
                if (duplicateKeys.Count > 0)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] SaveWeaponProficiencyFullData: 중복 위치 발견 - 위치: {newLocation}, itemId: {data.itemId}, 중복 개수: {duplicateKeys.Count}");
#endif
                    foreach (var duplicateKey in duplicateKeys)
                    {
                        _proficiencyData.Remove(duplicateKey);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] SaveWeaponProficiencyFullData: 중복 데이터 제거 - key: {duplicateKey}");
#endif
                    }
                }
            }

            _proficiencyData[uniqueId] = data;
            _hasUnsavedChanges = true;
            
            // Item.variables에 저장하므로 파일 저장은 더 이상 필요 없음
            // if (immediateSave)
            // {
            //     SaveData(force: true);
            // }
            // else
            // {
            //     CheckAndSaveBatch();
            // }
        }
        
        /// <summary>
        /// 현재 씬이 Base 기지인지 확인
        /// </summary>
        private bool IsBaseScene()
        {
            // 씬 이름 부분 매칭 대신 SceneHelper 사용 (전투맵 오판 방지)
            return SceneHelper.IsBaseScene();
        }

        /// <summary>
        /// 배치 저장 체크 및 실행 (주기적으로 호출)
        /// 이제는 Item.variables에 저장하므로 파일 저장은 필요 없음
        /// </summary>
        public void CheckAndSaveBatch()
        {
            // Item.variables에 저장하므로 파일 저장은 더 이상 필요 없음
            // 이 메서드는 호환성을 위해 유지하지만 아무 작업도 수행하지 않음
            return;
        }

        /// <summary>
        /// 원본 스탯 값 저장 (고유 ID로)
        /// </summary>
        public void SaveOriginalStat(string uniqueId, int statHash, float originalValue)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return;
                
            var data = GetWeaponProficiencyFullData(uniqueId);
            if (data == null)
            {
                // uniqueId에서 TypeID 추출
                int itemId = GunMaster.Helpers.ItemUniqueIdHelper.ExtractTypeId(uniqueId);
                data = new WeaponProficiencyFullData
                {
                    itemId = itemId,
                    uniqueId = uniqueId,
                    lastLocationUpdateTime = Time.timeAsDouble // 초기 생성 시간 기록
                };
            }

            if (data.originalStats == null)
            {
                data.originalStats = new Dictionary<int, float>();
            }

            data.originalStats[statHash] = originalValue;
            SaveWeaponProficiencyFullData(data);
        }

        /// <summary>
        /// 원본 스탯 값 가져오기 (고유 ID로)
        /// </summary>
        public float GetOriginalStat(string uniqueId, int statHash)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return 0f;
                
            var data = GetWeaponProficiencyFullData(uniqueId);
            if (data?.originalStats != null && data.originalStats.TryGetValue(statHash, out float value))
            {
                return value;
            }
            return 0f;
        }

        /// <summary>
        /// 원본 스탯 값이 저장되어 있는지 확인 (고유 ID로)
        /// </summary>
        public bool HasOriginalStat(string uniqueId, int statHash)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return false;
                
            var data = GetWeaponProficiencyFullData(uniqueId);
            return data?.originalStats != null && data.originalStats.ContainsKey(statHash);
        }

        /// <summary>
        /// 모든 총기 숙련도 데이터 가져오기 (복원용 - 위치 기반)
        /// </summary>
        public Dictionary<string, WeaponProficiencyFullData> GetAllProficiencyData()
        {
            var result = new Dictionary<string, WeaponProficiencyFullData>();
            foreach (var kvp in _proficiencyData)
            {
                var data = kvp.Value;
                if (data != null)
                {
// statBoosts가 있지만 statBoostsList가 비어있으면 복원
                    if ((data.statBoosts != null && data.statBoosts.Count > 0) && 
                        (data.statBoostsList == null || data.statBoostsList.Count == 0))
                    {
// statBoosts에서 List 복원
                        data.statBoosts = data.statBoosts; // setter를 호출하여 List 업데이트
                    }
                    // statBoostsList가 있지만 statBoosts가 비어있으면 복원
                    else if ((data.statBoosts == null || data.statBoosts.Count == 0) && 
                             (data.statBoostsList != null && data.statBoostsList.Count > 0))
                    {
// statBoostsList에서 Dictionary 복원
                        var restoredStatBoosts = new Dictionary<int, float>();
                        foreach (var entry in data.statBoostsList)
                        {
                            if (entry != null)
                                restoredStatBoosts[entry.statHash] = entry.value;
                        }
                        data.statBoosts = restoredStatBoosts;
                        
                        // originalStats도 복원
                        if ((data.originalStats == null || data.originalStats.Count == 0) && 
                            (data.originalStatsList != null && data.originalStatsList.Count > 0))
                        {
                            var restoredOriginalStats = new Dictionary<int, float>();
                            foreach (var entry in data.originalStatsList)
                            {
                                if (entry != null)
                                    restoredOriginalStats[entry.statHash] = entry.value;
                            }
                            data.originalStats = restoredOriginalStats;
                        }
}
                }
                result[kvp.Key] = data;
            }
            return result;
        }
        
        /// <summary>
        /// 런타임 객체 주소 기반 데이터 가져오기
        /// Item.variables에서 item.GetString(PROFICIENCY_DATA_KEY)로 데이터를 가져옵니다.
        /// </summary>
        public WeaponProficiencyFullData? GetRuntimeProficiencyData(Item item)
        {
            if (item == null)
                return null;
            
            // Item.variables에서 item.GetString(PROFICIENCY_DATA_KEY)로 데이터 가져오기
            var data = ItemVariablesHelper.LoadProficiencyData(item);
            
            // 수동 분배 모드일 때 statPoints 재계산 (초기화 시 누적 방지)
            if (data != null && !ProficiencySettings.AutoStatAllocation)
            {
                // 현재 레벨까지의 총 포인트 계산 (레벨업으로 얻은 포인트)
                int currentLevel = data.proficiencyCount;
                int totalPointsForLevel = CalculateTotalStatPointsForLevel(currentLevel);
                
                // 목표 달성으로 얻은 자유 포인트 계산
                int freePoints = GetFreePointsForWeapon(item);
                
                // 총 포인트 = 레벨업 포인트 + 자유 포인트
                int totalPoints = totalPointsForLevel + freePoints;
                
                // 투자된 포인트 계산 (1포인트 고정 모드 시 투자당 1로 계산)
                int investedPoints = 0;
                if (data.investedStatPoints != null)
                {
                    foreach (var kvp in data.investedStatPoints)
                    {
                        int statHash = kvp.Key;
                        int investmentCount = kvp.Value;
                        
                        int cost;
                        if (ProficiencySettings.OnePointPerInvestment)
                        {
                            cost = investmentCount; // 1포인트당 1
                        }
                        else
                        {
                            cost = 0;
                            for (int i = 1; i <= investmentCount; i++)
                            {
                                if (StatBoostSystem.DoubleCostStats.Contains(statHash))
                                    cost += i * i;
                                else
                                    cost += i;
                            }
                        }
                        investedPoints += cost;
                    }
                }
                
                // 잔여 포인트 = 총 포인트 - 투자된 포인트
                // 총 포인트 = 레벨업 포인트 + 자유 포인트
                // 자유 포인트를 사용한 투자는 statPoints에서 차감되지 않으므로,
                // investedPoints에서 자유 포인트 사용량을 빼서 계산
                int freePointsUsed = data.freePointsUsed; // 사용한 자유 포인트
                
                // freePointsUsed가 초기화되지 않았거나 음수인 경우 0으로 설정
                if (freePointsUsed < 0)
                {
                    freePointsUsed = 0;
                }
                
                // freePointsUsed가 investedPoints보다 크면 investedPoints로 제한
                // (자유 포인트 사용량이 투자된 포인트보다 클 수 없음)
                freePointsUsed = Mathf.Min(freePointsUsed, investedPoints);
                
                int investedPointsFromStatPoints = Mathf.Max(0, investedPoints - freePointsUsed); // statPoints에서 차감된 투자 비용
                int correctStatPoints = totalPointsForLevel - investedPointsFromStatPoints;
                
                // statPoints는 음수가 될 수 없음
                correctStatPoints = Mathf.Max(0, correctStatPoints);
                
                // freePointsUsed도 올바르게 저장 (초기화되지 않았거나 잘못된 경우 수정)
                bool freePointsUsedChanged = false;
                if (data.freePointsUsed != freePointsUsed)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] GetRuntimeProficiencyData: freePointsUsed 수정 - itemId={data.itemId}, 이전={data.freePointsUsed}, 수정={freePointsUsed}");
#endif
                    data.freePointsUsed = freePointsUsed;
                    freePointsUsedChanged = true;
                }
                
                // statPoints가 올바르지 않으면 재계산
                if (data.statPoints != correctStatPoints || freePointsUsedChanged)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] GetRuntimeProficiencyData: statPoints 재계산 - itemId={data.itemId}, 레벨={currentLevel}, 이전={data.statPoints}, 레벨업포인트={totalPointsForLevel}, 자유포인트={freePoints}, 총포인트={totalPoints}, 투자={investedPoints}, 자유포인트사용={freePointsUsed}, statPoints투자={investedPointsFromStatPoints}, 재계산={correctStatPoints}");
#endif
                    data.statPoints = correctStatPoints;
                    // 재계산된 값을 저장하여 다음 호출 시 올바른 값이 반환되도록 함
                    SaveRuntimeProficiencyData(item, data);
                }
            }
            
            return data;
        }
        
        /// <summary>
        /// 현재 레벨까지의 총 스탯 포인트 계산 (레벨업 포인트만, 투자된 포인트는 제외)
        /// </summary>
        private int CalculateTotalStatPointsForLevel(int currentLevel)
        {
            if (currentLevel <= 0)
                return 0;
            
            int totalPoints = 0;
            for (int level = 1; level <= currentLevel; level++)
            {
                int points = 1; // 기본 1포인트
                
                // 10레벨 단위 보너스
                if (level % 10 == 0)
                {
                    points += 2; // 추가 2포인트
                }
                
                totalPoints += points;
            }
            
            return totalPoints;
        }
        
        /// <summary>
        /// 무기별 자유 포인트 가져오기 (statBoost + otherGoals 모두 카운트)
        /// </summary>
        public int GetFreePointsForWeapon(Item item)
        {
            if (item == null)
                return 0;
            
            try
            {
                string weaponId = item.TypeID.ToString();
                var data = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.Instance.GetData();
                
                if (data?.achievedGoals == null)
                    return 0;
                
                int weaponFreePoints = 0;
                
                // 1. statBoost에서 달성한 목표 계산
                if (data.achievedGoals.statBoost != null && data.achievedGoals.statBoost.ContainsKey(weaponId))
                {
                    var weaponStatBoosts = data.achievedGoals.statBoost[weaponId];
                    if (weaponStatBoosts != null)
                    {
                        foreach (var statKvp in weaponStatBoosts)
                        {
                            foreach (var percentageKvp in statKvp.Value)
                            {
                                if (percentageKvp.Value) // 달성한 목표만
                                {
                                    weaponFreePoints += 1;
                                }
                            }
                        }
                    }
                }
                
                // 2. otherGoals에서 달성한 목표 계산 (레벨 목표, 마일스톤 목표 등)
                if (data.achievedGoals.otherGoals != null && data.achievedGoals.otherGoals.ContainsKey(weaponId))
                {
                    var weaponOtherGoals = data.achievedGoals.otherGoals[weaponId];
                    if (weaponOtherGoals != null)
                    {
                        foreach (var goalKvp in weaponOtherGoals)
                        {
                            if (goalKvp.Value) // 달성한 목표만
                            {
                                weaponFreePoints += 1;
                            }
                        }
                    }
                }
                
                return weaponFreePoints;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] WeaponProficiencyDataManager.GetFreePointsForWeapon 오류: {ex.Message}");
#endif
                return 0;
            }
        }
        
        /// <summary>
        /// 런타임 객체 주소 기반 데이터 저장
        /// Item.variables에 직접 저장하므로 위치와 상관없이 동작합니다.
        /// </summary>
        public void SaveRuntimeProficiencyData(Item item, WeaponProficiencyFullData data)
        {
            if (item == null || data == null)
                return;
            
            // uniqueId가 없으면 생성 (Item.variables에서 가져오거나 새로 생성)
            if (string.IsNullOrEmpty(data.uniqueId))
            {
                var existingData = ItemVariablesHelper.LoadProficiencyData(item);
                if (existingData != null && !string.IsNullOrEmpty(existingData.uniqueId))
                {
                    // 기존 uniqueId 사용
                    data.uniqueId = existingData.uniqueId;
                }
                else
                {
                    // 새로 생성 (itemId와 객체 주소 기반)
                    int itemAddress = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item);
                    data.uniqueId = $"{data.itemId}_{itemAddress}";
                }
            }
            
            // Item.variables에 저장 (세이브 파일에 자동으로 저장됨)
            // randomBoosts와 investedBoosts를 별도로 전달
            ItemVariablesHelper.SaveProficiencyData(item, data, data.randomBoosts, data.investedBoosts);
        }
        
        /// <summary>
        /// 위치 기반 데이터를 런타임 객체 주소와 매핑 (로드 시 호출)
        /// Item.variables에서 item.GetString(PROFICIENCY_DATA_KEY)로 데이터를 가져옵니다.
        /// </summary>
        public void MapLocationDataToRuntimeObject(Item item, string location)
        {
            if (item == null || string.IsNullOrEmpty(location))
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] MapLocationDataToRuntimeObject: 잘못된 파라미터 - item={item?.TypeID ?? -1}, location={location}");
#endif
                return;
            }
            
            // Item.variables에서 item.GetString(PROFICIENCY_DATA_KEY)로 데이터 가져오기
            var variablesData = ItemVariablesHelper.LoadProficiencyData(item);
            if (variablesData != null)
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] MapLocationDataToRuntimeObject: Item.variables에서 데이터 로드 - itemId={variablesData.itemId}, location={location}");
#endif
                // Item.variables에 데이터가 있으면 위치 기반 데이터는 사용하지 않음
                return;
            }
            
#if DEBUG
            UnityEngine.Debug.LogWarning($"[GunMaster] MapLocationDataToRuntimeObject: Item.variables에 데이터 없음 - itemId={item.TypeID}, location={location}");
#endif
            // Item.variables에 데이터가 없으면 아무것도 하지 않음 (위치 기반 데이터는 더 이상 사용하지 않음)
        }
        
        /// <summary>
        /// 런타임 데이터 초기화 (씬 로드 시 호출)
        /// </summary>
        public void ClearRuntimeData()
        {
            lock (_runtimeDataLock)
            {
                _runtimeProficiencyData.Clear();
            }
        }
        
        /// <summary>
        /// 특정 아이템의 런타임 데이터 삭제
        /// </summary>
        public void ClearRuntimeDataForItem(Item item)
        {
            if (item == null)
                return;
                
            int itemAddress = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item);
            lock (_runtimeDataLock)
            {
                _runtimeProficiencyData.Remove(itemAddress);
            }
        }

        /// <summary>
        /// 모든 데이터 초기화 (디버그용)
        /// </summary>
        public void ResetAllData()
        {
            // 1. 런타임 데이터 초기화
            lock (_runtimeDataLock)
            {
                _runtimeProficiencyData.Clear();
            }
            
            // 2. 저장된 데이터 초기화
            _proficiencyData.Clear();
            
            // 3. 로컬 파일 삭제
            try
            {
                string dataFilePath = DataFilePath;
                if (File.Exists(dataFilePath))
                {
                    File.Delete(dataFilePath);
                }
                
                // 백업 파일도 삭제
                string backupPath = dataFilePath + ".backup";
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ResetAllData: 파일 삭제 오류 - {ex.Message}");
#endif
            }
            
            // 4. Steam Cloud 파일 삭제
            try
            {
                if (SteamCloudHelper.IsCloudEnabled())
                {
                    SteamCloudHelper.DeleteFromCloud();
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ResetAllData: Steam Cloud 삭제 오류 - {ex.Message}");
#endif
            }
            
            // 5. 변경 플래그 초기화 (데이터가 없으므로 저장할 필요 없음)
            _hasUnsavedChanges = false;
        }

        /// <summary>
        /// 특정 총기 데이터 초기화 (디버그용)
        /// </summary>
        public void ResetWeaponData(string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return;
                
            _proficiencyData.Remove(uniqueId);
            _hasUnsavedChanges = true;
            SaveData(force: true);
        }

        /// <summary>
        /// 특정 총기 데이터 삭제 (위치 변경 시 마이그레이션 후 기존 데이터 삭제용)
        /// </summary>
        public void RemoveWeaponProficiencyData(string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return;
                
            if (_proficiencyData.Remove(uniqueId))
            {
                _hasUnsavedChanges = true;
            }
        }

        /// <summary>
        /// 저장 데이터 구조 (JsonUtility는 Dictionary를 지원하지 않으므로 리스트 사용)
        /// </summary>
        [Serializable]
        private class ProficiencySaveData
        {
            public List<WeaponProficiencyFullData> weaponProficiencies = new List<WeaponProficiencyFullData>();
        }

        #region 데이터 정리 기능

        /// <summary>
        /// 같은 위치에 중복된 데이터를 정리합니다. (데이터 무결성 보장)
        /// 각 위치에는 하나의 아이템만 존재해야 합니다.
        /// </summary>
        /// <returns>정리된 중복 항목 수</returns>
        private int CleanupDuplicateLocations()
        {
            int removedCount = 0;
            var locationGroups = new Dictionary<string, List<(string key, WeaponProficiencyFullData data, double updateTime)>>();

            try
            {
                // 1. 위치별로 데이터 그룹화
                foreach (var kvp in _proficiencyData)
                {
                    if (kvp.Value == null)
                        continue;

                    string location = kvp.Key;
                    double updateTime = kvp.Value.lastLocationUpdateTime;

                    if (!locationGroups.ContainsKey(location))
                    {
                        locationGroups[location] = new List<(string, WeaponProficiencyFullData, double)>();
                    }

                    locationGroups[location].Add((kvp.Key, kvp.Value, updateTime));
                }

                // 2. 중복 위치 발견 시 정리
                foreach (var group in locationGroups)
                {
                    string location = group.Key;
                    var items = group.Value;

                    if (items.Count > 1)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] 중복 위치 발견: {location}에 {items.Count}개 항목 존재");
#endif
                        // 최신 업데이트 시간을 가진 데이터를 유지 (lastLocationUpdateTime 기준)
                        // 업데이트 시간이 같거나 0인 경우, 더 높은 경험치를 가진 데이터를 유지
                        var sortedItems = items.OrderByDescending(x => x.updateTime)
                                              .ThenByDescending(x => x.data.currentXP)
                                              .ThenByDescending(x => x.data.proficiencyCount)
                                              .ToList();

                        // 첫 번째 항목(최신/최고 데이터) 유지
                        var keepItem = sortedItems[0];
                        
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] 위치 {location} 정리: {keepItem.data.itemId} 유지 (업데이트 시간: {keepItem.updateTime}, XP: {keepItem.data.currentXP})");
#endif

                        // 나머지 항목 제거
                        for (int i = 1; i < sortedItems.Count; i++)
                        {
                            var removeItem = sortedItems[i];
                            _proficiencyData.Remove(removeItem.key);
                            removedCount++;

#if DEBUG
                            UnityEngine.Debug.LogWarning($"[GunMaster] 위치 {location}에서 중복 제거: itemId {removeItem.data.itemId} (업데이트 시간: {removeItem.updateTime}, XP: {removeItem.data.currentXP})");
#endif
                        }
                    }
                }

                if (removedCount > 0)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 중복 위치 정리 완료: {removedCount}개 항목 제거됨");
#endif
                    _hasUnsavedChanges = true; // 변경사항이 있으므로 저장 필요
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 중복 위치 정리 중 오류: {ex.Message}");
#endif
            }

            return removedCount;
        }

        /// <summary>
        /// 위치 중복 검증을 수행합니다.
        /// </summary>
        /// <returns>중복 위치 정보 (위치 -> 중복 개수)</returns>
        public Dictionary<string, int> ValidateLocationUniqueness()
        {
            var duplicates = new Dictionary<string, int>();
            var locationCounts = new Dictionary<string, int>();

            try
            {
                // 위치별 개수 카운트
                foreach (var kvp in _proficiencyData)
                {
                    if (kvp.Value == null)
                        continue;

                    string location = kvp.Key;
                    if (!locationCounts.ContainsKey(location))
                    {
                        locationCounts[location] = 0;
                    }
                    locationCounts[location]++;
                }

                // 중복 위치 찾기
                foreach (var kvp in locationCounts)
                {
                    if (kvp.Value > 1)
                    {
                        duplicates[kvp.Key] = kvp.Value;
                    }
                }

#if DEBUG
                if (duplicates.Count > 0)
                {
                    UnityEngine.Debug.LogWarning($"[GunMaster] 위치 중복 검증: {duplicates.Count}개 위치에서 중복 발견");
                    foreach (var dup in duplicates)
                    {
                        UnityEngine.Debug.LogWarning($"[GunMaster] - 위치 {dup.Key}: {dup.Value}개 항목");
                    }
                }
                else
                {
                    UnityEngine.Debug.Log("[GunMaster] 위치 중복 검증: 중복 없음 (정상)");
                }
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 위치 중복 검증 중 오류: {ex.Message}");
#endif
            }

            return duplicates;
        }

        /// <summary>
        /// 데이터 무결성 검증에 위치 중복 체크를 추가합니다.
        /// </summary>
        private void ValidateLocationIntegrity(DataIntegrityCheck check)
        {
            try
            {
                var duplicates = ValidateLocationUniqueness();
                if (duplicates.Count > 0)
                {
                    check.IsValid = false;
                    check.InvalidItems += duplicates.Values.Sum() - duplicates.Count; // 중복 항목 수 (유지할 항목 제외)
                    foreach (var dup in duplicates)
                    {
                        check.Issues.Add($"위치 중복: {dup.Key}에 {dup.Value}개 항목 존재 (1개만 허용)");
                    }
                }
            }
            catch (Exception ex)
            {
                check.IsValid = false;
                check.Issues.Add($"위치 중복 검증 중 오류: {ex.Message}");
            }
        }

        #endregion

        #region 데이터 동기화 기능

        /// <summary>
        /// 데이터 동기화 결과 구조체
        /// </summary>
        public struct DataSyncResult
        {
            public bool IsSuccess;
            public int TotalItems;
            public int SyncedItems;
            public int FailedItems;
            public List<string> Errors;
            public DateTime SyncTime;

            public DataSyncResult()
            {
                IsSuccess = false;
                TotalItems = 0;
                SyncedItems = 0;
                FailedItems = 0;
                Errors = new List<string>();
                SyncTime = DateTime.Now;
            }
        }

        /// <summary>
        /// 데이터 무결성 검증 결과 구조체
        /// </summary>
        public struct DataIntegrityCheck
        {
            public bool IsValid;
            public int TotalItems;
            public int ValidItems;
            public int InvalidItems;
            public List<string> Issues;
            public DateTime CheckTime;

            public DataIntegrityCheck()
            {
                IsValid = true;
                TotalItems = 0;
                ValidItems = 0;
                InvalidItems = 0;
                Issues = new List<string>();
                CheckTime = DateTime.Now;
            }
        }

        /// <summary>
        /// 데이터 무결성 검증을 수행합니다.
        /// </summary>
        /// <returns>검증 결과</returns>
        public DataIntegrityCheck ValidateDataIntegrity()
        {
            var result = new DataIntegrityCheck();
            result.CheckTime = DateTime.Now;

            try
            {
                lock (_runtimeDataLock)
                {
                    result.TotalItems = _runtimeProficiencyData.Count + _proficiencyData.Count;

                    // 런타임 데이터 검증
                    foreach (var kvp in _runtimeProficiencyData)
                    {
                        var data = kvp.Value;
                        if (data == null)
                        {
                            result.InvalidItems++;
                            result.Issues.Add($"런타임 데이터 null 발견: 키 {kvp.Key}");
                            result.IsValid = false;
                            continue;
                        }

                        if (string.IsNullOrEmpty(data.uniqueId))
                        {
                            result.InvalidItems++;
                            result.Issues.Add($"런타임 데이터 uniqueId 누락: 키 {kvp.Key}, itemId {data.itemId}");
                            result.IsValid = false;
                            continue;
                        }

                        if (data.proficiencyCount < 0 || data.currentXP < 0)
                        {
                            result.InvalidItems++;
                            result.Issues.Add($"런타임 데이터 음수 값: 키 {kvp.Key}, proficiencyCount {data.proficiencyCount}, currentXP {data.currentXP}");
                            result.IsValid = false;
                            continue;
                        }

                        result.ValidItems++;
                    }

                    // 저장 데이터 검증
                    foreach (var kvp in _proficiencyData)
                    {
                        var data = kvp.Value;
                        if (data == null)
                        {
                            result.InvalidItems++;
                            result.Issues.Add($"저장 데이터 null 발견: 위치 {kvp.Key}");
                            result.IsValid = false;
                            continue;
                        }

                        if (string.IsNullOrEmpty(data.uniqueId))
                        {
                            result.InvalidItems++;
                            result.Issues.Add($"저장 데이터 uniqueId 누락: 위치 {kvp.Key}, itemId {data.itemId}");
                            result.IsValid = false;
                            continue;
                        }

                        if (data.proficiencyCount < 0 || data.currentXP < 0)
                        {
                            result.InvalidItems++;
                            result.Issues.Add($"저장 데이터 음수 값: 위치 {kvp.Key}, proficiencyCount {data.proficiencyCount}, currentXP {data.currentXP}");
                            result.IsValid = false;
                            continue;
                        }

                        result.ValidItems++;
                    }

                    // 위치 중복 검증 추가
                    ValidateLocationIntegrity(result);
                }
            }
            catch (Exception ex)
            {
                result.IsValid = false;
                result.Issues.Add($"무결성 검증 중 예외 발생: {ex.Message}");
            }

#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] 데이터 무결성 검증 완료: 총 {result.TotalItems}개, 유효 {result.ValidItems}개, 무효 {result.InvalidItems}개");
            if (!result.IsValid && result.Issues.Count > 0)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] 무결성 검증 문제: {string.Join("; ", result.Issues)}");
            }
#endif

            return result;
        }

        /// <summary>
        /// 저장된 데이터와 메모리 데이터를 비교하여 동기화 상태를 검증합니다.
        /// </summary>
        /// <returns>동기화 검증 결과</returns>
        public DataSyncResult SyncDataValidation()
        {
            var result = new DataSyncResult();
            result.SyncTime = DateTime.Now;

            try
            {
                // 1. 현재 저장된 데이터 로드
                var savedData = LoadSavedDataForSync();
                if (savedData == null)
                {
                    result.Errors.Add("저장된 데이터를 로드할 수 없습니다.");
                    return result;
                }

                lock (_runtimeDataLock)
                {
                    // 2. 런타임 데이터를 위치 기반으로 변환하여 비교
                    var runtimeLocationData = ConvertRuntimeDataToLocationData();

                    // 런타임 데이터가 없을 때는 _proficiencyData와 저장된 파일을 직접 비교
                    if (runtimeLocationData.Count == 0)
                    {
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] 런타임 데이터가 없음 - _proficiencyData와 저장된 파일 직접 비교");
#endif
                        // _proficiencyData와 저장된 파일 비교
                        result.TotalItems = Math.Max(savedData.Count, _proficiencyData.Count);

                        foreach (var kvp in _proficiencyData)
                        {
                            string location = kvp.Key;
                            var memoryData = kvp.Value;

                            if (savedData.TryGetValue(location, out var savedItem))
                            {
                                // 데이터 비교
                                if (CompareWeaponProficiencyData(memoryData, savedItem))
                                {
                                    result.SyncedItems++;
                                }
                                else
                                {
                                    result.FailedItems++;
                                    result.Errors.Add($"데이터 불일치: 위치 {location}, itemId {memoryData.itemId}");
                                }
                            }
                            else
                            {
                                result.FailedItems++;
                                result.Errors.Add($"저장 데이터 누락: 위치 {location}, itemId {memoryData.itemId}");
                            }
                        }

                        // 저장 데이터에만 있는 항목 확인
                        foreach (var kvp in savedData)
                        {
                            if (!_proficiencyData.ContainsKey(kvp.Key))
                            {
                                result.FailedItems++;
                                result.Errors.Add($"메모리 데이터 누락: 위치 {kvp.Key}, itemId {kvp.Value.itemId}");
                            }
                        }
                    }
                    else
                    {
                        // 런타임 데이터가 있을 때는 런타임 데이터와 비교
                        result.TotalItems = Math.Max(savedData.Count, runtimeLocationData.Count);

                        // 3. 데이터 비교
                        foreach (var kvp in runtimeLocationData)
                        {
                            string location = kvp.Key;
                            var runtimeData = kvp.Value;

                            if (savedData.TryGetValue(location, out var savedItem))
                            {
                                // 데이터 비교
                                if (CompareWeaponProficiencyData(runtimeData, savedItem))
                                {
                                    result.SyncedItems++;
                                }
                                else
                                {
                                    result.FailedItems++;
                                    result.Errors.Add($"데이터 불일치: 위치 {location}, itemId {runtimeData.itemId}");
                                }
                            }
                            else
                            {
                                result.FailedItems++;
                                result.Errors.Add($"저장 데이터 누락: 위치 {location}, itemId {runtimeData.itemId}");
                            }
                        }

                        // 저장 데이터에만 있는 항목 확인
                        foreach (var kvp in savedData)
                        {
                            if (!runtimeLocationData.ContainsKey(kvp.Key))
                            {
                                result.FailedItems++;
                                result.Errors.Add($"런타임 데이터 누락: 위치 {kvp.Key}, itemId {kvp.Value.itemId}");
                            }
                        }
                    }
                }

                result.IsSuccess = result.FailedItems == 0;
            }
            catch (Exception ex)
            {
                result.IsSuccess = false;
                result.Errors.Add($"동기화 검증 중 예외 발생: {ex.Message}");
            }

#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] 데이터 동기화 검증 완료: 총 {result.TotalItems}개, 동기화 {result.SyncedItems}개, 불일치 {result.FailedItems}개");
            if (!result.IsSuccess && result.Errors.Count > 0 && result.Errors.Count <= 10)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] 동기화 검증 오류: {string.Join("; ", result.Errors)}");
            }
            else if (!result.IsSuccess && result.Errors.Count > 10)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] 동기화 검증 오류: {result.Errors.Count}개 오류 (처음 10개만 표시): {string.Join("; ", result.Errors.Take(10))}");
            }
#endif

            return result;
        }

        /// <summary>
        /// 데이터 동기화를 수행합니다. 불일치하는 데이터를 수정합니다.
        /// </summary>
        /// <param name="forceSync">강제 동기화 여부 (true일 경우 저장 데이터를 우선)</param>
        /// <returns>동기화 결과</returns>
        public DataSyncResult PerformDataSync(bool forceSync = false)
        {
            var result = new DataSyncResult();
            result.SyncTime = DateTime.Now;

            try
            {
                // 1. 먼저 데이터 무결성 검증
                var integrityCheck = ValidateDataIntegrity();
                if (!integrityCheck.IsValid)
                {
                    result.Errors.Add("데이터 무결성 검증 실패로 동기화 중단");
                    result.Errors.AddRange(integrityCheck.Issues);
                    return result;
                }

                // 2. 저장된 데이터 로드
                var savedData = LoadSavedDataForSync();
                if (savedData == null)
                {
                    result.Errors.Add("저장된 데이터를 로드할 수 없습니다.");
                    return result;
                }

                lock (_runtimeDataLock)
                {
                    var runtimeLocationData = ConvertRuntimeDataToLocationData();
                    int syncCount = 0;

                    // 런타임 데이터가 없을 때는 _proficiencyData를 기준으로 동기화
                    if (runtimeLocationData.Count == 0)
                    {
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] 런타임 데이터가 없음 - _proficiencyData와 저장된 파일 동기화");
#endif
                        result.TotalItems = Math.Max(savedData.Count, _proficiencyData.Count);

                        // _proficiencyData를 기준으로 동기화
                        foreach (var kvp in _proficiencyData)
                        {
                            string location = kvp.Key;
                            var memoryData = kvp.Value;

                            if (savedData.TryGetValue(location, out var savedItem))
                            {
                                if (!CompareWeaponProficiencyData(memoryData, savedItem))
                                {
                                    if (forceSync)
                                    {
                                        // 강제 동기화: 저장 데이터를 메모리로 복사
                                        memoryData.proficiencyCount = savedItem.proficiencyCount;
                                        memoryData.currentXP = savedItem.currentXP;
                                        memoryData.proficiency = savedItem.proficiency;
                                        memoryData.statBoosts = new Dictionary<int, float>(savedItem.statBoosts);
                                        memoryData.originalStats = new Dictionary<int, float>(savedItem.originalStats);
                                        memoryData.investedStatPoints = new Dictionary<int, int>(savedItem.investedStatPoints);
                                        memoryData.statPoints = savedItem.statPoints;
                                        memoryData.currentStage = savedItem.currentStage;
                                        memoryData.lastLocationUpdateTime = savedItem.lastLocationUpdateTime;
                                    }
                                    else
                                    {
                                        // 정상 동기화: 메모리를 저장 데이터로 업데이트
                                        savedItem.proficiencyCount = memoryData.proficiencyCount;
                                        savedItem.currentXP = memoryData.currentXP;
                                        savedItem.proficiency = memoryData.proficiency;
                                        savedItem.statBoosts = new Dictionary<int, float>(memoryData.statBoosts);
                                        savedItem.originalStats = new Dictionary<int, float>(memoryData.originalStats);
                                        savedItem.investedStatPoints = new Dictionary<int, int>(memoryData.investedStatPoints);
                                        savedItem.statPoints = memoryData.statPoints;
                                        savedItem.currentStage = memoryData.currentStage;
                                        savedItem.lastLocationUpdateTime = memoryData.lastLocationUpdateTime;
                                    }
                                    syncCount++;
                                }
                                result.SyncedItems++;
                            }
                            else
                            {
                                // 저장 데이터에 없는 경우 추가 (forceSync가 false일 때만)
                                if (!forceSync)
                                {
                                    savedData[location] = CreateDeepCopy(memoryData);
                                    syncCount++;
                                }
                                result.SyncedItems++;
                            }
                        }

                        // 저장 데이터에만 있는 항목 처리
                        foreach (var kvp in savedData)
                        {
                            if (!_proficiencyData.ContainsKey(kvp.Key))
                            {
                                if (forceSync)
                                {
                                    // 강제 동기화: 저장 데이터를 메모리에 추가
                                    _proficiencyData[kvp.Key] = CreateDeepCopy(kvp.Value);
                                }
                                else
                                {
                                    // 정상 동기화: 저장 데이터에서 제거하지 않음 (아이템이 나중에 로드될 수 있음)
                                }
                                syncCount++;
                                result.SyncedItems++;
                            }
                        }
                    }
                    else
                    {
                        // 런타임 데이터가 있을 때는 런타임 데이터를 기준으로 동기화
                        result.TotalItems = Math.Max(savedData.Count, runtimeLocationData.Count);

                        // 3. 런타임 데이터를 기준으로 동기화
                        foreach (var kvp in runtimeLocationData)
                        {
                            string location = kvp.Key;
                            var runtimeData = kvp.Value;

                            if (savedData.TryGetValue(location, out var savedItem))
                            {
                                if (!CompareWeaponProficiencyData(runtimeData, savedItem))
                                {
                                    if (forceSync)
                                    {
                                        // 강제 동기화: 저장 데이터를 런타임으로 복사
                                        runtimeData.proficiencyCount = savedItem.proficiencyCount;
                                        runtimeData.currentXP = savedItem.currentXP;
                                        runtimeData.proficiency = savedItem.proficiency;
                                        runtimeData.statBoosts = new Dictionary<int, float>(savedItem.statBoosts);
                                        runtimeData.originalStats = new Dictionary<int, float>(savedItem.originalStats);
                                        runtimeData.investedStatPoints = new Dictionary<int, int>(savedItem.investedStatPoints);
                                        runtimeData.statPoints = savedItem.statPoints;
                                        runtimeData.currentStage = savedItem.currentStage;
                                        runtimeData.lastLocationUpdateTime = savedItem.lastLocationUpdateTime;
                                    }
                                    else
                                    {
                                        // 정상 동기화: 런타임을 저장 데이터로 업데이트
                                        savedItem.proficiencyCount = runtimeData.proficiencyCount;
                                        savedItem.currentXP = runtimeData.currentXP;
                                        savedItem.proficiency = runtimeData.proficiency;
                                        savedItem.statBoosts = new Dictionary<int, float>(runtimeData.statBoosts);
                                        savedItem.originalStats = new Dictionary<int, float>(runtimeData.originalStats);
                                        savedItem.investedStatPoints = new Dictionary<int, int>(runtimeData.investedStatPoints);
                                        savedItem.statPoints = runtimeData.statPoints;
                                        savedItem.currentStage = runtimeData.currentStage;
                                        savedItem.lastLocationUpdateTime = runtimeData.lastLocationUpdateTime;
                                    }
                                    syncCount++;
                                }
                            }
                            else
                            {
                                // 저장 데이터에 없는 경우 추가
                                _proficiencyData[location] = CreateDeepCopy(runtimeData);
                                syncCount++;
                            }
                            result.SyncedItems++;
                        }

                        // 4. 저장 데이터에만 있는 항목 정리 (런타임에 없는 경우)
                        var locationsToRemove = new List<string>();
                        foreach (var kvp in savedData)
                        {
                            if (!runtimeLocationData.ContainsKey(kvp.Key))
                            {
                                if (forceSync)
                                {
                                    // 강제 동기화: 저장 데이터를 런타임에 추가하지 않음 (아이템이 로드되지 않았을 수 있음)
                                }
                                else
                                {
                                    // 정상 동기화: 저장 데이터에서 제거하지 않음 (아이템이 나중에 로드될 수 있음)
                                }
                                // locationsToRemove.Add(kvp.Key); // 제거하지 않음
                            }
                        }
                    }

                    result.FailedItems = result.TotalItems - result.SyncedItems;
                    result.IsSuccess = true;

                    // 5. 동기화 후 변경사항 저장
                    if (syncCount > 0)
                    {
                        _hasUnsavedChanges = true;
                        SaveData(force: true);
                    }
                }
            }
            catch (Exception ex)
            {
                result.IsSuccess = false;
                result.Errors.Add($"동기화 수행 중 예외 발생: {ex.Message}");
            }

#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] 데이터 동기화 수행 완료: 총 {result.TotalItems}개, 동기화 {result.SyncedItems}개, 변경 {result.FailedItems}개");
            if (!result.IsSuccess && result.Errors.Count > 0)
            {
                UnityEngine.Debug.LogError($"[GunMaster] 동기화 수행 오류: {string.Join("; ", result.Errors)}");
            }
#endif

            return result;
        }

        /// <summary>
        /// 동기화 검증을 위한 저장 데이터 로드 (현재 저장 파일에서 직접 로드)
        /// </summary>
        private Dictionary<string, WeaponProficiencyFullData> LoadSavedDataForSync()
        {
            try
            {
                string dataFilePath = DataFilePath;
                if (!File.Exists(dataFilePath))
                    return new Dictionary<string, WeaponProficiencyFullData>();

                var dataList = LoadDataBinary(dataFilePath);
                if (dataList == null)
                    return new Dictionary<string, WeaponProficiencyFullData>();

                // 리스트를 위치 기반 딕셔너리로 변환
                var dataDict = new Dictionary<string, WeaponProficiencyFullData>();
                foreach (var data in dataList)
                {
                    if (data != null && !string.IsNullOrEmpty(data.uniqueId))
                    {
                        string location = ExtractLocationFromUniqueId(data.uniqueId);
                        if (!string.IsNullOrEmpty(location))
                        {
                            dataDict[location] = data;
                        }
                    }
                }

                return dataDict;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 동기화용 데이터 로드 실패: {ex.Message}");
#endif
                return null;
            }
        }

        /// <summary>
        /// 런타임 데이터를 위치 기반으로 변환
        /// </summary>
        private Dictionary<string, WeaponProficiencyFullData> ConvertRuntimeDataToLocationData()
        {
            var locationData = new Dictionary<string, WeaponProficiencyFullData>();

            foreach (var kvp in _runtimeProficiencyData)
            {
                var data = kvp.Value;
                if (data != null && !string.IsNullOrEmpty(data.uniqueId))
                {
                    // uniqueId에서 위치 정보 추출 시도
                    string location = ExtractLocationFromUniqueId(data.uniqueId);
                    if (!string.IsNullOrEmpty(location))
                    {
                        locationData[location] = data;
                    }
                }
            }

            return locationData;
        }

        /// <summary>
        /// UniqueId에서 위치 정보를 추출
        /// </summary>
        private string ExtractLocationFromUniqueId(string uniqueId)
        {
            if (string.IsNullOrEmpty(uniqueId))
                return "";

            // 형식: "itemId_address_location" 또는 "itemId_address_location_Extra_containerLocation"
            var parts = uniqueId.Split('_');
            if (parts.Length >= 3)
            {
                string location = parts[2];
                if (parts.Length > 3 && parts[3] == "Extra")
                {
                    // 컨테이너 위치인 경우
                    return string.Join("_", parts.Skip(4));
                }
                return location;
            }

            return "";
        }

        /// <summary>
        /// 두 WeaponProficiencyData 객체를 비교
        /// </summary>
        private bool CompareWeaponProficiencyData(WeaponProficiencyFullData a, WeaponProficiencyFullData b)
        {
            if (a == null || b == null)
                return a == b;

            // 기본 필드 비교
            if (a.itemId != b.itemId ||
                a.proficiencyCount != b.proficiencyCount ||
                a.currentXP != b.currentXP ||
                Math.Abs(a.proficiency - b.proficiency) > 0.001f ||
                a.statPoints != b.statPoints ||
                a.currentStage != b.currentStage ||
                Math.Abs(a.lastLocationUpdateTime - b.lastLocationUpdateTime) > 0.001)
            {
                return false;
            }

            // Dictionary 비교 (statBoosts)
            if (!CompareDictionaries(a.statBoosts, b.statBoosts))
                return false;

            // Dictionary 비교 (originalStats)
            if (!CompareDictionaries(a.originalStats, b.originalStats))
                return false;

            // Dictionary 비교 (investedStatPoints)
            if (!CompareDictionaries(a.investedStatPoints, b.investedStatPoints))
                return false;

            return true;
        }

        /// <summary>
        /// Dictionary 비교 헬퍼 메소드
        /// </summary>
        private bool CompareDictionaries<TKey, TValue>(Dictionary<TKey, TValue> a, Dictionary<TKey, TValue> b)
        {
            if (a == null && b == null)
                return true;
            if (a == null || b == null)
                return false;
            if (a.Count != b.Count)
                return false;

            foreach (var kvp in a)
            {
                if (!b.TryGetValue(kvp.Key, out var bValue))
                    return false;
                if (!EqualityComparer<TValue>.Default.Equals(kvp.Value, bValue))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 깊은 복사 생성
        /// </summary>
        private WeaponProficiencyFullData CreateDeepCopy(WeaponProficiencyFullData original)
        {
            if (original == null)
                return null;

            var copy = new WeaponProficiencyFullData
            {
                itemId = original.itemId,
                uniqueId = original.uniqueId,
                proficiency = original.proficiency,
                proficiencyCount = original.proficiencyCount,
                maxProficiencyCount = original.maxProficiencyCount,
                currentXP = original.currentXP,
                maxXP = original.maxXP,
                currentStage = original.currentStage,
                lastLocationUpdateTime = original.lastLocationUpdateTime,
                isStatPointSystemEnabled = original.isStatPointSystemEnabled,
                statPoints = original.statPoints
            };

            // Dictionary 복사
            copy.statBoosts = new Dictionary<int, float>(original.statBoosts ?? new Dictionary<int, float>());
            copy.originalStats = new Dictionary<int, float>(original.originalStats ?? new Dictionary<int, float>());
            copy.investedStatPoints = new Dictionary<int, int>(original.investedStatPoints ?? new Dictionary<int, int>());

            return copy;
        }

        /// <summary>
        /// 동기화 결과 로깅
        /// </summary>
        public void LogDataSyncResults(DataSyncResult result, string operationName = "데이터 동기화")
        {
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] ===== {operationName} 결과 =====");
            UnityEngine.Debug.Log($"[GunMaster] 성공 여부: {result.IsSuccess}");
            UnityEngine.Debug.Log($"[GunMaster] 총 항목 수: {result.TotalItems}");
            UnityEngine.Debug.Log($"[GunMaster] 동기화된 항목: {result.SyncedItems}");
            UnityEngine.Debug.Log($"[GunMaster] 실패한 항목: {result.FailedItems}");
            UnityEngine.Debug.Log($"[GunMaster] 동기화 시간: {result.SyncTime:yyyy-MM-dd HH:mm:ss.fff}");

            if (result.Errors.Count > 0)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] 오류 목록 ({result.Errors.Count}개):");
                foreach (var error in result.Errors)
                {
                    UnityEngine.Debug.LogWarning($"[GunMaster] - {error}");
                }
            }

            UnityEngine.Debug.Log($"[GunMaster] ===== {operationName} 완료 =====");
#endif
        }

        /// <summary>
        /// 데이터 동기화 기능 테스트를 수행합니다.
        /// </summary>
        /// <returns>테스트 결과</returns>
        public string RunDataSyncTests()
        {
            var testResults = new System.Text.StringBuilder();
            testResults.AppendLine("[GunMaster] ===== 데이터 동기화 기능 테스트 시작 =====");
            testResults.AppendLine($"테스트 시간: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");

            try
            {
                // 테스트 1: 데이터 무결성 검증
                testResults.AppendLine("\n--- 테스트 1: 데이터 무결성 검증 ---");
                var integrityResult = ValidateDataIntegrity();
                testResults.AppendLine($"결과: {(integrityResult.IsValid ? "통과" : "실패")}");
                testResults.AppendLine($"총 항목: {integrityResult.TotalItems}, 유효: {integrityResult.ValidItems}, 무효: {integrityResult.InvalidItems}");
                if (!integrityResult.IsValid && integrityResult.Issues.Count > 0)
                {
                    testResults.AppendLine($"문제점: {string.Join("; ", integrityResult.Issues)}");
                }

                // 테스트 2: 동기화 검증
                testResults.AppendLine("\n--- 테스트 2: 동기화 검증 ---");
                var syncValidationResult = SyncDataValidation();
                testResults.AppendLine($"결과: {(syncValidationResult.IsSuccess ? "통과" : "실패")}");
                testResults.AppendLine($"총 항목: {syncValidationResult.TotalItems}, 동기화: {syncValidationResult.SyncedItems}, 불일치: {syncValidationResult.FailedItems}");
                if (!syncValidationResult.IsSuccess && syncValidationResult.Errors.Count > 0)
                {
                    testResults.AppendLine($"오류: {string.Join("; ", syncValidationResult.Errors)}");
                }

                // 테스트 3: 동기화 수행 (강제 동기화 모드)
                testResults.AppendLine("\n--- 테스트 3: 동기화 수행 (저장 데이터 우선) ---");
                var syncPerformResult = PerformDataSync(forceSync: true);
                testResults.AppendLine($"결과: {(syncPerformResult.IsSuccess ? "통과" : "실패")}");
                testResults.AppendLine($"총 항목: {syncPerformResult.TotalItems}, 동기화: {syncPerformResult.SyncedItems}, 변경: {syncPerformResult.FailedItems}");
                if (!syncPerformResult.IsSuccess && syncPerformResult.Errors.Count > 0)
                {
                    testResults.AppendLine($"오류: {string.Join("; ", syncPerformResult.Errors)}");
                }

                // 테스트 4: 동기화 수행 (런타임 데이터 우선)
                testResults.AppendLine("\n--- 테스트 4: 동기화 수행 (런타임 데이터 우선) ---");
                syncPerformResult = PerformDataSync(forceSync: false);
                testResults.AppendLine($"결과: {(syncPerformResult.IsSuccess ? "통과" : "실패")}");
                testResults.AppendLine($"총 항목: {syncPerformResult.TotalItems}, 동기화: {syncPerformResult.SyncedItems}, 변경: {syncPerformResult.FailedItems}");
                if (!syncPerformResult.IsSuccess && syncPerformResult.Errors.Count > 0)
                {
                    testResults.AppendLine($"오류: {string.Join("; ", syncPerformResult.Errors)}");
                }

                // 테스트 5: 최종 검증
                testResults.AppendLine("\n--- 테스트 5: 최종 동기화 검증 ---");
                syncValidationResult = SyncDataValidation();
                testResults.AppendLine($"결과: {(syncValidationResult.IsSuccess ? "통과" : "실패")}");
                testResults.AppendLine($"총 항목: {syncValidationResult.TotalItems}, 동기화: {syncValidationResult.SyncedItems}, 불일치: {syncValidationResult.FailedItems}");
                if (!syncValidationResult.IsSuccess && syncValidationResult.Errors.Count > 0)
                {
                    testResults.AppendLine($"오류: {string.Join("; ", syncValidationResult.Errors)}");
                }

                // 전체 테스트 결과 요약
                bool allTestsPassed = integrityResult.IsValid && syncValidationResult.IsSuccess;
                testResults.AppendLine($"\n===== 테스트 결과 요약 =====");
                testResults.AppendLine($"전체 테스트: {(allTestsPassed ? "모두 통과" : "일부 실패")}");
                testResults.AppendLine($"무결성 검증: {(integrityResult.IsValid ? "통과" : "실패")}");
                testResults.AppendLine($"최종 동기화: {(syncValidationResult.IsSuccess ? "통과" : "실패")}");

            }
            catch (Exception ex)
            {
                testResults.AppendLine($"\n테스트 중 예외 발생: {ex.Message}");
                testResults.AppendLine($"스택 트레이스: {ex.StackTrace}");
            }

            testResults.AppendLine($"[GunMaster] ===== 데이터 동기화 기능 테스트 완료 =====");

#if DEBUG
            UnityEngine.Debug.Log(testResults.ToString());
#endif

            return testResults.ToString();
        }

        #region 백업 파일 관리

        /// <summary>
        /// 특정 슬롯의 백업 파일 목록을 가져옵니다. (최신순)
        /// </summary>
        /// <param name="saveSlot">저장 슬롯 번호 (null이면 현재 슬롯)</param>
        /// <returns>백업 파일 정보 목록 (FileName, BackupTime, FileSize, IsMaintenance)</returns>
        public List<(string FileName, DateTime BackupTime, long FileSize, bool IsMaintenance)> GetBackupFileList(int? saveSlot = null)
        {
            // 슬롯이 명시적으로 전달되지 않은 경우에만 캐시를 클리어하고 현재 슬롯 정보 업데이트
            // 명시적으로 전달된 경우에는 해당 슬롯을 사용
            int targetSlot;
            if (saveSlot.HasValue)
            {
                // 명시적으로 슬롯이 전달된 경우 해당 슬롯 사용
                targetSlot = saveSlot.Value;
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] GetBackupFileList: 명시적으로 전달된 슬롯 {targetSlot} 사용");
#endif
            }
            else
            {
                // 슬롯이 전달되지 않은 경우에만 캐시를 클리어하고 현재 슬롯 정보 업데이트
                GunMaster.Helpers.SaveSlotHelper.ClearCache();
                UpdateCurrentSaveSlot();
                targetSlot = _currentSaveSlot ?? 0;
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] GetBackupFileList: 현재 슬롯 {targetSlot} 사용");
#endif
            }
            
            var backupFiles = GetBackupFiles(targetSlot);
            string maintenancePrefix = $"proficiency_data_slot{targetSlot}_maintenance";
            
            return backupFiles.Select(f => (
                FileName: f.Name,
                BackupTime: f.LastWriteTime,
                FileSize: f.Length,
                IsMaintenance: f.Name.StartsWith(maintenancePrefix, StringComparison.OrdinalIgnoreCase)
            )).ToList();
        }

        /// <summary>
        /// 특정 백업 파일에서 데이터를 복원합니다.
        /// </summary>
        /// <param name="backupFileName">백업 파일명</param>
        /// <param name="saveSlot">저장 슬롯 번호 (null이면 현재 슬롯)</param>
        /// <returns>복원 성공 여부</returns>
        public bool RestoreFromBackup(string backupFileName, int? saveSlot = null)
        {
            try
            {
                int targetSlot = saveSlot ?? (_currentSaveSlot ?? 0);
                string persistentPath = Application.persistentDataPath;
                string modDataFolder = Path.Combine(persistentPath, "GunMaster");
                string backupPath = Path.Combine(modDataFolder, backupFileName);
                string dataFilePath = GetDataFilePath(targetSlot);

                if (!File.Exists(backupPath))
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] 백업 파일이 존재하지 않음: {backupFileName}");
#endif
                    return false;
                }

                // 현재 파일을 백업으로 복사 (안전을 위해)
                if (File.Exists(dataFilePath))
                {
                    DateTime backupTime = DateTime.Now;
                    string currentBackupPath = GetBackupFilePath(targetSlot, backupTime);
                    File.Copy(dataFilePath, currentBackupPath, overwrite: true);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 현재 파일을 백업으로 복사: {Path.GetFileName(currentBackupPath)}");
#endif
                }

                // 유니크 ID 기반 복원 시도 (백업 파일이 새 형식인 경우)
                // RestoreFromBackupByUniqueId는 백업 파일에서 직접 데이터를 읽어서 복원하므로
                // 파일 복사나 ReloadData()는 불필요함
                bool restoreSuccess = false;
                try
                {
                    RestoreFromBackupByUniqueId(backupFileName, targetSlot);
                    restoreSuccess = true;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 유니크 ID 기반 백업 복원 완료");
#endif
                }
                catch (InvalidDataException formatEx)
                {
                    // 형식이 맞지 않으면 파일 삭제
                    try
                    {
                        File.Delete(backupPath);
                        string errorMessage = $"[GunMaster] 백업 파일 형식이 올바르지 않아 파일을 삭제했습니다: {backupFileName}";
                        UnityEngine.Debug.LogError(errorMessage);
                        UnityEngine.Debug.LogError($"[GunMaster] 오류 상세: {formatEx.Message}");
                        return false;
                    }
                    catch (Exception deleteEx)
                    {
                        UnityEngine.Debug.LogError($"[GunMaster] 백업 파일 삭제 실패: {deleteEx.Message}");
                        return false;
                    }
                }
                catch (Exception uniqueIdEx)
                {
                    // 새 형식이 아니면 기존 방식으로 복원 (파일 복사 후 ReloadData)
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 유니크 ID 기반 복원 실패 (기존 방식으로 복원): {uniqueIdEx.Message}");
#endif
                    
                    // 백업 파일에서 복원
                    File.Copy(backupPath, dataFilePath, overwrite: true);
                    
                    // Steam Cloud에 동기화 (복원된 데이터를 클라우드에 저장)
                    if (SteamCloudHelper.IsCloudEnabled())
                    {
                        try
                        {
                            byte[] dataBytes = File.ReadAllBytes(dataFilePath);
                            if (dataBytes != null && dataBytes.Length > 0)
                            {
                                bool cloudSaveSuccess = SteamCloudHelper.SaveToCloud(dataBytes);
                                if (cloudSaveSuccess)
                                {
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] 백업 복원 후 Steam Cloud 동기화 완료");
#endif
                                }
                                else
                                {
#if DEBUG
                                    UnityEngine.Debug.LogWarning($"[GunMaster] 백업 복원 후 Steam Cloud 동기화 실패");
#endif
                                }
                            }
                        }
                        catch (Exception cloudEx)
                        {
#if DEBUG
                            UnityEngine.Debug.LogWarning($"[GunMaster] 백업 복원 후 Steam Cloud 동기화 중 오류: {cloudEx.Message}");
#endif
                        }
                    }
                    
                    // 데이터 재로드 (기존 방식)
                    ReloadData();
                    
                    var proficiencySystem = WeaponProficiencySystem.Instance;
                    if (proficiencySystem != null)
                    {
                        proficiencySystem.ApplyLoadedDataToItems();
                    }
                }
                
                // 복원된 데이터를 즉시 저장 (다음 접속 시에도 유지되도록)
                SaveData(force: true, saveSlot: targetSlot, createBackup: false);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 백업 복원 완료");
#endif
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 백업 파일에서 복원 완료: {backupFileName}");
#endif
                return true;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 백업 파일 복원 실패: {ex.Message}");
#endif
                return false;
            }
        }

        /// <summary>
        /// 특정 백업 파일을 삭제합니다.
        /// </summary>
        /// <param name="backupFileName">백업 파일명</param>
        /// <param name="saveSlot">저장 슬롯 번호 (null이면 현재 슬롯)</param>
        /// <returns>삭제 성공 여부</returns>
        public bool DeleteBackupFile(string backupFileName, int? saveSlot = null)
        {
            try
            {
                int targetSlot = saveSlot ?? (_currentSaveSlot ?? 0);
                string persistentPath = Application.persistentDataPath;
                string modDataFolder = Path.Combine(persistentPath, "GunMaster");
                string backupPath = Path.Combine(modDataFolder, backupFileName);

                if (!File.Exists(backupPath))
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 백업 파일이 존재하지 않음: {backupFileName}");
#endif
                    return false;
                }

                File.Delete(backupPath);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 백업 파일 삭제 완료: {backupFileName}");
#endif
                return true;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 백업 파일 삭제 실패: {ex.Message}");
#endif
                return false;
            }
        }

        /// <summary>
        /// 모든 오래된 백업 파일을 정리합니다.
        /// </summary>
        /// <param name="saveSlot">저장 슬롯 번호 (null이면 현재 슬롯)</param>
        public void CleanupAllOldBackups(int? saveSlot = null)
        {
            int targetSlot = saveSlot ?? (_currentSaveSlot ?? 0);
            CleanupOldBackups(targetSlot);
        }

        #endregion

        #region 저장 타이밍 관리

        /// <summary>
        /// 자동 저장 간격 (초) - 기본 5분
        /// </summary>
        private const float AUTO_SAVE_INTERVAL = 300.0f; // 5분

        /// <summary>
        /// 마지막 자동 저장 검증 시간
        /// </summary>
        private float _lastAutoSaveCheckTime = 0.0f;

        /// <summary>
        /// 자동 저장 검증 간격 (초) - 기본 30초
        /// </summary>
        private const float AUTO_SAVE_CHECK_INTERVAL = 30.0f; // 30초

        /// <summary>
        /// 즉시 저장이 필요한지 확인하고 수행합니다.
        /// </summary>
        /// <param name="force">강제 저장 여부</param>
        /// <returns>저장 수행 여부</returns>
        public bool CheckAndPerformSave(bool force = false)
        {
            float currentTime = Time.time;

            // 강제 저장 또는 변경사항이 있는 경우
            if (force || _hasUnsavedChanges)
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 즉시 저장 수행: 강제={force}, 변경사항={_hasUnsavedChanges}");
#endif
                SaveData(force: true);
                _lastSaveTime = currentTime;
                return true;
            }

            // 자동 저장 타이밍 확인
            if (currentTime - _lastSaveTime >= AUTO_SAVE_INTERVAL)
            {
                // 데이터 변경사항이 없어도 자동 저장 수행 (안전성 보장)
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 자동 저장 타이밍 도달 ({AUTO_SAVE_INTERVAL}초 경과) - 안전 저장 수행");
#endif
                SaveData(force: true);
                _lastSaveTime = currentTime;
                return true;
            }

            // 자동 저장 검증 타이밍 확인
            if (currentTime - _lastAutoSaveCheckTime >= AUTO_SAVE_CHECK_INTERVAL)
            {
                _lastAutoSaveCheckTime = currentTime;

                try
                {
                    var syncResult = SyncDataValidation();
                    if (!syncResult.IsSuccess)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] 자동 검증에서 데이터 불일치 감지 - 복구 저장 수행");
#endif
                        SaveData(force: true);
                        _lastSaveTime = currentTime;
                        return true;
                    }
                }
                catch (Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 자동 검증 중 오류 (무시됨): {ex.Message}");
#endif
                }
            }

            return false;
        }

        /// <summary>
        /// 게임 종료/씬 변경 등 중요 이벤트에서 호출할 저장 메소드
        /// </summary>
        /// <summary>
        /// 중요 이벤트 저장 (게임 종료, 객체 파괴 시 호출)
        /// </summary>
        /// <param name="createBackup">백업 파일 생성 여부 (기본값: true, Base 씬에서만 백업 생성)</param>
        public void SaveOnCriticalEvent(bool createBackup = true)
        {
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] 중요 이벤트 처리 시작 - 백업 생성: {createBackup}");
#endif

            try
            {
                // 백업 생성 요청이 있으면 Base 씬인지 확인
                bool shouldCreateBackup = createBackup && IsBaseScene();
                
#if DEBUG
                if (createBackup && !shouldCreateBackup)
                {
                    UnityEngine.Debug.Log($"[GunMaster] 중요 이벤트 처리: Base 씬이 아니므로 백업 생성 스킵");
                }
#endif

                // Item.variables에 데이터를 저장하므로 바이너리 파일 기반 동기화는 더 이상 필요 없음
                // 데이터는 Item.variables에서 직접 로드되므로 별도의 동기화 과정이 불필요
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 중요 이벤트 처리: Item.variables 기반 사용 중 - 바이너리 파일 동기화 스킵");
#endif

                // 백업 생성 수행 (Base 씬에서만)
                SaveData(force: true, createBackup: shouldCreateBackup);
                _lastSaveTime = Time.time;

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 중요 이벤트 저장 완료");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 중요 이벤트 저장 중 오류: {ex.Message}");
#endif
                // 오류가 발생해도 최대한 저장 시도
                try
                {
                    SaveData(force: true);
                    _lastSaveTime = Time.time;
                }
                catch (Exception saveEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] 중요 이벤트 저장 재시도 실패: {saveEx.Message}");
#endif
                }
            }
        }

        /// <summary>
        /// 저장 타이밍 정보를 반환합니다.
        /// </summary>
        /// <returns>저장 타이밍 정보</returns>
        public string GetSaveTimingInfo()
        {
            float currentTime = Time.time;
            float timeSinceLastSave = currentTime - _lastSaveTime;
            float timeToNextAutoSave = Math.Max(0, AUTO_SAVE_INTERVAL - timeSinceLastSave);
            float timeToNextCheck = Math.Max(0, AUTO_SAVE_CHECK_INTERVAL - (currentTime - _lastAutoSaveCheckTime));

            var info = new System.Text.StringBuilder();
            info.AppendLine($"[GunMaster] 저장 타이밍 정보:");
            info.AppendLine($"마지막 저장: {timeSinceLastSave:F1}초 전");
            info.AppendLine($"다음 자동 저장: {timeToNextAutoSave:F1}초 후");
            info.AppendLine($"다음 검증: {timeToNextCheck:F1}초 후");
            info.AppendLine($"변경사항 있음: {_hasUnsavedChanges}");
            info.AppendLine($"저장 중: {_isSaving}");

            return info.ToString().Trim();
        }

        /// <summary>
        /// 저장 설정을 재설정합니다. (새 게임 시작 등에서 호출)
        /// </summary>
        public void ResetSaveTiming()
        {
            _lastSaveTime = 0.0f;
            _lastAutoSaveCheckTime = 0.0f;
            _hasUnsavedChanges = false;

#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] 저장 타이밍 초기화 완료");
#endif
        }

        #endregion
        
        #region 백업 데이터 수집 및 복원 (유니크 ID 기반)
        
        /// <summary>
        /// 플레이어의 모든 아이템에서 백업 데이터 수집 (유니크 ID + Item.variables 전체)
        /// </summary>
        public void CollectBackupDataFromAllItems(List<BackupItemData> backupDataList)
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player == null || player.CharacterItem == null)
                    return;
                
                var processedItems = new HashSet<Item>();
                
                // 1. 플레이어 인벤토리의 아이템
                if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                {
                    foreach (var item in player.CharacterItem.Inventory.Content)
                    {
                        if (item == null || !GunHelper.IsWeapon(item) || processedItems.Contains(item))
                            continue;
                        
                        processedItems.Add(item);
                        CollectBackupDataFromItem(item, backupDataList);
                    }
                }
                
                // 2. 플레이어 슬롯의 아이템
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content == null)
                            continue;
                        
                        var item = slot.Content;
                        if (!GunHelper.IsWeapon(item) || processedItems.Contains(item))
                            continue;
                        
                        processedItems.Add(item);
                        CollectBackupDataFromItem(item, backupDataList);
                    }
                }
                
                // 3. 창고 아이템 수집 (FindObjectsOfType 호출 최적화)
                // 주의: FindObjectsOfType은 무거운 작업이므로 프레임 드롭을 방지하기 위해
                // 백업 생성 시에는 플레이어 인벤토리/슬롯의 아이템만 백업하거나,
                // 창고 아이템 수집을 여러 프레임에 걸쳐 처리해야 함
                // 현재는 플레이어 인벤토리/슬롯의 아이템만 백업하여 프레임 드롭 방지
                // 창고 아이템은 Item.variables에 저장되므로 별도 백업이 필요하지 않음
                
                // 백업 생성 시 FindObjectsOfType 호출을 제거하여 프레임 드롭 방지
                // 플레이어 인벤토리와 슬롯의 아이템만 백업하면 충분함
                // 창고 아이템은 Item.variables에 저장되므로 별도 백업 불필요
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] CollectBackupDataFromAllItems: 플레이어 인벤토리/슬롯 아이템만 백업 (창고 아이템 제외 - 프레임 드롭 방지)");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] CollectBackupDataFromAllItems 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 특정 아이템에서 백업 데이터 수집
        /// </summary>
        private void CollectBackupDataFromItem(Item item, List<BackupItemData> backupDataList)
        {
            if (item == null)
                return;
            
            try
            {
                // 유니크 ID 가져오기
                string? uniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(item);
                if (string.IsNullOrEmpty(uniqueId))
                    return; // 유니크 ID가 없으면 백업하지 않음
                
                // WeaponProficiencyFullData 가져오기
                var proficiencyData = ItemVariablesHelper.LoadProficiencyData(item);
                if (proficiencyData == null)
                    return; // 데이터가 없으면 백업하지 않음
                
                // GunMaster 모드에서 사용하는 Item.variables 키의 값만 가져오기
                var itemVariables = ItemVariablesHelper.GetGunMasterItemVariables(item);
                
                // 백업 데이터 생성
                var backupData = new BackupItemData
                {
                    uniqueId = uniqueId,
                    itemId = item.TypeID,
                    proficiencyData = proficiencyData,
                    itemVariables = itemVariables.Select(kvp => new BackupItemData.VariableEntry
                    {
                        key = kvp.Key,
                        value = kvp.Value
                    }).ToList()
                };
                
                backupDataList.Add(backupData);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] CollectBackupDataFromItem 오류 - itemId={item?.TypeID}: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 백업 데이터를 바이너리 형식으로 기록
        /// </summary>
        public void SaveBackupDataBinary(List<BackupItemData> backupDataList, string filePath)
        {
            try
            {
                using (var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write))
                using (var writer = new BinaryWriter(fileStream, Encoding.UTF8))
                {
                    // 파일 헤더: 매직 넘버 + 버전 (백업용)
                    writer.Write(Encoding.UTF8.GetBytes("GUNMASTER_BACKUP_V1"));
                    writer.Write(1); // 버전
                    
                    // 데이터 개수
                    writer.Write(backupDataList.Count);
                    
                    // 각 백업 데이터 기록
                    foreach (var backupData in backupDataList)
                    {
                        // 유니크 ID
                        byte[] uniqueIdBytes = Encoding.UTF8.GetBytes(backupData.uniqueId ?? "");
                        writer.Write(uniqueIdBytes.Length);
                        writer.Write(uniqueIdBytes);
                        
                        // 아이템 ID
                        writer.Write(backupData.itemId);
                        
                        // WeaponProficiencyFullData 저장 (기존 로직 재사용)
                        var proficiencyData = backupData.proficiencyData;
                        if (proficiencyData != null)
                        {
                            proficiencyData.PrepareForSerialization();
                            
                            // 기본 데이터
                            writer.Write(proficiencyData.proficiency);
                            writer.Write(proficiencyData.proficiencyCount);
                            writer.Write(proficiencyData.maxProficiencyCount);
                            writer.Write(proficiencyData.currentXP);
                            writer.Write(proficiencyData.maxXP);
                            writer.Write((int)proficiencyData.currentStage);
                            writer.Write(proficiencyData.lastLocationUpdateTime);
                            writer.Write(proficiencyData.isStatPointSystemEnabled);
                            writer.Write(proficiencyData.statPoints);
                            
                            // statBoostsList
                            int statBoostsCount = proficiencyData.statBoostsList?.Count ?? 0;
                            writer.Write(statBoostsCount);
                            if (proficiencyData.statBoostsList != null)
                            {
                                foreach (var entry in proficiencyData.statBoostsList)
                                {
                                    writer.Write(entry.statHash);
                                    writer.Write(entry.value);
                                }
                            }
                            
                            // originalStatsList
                            int originalStatsCount = proficiencyData.originalStatsList?.Count ?? 0;
                            writer.Write(originalStatsCount);
                            if (proficiencyData.originalStatsList != null)
                            {
                                foreach (var entry in proficiencyData.originalStatsList)
                                {
                                    writer.Write(entry.statHash);
                                    writer.Write(entry.value);
                                }
                            }
                            
                            // investedStatPointsList
                            int investedStatPointsCount = proficiencyData.investedStatPointsList?.Count ?? 0;
                            writer.Write(investedStatPointsCount);
                            if (proficiencyData.investedStatPointsList != null)
                            {
                                foreach (var entry in proficiencyData.investedStatPointsList)
                                {
                                    writer.Write(entry.statHash);
                                    writer.Write(entry.investedPoints);
                                }
                            }
                        }
                        else
                        {
                            // proficiencyData가 null인 경우 기본값으로 저장
                            writer.Write(0f); // proficiency
                            writer.Write(0); // proficiencyCount
                            writer.Write(100); // maxProficiencyCount
                            writer.Write(0); // currentXP
                            writer.Write(int.MaxValue); // maxXP
                            writer.Write(0); // currentStage
                            writer.Write(0.0); // lastLocationUpdateTime
                            writer.Write(false); // isStatPointSystemEnabled
                            writer.Write(0); // statPoints
                            writer.Write(0); // statBoostsCount
                            writer.Write(0); // originalStatsCount
                            writer.Write(0); // investedStatPointsCount
                        }
                        
                        // Item.variables 저장
                        int variablesCount = backupData.itemVariables?.Count ?? 0;
                        writer.Write(variablesCount);
                        if (backupData.itemVariables != null)
                        {
                            foreach (var variable in backupData.itemVariables)
                            {
                                byte[] keyBytes = Encoding.UTF8.GetBytes(variable.key ?? "");
                                byte[] valueBytes = Encoding.UTF8.GetBytes(variable.value ?? "");
                                writer.Write(keyBytes.Length);
                                writer.Write(keyBytes);
                                writer.Write(valueBytes.Length);
                                writer.Write(valueBytes);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SaveBackupDataBinary 오류: {ex.Message}");
#endif
                throw;
            }
        }
        
        /// <summary>
        /// 백업 파일에서 데이터 복원 (유니크 ID 기반)
        /// </summary>
        public void RestoreFromBackupByUniqueId(string backupFileName, int? saveSlot = null)
        {
            int targetSlot = saveSlot ?? (_currentSaveSlot ?? 0);
            string persistentPath = Application.persistentDataPath;
            string modDataFolder = Path.Combine(persistentPath, "GunMaster");
            string backupPath = Path.Combine(modDataFolder, backupFileName);
            
            try
            {
                
                if (!File.Exists(backupPath))
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] 백업 파일이 존재하지 않음: {backupFileName}");
#endif
                    return;
                }
                
                // 백업 데이터 로드
                List<BackupItemData>? backupDataList = null;
                try
                {
                    backupDataList = LoadBackupDataBinary(backupPath);
                }
                catch (InvalidDataException formatEx)
                {
                    // 형식이 맞지 않으면 파일 삭제
                    try
                    {
                        File.Delete(backupPath);
                        string errorMessage = $"[GunMaster] 백업 파일 형식이 올바르지 않아 파일을 삭제했습니다: {backupFileName}";
                        UnityEngine.Debug.LogError(errorMessage);
                        UnityEngine.Debug.LogError($"[GunMaster] 오류 상세: {formatEx.Message}");
                        return;
                    }
                    catch (Exception deleteEx)
                    {
                        UnityEngine.Debug.LogError($"[GunMaster] 백업 파일 삭제 실패: {deleteEx.Message}");
                        return;
                    }
                }
                
                if (backupDataList == null || backupDataList.Count == 0)
                {
                    UnityEngine.Debug.LogWarning($"[GunMaster] 백업 파일에 데이터가 없음: {backupFileName}");
                    return;
                }
                
                // 플레이어의 모든 아이템 수집
                var player = CharacterMainControl.Main;
                if (player == null || player.CharacterItem == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 플레이어를 찾을 수 없어 복원 불가");
#endif
                    return;
                }
                
                var allPlayerItems = new List<Item>();
                var processedItems = new HashSet<Item>();
                
                // 1. 플레이어 인벤토리의 아이템
                if (player.CharacterItem.Inventory != null && player.CharacterItem.Inventory.Content != null)
                {
                    foreach (var item in player.CharacterItem.Inventory.Content)
                    {
                        if (item != null && GunHelper.IsWeapon(item) && !processedItems.Contains(item))
                        {
                            allPlayerItems.Add(item);
                            processedItems.Add(item);
                        }
                    }
                }
                
                // 2. 플레이어 슬롯의 아이템
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && GunHelper.IsWeapon(slot.Content) && !processedItems.Contains(slot.Content))
                        {
                            allPlayerItems.Add(slot.Content);
                            processedItems.Add(slot.Content);
                        }
                    }
                }
                
                // 3. 모든 아이템 순회 (창고, 애완동물 상자, 상자 등)
                var allItems = UnityEngine.Object.FindObjectsOfType<Item>(true);
                foreach (var item in allItems)
                {
                    if (item != null && GunHelper.IsWeapon(item) && !processedItems.Contains(item))
                    {
                        string itemLocation = GunMaster.Helpers.ItemLocationHelper.GetItemLocation(item);
                        if (itemLocation.StartsWith("Container_") || itemLocation.StartsWith("Storage_"))
                        {
                            allPlayerItems.Add(item);
                            processedItems.Add(item);
                        }
                    }
                }
                
                // 복원: 유니크 ID 우선 매칭, 없으면 아이템 타입 매칭
                int restoredCount = 0;
                var usedBackupData = new HashSet<string>(); // 이미 사용된 백업 데이터 추적
                
                foreach (var item in allPlayerItems)
                {
                    // 1단계: 유니크 ID로 매칭
                    string? itemUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(item);
                    BackupItemData? matchedBackupData = null;
                    
                    if (!string.IsNullOrEmpty(itemUniqueId))
                    {
                        matchedBackupData = backupDataList.FirstOrDefault(b => b.uniqueId == itemUniqueId);
                    }
                    
                    // 2단계: 유니크 ID 매칭 실패 시 아이템 타입으로 매칭
                    if (matchedBackupData == null)
                    {
                        matchedBackupData = backupDataList.FirstOrDefault(b => 
                            b.itemId == item.TypeID && 
                            !usedBackupData.Contains(b.uniqueId));
                    }
                    
                    if (matchedBackupData != null)
                    {
                        // 유니크 ID가 일치하는 경우 백업 파일의 모든 데이터로 완전히 덮어쓰기
                        bool isExactMatch = !string.IsNullOrEmpty(itemUniqueId) && itemUniqueId == matchedBackupData.uniqueId;
                        
                        if (isExactMatch)
                        {
                            // 유니크 ID가 일치: 백업 파일의 모든 데이터로 완전히 덮어쓰기
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] 백업 복원 (유니크 ID 일치): itemId={item.TypeID}, uniqueId={matchedBackupData.uniqueId} - 모든 데이터 덮어쓰기");
#endif
                            
                            // WeaponProficiencyFullData 복원 (백업 파일 기준으로 완전히 덮어쓰기)
                            if (matchedBackupData.proficiencyData != null)
                            {
                                // 직렬화된 데이터 복원
                                matchedBackupData.proficiencyData.RestoreFromSerialization();
                                
                                // 백업 파일의 uniqueId 유지 (현재 아이템의 uniqueId와 일치하므로)
                                matchedBackupData.proficiencyData.uniqueId = matchedBackupData.uniqueId;
                                
                                // 백업 파일의 모든 데이터로 덮어쓰기 (레벨, 경험치, 스탯 등)
                                SaveRuntimeProficiencyData(item, matchedBackupData.proficiencyData);
                                
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] 백업 복원 완료 - 레벨={matchedBackupData.proficiencyData.proficiencyCount}, 경험치={matchedBackupData.proficiencyData.currentXP}, 스탯포인트={matchedBackupData.proficiencyData.statPoints}, 스탯강화={matchedBackupData.proficiencyData.statBoosts?.Count ?? 0}개");
#endif
                            }
                            
                            // Item.variables도 백업 파일 기준으로 완전히 덮어쓰기
                            var variablesDict = matchedBackupData.itemVariables.ToDictionary(v => v.key, v => v.value);
                            GunMaster.Helpers.ItemVariablesHelper.RestoreGunMasterItemVariables(item, variablesDict);
                        }
                        else
                        {
                            // 유니크 ID가 일치하지 않음: 기존 방식으로 복원 (아이템 타입 매칭)
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] 백업 복원 (아이템 타입 매칭): itemId={item.TypeID}, 백업 uniqueId={matchedBackupData.uniqueId} - 기존 방식으로 복원");
#endif
                            
                            // GunMaster 모드에서 사용하는 Item.variables 키의 값만 복원
                            var variablesDict = matchedBackupData.itemVariables.ToDictionary(v => v.key, v => v.value);
                            GunMaster.Helpers.ItemVariablesHelper.RestoreGunMasterItemVariables(item, variablesDict);
                            
                            // WeaponProficiencyFullData 복원
                            if (matchedBackupData.proficiencyData != null)
                            {
                                matchedBackupData.proficiencyData.RestoreFromSerialization();
                                
                                // 현재 아이템의 uniqueId로 업데이트
                                string? currentUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(item);
                                if (!string.IsNullOrEmpty(currentUniqueId))
                                {
                                    matchedBackupData.proficiencyData.uniqueId = currentUniqueId;
                                }
                                
                                SaveRuntimeProficiencyData(item, matchedBackupData.proficiencyData);
                            }
                        }
                        
                        usedBackupData.Add(matchedBackupData.uniqueId);
                        restoredCount++;
                        
#if DEBUG
                        if (!isExactMatch)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] 백업 복원 성공 - itemId={item.TypeID}, uniqueId={matchedBackupData.uniqueId}");
                        }
#endif
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 백업 복원 완료 - {restoredCount}개 아이템 복원됨");
#endif
            }
            catch (InvalidDataException formatEx)
            {
                // 형식이 맞지 않으면 파일 삭제
                try
                {
                    File.Delete(backupPath);
                    string errorMessage = $"[GunMaster] 백업 파일 형식이 올바르지 않아 파일을 삭제했습니다: {backupFileName}";
                    UnityEngine.Debug.LogError(errorMessage);
                    UnityEngine.Debug.LogError($"[GunMaster] 오류 상세: {formatEx.Message}");
                }
                catch (Exception deleteEx)
                {
                    UnityEngine.Debug.LogError($"[GunMaster] 백업 파일 삭제 실패: {deleteEx.Message}");
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] 백업 복원 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 백업 파일에서 데이터 로드
        /// </summary>
        private List<BackupItemData>? LoadBackupDataBinary(string filePath)
        {
            var backupDataList = new List<BackupItemData>();
            
            try
            {
                if (!File.Exists(filePath))
                    return null;
                
                using (var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                using (var reader = new BinaryReader(fileStream, Encoding.UTF8))
                {
                    // 파일 헤더 확인
                    byte[] magicBytes = reader.ReadBytes(19); // "GUNMASTER_BACKUP_V1" (19바이트)
                    string magic = Encoding.UTF8.GetString(magicBytes);
                    if (magic != "GUNMASTER_BACKUP_V1")
                    {
                        string errorMessage = $"[GunMaster] 백업 파일 형식이 올바르지 않습니다. 파일을 로드할 수 없습니다: {Path.GetFileName(filePath)} (감지된 형식: {magic})";
                        UnityEngine.Debug.LogError(errorMessage);
                        throw new InvalidDataException(errorMessage);
                    }
                    
                    int version = reader.ReadInt32();
                    int count = reader.ReadInt32();
                    
                    for (int i = 0; i < count; i++)
                    {
                        try
                        {
                            // 유니크 ID
                            int uniqueIdLength = reader.ReadInt32();
                            string uniqueId = Encoding.UTF8.GetString(reader.ReadBytes(uniqueIdLength));
                            
                            // 아이템 ID
                            int itemId = reader.ReadInt32();
                            
                            // WeaponProficiencyFullData 로드
                            var proficiencyData = new WeaponProficiencyFullData
                            {
                                itemId = itemId,
                                uniqueId = uniqueId,
                                proficiency = reader.ReadSingle(),
                                proficiencyCount = reader.ReadInt32(),
                                maxProficiencyCount = reader.ReadInt32(),
                                currentXP = reader.ReadInt32(),
                                maxXP = reader.ReadInt32(),
                                currentStage = (ProficiencyStage)reader.ReadInt32(),
                                lastLocationUpdateTime = reader.ReadDouble(),
                                isStatPointSystemEnabled = reader.ReadBoolean(),
                                statPoints = reader.ReadInt32()
                            };
                            
                            // statBoostsList
                            int statBoostsCount = reader.ReadInt32();
                            proficiencyData.statBoostsList = new List<StatBoostEntry>();
                            for (int j = 0; j < statBoostsCount; j++)
                            {
                                proficiencyData.statBoostsList.Add(new StatBoostEntry
                                {
                                    statHash = reader.ReadInt32(),
                                    value = reader.ReadSingle()
                                });
                            }
                            
                            // originalStatsList
                            int originalStatsCount = reader.ReadInt32();
                            proficiencyData.originalStatsList = new List<StatBoostEntry>();
                            for (int j = 0; j < originalStatsCount; j++)
                            {
                                proficiencyData.originalStatsList.Add(new StatBoostEntry
                                {
                                    statHash = reader.ReadInt32(),
                                    value = reader.ReadSingle()
                                });
                            }
                            
                            // investedStatPointsList
                            int investedStatPointsCount = reader.ReadInt32();
                            proficiencyData.investedStatPointsList = new List<StatPointEntry>();
                            for (int j = 0; j < investedStatPointsCount; j++)
                            {
                                proficiencyData.investedStatPointsList.Add(new StatPointEntry
                                {
                                    statHash = reader.ReadInt32(),
                                    investedPoints = reader.ReadInt32()
                                });
                            }
                            
                            // Item.variables 로드
                            int variablesCount = reader.ReadInt32();
                            var itemVariables = new List<BackupItemData.VariableEntry>();
                            for (int j = 0; j < variablesCount; j++)
                            {
                                int keyLength = reader.ReadInt32();
                                string key = Encoding.UTF8.GetString(reader.ReadBytes(keyLength));
                                int valueLength = reader.ReadInt32();
                                string value = Encoding.UTF8.GetString(reader.ReadBytes(valueLength));
                                itemVariables.Add(new BackupItemData.VariableEntry
                                {
                                    key = key,
                                    value = value
                                });
                            }
                            
                            backupDataList.Add(new BackupItemData
                            {
                                uniqueId = uniqueId,
                                itemId = itemId,
                                proficiencyData = proficiencyData,
                                itemVariables = itemVariables
                            });
                        }
                        catch (Exception itemEx)
                        {
#if DEBUG
                            UnityEngine.Debug.LogError($"[GunMaster] 백업 데이터 항목 {i+1}/{count} 로드 실패: {itemEx.Message}");
#endif
                        }
                    }
                }
            }
            catch (InvalidDataException)
            {
                // 형식 오류는 상위로 전달 (파일 삭제를 위해)
                throw;
            }
            catch (Exception ex)
            {
                string errorMessage = $"[GunMaster] 백업 파일 로드 실패: {ex.Message}";
                UnityEngine.Debug.LogError(errorMessage);
                throw new InvalidDataException(errorMessage, ex);
            }
            
            return backupDataList;
        }
        
        #endregion

        #endregion
    }
}

