using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Duckov.Modding;
using UnityEngine;

namespace GunMaster.Helpers
{
    /// <summary>
    /// ModSetting API Wrapper
    /// </summary>
    public static class ModSettingAPI
    {
        private const string ADD_DROP_DOWN_LIST = "AddDropDownList";
        private const string ADD_SLIDER = "AddSlider";
        private const string ADD_TOGGLE = "AddToggle";
        private const string ADD_KEYBINDING = "AddKeybinding";
        private const string GET_VALUE = "GetValue";
        private const string SET_VALUE = "SetValue";
        private const string REMOVE_UI = "RemoveUI";
        private const string REMOVE_MOD = "RemoveMod";
        private const string ADD_INPUT = "AddInput";
        private const string HAS_CONFIG = "HasConfig";
        private const string GET_SAVED_VALUE = "GetSavedValue";
        private const string ADD_KEYBINDING_WITH_DEFAULT = "AddKeybindingWithDefault";
        private const string ADD_BUTTON = "AddButton";
        private const string ADD_GROUP = "AddGroup";
        private static float Version = 0.3f;
        public const string MOD_NAME = "ModSetting";
        private const string TYPE_NAME = "ModSetting.ModBehaviour";
        private static Type? modBehaviour;
        private static ModInfo? modInfo;

        public static bool IsInit { get; private set; }
        
        /// <summary>
        /// ModSetting 모드 사용 가능 여부
        /// </summary>
        public static bool IsModSettingAvailable { get; private set; }

        // 캐시 델리게이트로 반복 리플렉션 방지
        private static Dictionary<string, Delegate> methodCache = new Dictionary<string, Delegate>();

        private static readonly string[] methodNames = new[] {
            ADD_DROP_DOWN_LIST,
            ADD_SLIDER,
            ADD_TOGGLE,
            ADD_KEYBINDING,
            GET_VALUE,
            SET_VALUE,
            REMOVE_UI,
            REMOVE_MOD,
            ADD_INPUT,
            HAS_CONFIG,
            GET_SAVED_VALUE,
            ADD_KEYBINDING_WITH_DEFAULT,
            ADD_BUTTON,
            ADD_GROUP
        };

        /// <summary>
        /// API 초기화
        /// ModSetting 모드가 있으면 사용하고, 없으면 자체 UI 시스템 사용
        /// </summary>
        /// <param name="modInfo">모드 정보</param>
        /// <returns>ModSetting 모드가 있고 초기화 성공하면 true, 없으면 false (샘플 코드 패턴 따름)</returns>
        public static bool Init(ModInfo modInfo)
        {
            if (IsInit) 
            {
                // 이미 초기화되었으면 ModSetting 사용 가능 여부 반환
                return IsModSettingAvailable;
            }
            
            ModSettingAPI.modInfo = modInfo;
            
            // ModSetting 모드 찾기 시도
            modBehaviour = FindTypeInAssemblies(TYPE_NAME);
            if (modBehaviour != null)
            {
                // ModSetting 모드가 있으면 초기화 시도
                if (VersionAvailable())
                {
                    bool allMethodsFound = true;
                    foreach (string methodName in methodNames)
                    {
                        MethodInfo[] methodInfos = modBehaviour.GetMethods(BindingFlags.Public | BindingFlags.Static)
                            .Where(m => m.Name == methodName)
                            .ToArray();
                        if (methodInfos.Length == 0)
                        {
                            allMethodsFound = false;
                            break;
                        }
                    }

                    if (allMethodsFound)
                    {
                        IsModSettingAvailable = true;
                        IsInit = true;
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] ModSetting 모드 발견 - ModSetting API 사용");
#endif
                        return true;
                    }
                }
            }

            // ModSetting 모드가 없거나 초기화 실패 - 자체 시스템 사용
            IsModSettingAvailable = false;
            IsInit = true; // 자체 시스템을 사용하므로 초기화 완료로 표시
#if DEBUG
            UnityEngine.Debug.Log("[GunMaster] ModSetting 모드 없음 - 자체 설정 UI 시스템 사용");
#endif
            return false; // ModSetting 모드가 없으면 false 반환 (샘플 코드 패턴)
        }

        /// <summary>
        /// 토글 컨트롤 추가
        /// ModSetting 모드가 있으면 ModSetting에 추가, 없으면 자체 UI에 추가
        /// </summary>
        /// <param name="key">컨트롤 키</param>
        /// <param name="description">설명 텍스트</param>
        /// <param name="enable">현재 값</param>
        /// <param name="onValueChange">값 변경 시 콜백 함수</param>
        /// <returns></returns>
        public static bool AddToggle(string key, string description,
            bool enable, Action<bool>? onValueChange = null)
        {
            try
            {
                if (!IsInit) return false;

                if (IsModSettingAvailable)
                {
                    // ModSetting 모드 사용
                    if (modInfo == null || !Available(key)) return false;
                    Type delegateType = typeof(Action<ModInfo, string, string, bool, Action<bool>>);
                    return InvokeMethod(ADD_TOGGLE,
                        ADD_TOGGLE,
                        new object[] { modInfo, key, description, enable, onValueChange },
                        delegateType);
                }
                else
                {
                    // 자체 UI 시스템 사용
                    try
                    {
                        UI.GunMasterSettingsUI.Instance.AddToggle(key, description, enable, onValueChange);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.LogError($"[GunMaster] ModSettingAPI.AddToggle GunMasterSettingsUI 오류: {ex.Message}\n{ex.StackTrace}");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ModSettingAPI.AddToggle 오류: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// 슬라이더 컨트롤 추가
        /// ModSetting 모드가 있으면 ModSetting에 추가, 없으면 자체 UI에 추가
        /// </summary>
        /// <param name="key">컨트롤 키</param>
        /// <param name="description">설명 텍스트</param>
        /// <param name="defaultValue">기본값</param>
        /// <param name="sliderRange">슬라이더 범위 (x: 최소값, y: 최대값)</param>
        /// <param name="onValueChange">값 변경 시 콜백 함수</param>
        /// <param name="decimalPlaces">소수점 자릿수</param>
        /// <param name="characterLimit">입력 문자 제한</param>
        /// <returns></returns>
        public static bool AddSlider(string key, string description,
            float defaultValue, Vector2 sliderRange, Action<float>? onValueChange = null, int decimalPlaces = 1,
            int characterLimit = 5)
        {
            try
            {
                if (!IsInit) return false;

                if (IsModSettingAvailable)
                {
                    // ModSetting 모드 사용
                    if (modInfo == null || !Available(key)) return false;
                    Type[] paramTypes = {
                        typeof(ModInfo), typeof(string), typeof(string),
                        typeof(float), typeof(Vector2), typeof(Action<float>), typeof(int), typeof(int)
                    };
                    Type delegateType = typeof(Action<ModInfo, string, string, float, Vector2, Action<float>, int, int>);
                    return InvokeMethod(ADD_SLIDER + "Float",
                        ADD_SLIDER,
                        new object[]
                            { modInfo, key, description, defaultValue, sliderRange, onValueChange, decimalPlaces, characterLimit },
                        delegateType,
                        paramTypes);
                }
                else
                {
                    // 자체 UI 시스템 사용 (현재는 OptionsPanel에 직접 추가하므로 여기서는 false 반환)
                    // 또는 필요시 자체 슬라이더 UI를 생성할 수 있음
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ModSettingAPI.AddSlider: ModSetting 모드 없음 - 자체 UI 시스템에서 처리");
#endif
                    return false;
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ModSettingAPI.AddSlider 오류: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// 저장된 설정 값 가져오기
        /// </summary>
        /// <param name="key">컨트롤 키</param>
        /// <param name="value">저장된 값</param>
        /// <typeparam name="T">값 타입</typeparam>
        /// <returns></returns>
        public static bool GetSavedValue<T>(string key, out T value)
        {
            value = default(T)!;
            try
            {
                if (!IsInit) return false;

                if (IsModSettingAvailable)
                {
                    // ModSetting 모드 사용
                    if (modInfo == null || !Available(key)) return false;
                    MethodInfo? methodInfo = GetStaticPublicMethodInfo(GET_SAVED_VALUE);
                    if (methodInfo == null) return false;
                    MethodInfo? genericMethod = methodInfo.MakeGenericMethod(typeof(T));
                    // out 파라미터를 위한 파라미터 배열 준비
                    object[] parameters = new object[] { modInfo, key, null };
                    bool result = (bool)(genericMethod.Invoke(null, parameters) ?? false);
                    // out 파라미터 값 가져오기
                    value = (T)(parameters[2] ?? default(T)!);
                    return result;
                }
                else
                {
                    // 자체 UI 시스템 사용
                    try
                    {
                        return UI.GunMasterSettingsUI.Instance.GetValue(key, out value);
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.LogWarning($"[GunMaster] ModSettingAPI.GetSavedValue GunMasterSettingsUI 오류: {ex.Message}");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ModSettingAPI.GetSavedValue 오류: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// 설정 값 설정
        /// </summary>
        /// <param name="key">컨트롤 키</param>
        /// <param name="value">설정할 값</param>
        /// <param name="callback">콜백 함수 (선택사항)</param>
        /// <typeparam name="T">값 타입</typeparam>
        /// <returns></returns>
        public static bool SetValue<T>(string key, T value, Action<bool>? callback = null)
        {
            try
            {
                if (!IsInit) return false;

                if (IsModSettingAvailable)
                {
                    // ModSetting 모드 사용
                    if (modInfo == null || !Available(key)) return false;
                    MethodInfo? methodInfo = GetStaticPublicMethodInfo(SET_VALUE);
                    if (methodInfo == null) return false;
                    MethodInfo? genericMethod = methodInfo.MakeGenericMethod(typeof(T));
                    genericMethod.Invoke(null, new object[] { modInfo, key, value, callback });
                    return true;
                }
                else
                {
                    // 자체 UI 시스템 사용
                    try
                    {
                        UI.GunMasterSettingsUI.Instance.SetValue(key, value, callback);
                        return true;
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.LogWarning($"[GunMaster] ModSettingAPI.SetValue GunMasterSettingsUI 오류: {ex.Message}");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ModSettingAPI.SetValue 오류: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// 이 모드의 설정 파일이 존재하는지 확인
        /// </summary>
        /// <returns></returns>
        public static bool HasConfig()
        {
            try
            {
                if (!IsInit) return false;

                if (IsModSettingAvailable)
                {
                    // ModSetting 모드 사용
                    if (modInfo == null || !Available()) return false;
                    MethodInfo? methodInfo = GetStaticPublicMethodInfo(HAS_CONFIG);
                    if (methodInfo == null) return false;
                    return (bool)(methodInfo.Invoke(null, new object[] { modInfo }) ?? false);
                }
                else
                {
                    // 자체 UI 시스템 사용 - PlayerPrefs에 설정이 있는지 확인
                    try
                    {
                        return PlayerPrefs.HasKey("GunMaster_AutoStatAllocation");
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.LogWarning($"[GunMaster] ModSettingAPI.HasConfig PlayerPrefs 오류: {ex.Message}");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ModSettingAPI.HasConfig 오류: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        private static bool Available()
        {
            if (!IsInit || modInfo == null) return false;
            // ModInfo의 속성에 리플렉션으로 접근
            try
            {
                var nameProp = modInfo.GetType().GetProperty("name");
                var displayNameProp = modInfo.GetType().GetProperty("displayName");
                if (nameProp == null || displayNameProp == null) return false;
                var name = nameProp.GetValue(modInfo) as string;
                var displayName = displayNameProp.GetValue(modInfo) as string;
                return !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(displayName);
            }
            catch
            {
                return false;
            }
        }

        private static bool Available(string key)
        {
            if (!IsInit || modInfo == null || key == null) return false;
            // ModInfo의 속성에 리플렉션으로 접근
            try
            {
                var nameProp = modInfo.GetType().GetProperty("name");
                var displayNameProp = modInfo.GetType().GetProperty("displayName");
                if (nameProp == null || displayNameProp == null) return false;
                var name = nameProp.GetValue(modInfo) as string;
                var displayName = displayNameProp.GetValue(modInfo) as string;
                return !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(displayName);
            }
            catch
            {
                return false;
            }
        }

        private static bool VersionAvailable()
        {
            FieldInfo? versionField = modBehaviour?.GetField("Version", BindingFlags.Public | BindingFlags.Static);
            if (versionField != null && versionField.FieldType == typeof(float))
            {
                float modSettingVersion = (float)(versionField.GetValue(null) ?? 0f);
                if (!Mathf.Approximately(modSettingVersion, Version))
                {
                    UnityEngine.Debug.LogWarning($"[GunMaster] 경고: ModSetting 버전: {modSettingVersion} (API 버전: {Version}), 새 기능을 사용할 수 없습니다");
                    return false;
                }

                return true;
            }

            return false;
        }

        private static Type? FindTypeInAssemblies(string typeName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (Assembly assembly in assemblies)
            {
                if (assembly.FullName != null && assembly.FullName.Contains(MOD_NAME))
                {
                    UnityEngine.Debug.Log($"[GunMaster] {MOD_NAME} 관련 어셈블리 찾음: {assembly.FullName}");
                }

                Type? type = assembly.GetType(typeName);
                if (type != null) return type;
            }

            UnityEngine.Debug.Log("[GunMaster] 어셈블리를 찾을 수 없습니다");
            return null;
        }

        private static MethodInfo? GetStaticPublicMethodInfo(string methodName, Type[]? parameterTypes = null)
        {
            if (!IsInit) return null;
            BindingFlags bindingFlags = BindingFlags.Public | BindingFlags.Static;
            if (parameterTypes != null)
            {
                MethodInfo[] methodInfos = modBehaviour?.GetMethods(bindingFlags).Where(m => m.Name == methodName).ToArray() ?? Array.Empty<MethodInfo>();
                return methodInfos.Where(methodInfo =>
                {
                    ParameterInfo[] parameters = methodInfo.GetParameters();
                    if (parameters.Length != parameterTypes.Length) return false;
                    for (int i = 0; i < parameters.Length; i++)
                    {
                        // 파라미터 타입 매칭 처리 (상속 및 인터페이스 구현 포함)
                        if (!IsParameterTypeMatch(parameters[i].ParameterType, parameterTypes[i]))
                            return false;
                    }

                    return true;
                }).FirstOrDefault();
            }
            else
            {
                MethodInfo? methodInfo = modBehaviour?.GetMethod(methodName, bindingFlags);
                return methodInfo;
            }
        }

        private static bool IsParameterTypeMatch(Type parameterType, Type providedType)
        {
            // 정확한 매칭
            if (parameterType == providedType)
                return true;
            // 값 타입 및 nullable 타입 처리
            if (parameterType.IsValueType && Nullable.GetUnderlyingType(parameterType) == providedType)
                return true;
            // 상속 관계 처리
            if (parameterType.IsAssignableFrom(providedType))
                return true;
            return false;
        }

        private static bool InvokeMethod(string cacheKey, string methodName, object[] parameters, Type delegateType,
            Type[]? paramTypes = null)
        {
            if (!methodCache.ContainsKey(cacheKey))
            {
                MethodInfo? method = GetStaticPublicMethodInfo(methodName, paramTypes);
                if (method == null) return false;
                // 델리게이트 생성
                methodCache[cacheKey] = Delegate.CreateDelegate(delegateType, method);
            }

            try
            {
                methodCache[cacheKey].DynamicInvoke(parameters);
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] 델리게이트 호출 {methodName} 실패: {ex.Message}");
                return false;
            }
        }
    }
}

