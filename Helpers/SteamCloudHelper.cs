using System;
using System.IO;
using UnityEngine;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 스팀 클라우드 저장/로드 헬퍼 클래스
    /// Steamworks.NET을 사용하여 스팀 클라우드에 데이터를 저장하고 로드합니다.
    /// 저장 슬롯별로 별도의 파일을 사용합니다.
    /// </summary>
    public static class SteamCloudHelper
    {
        // 스팀 클라우드 저장 파일 이름 템플릿 (슬롯 번호 포함)
        private const string STEAM_CLOUD_FILE_NAME_TEMPLATE = "GunMaster_ProficiencyData_slot{0}.dat";
        
        /// <summary>
        /// 현재 저장 슬롯에 해당하는 스팀 클라우드 파일 이름을 가져옵니다.
        /// </summary>
        private static string GetCloudFileName()
        {
            int saveSlot = SaveSlotHelper.GetCurrentSaveSlot();
            return string.Format(STEAM_CLOUD_FILE_NAME_TEMPLATE, saveSlot);
        }
        
        // Steamworks.NET 사용 가능 여부 (캐시)
        private static bool? _isSteamworksAvailable = null;
        
        /// <summary>
        /// Steamworks.NET이 사용 가능한지 확인합니다.
        /// </summary>
        public static bool IsSteamworksAvailable()
        {
            if (_isSteamworksAvailable.HasValue)
                return _isSteamworksAvailable.Value;
            
            try
            {
                // 리플렉션을 사용하여 Steamworks.NET 타입 확인
                var steamworksAssembly = System.Reflection.Assembly.Load("com.rlabrecque.steamworks.net");
                if (steamworksAssembly != null)
                {
                    var remoteStorageType = steamworksAssembly.GetType("Steamworks.SteamRemoteStorage");
                    if (remoteStorageType != null)
                    {
                        _isSteamworksAvailable = true;
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] SteamCloudHelper: Steamworks.NET 사용 가능 확인됨");
#endif
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] SteamCloudHelper: Steamworks.NET 확인 실패 - {ex.Message}");
#endif
            }
            
            _isSteamworksAvailable = false;
            return false;
        }
        
        /// <summary>
        /// 스팀 클라우드가 활성화되어 있는지 확인합니다.
        /// </summary>
        public static bool IsCloudEnabled()
        {
            if (!IsSteamworksAvailable())
                return false;
            
            try
            {
                // 리플렉션을 사용하여 SteamRemoteStorage API 호출
                var steamworksAssembly = System.Reflection.Assembly.Load("com.rlabrecque.steamworks.net");
                var remoteStorageType = steamworksAssembly.GetType("Steamworks.SteamRemoteStorage");
                
                if (remoteStorageType != null)
                {
                    // IsCloudEnabledForAccount() 메서드 호출
                    var isCloudEnabledForAccountMethod = remoteStorageType.GetMethod("IsCloudEnabledForAccount", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    var isCloudEnabledForAppMethod = remoteStorageType.GetMethod("IsCloudEnabledForApp", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    
                    if (isCloudEnabledForAccountMethod != null && isCloudEnabledForAppMethod != null)
                    {
                        bool accountEnabled = (bool)(isCloudEnabledForAccountMethod.Invoke(null, null) ?? false);
                        bool appEnabled = (bool)(isCloudEnabledForAppMethod.Invoke(null, null) ?? false);
                        
                        return accountEnabled && appEnabled;
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] SteamCloudHelper: 스팀 클라우드 활성화 확인 실패 - {ex.Message}");
#endif
            }
            
            return false;
        }
        
        /// <summary>
        /// 스팀 클라우드에 파일이 존재하는지 확인합니다.
        /// </summary>
        public static bool FileExists()
        {
            if (!IsCloudEnabled())
                return false;
            
            try
            {
                var steamworksAssembly = System.Reflection.Assembly.Load("com.rlabrecque.steamworks.net");
                var remoteStorageType = steamworksAssembly.GetType("Steamworks.SteamRemoteStorage");
                
                if (remoteStorageType != null)
                {
                    var fileExistsMethod = remoteStorageType.GetMethod("FileExists", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                        null, new Type[] { typeof(string) }, null);
                    
                    if (fileExistsMethod != null)
                    {
                        // 현재 슬롯의 파일 확인
                        string fileName = GetCloudFileName();
                        bool currentSlotFileExists = (bool)(fileExistsMethod.Invoke(null, new object[] { fileName }) ?? false);
                        
                        if (currentSlotFileExists)
                            return true;
                        
                        // 기존 파일(슬롯 구분 없음)이 있는지 확인하고 마이그레이션
                        string oldFileName = "GunMaster_ProficiencyData.dat";
                        bool oldFileExists = (bool)(fileExistsMethod.Invoke(null, new object[] { oldFileName }) ?? false);
                        
                        if (oldFileExists)
                        {
                            // 기존 파일을 현재 슬롯 파일로 복사 (마이그레이션)
                            MigrateOldCloudFile(oldFileName, fileName, remoteStorageType);
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] SteamCloudHelper: 파일 존재 확인 실패 - {ex.Message}");
#endif
            }
            
            return false;
        }
        
        /// <summary>
        /// 기존 Steam Cloud 파일을 슬롯별 파일로 마이그레이션합니다.
        /// </summary>
        private static void MigrateOldCloudFile(string oldFileName, string newFileName, Type remoteStorageType)
        {
            try
            {
                // 파일 크기 확인
                var getFileSizeMethod = remoteStorageType.GetMethod("GetFileSize", 
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                    null, new Type[] { typeof(string) }, null);
                
                if (getFileSizeMethod != null)
                {
                    int fileSize = (int)(getFileSizeMethod.Invoke(null, new object[] { oldFileName }) ?? 0);
                    
                    if (fileSize > 0)
                    {
                        // 파일 읽기
                        var fileReadMethod = remoteStorageType.GetMethod("FileRead", 
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                            null, new Type[] { typeof(string), typeof(byte[]), typeof(int) }, null);
                        
                        if (fileReadMethod != null)
                        {
                            byte[] data = new byte[fileSize];
                            int bytesRead = (int)(fileReadMethod.Invoke(null, new object[] { oldFileName, data, fileSize }) ?? 0);
                            
                            if (bytesRead == fileSize)
                            {
                                // 새 파일로 저장
                                var fileWriteMethod = remoteStorageType.GetMethod("FileWrite", 
                                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                                    null, new Type[] { typeof(string), typeof(byte[]), typeof(int) }, null);
                                
                                if (fileWriteMethod != null)
                                {
                                    bool result = (bool)(fileWriteMethod.Invoke(null, new object[] { newFileName, data, data.Length }) ?? false);
                                    
#if DEBUG
                                    if (result)
                                    {
                                        UnityEngine.Debug.Log($"[GunMaster] SteamCloudHelper: 기존 클라우드 파일 마이그레이션 완료 - {oldFileName} -> {newFileName}");
                                    }
                                    else
                                    {
                                        UnityEngine.Debug.LogWarning($"[GunMaster] SteamCloudHelper: 기존 클라우드 파일 마이그레이션 실패 - {oldFileName} -> {newFileName}");
                                    }
#endif
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SteamCloudHelper: 기존 클라우드 파일 마이그레이션 오류 - {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 스팀 클라우드에 데이터를 저장합니다.
        /// </summary>
        /// <param name="data">저장할 데이터 (바이트 배열)</param>
        /// <returns>저장 성공 여부</returns>
        public static bool SaveToCloud(byte[] data)
        {
            if (!IsCloudEnabled() || data == null || data.Length == 0)
                return false;
            
            try
            {
                var steamworksAssembly = System.Reflection.Assembly.Load("com.rlabrecque.steamworks.net");
                var remoteStorageType = steamworksAssembly.GetType("Steamworks.SteamRemoteStorage");
                
                if (remoteStorageType != null)
                {
                    var fileWriteMethod = remoteStorageType.GetMethod("FileWrite", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                        null, new Type[] { typeof(string), typeof(byte[]), typeof(int) }, null);
                    
                    if (fileWriteMethod != null)
                    {
                        string fileName = GetCloudFileName();
                        bool result = (bool)(fileWriteMethod.Invoke(null, new object[] { fileName, data, data.Length }) ?? false);
                        
#if DEBUG
                        if (result)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] SteamCloudHelper: 스팀 클라우드 저장 성공 - 파일명: {fileName}, 크기: {data.Length}바이트");
                        }
                        else
                        {
                            UnityEngine.Debug.LogWarning($"[GunMaster] SteamCloudHelper: 스팀 클라우드 저장 실패 - 파일명: {fileName}");
                        }
#endif
                        
                        return result;
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SteamCloudHelper: 스팀 클라우드 저장 오류 - {ex.Message}");
#endif
            }
            
            return false;
        }
        
        /// <summary>
        /// 스팀 클라우드에서 데이터를 로드합니다.
        /// </summary>
        /// <returns>로드된 데이터 (바이트 배열), 실패 시 null</returns>
        public static byte[] LoadFromCloud()
        {
            if (!IsCloudEnabled() || !FileExists())
                return null;
            
            try
            {
                var steamworksAssembly = System.Reflection.Assembly.Load("com.rlabrecque.steamworks.net");
                var remoteStorageType = steamworksAssembly.GetType("Steamworks.SteamRemoteStorage");
                
                if (remoteStorageType != null)
                {
                    // 파일 크기 확인
                    var getFileSizeMethod = remoteStorageType.GetMethod("GetFileSize", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                        null, new Type[] { typeof(string) }, null);
                    
                    if (getFileSizeMethod != null)
                    {
                        string fileName = GetCloudFileName();
                        int fileSize = (int)(getFileSizeMethod.Invoke(null, new object[] { fileName }) ?? 0);
                        
                        if (fileSize > 0)
                        {
                            // 파일 읽기
                            var fileReadMethod = remoteStorageType.GetMethod("FileRead", 
                                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                                null, new Type[] { typeof(string), typeof(byte[]), typeof(int) }, null);
                            
                            if (fileReadMethod != null)
                            {
                                byte[] data = new byte[fileSize];
                                int bytesRead = (int)(fileReadMethod.Invoke(null, new object[] { fileName, data, fileSize }) ?? 0);
                                
                                if (bytesRead == fileSize)
                                {
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] SteamCloudHelper: 스팀 클라우드 로드 성공 - 파일명: {fileName}, 크기: {bytesRead}바이트");
#endif
                                    return data;
                                }
                                else
                                {
#if DEBUG
                                    UnityEngine.Debug.LogWarning($"[GunMaster] SteamCloudHelper: 스팀 클라우드 로드 실패 - 읽은 바이트 수 불일치 (예상: {fileSize}, 실제: {bytesRead})");
#endif
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SteamCloudHelper: 스팀 클라우드 로드 오류 - {ex.Message}");
#endif
            }
            
            return null;
        }
        
        /// <summary>
        /// 스팀 클라우드에서 파일을 삭제합니다.
        /// </summary>
        /// <returns>삭제 성공 여부</returns>
        public static bool DeleteFromCloud()
        {
            if (!IsCloudEnabled() || !FileExists())
                return false;
            
            try
            {
                var steamworksAssembly = System.Reflection.Assembly.Load("com.rlabrecque.steamworks.net");
                var remoteStorageType = steamworksAssembly.GetType("Steamworks.SteamRemoteStorage");
                
                if (remoteStorageType != null)
                {
                    var fileDeleteMethod = remoteStorageType.GetMethod("FileDelete", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                        null, new Type[] { typeof(string) }, null);
                    
                    if (fileDeleteMethod != null)
                    {
                        string fileName = GetCloudFileName();
                        bool result = (bool)(fileDeleteMethod.Invoke(null, new object[] { fileName }) ?? false);
                        
#if DEBUG
                        if (result)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] SteamCloudHelper: 스팀 클라우드 파일 삭제 성공 - 파일명: {fileName}");
                        }
                        else
                        {
                            UnityEngine.Debug.LogWarning($"[GunMaster] SteamCloudHelper: 스팀 클라우드 파일 삭제 실패 - 파일명: {fileName}");
                        }
#endif
                        
                        return result;
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SteamCloudHelper: 스팀 클라우드 파일 삭제 오류 - {ex.Message}");
#endif
            }
            
            return false;
        }
        
        /// <summary>
        /// 파일을 바이트 배열로 변환합니다.
        /// </summary>
        public static byte[] FileToBytes(string filePath)
        {
            if (!File.Exists(filePath))
                return null;
            
            try
            {
                return File.ReadAllBytes(filePath);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SteamCloudHelper: 파일 읽기 오류 - {ex.Message}");
#endif
                return null;
            }
        }
        
        /// <summary>
        /// 바이트 배열을 파일로 저장합니다.
        /// </summary>
        public static bool BytesToFile(byte[] data, string filePath)
        {
            if (data == null || data.Length == 0)
                return false;
            
            try
            {
                // 디렉토리가 없으면 생성
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                
                File.WriteAllBytes(filePath, data);
                return true;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SteamCloudHelper: 파일 쓰기 오류 - {ex.Message}");
#endif
                return false;
            }
        }
    }
}

