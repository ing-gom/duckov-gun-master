using System;
using System.Reflection;
using UnityEngine;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 게임의 저장 슬롯 정보를 가져오는 헬퍼 클래스
    /// 리플렉션을 사용하여 게임 내부 API에 접근합니다.
    /// </summary>
    public static class SaveSlotHelper
    {
        private static int? _cachedSaveSlot = null;
        private static Type? _saveManagerType = null;
        private static PropertyInfo? _currentSaveSlotProperty = null;
        private static MethodInfo? _getCurrentSaveSlotMethod = null;

        /// <summary>
        /// 현재 저장 슬롯 번호를 가져옵니다.
        /// </summary>
        /// <returns>저장 슬롯 번호 (0부터 시작, 없으면 -1)</returns>
        public static int GetCurrentSaveSlot()
        {
            // 캐시된 값이 있으면 반환
            if (_cachedSaveSlot.HasValue)
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] SaveSlotHelper: 캐시된 슬롯 번호 반환 - {_cachedSaveSlot.Value}");
#endif
                return _cachedSaveSlot.Value;
            }

            try
            {
                // 방법 1: SaveManager 클래스에서 찾기
                int slot = TryGetFromSaveManager();
                if (slot >= 0)
                {
                    _cachedSaveSlot = slot;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] SaveSlotHelper: SaveManager에서 슬롯 번호 가져옴 - {slot}");
#endif
                    return slot;
                }

                // 방법 2: SaveSlot 클래스에서 찾기
                slot = TryGetFromSaveSlot();
                if (slot >= 0)
                {
                    _cachedSaveSlot = slot;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] SaveSlotHelper: SaveSlot에서 슬롯 번호 가져옴 - {slot}");
#endif
                    return slot;
                }

                // 방법 3: GameSaveManager 클래스에서 찾기
                slot = TryGetFromGameSaveManager();
                if (slot >= 0)
                {
                    _cachedSaveSlot = slot;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] SaveSlotHelper: GameSaveManager에서 슬롯 번호 가져옴 - {slot}");
#endif
                    return slot;
                }

                // 방법 4: PlayerPrefs에서 찾기
                slot = TryGetFromPlayerPrefs();
                if (slot >= 0)
                {
                    _cachedSaveSlot = slot;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] SaveSlotHelper: PlayerPrefs에서 슬롯 번호 가져옴 - {slot}");
#endif
                    return slot;
                }

#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] SaveSlotHelper: 저장 슬롯 정보를 찾을 수 없습니다. 기본값 0을 사용합니다.");
#endif
                // 기본값: 0 (첫 번째 슬롯)
                _cachedSaveSlot = 0;
                return 0;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] SaveSlotHelper: 저장 슬롯 정보 가져오기 오류 - {ex.Message}");
#endif
                _cachedSaveSlot = 0;
                return 0;
            }
        }

        /// <summary>
        /// SaveManager 클래스에서 저장 슬롯 정보 가져오기
        /// </summary>
        private static int TryGetFromSaveManager()
        {
            try
            {
                if (_saveManagerType == null)
                {
                    // TeamSoda 어셈블리에서 SaveManager 찾기
                    foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        try
                        {
                            string? assemblyName = assembly.GetName().Name;
                            if (assemblyName == null || 
                                (!assemblyName.Contains("TeamSoda") && 
                                 !assemblyName.Contains("Duckov")))
                            {
                                continue;
                            }

                            _saveManagerType = assembly.GetType("SaveManager") ??
                                             assembly.GetType("TeamSoda.Duckov.Core.SaveManager") ??
                                             assembly.GetType("Duckov.SaveManager");
                            
                            if (_saveManagerType != null)
                            {
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] SaveSlotHelper: SaveManager 타입 발견 - {_saveManagerType.FullName}");
#endif
                                break;
                            }
                        }
                        catch
                        {
                            // 무시
                        }
                    }
                }

                if (_saveManagerType == null)
                    return -1;

                // Instance 속성 찾기
                PropertyInfo? instanceProp = _saveManagerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                if (instanceProp == null)
                    return -1;

                object? instance = instanceProp.GetValue(null);
                if (instance == null)
                    return -1;

                // CurrentSaveSlot 속성 찾기
                if (_currentSaveSlotProperty == null)
                {
                    _currentSaveSlotProperty = _saveManagerType.GetProperty("CurrentSaveSlot", BindingFlags.Public | BindingFlags.Instance) ??
                                             _saveManagerType.GetProperty("SaveSlot", BindingFlags.Public | BindingFlags.Instance) ??
                                             _saveManagerType.GetProperty("SlotIndex", BindingFlags.Public | BindingFlags.Instance);
                }

                if (_currentSaveSlotProperty != null)
                {
                    object? slotValue = _currentSaveSlotProperty.GetValue(instance);
                    if (slotValue != null && int.TryParse(slotValue.ToString(), out int slot))
                    {
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] SaveSlotHelper: SaveManager 속성 '{_currentSaveSlotProperty.Name}'에서 슬롯 번호 가져옴 - {slot} (원본 값: {slotValue})");
#endif
                        return slot;
                    }
                }

                // GetCurrentSaveSlot 메서드 찾기
                if (_getCurrentSaveSlotMethod == null)
                {
                    _getCurrentSaveSlotMethod = _saveManagerType.GetMethod("GetCurrentSaveSlot", BindingFlags.Public | BindingFlags.Instance) ??
                                               _saveManagerType.GetMethod("GetSaveSlot", BindingFlags.Public | BindingFlags.Instance);
                }

                if (_getCurrentSaveSlotMethod != null)
                {
                    object? result = _getCurrentSaveSlotMethod.Invoke(instance, null);
                    if (result != null && int.TryParse(result.ToString(), out int slot))
                    {
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] SaveSlotHelper: SaveManager 메서드 '{_getCurrentSaveSlotMethod.Name}'에서 슬롯 번호 가져옴 - {slot} (원본 값: {result})");
#endif
                        return slot;
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] SaveSlotHelper: SaveManager에서 가져오기 실패 - {ex.Message}");
#endif
            }

            return -1;
        }

        /// <summary>
        /// SaveSlot 클래스에서 저장 슬롯 정보 가져오기
        /// </summary>
        private static int TryGetFromSaveSlot()
        {
            try
            {
                Type? saveSlotType = null;
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        string? assemblyName = assembly.GetName().Name;
                        if (assemblyName == null || 
                            (!assemblyName.Contains("TeamSoda") && 
                             !assemblyName.Contains("Duckov")))
                        {
                            continue;
                        }

                        saveSlotType = assembly.GetType("SaveSlot") ??
                                     assembly.GetType("TeamSoda.Duckov.Core.SaveSlot") ??
                                     assembly.GetType("Duckov.SaveSlot");
                        
                        if (saveSlotType != null)
                        {
                            break;
                        }
                    }
                    catch
                    {
                        // 무시
                    }
                }

                if (saveSlotType == null)
                    return -1;

                // Current 속성 찾기
                PropertyInfo? currentProp = saveSlotType.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
                if (currentProp != null)
                {
                    object? current = currentProp.GetValue(null);
                    if (current != null)
                    {
                        PropertyInfo? indexProp = current.GetType().GetProperty("Index") ??
                                                 current.GetType().GetProperty("SlotIndex") ??
                                                 current.GetType().GetProperty("Number");
                        if (indexProp != null)
                        {
                            object? indexValue = indexProp.GetValue(current);
                            if (indexValue != null && int.TryParse(indexValue.ToString(), out int slot))
                            {
                                return slot;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] SaveSlotHelper: SaveSlot에서 가져오기 실패 - {ex.Message}");
#endif
            }

            return -1;
        }

        /// <summary>
        /// GameSaveManager 클래스에서 저장 슬롯 정보 가져오기
        /// </summary>
        private static int TryGetFromGameSaveManager()
        {
            try
            {
                Type? gameSaveManagerType = null;
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        string? assemblyName = assembly.GetName().Name;
                        if (assemblyName == null || 
                            (!assemblyName.Contains("TeamSoda") && 
                             !assemblyName.Contains("Duckov")))
                        {
                            continue;
                        }

                        gameSaveManagerType = assembly.GetType("GameSaveManager") ??
                                            assembly.GetType("TeamSoda.Duckov.Core.GameSaveManager") ??
                                            assembly.GetType("Duckov.GameSaveManager");
                        
                        if (gameSaveManagerType != null)
                        {
                            break;
                        }
                    }
                    catch
                    {
                        // 무시
                    }
                }

                if (gameSaveManagerType == null)
                    return -1;

                // Instance 속성 찾기
                PropertyInfo? instanceProp = gameSaveManagerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                if (instanceProp == null)
                    return -1;

                object? instance = instanceProp.GetValue(null);
                if (instance == null)
                    return -1;

                // CurrentSaveSlot 속성 찾기
                PropertyInfo? currentSaveSlotProp = gameSaveManagerType.GetProperty("CurrentSaveSlot", BindingFlags.Public | BindingFlags.Instance) ??
                                                    gameSaveManagerType.GetProperty("SaveSlot", BindingFlags.Public | BindingFlags.Instance);
                if (currentSaveSlotProp != null)
                {
                    object? slotValue = currentSaveSlotProp.GetValue(instance);
                    if (slotValue != null && int.TryParse(slotValue.ToString(), out int slot))
                    {
                        return slot;
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] SaveSlotHelper: GameSaveManager에서 가져오기 실패 - {ex.Message}");
#endif
            }

            return -1;
        }

        /// <summary>
        /// PlayerPrefs에서 저장 슬롯 정보 가져오기 (최후의 수단)
        /// </summary>
        private static int TryGetFromPlayerPrefs()
        {
            try
            {
                // PlayerPrefs에서 저장 슬롯 관련 키 찾기
                string[] possibleKeys = new string[]
                {
                    "CurrentSaveSlot",
                    "SaveSlot",
                    "SlotIndex",
                    "CurrentSlot",
                    "GameSaveSlot"
                };

                foreach (var key in possibleKeys)
                {
                    if (PlayerPrefs.HasKey(key))
                    {
                        int slot = PlayerPrefs.GetInt(key, -1);
                        if (slot >= 0)
                        {
                            return slot;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] SaveSlotHelper: PlayerPrefs에서 가져오기 실패 - {ex.Message}");
#endif
            }

            return -1;
        }

        /// <summary>
        /// 캐시된 저장 슬롯 정보를 초기화합니다.
        /// 저장 슬롯이 변경되었을 때 호출해야 합니다.
        /// </summary>
        public static void ClearCache()
        {
            _cachedSaveSlot = null;
        }
    }
}

