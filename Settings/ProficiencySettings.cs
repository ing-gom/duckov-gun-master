using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Duckov.Modding;
using Duckov.Options;
using Duckov.Options.UI;
using SodaCraft.Localizations;
using Ducky.Sdk.Localizations;
using Ducky.Sdk.ModBehaviours;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using GunMaster.Helpers;
using GunMaster.Systems;
using GunMaster.UI;
using GunMaster.Extensions;

namespace GunMaster.Settings
{
    /// <summary>
    /// 경험치 아이콘 표시 위치
    /// </summary>
    public enum ProficiencyIconDisplayMode
    {
        Disabled = 0,    // 비활성화
        Front = 1,       // 활성화(앞) - 체력바 앞
        Back = 2         // 활성화(뒤) - 체력게이지 뒤
    }
    
    /// <summary>
    /// 무기 레벨 제한 모드
    /// </summary>
    public enum WeaponLevelLimitMode
    {
        Unlimited = 0,  // 제한없음
        Level50 = 1,    // 50레벨
        Level100 = 2    // 100레벨
    }
    
    /// <summary>
    /// 숙련도 관련 설정 관리 클래스
    /// OptionsManager를 통해 설정을 관리하고 OptionsPanel에 UI를 추가합니다
    /// </summary>
    public static class ProficiencySettings
    {
        /// <summary>옵션·슬라이더에서 허용하는 강화 배율 상한</summary>
        private const float EnhancementMultiplierMax = 10.0f;

        /// <summary>옵션·슬라이더에서 허용하는 경험치 획득량 배율 상한</summary>
        private const float ExperienceMultiplierMax = 10.0f;

        private const bool DEFAULT_VALUE = true;
        private static bool _isInitialized = false;
        private static KeyBindingManager? _keyBindingManager = null;
        private static KeyBindingConfig? _statWindowHotkeyConfig = null;
        
        /// <summary>
        /// 키 바인딩 중인지 확인
        /// </summary>
        public static bool IsKeyBindingRebinding()
        {
            if (_keyBindingManager == null)
                return false;
            
            // KeyBindingManager의 IsRebinding 상태 확인
            return _keyBindingManager.IsRebinding;
        }
        
        // ModInfo 저장 (ModBehaviour에서 설정)
        private static ModInfo? _savedModInfo = null;
        
        /// <summary>
        /// ModInfo 설정 (ModBehaviour에서 호출)
        /// </summary>
        public static void SetModInfo(ModInfo modInfo)
        {
            _savedModInfo = modInfo;
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: ModInfo 저장 완료");
#endif
        }

        /// <summary>
        /// ModInfo에서 모드 루트 경로를 가져옵니다 (리플렉션).
        /// 로더가 제공하는 경로(Workshop/수동 설치)를 우선 사용하면 에셋 경로 인식 문제를 줄일 수 있습니다.
        /// </summary>
        /// <returns>모드 루트 디렉터리 경로, 없으면 null</returns>
        public static string GetModRootPath()
        {
            if (_savedModInfo == null)
                return null;
            try
            {
                var t = _savedModInfo.Value.GetType();
                // 흔한 속성 이름: path, Path, rootPath, directory, Directory, modPath, basePath, location
                string[] propNames = { "path", "Path", "rootPath", "RootPath", "directory", "Directory", "modPath", "ModPath", "basePath", "BasePath", "location", "Location" };
                foreach (string name in propNames)
                {
                    var prop = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                    if (prop == null)
                        continue;
                    var value = prop.GetValue(_savedModInfo.Value);
                    if (value is string s && !string.IsNullOrWhiteSpace(s) && System.IO.Directory.Exists(s))
                    {
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.GetModRootPath: ModInfo.{name} = {s}");
#endif
                        return s;
                    }
                }
                return null;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ProficiencySettings.GetModRootPath: {ex.Message}");
#endif
                return null;
            }
        }

        // NumericalStats 모드 패턴: 필드로 선언
        public static bool AutoStatAllocation;
        
        /// <summary>
        /// 투자 비용 1포인트 고정 모드 (기본값: false)
        /// true 시 모든 스탯 투자 비용 1포인트, 강화량은 탄창 +1/이동속도 +0.001/일반 스탯 감소 적용
        /// </summary>
        public static bool OnePointPerInvestment = false;
        
        /// <summary>
        /// 강화 배율 (기본값: 1.0, 최대 10.0배)
        /// </summary>
        public static float EnhancementMultiplier = 1.0f;
        
        /// <summary>
        /// 경험치 획득량 배율 (기본값: 1.0, 최대 10.0배)
        /// </summary>
        public static float ExperienceMultiplier = 1.0f;
        
        /// <summary>
        /// 경험치 아이콘 표시 모드 (기본값: Front - 체력바 앞)
        /// </summary>
        public static ProficiencyIconDisplayMode IconDisplayMode = ProficiencyIconDisplayMode.Front;
        
        /// <summary>
        /// 무기 레벨 제한 모드 (기본값: Unlimited - 제한없음)
        /// </summary>
        public static WeaponLevelLimitMode LevelLimitMode = WeaponLevelLimitMode.Unlimited;
        
        /// <summary>
        /// 상태창 열기 단축키 (기본값: K)
        /// </summary>
        public static KeyCode StatWindowHotkey = KeyCode.K;
        
        /// <summary>
        /// K키 단축키 활성화 여부 (기본값: true)
        /// </summary>
        public static bool EnableKKeyShortcut = true;
        
        /// <summary>
        /// H키 단축키 활성화 여부 (기본값: true)
        /// </summary>
        public static bool EnableHKeyShortcut = true;
        
#if DEBUG
        /// <summary>
        /// 개발 모드: 경험치 획득 시 레벨업 (디버그 빌드에서만 활성화)
        /// </summary>
        public static bool DevModeInstantLevelUp = true;
#endif

        /// <summary>
        /// 자동 스탯 분배 설정 변경 이벤트
        /// </summary>
        public static event Action<bool>? OnAutoStatAllocationChanged;
        
        /// <summary>
        /// 1포인트 고정 모드 설정 변경 이벤트
        /// </summary>
        public static event Action<bool>? OnOnePointPerInvestmentChanged;
        
        /// <summary>
        /// 강화 배율 설정 변경 이벤트
        /// </summary>
        public static event Action<float>? OnEnhancementMultiplierChanged;
        
        /// <summary>
        /// 경험치 획득량 배율 설정 변경 이벤트
        /// </summary>
        public static event Action<float>? OnExperienceMultiplierChanged;
        
        /// <summary>
        /// 아이콘 표시 모드 설정 변경 이벤트
        /// </summary>
        public static event Action<ProficiencyIconDisplayMode>? OnIconDisplayModeChanged;
        
        /// <summary>
        /// 무기 레벨 제한 모드 설정 변경 이벤트
        /// </summary>
        public static event Action<WeaponLevelLimitMode>? OnLevelLimitModeChanged;
        
        /// <summary>
        /// 상태창 단축키 설정 변경 이벤트
        /// </summary>
        public static event Action<KeyCode>? OnStatWindowHotkeyChanged;
        
        /// <summary>
        /// K키 단축키 활성화 설정 변경 이벤트
        /// </summary>
        public static event Action<bool>? OnEnableKKeyShortcutChanged;
        
        /// <summary>
        /// H키 단축키 활성화 설정 변경 이벤트
        /// </summary>
        public static event Action<bool>? OnEnableHKeyShortcutChanged;

        /// <summary>
        /// Bool 값 설정 헬퍼 (NumericalStats 모드와 정확히 동일)
        /// </summary>
        private static void SetBool(ref bool field, bool value, Action<bool> invoker)
        {
            if (field == value) return;
            field = value;
            invoker?.Invoke(value);
        }
        
        /// <summary>
        /// Float 값 설정 헬퍼
        /// </summary>
        private static void SetFloat(ref float field, float value, Action<float> invoker)
        {
            if (Mathf.Approximately(field, value)) return;
            field = value;
            invoker?.Invoke(value);
        }
        
        /// <summary>
        /// Enum 값 설정 헬퍼
        /// </summary>
        private static void SetEnum<T>(ref T field, T value, Action<T> invoker) where T : struct, Enum
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            invoker?.Invoke(value);
        }

        /// <summary>
        /// 자동 스탯 분배 설정 변경 (NumericalStats 모드 패턴)
        /// </summary>
        public static void SetAutoStatAllocation(bool value)
        {
            SetBool(ref AutoStatAllocation, value, v => OnAutoStatAllocationChanged?.Invoke(v));
            // OptionsManager를 통해 설정 저장
            OptionsManager.Save("GunMaster_AutoStatAllocation", value);
        }
        
        /// <summary>
        /// 1포인트 고정 모드 설정 변경
        /// </summary>
        public static void SetOnePointPerInvestment(bool value)
        {
            SetBool(ref OnePointPerInvestment, value, v => OnOnePointPerInvestmentChanged?.Invoke(v));
            OptionsManager.Save("GunMaster_OnePointPerInvestment", value);
        }
        
        /// <summary>
        /// 강화 배율 설정 변경
        /// </summary>
        public static void SetEnhancementMultiplier(float value)
        {
            SetFloat(ref EnhancementMultiplier, value, v => OnEnhancementMultiplierChanged?.Invoke(v));
            OptionsManager.Save("GunMaster_EnhancementMultiplier", value);
        }
        
        /// <summary>
        /// 경험치 획득량 배율 설정 변경
        /// </summary>
        public static void SetExperienceMultiplier(float value)
        {
            SetFloat(ref ExperienceMultiplier, value, v => OnExperienceMultiplierChanged?.Invoke(v));
            OptionsManager.Save("GunMaster_ExperienceMultiplier", value);
        }
        
        /// <summary>
        /// 아이콘 표시 모드 설정 변경
        /// </summary>
        public static void SetIconDisplayMode(ProficiencyIconDisplayMode value)
        {
            SetEnum(ref IconDisplayMode, value, v => OnIconDisplayModeChanged?.Invoke(v));
            OptionsManager.Save("GunMaster_IconDisplayMode", (int)value);
        }
        
        /// <summary>
        /// 무기 레벨 제한 모드 설정 변경
        /// </summary>
        public static void SetLevelLimitMode(WeaponLevelLimitMode value)
        {
            SetEnum(ref LevelLimitMode, value, v => OnLevelLimitModeChanged?.Invoke(v));
            OptionsManager.Save("GunMaster_LevelLimitMode", (int)value);
        }
        
        /// <summary>
        /// 상태창 단축키 설정 변경
        /// </summary>
        public static void SetStatWindowHotkey(KeyCode value)
        {
            if (StatWindowHotkey == value) return;
            StatWindowHotkey = value;
            OnStatWindowHotkeyChanged?.Invoke(value);
            OptionsManager.Save("GunMaster_StatWindowHotkey", (int)value);
        }
        
        /// <summary>
        /// K키 단축키 활성화 설정 변경
        /// </summary>
        public static void SetEnableKKeyShortcut(bool value)
        {
            SetBool(ref EnableKKeyShortcut, value, v => OnEnableKKeyShortcutChanged?.Invoke(v));
            OptionsManager.Save("GunMaster_EnableKKeyShortcut", value);
        }
        
        /// <summary>
        /// H키 단축키 활성화 설정 변경
        /// </summary>
        public static void SetEnableHKeyShortcut(bool value)
        {
            SetBool(ref EnableHKeyShortcut, value, v => OnEnableHKeyShortcutChanged?.Invoke(v));
            OptionsManager.Save("GunMaster_EnableHKeyShortcut", value);
        }

        /// <summary>
        /// 키 바인딩 시스템 초기화
        /// </summary>
        public static void InitializeKeyBinding(ModInfo modInfo)
        {
            if (_keyBindingManager == null)
            {
                _keyBindingManager = new KeyBindingManager();
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: KeyBindingManager 생성 완료");
#endif
            }
            
            string modId = GetModId(modInfo);
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: GetModId 결과 - '{modId}' (길이: {modId?.Length ?? 0})");
#endif
            
            if (_statWindowHotkeyConfig == null)
            {
                // GetModId가 실패해도 기본값("GunMaster")을 사용하여 생성
                if (string.IsNullOrEmpty(modId))
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings: GetModId가 빈 문자열을 반환하여 기본값 'GunMaster' 사용");
#endif
                    modId = "GunMaster";
                }
                
                _statWindowHotkeyConfig = new KeyBindingConfig(
                    "StatWindowHotkey",
                    L.UI.Option_StatWindowHotkey,
                    KeyCode.K,
                    modInfo
                );
                // 저장된 값 로드
                _statWindowHotkeyConfig.LoadValue();
                // StatWindowHotkey와 동기화
                StatWindowHotkey = _statWindowHotkeyConfig.KeyCode;
                _statWindowHotkeyConfig.OnValueChange += (keyCode) =>
                {
                    SetStatWindowHotkey(keyCode);
                };
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: KeyBindingConfig 생성 완료");
#endif
            }
            else
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: KeyBindingConfig가 이미 존재합니다");
#endif
            }
        }
        
        /// <summary>
        /// ModInfo에서 모드 ID를 가져옵니다 (리플렉션 사용)
        /// </summary>
        private static string GetModId(ModInfo modInfo)
        {
            try
            {
                var nameProp = modInfo.GetType().GetProperty("name");
                if (nameProp != null)
                {
                    return nameProp.GetValue(modInfo) as string ?? string.Empty;
                }
            }
            catch
            {
                // 리플렉션 실패 시 빈 문자열 반환
            }
            return string.Empty;
        }
        
        /// <summary>
        /// 설정 초기화 (OptionsManager를 통해 저장된 값 로드)
        /// NumericalStats 모드처럼 매번 로드하도록 변경 (호환성을 위해 유지)
        /// </summary>
        /// <param name="modInfo">모드 정보 (선택사항, 키 바인딩 초기화에 사용)</param>
        public static void Init(ModInfo? modInfo = null)
        {
            // NumericalStats 모드처럼 매번 설정을 로드하도록 ReloadSettings 호출
            ReloadSettings();
            
            // 키 바인딩 시스템 초기화 (ModInfo가 제공된 경우)
            if (modInfo != null)
            {
                InitializeKeyBinding(modInfo.Value);
            }
            
            // 초기화 플래그 설정 (다른 곳에서 사용할 수 있으므로)
            if (!_isInitialized)
            {
                _isInitialized = true;
            }
        }

        /// <summary>
        /// 설정 재로드 (씬 변경 후 등에 사용, _isInitialized 플래그 무시)
        /// NumericalStats 모드처럼 매번 설정을 로드
        /// </summary>
        public static void ReloadSettings()
        {
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] ========== 설정 로드 시작 ==========");
            UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] 시작 시간: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
#endif
            
            try
            {
                // NumericalStats 모드 패턴: SetXXX 메서드를 사용하여 설정 로드
                bool loadedValue = OptionsManager.Load("GunMaster_AutoStatAllocation", DEFAULT_VALUE);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] AutoStatAllocation 로드: {loadedValue} (기본값: {DEFAULT_VALUE})");
#endif
                SetAutoStatAllocation(loadedValue);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] AutoStatAllocation 설정 완료: {AutoStatAllocation}");
#endif
                
                // 1포인트 고정 모드 로드
                bool loadedOnePoint = OptionsManager.Load("GunMaster_OnePointPerInvestment", false);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] OnePointPerInvestment 로드: {loadedOnePoint} (기본값: false)");
#endif
                SetOnePointPerInvestment(loadedOnePoint);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] OnePointPerInvestment 설정 완료: {OnePointPerInvestment}");
#endif
                
                // 강화 배율 로드
                float loadedEnhancementMultiplier = OptionsManager.Load("GunMaster_EnhancementMultiplier", 1.0f);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] EnhancementMultiplier 로드: {loadedEnhancementMultiplier} (기본값: 1.0)");
#endif
                if (loadedEnhancementMultiplier > EnhancementMultiplierMax)
                {
                    loadedEnhancementMultiplier = EnhancementMultiplierMax;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] EnhancementMultiplier 조정: 상한({EnhancementMultiplierMax}배) 초과이므로 {EnhancementMultiplierMax}배로 변경");
#endif
                }
                SetEnhancementMultiplier(loadedEnhancementMultiplier);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] EnhancementMultiplier 설정 완료: {EnhancementMultiplier}");
#endif
                
                // 경험치 획득량 배율 로드
                float loadedExperienceMultiplier = OptionsManager.Load("GunMaster_ExperienceMultiplier", 1.0f);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] ExperienceMultiplier 로드: {loadedExperienceMultiplier} (기본값: 1.0)");
#endif
                if (loadedExperienceMultiplier > ExperienceMultiplierMax)
                {
                    loadedExperienceMultiplier = ExperienceMultiplierMax;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] ExperienceMultiplier 조정: 상한({ExperienceMultiplierMax}배) 초과이므로 {ExperienceMultiplierMax}배로 변경");
#endif
                }
                SetExperienceMultiplier(loadedExperienceMultiplier);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] ExperienceMultiplier 설정 완료: {ExperienceMultiplier}");
#endif
                
                // 아이콘 표시 모드 로드
                int loadedIconDisplayMode = OptionsManager.Load("GunMaster_IconDisplayMode", (int)ProficiencyIconDisplayMode.Front);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] IconDisplayMode 로드: {loadedIconDisplayMode} (기본값: {(int)ProficiencyIconDisplayMode.Front})");
#endif
                SetIconDisplayMode((ProficiencyIconDisplayMode)loadedIconDisplayMode);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] IconDisplayMode 설정 완료: {IconDisplayMode}");
#endif
                
                // 무기 레벨 제한 모드 로드
                int loadedLevelLimitMode = OptionsManager.Load("GunMaster_LevelLimitMode", (int)WeaponLevelLimitMode.Unlimited);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] LevelLimitMode 로드: {loadedLevelLimitMode} (기본값: {(int)WeaponLevelLimitMode.Unlimited})");
#endif
                SetLevelLimitMode((WeaponLevelLimitMode)loadedLevelLimitMode);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] LevelLimitMode 설정 완료: {LevelLimitMode}");
#endif
                
                // 상태창 단축키 로드
                int loadedStatWindowHotkey = OptionsManager.Load("GunMaster_StatWindowHotkey", (int)KeyCode.K);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] StatWindowHotkey 로드: {loadedStatWindowHotkey} (기본값: {(int)KeyCode.K})");
#endif
                SetStatWindowHotkey((KeyCode)loadedStatWindowHotkey);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] StatWindowHotkey 설정 완료: {StatWindowHotkey}");
#endif
                
                // K키 단축키 활성화 로드
                bool loadedEnableKKeyShortcut = OptionsManager.Load("GunMaster_EnableKKeyShortcut", true);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] EnableKKeyShortcut 로드: {loadedEnableKKeyShortcut} (기본값: true)");
#endif
                SetEnableKKeyShortcut(loadedEnableKKeyShortcut);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] EnableKKeyShortcut 설정 완료: {EnableKKeyShortcut}");
#endif
                
                // H키 단축키 활성화 로드
                bool loadedEnableHKeyShortcut = OptionsManager.Load("GunMaster_EnableHKeyShortcut", true);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] EnableHKeyShortcut 로드: {loadedEnableHKeyShortcut} (기본값: true)");
#endif
                SetEnableHKeyShortcut(loadedEnableHKeyShortcut);
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] EnableHKeyShortcut 설정 완료: {EnableHKeyShortcut}");
#endif
                
                // 위치 정보 로드 (NumericalStats 모드 방식)
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] [ProficiencySettings] 표시 위치 로드 시작");
#endif
                LoadDisplayPositions();
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] 표시 위치 로드 완료: {SettingsTabPosition}");
                
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] 완료 시간: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] ========== 설정 로드 완료 ==========");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] [ProficiencySettings] 설정 로드 오류: {ex.Message}\n{ex.StackTrace}");
                // 오류 발생 시 기본값 사용
                AutoStatAllocation = DEFAULT_VALUE;
                OnePointPerInvestment = false;
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] 오류 발생으로 기본값 사용: {AutoStatAllocation}, OnePointPerInvestment=false");
                UnityEngine.Debug.Log($"[GunMaster] [ProficiencySettings] ========== 설정 로드 실패 ==========");
#endif
            }
        }

        // 위치 관련 필드 (NumericalStats 모드 방식 - 정확히 동일한 패턴)
        private static Vector2 s_settingsTabPosition = new Vector2(0f, 0f);

        /// <summary>
        /// 설정 탭 위치 (NumericalStats 모드의 WaterDisplayPosition 패턴)
        /// </summary>
        public static Vector2 SettingsTabPosition
        {
            get => s_settingsTabPosition;
            set => SetVector2(ref s_settingsTabPosition, value, OnSettingsTabPositionChanged);
        }
        public static event Action<Vector2>? OnSettingsTabPositionChanged;

        /// <summary>
        /// Vector2 값 설정 헬퍼 (NumericalStats 모드와 정확히 동일)
        /// </summary>
        private static void SetVector2(ref Vector2 field, Vector2 value, Action<Vector2>? invoker)
        {
            if (field == value) return;
            field = value;
            invoker?.Invoke(value);
        }

        /// <summary>
        /// 설정 탭 위치 설정 (NumericalStats 모드의 SetWaterDisplayPosition 패턴과 정확히 동일)
        /// </summary>
        public static void SetSettingsTabPosition(Vector2 value)
        {
            SetVector2(ref s_settingsTabPosition, value, OnSettingsTabPositionChanged);
            // OptionsManager通常用于保存基本类型，这里将Vector2拆分为x和y
            OptionsManager.Save("GunMaster_SettingsTabPosX", value.x);
            OptionsManager.Save("GunMaster_SettingsTabPosY", value.y);
        }

        /// <summary>
        /// 표시 위치 로드 (NumericalStats 모드의 LoadDisplayPositions와 정확히 동일한 패턴)
        /// </summary>
        public static void LoadDisplayPositions()
        {
            // Debug.Log("[GunMaster] ProficiencySettings: 正在加载显示位置设置...");
            try
            {
                // 설정 탭 위치 로드 (NumericalStats 모드의 WaterDisplayPosition 패턴과 동일)
                float tabPosX = OptionsManager.Load("GunMaster_SettingsTabPosX", s_settingsTabPosition.x);
                float tabPosY = OptionsManager.Load("GunMaster_SettingsTabPosY", s_settingsTabPosition.y);
                SetSettingsTabPosition(new Vector2(tabPosX, tabPosY));
                // Debug.Log($"[GunMaster] ProficiencySettings: 设置选项卡位置加载完成: ({tabPosX}, {tabPosY})");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.LoadDisplayPositions 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 정리 (이벤트 구독 해제)
        /// </summary>
        public static void Clear()
        {
            OnAutoStatAllocationChanged = null;
            OnOnePointPerInvestmentChanged = null;
            OnEnhancementMultiplierChanged = null;
            OnExperienceMultiplierChanged = null;
            OnIconDisplayModeChanged = null;
            OnLevelLimitModeChanged = null;
            _isInitialized = false;
            s_settingsTabAdded = false; // 설정 탭 추가 플래그 초기화
        }

        /// <summary>
        /// 설정 탭 추가 플래그 리셋 (씬 변경 시 호출)
        /// </summary>
        public static void ResetSettingsTabFlag()
        {
            s_settingsTabAdded = false;
#if DEBUG
            UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 설정 탭 추가 플래그 리셋됨");
#endif
        }

        // OptionsPanel UI 관련 필드
        private static GameObject? s_tabButtonPrefab;
        private static GameObject? s_optionUIEntryObject;
        private static GameObject? s_optionUIDropDown;
        private static bool s_settingsTabAdded = false; // 중복 추가 방지
        
        // 백업 파일 선택 관련
        private static TMP_Dropdown? s_backupFileDropdown = null;
        private static List<(string FileName, DateTime BackupTime, long FileSize, bool IsMaintenance)> s_backupFileList = new List<(string, DateTime, long, bool)>();
        // 슬롯별 백업 파일 목록 캐싱 (슬롯 변경 시 올바른 목록을 표시하기 위해)
        private static Dictionary<int, List<(string FileName, DateTime BackupTime, long FileSize, bool IsMaintenance)>> s_backupFileListCache = new Dictionary<int, List<(string, DateTime, long, bool)>>();
        private static int? s_cachedSlot = null; // 현재 캐싱된 슬롯
        
        // 슬라이더 관련
        private static SliderUI? s_enhancementMultiplierSliderUI = null;
        private static SliderUI? s_experienceMultiplierSliderUI = null;

        private static Func<OptionsPanel_TabButton, GameObject>? GetTabButtonTabObjDelegate;
        private static Action<OptionsPanel_TabButton, GameObject>? SetTabButtonTabObjDelegate;

        /// <summary>
        /// 현재 씬이 base 기지인지 확인
        /// </summary>
        public static bool IsBaseScene()
        {
            try
            {
                // 씬 이름 Contains 매칭 금지: "Level_SnowMilitaryBase"(37번 실험 구역) 등이 오판된다.
                bool isBase = SceneHelper.IsBaseScene();
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.IsBaseScene: 씬 = '{SceneHelper.GetActiveSceneName()}', 결과 = {isBase}");
#endif
                return isBase;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.IsBaseScene 오류: {ex.Message}");
#endif
                return false;
            }
        }

        /// <summary>
        /// 현재 씬이 메인메뉴인지 확인
        /// </summary>
        public static bool IsMainMenuScene()
        {
            try
            {
                // "_Main" 부분 매칭 금지: 모든 전투맵 메인 씬이 "Level_XXX_Main" 이라
                // 서브 씬 이동 중 활성 씬이 메인 씬이 되면 설정 탭이 제거되는 버그가 있었다.
                bool isMainMenu = SceneHelper.IsMainMenuScene();
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.IsMainMenuScene: 씬 = '{SceneHelper.GetActiveSceneName()}', 결과 = {isMainMenu}");
#endif
                return isMainMenu;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.IsMainMenuScene 오류: {ex.Message}");
#endif
                return false;
            }
        }

        /// <summary>
        /// 현재 씬이 전투맵인지 확인 (Base도 메인메뉴도 아닌 경우)
        /// </summary>
        public static bool IsCombatScene()
        {
            return !IsBaseScene() && !IsMainMenuScene();
        }

        /// <summary>
        /// OptionsPanel에 설정 탭 추가
        /// 베이스 맵 또는 전투맵에서 호출 가능 (메인메뉴에서는 제거됨)
        /// </summary>
        public static void AddSettingsTab(OptionsPanel optionsPanel)
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings.AddSettingsTab 호출됨");
#endif
                
                // 메인메뉴에서는 탭 추가하지 않음
                if (IsMainMenuScene())
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 메인메뉴이므로 탭 추가하지 않음");
#endif
                    return;
                }
                
                // 이미 추가되었으면 중복 추가 방지 (하지만 Base 씬이므로 유지)
                if (s_settingsTabAdded)
                {
                    // 탭이 이미 있지만 비활성화되어 있을 수 있으므로 확인
                    if (optionsPanel != null)
                    {
                        var checkTabButtonsField = typeof(OptionsPanel).GetField("tabButtons", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (checkTabButtonsField != null)
                        {
                            var checkTabButtons = checkTabButtonsField.GetValue(optionsPanel) as List<OptionsPanel_TabButton>;
                            if (checkTabButtons != null)
                            {
                                var checkExistingTab = checkTabButtons.FirstOrDefault(btn => btn != null && btn.gameObject != null && btn.gameObject.name.Contains("GunMaster"));
                                if (checkExistingTab != null && !checkExistingTab.gameObject.activeSelf)
                                {
                                    checkExistingTab.gameObject.SetActive(true);
                                }
                                else if (checkExistingTab == null)
                                {
                                    // 탭이 없으면 플래그 리셋하고 다시 추가
                                    s_settingsTabAdded = false;
                                }
                            }
                        }
                    }
                    
                if (s_settingsTabAdded)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 설정 탭이 이미 추가되었습니다");
#endif
                    return;
                    }
                }

                if (optionsPanel == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: OptionsPanel이 null입니다");
                    return;
                }

                // tabButtons 필드 가져오기
                var tabButtonsField = typeof(OptionsPanel).GetField("tabButtons", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tabButtonsField == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: OptionsPanel.tabButtons 필드를 찾을 수 없습니다");
                    return;
                }

                var tabButtons = tabButtonsField.GetValue(optionsPanel) as List<OptionsPanel_TabButton>;
                if (tabButtons == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: tabButtons가 null입니다");
                    return;
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: tabButtons 개수 = {tabButtons.Count}");
#endif

                // 이미 GunMaster 탭이 있는지 확인
                var existingTab = tabButtons.FirstOrDefault(btn => btn != null && btn.gameObject != null && btn.gameObject.name.Contains("GunMaster"));
                if (existingTab != null)
                {
                    // 탭이 있지만 비활성화되어 있으면 다시 활성화
                    if (!existingTab.gameObject.activeSelf)
                    {
                        existingTab.gameObject.SetActive(true);
                    }
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: GunMaster 탭이 이미 존재합니다");
#endif
                    s_settingsTabAdded = true;
                    
                    // 탭이 이미 존재하더라도 설정을 새로고침 (슬롯 변경 후 올바른 목록 표시)
                    // RefreshSettingsInTab을 호출하면 내부에서 RefreshBackupFileList도 호출됨
                    var tabPanel = GetTabButtonTabObjDelegate?.Invoke(existingTab);
#if DEBUG
                    if (tabPanel != null)
                    {
                        UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 탭 패널 찾음, RefreshSettingsInTab 호출");
                    }
                    else
                    {
                        UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 탭 패널을 찾을 수 없음 (GetTabButtonTabObjDelegate가 null이거나 탭 패널이 없음)");
                    }
#endif
                    if (tabPanel != null)
                    {
                        // 탭이 이미 존재하므로 항목을 추가하지 않고 목록만 새로고침
                        // RefreshSettingsInTab에서 기존 항목을 찾아서 초기화
                        RefreshSettingsInTab(tabPanel);
                    }
                    else
                    {
                        // 탭 패널을 찾을 수 없으면 RefreshBackupFileList만 호출
                        RefreshBackupFileList();
                    }
                    return;
                }

                // 설정 탭 버튼 생성
                if (CreateMySettingsTabButton(tabButtons, out var resultButton))
                {
                    if (resultButton != null)
                    {
                        // 원본 탭 버튼의 부모를 찾아서 설정
                        if (tabButtons.Count > 0 && tabButtons[0] != null)
                        {
                            var originalParent = tabButtons[0].transform.parent;
                            if (originalParent != null)
                            {
                                resultButton.transform.SetParent(originalParent, false);
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 탭 버튼 부모 설정 완료 - {originalParent.name}");
#endif
                            }
                        }
                        
                        // onClicked 이벤트 초기화 (NumericalStats 패턴)
                        resultButton.onClicked += (button, data) =>
                        {
                            data.Use();
                            optionsPanel.SetSelection(button);
                        };
                        
                        // 탭 버튼의 타이틀 설정
                        var title = resultButton.GetComponentInChildren<TextMeshProUGUI>();
                        if (title != null)
                        {
                            title.text = L.UI.ModOptionTitle;
                        }
                        
                        // 탭 패널 가져오기 (NumericalStats 패턴)
                        var myTabPanel = GetTabButtonTabObjDelegate?.Invoke(resultButton);
                        if (myTabPanel != null)
                        {
                            // 탭 패널이 원본 탭 패널이 아닌지 확인 (안전장치)
                            // myTabPanel은 s_tabButtonPrefab에서 생성된 것이므로 원본과는 독립적이어야 함
                            // 하지만 혹시 모를 상황을 대비해 이름 확인
                            bool isGunMasterTabPanel = myTabPanel.name == "GunMaster_TabPanel" || myTabPanel.name.Contains("GunMaster");
                            
                            if (!isGunMasterTabPanel)
                            {
                                // 이름이 GunMaster가 아니면 원본 탭 패널일 수 있으므로 이름 변경
                                myTabPanel.name = "GunMaster_TabPanel";
#if DEBUG
                                UnityEngine.Debug.LogWarning($"[GunMaster] ProficiencySettings: 탭 패널 이름이 예상과 다름. 이름 변경: {myTabPanel.name} -> GunMaster_TabPanel");
#endif
                            }
                            
                            // 탭 패널을 ScrollView/Viewport/Content의 자식으로 설정 (NumericalStats 패턴)
                            var contentArea = resultButton.transform.parent?.parent?.Find("ScrollView/Viewport/Content");
                            if (contentArea != null)
                            {
                                myTabPanel.transform.SetParent(contentArea, false);
                                myTabPanel.transform.localScale = Vector3.one;
                                
                                // 탭 패널이 Content에 제대로 설정되었는지 확인
                                if (myTabPanel.transform.parent != contentArea)
                                {
#if DEBUG
                                    UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings: 탭 패널 부모 설정 실패 - 예상: {contentArea.name}, 실제: {myTabPanel.transform.parent?.name}");
#endif
                                    return;
                                }
                                
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 탭 패널을 Content에 설정 완료 - {contentArea.name}, 탭 패널 이름: {myTabPanel.name}, 부모: {myTabPanel.transform.parent?.name}");
#endif
                                
                                // 탭 패널의 기존 자식들(기본 옵션) 모두 제거
                                // 중요: myTabPanel은 프리팹에서 생성된 것이므로 원본에는 영향 없음
                                // 프리팹 초기화 시 이미 자식들이 제거되었지만, 혹시 모를 상황을 대비해 다시 확인
                                // 추가 안전장치: 이름이 GunMaster인지 다시 확인
                                // 더 안전하게: myTabPanel이 원본 탭 패널이 아닌지 확인 (부모 체크)
                                bool isValidGunMasterTabPanel = (myTabPanel.name == "GunMaster_TabPanel" || myTabPanel.name.Contains("GunMaster")) &&
                                                                (myTabPanel.transform.parent == contentArea);
                                
                                if (!isValidGunMasterTabPanel)
                                {
#if DEBUG
                                    UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings: 위험! 예상치 못한 탭 패널 이름 또는 부모 - {myTabPanel.name}, 부모: {myTabPanel.transform.parent?.name}, 자식 제거 스킵 (기본 설정 탭 보호)");
#endif
                                    // 이름이 GunMaster가 아니거나 부모가 Content가 아니면 원본 탭 패널일 수 있으므로 설정 항목 추가하지 않음
                                    // 기본 설정 탭을 보호하기 위해 여기서 종료
                                    return;
                                }
                                
                                // GunMaster 탭 패널이므로 안전하게 자식 제거
                                // 프리팹 초기화 시 이미 제거되었지만, 혹시 모를 상황을 대비해 다시 확인
                                int childCount = myTabPanel.transform.childCount;
                                if (childCount > 0)
                                {
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 탭 패널 자식 제거 시작 - 자식 개수: {childCount}, 탭 패널 이름: {myTabPanel.name}");
#endif
                                    // 자식들을 리스트로 먼저 수집하여 안전하게 제거
                                    var childrenToRemove = new List<Transform>();
                                    for (int i = 0; i < myTabPanel.transform.childCount; i++)
                                    {
                                        var child = myTabPanel.transform.GetChild(i);
                                        if (child != null)
                                        {
                                            childrenToRemove.Add(child);
                                        }
                                    }
                                    
                                    // 수집된 자식들 제거
                                    foreach (var child in childrenToRemove)
                                    {
                                        if (child != null && child.gameObject != null)
                                        {
#if DEBUG
                                            if (!child.name.Contains("GunMaster"))
                                            {
                                                UnityEngine.Debug.LogWarning($"[GunMaster] ProficiencySettings: 예상치 못한 자식 발견 - {child.name}, 제거 진행");
                                            }
#endif
                                            UnityEngine.Object.DestroyImmediate(child.gameObject);
                                        }
                                    }
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 탭 패널의 기존 자식들 제거 완료 - 제거된 자식 개수: {childrenToRemove.Count}");
#endif
                                }
                                
                                // 다른 모드 탭 패널 비활성화 로직 제거 (충돌 방지)
                                // OptionsPanel이 자체적으로 탭 관리하므로 여기서 간섭하지 않음
                                
                                // GunMaster 탭 패널 활성화 (설정이 보이도록)
                                if (!myTabPanel.activeSelf)
                                {
                                    myTabPanel.SetActive(true);
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: GunMaster 탭 패널 활성화 완료 - {myTabPanel.name}");
#endif
                                }
                                
                                // 다른 모드 탭 패널 비활성화 로직 제거 (충돌 방지)
                                // OptionsPanel이 자체적으로 탭 관리하므로 여기서 간섭하지 않음
                                
                                // 설정 항목 추가 (탭 패널의 자식으로)
                                // 탭 패널이 Content에 제대로 설정되고 활성화된 후에만 추가
                                AddSettingsToTab(myTabPanel, optionsPanel);
                                
                                // 탭이 추가된 후 백업 파일 목록 새로고침 (최신 슬롯 정보 반영)
                                RefreshBackupFileList();
                            }
                            else
                            {
                                UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: ScrollView/Viewport/Content를 찾을 수 없습니다");
                            }
                        }
                        else
                        {
                            UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: 탭 패널을 찾을 수 없습니다");
                        }
                        
                        tabButtons.Add(resultButton);
                        s_settingsTabAdded = true;
                        
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 설정 탭 버튼이 tabButtons에 추가됨");
#endif
                        
                        // GunMaster 탭 버튼 강제 선택 제거 (다른 모드와의 충돌 방지)
                        // 사용자가 직접 탭을 선택하도록 하거나, OptionsPanel이 자체적으로 관리하도록 함
                        // 다른 모드의 설정이 초기화되는 것을 방지하기 위해 SetSelection 호출 제거
                        
                        // OptionsPanel.Setup 재호출 제거 (무한 루프 방지 및 Postfix에서 처리)

#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 설정 탭 추가 완료");
#endif
                    }
                }
                else
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: 설정 탭 버튼 생성 실패");
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.AddSettingsTab 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// OptionsPanel에서 설정 탭 제거 (메인메뉴 진입 시 호출)
        /// </summary>
        public static void RemoveSettingsTab(OptionsPanel optionsPanel)
        {
            try
            {
#if DEBUG
                string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.RemoveSettingsTab 호출됨 - 현재 씬: {sceneName}");
#endif
                
                if (optionsPanel == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings.RemoveSettingsTab: OptionsPanel이 null입니다");
#endif
                    return;
                }

                // tabButtons 필드 가져오기
                var tabButtonsField = typeof(OptionsPanel).GetField("tabButtons", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tabButtonsField == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings.RemoveSettingsTab: tabButtons 필드를 찾을 수 없습니다");
#endif
                    return;
                }

                var tabButtons = tabButtonsField.GetValue(optionsPanel) as List<OptionsPanel_TabButton>;
                if (tabButtons == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings.RemoveSettingsTab: tabButtons가 null입니다");
#endif
                    return;
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.RemoveSettingsTab: tabButtons 개수 = {tabButtons.Count}");
                // 모든 탭 버튼 이름 출력
                foreach (var btn in tabButtons)
                {
                    if (btn != null && btn.gameObject != null)
                    {
                        UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.RemoveSettingsTab: 탭 버튼 발견 - {btn.gameObject.name}");
                    }
                }
#endif

                // GunMaster 탭 버튼 찾기 (정확한 이름으로만 찾기 - 기본 설정 탭과 혼동 방지)
                OptionsPanel_TabButton? gunMasterTabButton = null;
                
                // 방법 1: 정확한 이름으로 찾기 (가장 안전한 방법)
                gunMasterTabButton = tabButtons.FirstOrDefault(btn => 
                    btn != null && 
                    btn.gameObject != null && 
                    (btn.gameObject.name == "GunMaster_Settings_TabButton" || 
                     btn.gameObject.name.Contains("GunMaster_Settings")));
                
#if DEBUG
                if (gunMasterTabButton != null)
                {
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.RemoveSettingsTab: 방법 1로 탭 버튼 찾음 - {gunMasterTabButton.gameObject.name}");
                }
#endif
                
                // 방법 2: 탭 패널 이름으로 찾기 (더 정확함)
                if (gunMasterTabButton == null && GetTabButtonTabObjDelegate != null)
                {
                    foreach (var btn in tabButtons)
                    {
                        if (btn == null || btn.gameObject == null) continue;
                        
                        var tabPanel = GetTabButtonTabObjDelegate(btn);
                        if (tabPanel != null && 
                            (tabPanel.name == "GunMaster_TabPanel" || 
                             tabPanel.name.Contains("GunMaster_TabPanel")))
                        {
                            gunMasterTabButton = btn;
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.RemoveSettingsTab: 방법 2로 탭 버튼 찾음 - {btn.gameObject.name}, 탭 패널: {tabPanel.name}");
#endif
                            break;
                        }
                    }
                }

                if (gunMasterTabButton != null)
                {
                    // 탭 패널도 제거
                    var tabPanel = GetTabButtonTabObjDelegate?.Invoke(gunMasterTabButton);
                    if (tabPanel != null)
                    {
                        UnityEngine.Object.Destroy(tabPanel);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.RemoveSettingsTab: 탭 패널 제거 완료 - {tabPanel.name}");
#endif
                    }
                    
                    // 탭 버튼 비활성화
                    gunMasterTabButton.gameObject.SetActive(false);
                    
                    // tabButtons 리스트에서 제거
                    bool removed = tabButtons.Remove(gunMasterTabButton);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings.RemoveSettingsTab: tabButtons에서 제거 결과 = {removed}");
#endif
                    
                    // 탭 버튼 파괴
                    UnityEngine.Object.Destroy(gunMasterTabButton.gameObject);
                    
                    // 플래그 리셋
                    s_settingsTabAdded = false;
                    
                    // 탭 제거 후 첫 번째 탭 강제 선택 제거 (다른 모드와의 충돌 방지)
                    // OptionsPanel이 자체적으로 탭 선택을 관리하므로 여기서 간섭하지 않음
                    // 다른 모드의 설정이 초기화되는 것을 방지
                    
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencySettings.RemoveSettingsTab: 설정 탭 제거 완료");
#endif
                }
                else
                {
                    // 탭을 찾지 못했지만 플래그는 리셋
                    s_settingsTabAdded = false;
                    
                    // 탭을 찾지 못한 경우에도 강제 선택 제거 (다른 모드와의 충돌 방지)
                    
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencySettings.RemoveSettingsTab: 설정 탭을 찾을 수 없지만 플래그 리셋");
#endif
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.RemoveSettingsTab 오류: {ex.Message}\n{ex.StackTrace}");
                // 에러가 발생해도 플래그는 리셋
                s_settingsTabAdded = false;
            }
        }

        /// <summary>
        /// 설정 탭 버튼 생성
        /// </summary>
        private static bool CreateMySettingsTabButton(List<OptionsPanel_TabButton> originalTabButtons, out OptionsPanel_TabButton resultButton)
        {
            resultButton = null;
            try
            {
                if (s_tabButtonPrefab == null)
                {
                    InitializePrefabs(originalTabButtons);
                    if (s_tabButtonPrefab == null)
                    {
                        UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: TabButton prefab이 null입니다");
                        return false;
                    }
                }

                // 프리팹에서 완전히 독립적인 인스턴스 생성
                var newButtonObject = UnityEngine.Object.Instantiate(s_tabButtonPrefab);
                newButtonObject.name = "GunMaster_Settings_TabButton";
                newButtonObject.SetActive(true);
                resultButton = newButtonObject.GetComponent<OptionsPanel_TabButton>();
                
                // 탭 패널이 올바르게 복사되었는지 확인
                if (resultButton != null && GetTabButtonTabObjDelegate != null)
                {
                    var tabPanel = GetTabButtonTabObjDelegate(resultButton);
                    if (tabPanel != null)
                    {
                        // 탭 패널의 이름이 GunMaster가 아니면 변경 (원본과 혼동 방지)
                        if (!tabPanel.name.Contains("GunMaster"))
                        {
                            tabPanel.name = "GunMaster_TabPanel";
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 탭 패널 이름 변경 - {tabPanel.name}");
#endif
                        }
                    }
                }
                
                return resultButton != null;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.CreateMySettingsTabButton 오류: {ex}");
                return false;
            }
        }

        /// <summary>
        /// 프리팹 초기화
        /// </summary>
        private static void InitializePrefabs(List<OptionsPanel_TabButton> originalTabButtons)
        {
            try
            {
                GetTabButtonTabObjDelegate ??= ReflectionHelper.CreateFieldGetter<OptionsPanel_TabButton, GameObject>("tab");
                SetTabButtonTabObjDelegate ??= ReflectionHelper.CreateFieldSetter<OptionsPanel_TabButton, GameObject>("tab");

                if (originalTabButtons == null || originalTabButtons.Count == 0)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: 원본 탭 버튼 리스트가 비어있습니다");
                    return;
                }

                // 첫 번째 탭 버튼을 템플릿으로 사용
                var originalTabButtonComp = originalTabButtons.FirstOrDefault();
                if (originalTabButtonComp == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: 템플릿 탭 버튼을 찾을 수 없습니다");
                    return;
                }

                var originalTabButtonObject = originalTabButtonComp.gameObject;

                // 1. 탭 버튼 프리팹 생성
                s_tabButtonPrefab = UnityEngine.Object.Instantiate(originalTabButtonObject, null, false);
                s_tabButtonPrefab.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(s_tabButtonPrefab);
                s_tabButtonPrefab.name = "GunMaster_TabButton_Prefab";

                // 텍스트 초기화
                if (s_tabButtonPrefab.TryGetComponent<TextMeshProUGUI>(out var text))
                {
                    text.text = string.Empty;
                }

                var labelObject = s_tabButtonPrefab.transform.Find("Label")?.gameObject;
                if (labelObject != null && labelObject.TryGetComponent(out TextLocalizor t))
                {
                    t.Key = "GunMaster_ModOptionTitle";
                }

                // 2. 탭 패널 가져오기
                var originalTabPanel = GetTabButtonTabObjDelegate?.Invoke(originalTabButtonComp);
                if (originalTabPanel == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: 원본 탭 패널을 찾을 수 없습니다");
                    UnityEngine.Object.Destroy(s_tabButtonPrefab);
                    s_tabButtonPrefab = null;
                    return;
                }

                // 탭 패널 복사
                var myTabPanelObject = UnityEngine.Object.Instantiate(originalTabPanel, s_tabButtonPrefab.transform, true);
                myTabPanelObject.name = "GunMaster_TabPanel";
                
                // 복사된 탭 패널의 자식들 즉시 제거 (원본 탭 패널과 완전히 분리)
                // 이렇게 하면 원본 탭 패널의 자식들이 복사본에 남아있지 않음
                while (myTabPanelObject.transform.childCount > 0)
                {
                    var child = myTabPanelObject.transform.GetChild(0);
                    if (child != null)
                    {
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                    }
                    else
                    {
                        break;
                    }
                }
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 프리팹 탭 패널의 자식들 제거 완료 (원본과 완전히 분리)");
#endif

                // 탭 버튼의 tab 필드 설정
                var thisTabButton = s_tabButtonPrefab.GetComponent<OptionsPanel_TabButton>();
                SetTabButtonTabObjDelegate?.Invoke(thisTabButton, myTabPanelObject);

                // 3. 옵션 UI 엔트리 프리팹 생성 (NumericalStats 패턴: 원본 탭 패널의 첫 번째 자식을 직접 복사)
                // 중요: 원본 탭 패널(originalTabPanel)에서 직접 복사하여 기본 설정 탭과 완전히 분리
                var originalFirstChild = originalTabPanel.transform.GetChild(0)?.gameObject;
                if (originalFirstChild != null)
                {
                    // 원본 탭 패널의 첫 번째 자식을 직접 복사 (기본 설정 탭과 완전히 분리된 독립적인 프리팹 생성)
                    // Instantiate의 세 번째 파라미터 worldPositionStays를 true로 설정하여 완전한 복사본 생성
                    s_optionUIEntryObject = UnityEngine.Object.Instantiate(originalFirstChild, null, true);
                    UnityEngine.Object.DontDestroyOnLoad(s_optionUIEntryObject);
                    s_optionUIEntryObject.SetActive(false);
                    s_optionUIEntryObject.name = "GunMaster_OptionEntry_Prefab";
                    
                    // 프리팹의 부모를 null로 설정하여 기본 설정 탭과 완전히 분리
                    s_optionUIEntryObject.transform.SetParent(null, false);
                    
                    // 프리팹은 독립적인 복사본이므로 원본 기본 설정 탭에는 영향 없음

                    // 슬라이더 UI 엔트리는 프리팹으로 저장하지 않고, 필요할 때 게임 시스템에서 직접 찾아서 사용

                    // OptionsUIEntry_Dropdown 처리
                    if (s_optionUIEntryObject.TryGetComponent<OptionsUIEntry_Dropdown>(out var myDropdownComp))
                    {
                        var getObjectDelegate = ReflectionHelper.CreateFieldGetter<OptionsUIEntry_Dropdown, TMP_Dropdown>("dropdown");
                        if (getObjectDelegate != null)
                        {
                            var thisTMPDropdown = getObjectDelegate(myDropdownComp);
                            if (thisTMPDropdown != null)
                            {
                                s_optionUIDropDown = UnityEngine.Object.Instantiate(thisTMPDropdown.gameObject, null, true);
                                s_optionUIDropDown.SetActive(false);
                                s_optionUIDropDown.name = "GunMaster_OptionEntry_Dropdown";
                                
                                var img = s_optionUIDropDown.transform.Find("Image");
                                if (img != null)
                                {
                                    img.gameObject.SetActive(false);
                                }

                                UnityEngine.Object.DontDestroyOnLoad(s_optionUIDropDown);
                                thisTMPDropdown.options.Clear();
                            }
                        }
                    }

                    // 텍스트 초기화
                    if (s_optionUIEntryObject.TryGetComponent<TextMeshProUGUI>(out var textMeshProUGUI))
                    {
                        textMeshProUGUI.text = string.Empty;
                    }

                    // LanguageOptionsProvider 제거
                    if (s_optionUIEntryObject.TryGetComponent<LanguageOptionsProvider>(out var compLanguageOptionsProvider))
                    {
                        UnityEngine.Object.DestroyImmediate(compLanguageOptionsProvider);
                    }
                }

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 프리팹 초기화 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.InitializePrefabs 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 재귀적으로 자식 Transform 찾기
        /// </summary>
        private static Transform? FindChildRecursive(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name)
                {
                    return child;
                }
                var found = FindChildRecursive(child, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        /// <summary>
        /// 배율 슬라이더 생성 및 설정 (entryInstance 내부 구조 활용)
        /// </summary>
        private static void CreateMultiplierSlider(GameObject entryInstance, float currentValue, float minValue, float maxValue,
            UnityEngine.Events.UnityAction<float> onValueChanged, ref SliderUI? sliderUIRef, ref TextMeshProUGUI? valueTextRef)
        {
            try
            {
                if (!entryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var dropdownComp))
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: OptionsUIEntry_Dropdown 컴포넌트를 찾을 수 없습니다");
                    return;
                }

                // entryInstance의 label 가져오기 (기존 레이아웃 유지)
                TextMeshProUGUI? label = null;
                string labelText = "";
                var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (labelField != null)
                {
                    label = labelField.GetValue(dropdownComp) as TextMeshProUGUI;
                    if (label != null)
                    {
                        labelText = label.text;
                    }
                }

                // dropdown 가져오기 및 위치 정보 복사
                TMP_Dropdown? dropdown = null;
                RectTransform? dropdownRect = null;
                var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (dropdownField != null)
                {
                    dropdown = dropdownField.GetValue(dropdownComp) as TMP_Dropdown;
                    if (dropdown != null)
                    {
                        dropdownRect = dropdown.GetComponent<RectTransform>();
                        // dropdown 숨기기
                        dropdown.gameObject.SetActive(false);
                    }
                }

                // entryInstance를 슬라이더 컨테이너로 사용
                var sliderContainer = entryInstance;

                // entryInstance의 레이아웃 컴포넌트 확인 및 유지
                // LayoutElement, ContentSizeFitter 등이 있으면 그대로 유지됨 (entryInstance를 그대로 사용하므로)

                // Slider 생성 (dropdown 위치에 배치)
                var sliderGameObject = new GameObject("Slider");
                sliderGameObject.transform.SetParent(sliderContainer.transform, false);
                sliderGameObject.transform.SetSiblingIndex(dropdown != null ? dropdown.transform.GetSiblingIndex() : sliderContainer.transform.childCount);
                var sliderRect = sliderGameObject.AddComponent<RectTransform>();
                
                // dropdown의 RectTransform 정보 복사
                if (dropdownRect != null)
                {
                    sliderRect.anchorMin = dropdownRect.anchorMin;
                    sliderRect.anchorMax = dropdownRect.anchorMax;
                    sliderRect.pivot = dropdownRect.pivot;
                    sliderRect.anchoredPosition = dropdownRect.anchoredPosition;
                    sliderRect.sizeDelta = dropdownRect.sizeDelta;
                    
                    // dropdown의 LayoutElement가 있으면 슬라이더에도 복사
                    if (dropdown.TryGetComponent<LayoutElement>(out var dropdownLayoutElement))
                    {
                        var sliderLayoutElement = sliderGameObject.AddComponent<LayoutElement>();
                        sliderLayoutElement.preferredWidth = dropdownLayoutElement.preferredWidth;
                        sliderLayoutElement.preferredHeight = dropdownLayoutElement.preferredHeight;
                        sliderLayoutElement.flexibleWidth = dropdownLayoutElement.flexibleWidth;
                        sliderLayoutElement.flexibleHeight = dropdownLayoutElement.flexibleHeight;
                        sliderLayoutElement.minWidth = dropdownLayoutElement.minWidth;
                        sliderLayoutElement.minHeight = dropdownLayoutElement.minHeight;
                        sliderLayoutElement.ignoreLayout = dropdownLayoutElement.ignoreLayout;
                    }
                }
                else
                {
                    // 기본 레이아웃 (dropdown이 없는 경우)
                    sliderRect.anchorMin = new Vector2(0, 0.5f);
                    sliderRect.anchorMax = new Vector2(1, 0.5f);
                    sliderRect.pivot = new Vector2(0.5f, 0.5f);
                    sliderRect.anchoredPosition = Vector2.zero;
                    sliderRect.sizeDelta = new Vector2(-100, 20);
                }

                var slider = sliderGameObject.AddComponent<Slider>();
                slider.minValue = minValue;
                slider.maxValue = maxValue;
                slider.wholeNumbers = false;

                // Slider 배경 및 핸들 생성 (기본 Unity UI 구조)
                var background = new GameObject("Background");
                background.transform.SetParent(sliderGameObject.transform, false);
                var bgRect = background.AddComponent<RectTransform>();
                bgRect.anchorMin = new Vector2(0, 0.25f);
                bgRect.anchorMax = new Vector2(1, 0.75f);
                bgRect.sizeDelta = Vector2.zero;
                var bgImage = background.AddComponent<UnityEngine.UI.Image>();
                bgImage.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
                slider.targetGraphic = bgImage;

                var fillArea = new GameObject("Fill Area");
                fillArea.transform.SetParent(sliderGameObject.transform, false);
                var fillAreaRect = fillArea.AddComponent<RectTransform>();
                fillAreaRect.anchorMin = new Vector2(0, 0.25f);
                fillAreaRect.anchorMax = new Vector2(1, 0.75f);
                fillAreaRect.sizeDelta = Vector2.zero;

                var fill = new GameObject("Fill");
                fill.transform.SetParent(fillArea.transform, false);
                var fillRect = fill.AddComponent<RectTransform>();
                fillRect.sizeDelta = Vector2.zero;
                var fillImage = fill.AddComponent<UnityEngine.UI.Image>();
                fillImage.color = new Color(0.3f, 0.8f, 1f, 1f);
                slider.fillRect = fillRect;

                var handleArea = new GameObject("Handle Slide Area");
                handleArea.transform.SetParent(sliderGameObject.transform, false);
                var handleAreaRect = handleArea.AddComponent<RectTransform>();
                handleAreaRect.sizeDelta = Vector2.zero;
                handleAreaRect.anchorMin = Vector2.zero;
                handleAreaRect.anchorMax = Vector2.one;

                var handle = new GameObject("Handle");
                handle.transform.SetParent(handleArea.transform, false);
                var handleRect = handle.AddComponent<RectTransform>();
                handleRect.sizeDelta = new Vector2(20, 20);
                var handleImage = handle.AddComponent<UnityEngine.UI.Image>();
                handleImage.color = Color.white;
                slider.handleRect = handleRect;

                // ValueField 생성 (dropdown 오른쪽에 배치)
                var valueFieldGameObject = new GameObject("ValueField");
                valueFieldGameObject.transform.SetParent(sliderContainer.transform, false);
                
                // dropdown이 있으면 dropdown 다음에 배치, 없으면 마지막에 배치
                if (dropdown != null)
                {
                    valueFieldGameObject.transform.SetSiblingIndex(dropdown.transform.GetSiblingIndex() + 1);
                }
                else
                {
                    valueFieldGameObject.transform.SetAsLastSibling();
                }
                
                var valueFieldRect = valueFieldGameObject.AddComponent<RectTransform>();
                
                // dropdown이 있으면 그 오른쪽에, 없으면 기본 위치에
                if (dropdownRect != null)
                {
                    valueFieldRect.anchorMin = new Vector2(1, 0.5f);
                    valueFieldRect.anchorMax = new Vector2(1, 0.5f);
                    valueFieldRect.pivot = new Vector2(0, 0.5f);
                    // dropdown의 오른쪽 끝 위치 계산 (pivot 기준으로 조정)
                    float dropdownRight = dropdownRect.anchoredPosition.x + (dropdownRect.sizeDelta.x * 0.5f);
                    valueFieldRect.anchoredPosition = new Vector2(dropdownRight + 10, 0);
                    valueFieldRect.sizeDelta = new Vector2(60, dropdownRect.sizeDelta.y);
                }
                else
                {
                    valueFieldRect.anchorMin = new Vector2(1, 0.5f);
                    valueFieldRect.anchorMax = new Vector2(1, 0.5f);
                    valueFieldRect.pivot = new Vector2(1, 0.5f);
                    valueFieldRect.anchoredPosition = new Vector2(-10, 0);
                    valueFieldRect.sizeDelta = new Vector2(60, 30);
                }

                var valueField = valueFieldGameObject.AddComponent<TMP_InputField>();
                valueField.interactable = false; // 직접 입력 방지

                // ValueField 텍스트 영역
                var textArea = new GameObject("Text Area");
                textArea.transform.SetParent(valueFieldGameObject.transform, false);
                var textAreaRect = textArea.AddComponent<RectTransform>();
                textAreaRect.sizeDelta = Vector2.zero;
                textAreaRect.anchorMin = Vector2.zero;
                textAreaRect.anchorMax = Vector2.one;
                valueField.textViewport = textAreaRect;

                var text = new GameObject("Text");
                text.transform.SetParent(textArea.transform, false);
                var textRect = text.AddComponent<RectTransform>();
                textRect.sizeDelta = Vector2.zero;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                var textComponent = text.AddComponent<TextMeshProUGUI>();
                textComponent.text = $"{currentValue:F1}x";
                textComponent.fontSize = 14;
                textComponent.alignment = TextAlignmentOptions.MidlineRight;
                valueField.textComponent = textComponent;
                valueTextRef = textComponent;

                // SliderUI 컴포넌트 추가 및 초기화
                if (label == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: label을 찾을 수 없습니다");
                    return;
                }

                var sliderUI = sliderContainer.AddComponent<SliderUI>();
                sliderUI.Init(label, slider, valueField, labelText, currentValue, minValue, maxValue, 1);

                // 값 변경 이벤트 연결
                sliderUI.onValueChange += (value) =>
                {
                    onValueChanged?.Invoke(value);
                };

                sliderUIRef = sliderUI;

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 슬라이더 생성 완료 (기존 레이아웃 유지) - 값: {currentValue}, 범위: {minValue}~{maxValue}");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.CreateMultiplierSlider 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 옵션 UI 엔트리 인스턴스 가져오기 (NumericalStats 모드 패턴)
        /// 중요: 프리팹에서 완전히 독립적인 인스턴스를 생성하여 기본 설정 탭과 완전히 분리
        /// </summary>
        public static GameObject GetOptionUIEntryInstance()
        {
            if (s_optionUIEntryObject == null)
            {
                UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: OptionUIEntry prefab is null.");
                return null;
            }

            // 프리팹에서 완전히 독립적인 인스턴스 생성 (기본 설정 탭과 완전히 분리)
            var instance = UnityEngine.Object.Instantiate(s_optionUIEntryObject);
            instance.SetActive(true);
            
            // 인스턴스의 이름을 변경하여 기본 설정 탭 항목과 혼동 방지
            instance.name = $"GunMaster_EntryInstance_{System.Guid.NewGuid().ToString("N").Substring(0, 8)}";
            
            // 인스턴스가 기본 설정 탭의 항목과 혼동되지 않도록 부모를 null로 설정 (나중에 SetParent로 설정됨)
            instance.transform.SetParent(null, false);
            
            return instance;
        }
        
        /// <summary>
        /// 강화 배율 인덱스 가져오기
        /// </summary>
        private static int GetEnhancementMultiplierIndex(float multiplier)
        {
            if (Mathf.Approximately(multiplier, 1.0f)) return 0;
            if (Mathf.Approximately(multiplier, 1.5f)) return 1;
            if (Mathf.Approximately(multiplier, 2.0f)) return 2;
            if (Mathf.Approximately(multiplier, 2.5f)) return 3;
            if (Mathf.Approximately(multiplier, 3.0f)) return 4;
            if (Mathf.Approximately(multiplier, EnhancementMultiplierMax)) return 5;
            return 0; // 기본값
        }
        
        /// <summary>
        /// 강화 배율 인덱스에서 값 가져오기
        /// </summary>
        private static float GetEnhancementMultiplierFromIndex(int index)
        {
            switch (index)
            {
                case 0: return 1.0f;
                case 1: return 1.5f;
                case 2: return 2.0f;
                case 3: return 2.5f;
                case 4: return 3.0f;
                case 5: return EnhancementMultiplierMax;
                default: return 1.0f;
            }
        }
        
        /// <summary>
        /// 경험치 획득량 배율 인덱스 가져오기
        /// </summary>
        private static int GetExperienceMultiplierIndex(float multiplier)
        {
            if (Mathf.Approximately(multiplier, 1.0f)) return 0;
            if (Mathf.Approximately(multiplier, 1.5f)) return 1;
            if (Mathf.Approximately(multiplier, 2.0f)) return 2;
            if (Mathf.Approximately(multiplier, 3.0f)) return 3;
            if (Mathf.Approximately(multiplier, ExperienceMultiplierMax)) return 4;
            return 0; // 기본값
        }
        
        /// <summary>
        /// 경험치 획득량 배율 인덱스에서 값 가져오기
        /// </summary>
        private static float GetExperienceMultiplierFromIndex(int index)
        {
            switch (index)
            {
                case 0: return 1.0f;
                case 1: return 1.5f;
                case 2: return 2.0f;
                case 3: return 3.0f;
                case 4: return ExperienceMultiplierMax;
                default: return 1.0f;
            }
        }

        /// <summary>
        /// UI 갱신 (언어 변경 시 호출, 베이스 맵 또는 전투맵에서 호출 가능)
        /// </summary>
        public static void RefreshUI(OptionsPanel optionsPanel)
        {
            try
            {
                // 메인메뉴에서는 UI 갱신하지 않음
                if (IsMainMenuScene())
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 메인메뉴이므로 UI 갱신하지 않음");
#endif
                    return;
                }
                
                if (optionsPanel == null)
                {
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings: RefreshUI - OptionsPanel이 null입니다");
                    return;
                }

                // 탭 버튼 찾기
                var tabButtonsField = typeof(OptionsPanel).GetField("tabButtons", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tabButtonsField == null)
                {
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings: RefreshUI - tabButtons 필드를 찾을 수 없습니다");
                    return;
                }

                var tabButtons = tabButtonsField.GetValue(optionsPanel) as List<OptionsPanel_TabButton>;
                if (tabButtons == null)
                {
                    return;
                }

                // GunMaster 탭 버튼 찾기
                var gunMasterTabButton = tabButtons.FirstOrDefault(btn => btn != null && btn.gameObject != null && btn.gameObject.name.Contains("GunMaster"));
                if (gunMasterTabButton == null)
                {
                    return;
                }

                // 탭 버튼 타이틀 갱신
                var title = gunMasterTabButton.GetComponentInChildren<TextMeshProUGUI>();
                if (title != null)
                {
                    title.text = L.UI.ModOptionTitle;
                }

                // TextLocalizor도 갱신
                var labelObject = gunMasterTabButton.transform.Find("Label")?.gameObject;
                if (labelObject != null && labelObject.TryGetComponent(out TextLocalizor textLocalizor))
                {
                    textLocalizor.Key = "GunMaster_ModOptionTitle";
                }

                // 탭 패널 가져오기
                var myTabPanel = GetTabButtonTabObjDelegate?.Invoke(gunMasterTabButton);
                if (myTabPanel != null)
                {
                    // 설정 항목 UI 갱신
                    RefreshSettingsInTab(myTabPanel);
                }

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: UI 갱신 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.RefreshUI 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 탭 패널 내의 설정 항목 UI 갱신
        /// </summary>
        private static void RefreshSettingsInTab(GameObject tabPanel)
        {
            try
            {
                if (tabPanel == null)
                {
                    return;
                }

                // GunMaster_AutoStatAllocation_Entry 찾기
                var entryTransform = tabPanel.transform.Find("GunMaster_AutoStatAllocation_Entry");
                if (entryTransform == null)
                {
                    // 자식 중에서 찾기
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_AutoStatAllocation_Entry")
                        {
                            entryTransform = child;
                            break;
                        }
                    }
                }

                if (entryTransform != null)
                {
                    var entryInstance = entryTransform.gameObject;
                    if (entryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var dropdownComp))
                    {
                        // 라벨 갱신
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(dropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_AutoStatAllocation;
                            }
                        }

                        // 드롭다운 옵션 갱신
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(dropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                // 현재 값 저장
                                int currentValue = dropdown.value;
                                
                                // 옵션 갱신
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                
                                // 값 복원 (범위 체크)
                                if (currentValue >= 0 && currentValue < dropdown.options.Count)
                                {
                                    dropdown.value = currentValue;
                                }
                                else
                                {
                                    dropdown.value = AutoStatAllocation ? 1 : 0;
                                }
                            }
                        }
                    }
                }

                // GunMaster_OnePointPerInvestment_Entry 갱신
                var onePointEntryTransform = tabPanel.transform.Find("GunMaster_OnePointPerInvestment_Entry");
                if (onePointEntryTransform == null)
                {
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_OnePointPerInvestment_Entry")
                        {
                            onePointEntryTransform = child;
                            break;
                        }
                    }
                }

                if (onePointEntryTransform != null)
                {
                    var onePointEntryInstance = onePointEntryTransform.gameObject;
                    if (onePointEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var onePointDropdownComp))
                    {
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(onePointDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_OnePointPerInvestment;
                            }
                        }

                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(onePointDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                int currentValue = dropdown.value;
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                if (currentValue >= 0 && currentValue < dropdown.options.Count)
                                {
                                    dropdown.value = currentValue;
                                }
                                else
                                {
                                    dropdown.value = OnePointPerInvestment ? 1 : 0;
                                }
                            }
                        }
                    }
                }

                // 아이콘 표시 모드 드롭다운 갱신
                var iconDisplayEntryTransform = tabPanel.transform.Find("GunMaster_IconDisplayMode_Entry");
                if (iconDisplayEntryTransform == null)
                {
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_IconDisplayMode_Entry")
                        {
                            iconDisplayEntryTransform = child;
                            break;
                        }
                    }
                }

                if (iconDisplayEntryTransform != null)
                {
                    var iconDisplayEntryInstance = iconDisplayEntryTransform.gameObject;
                    if (iconDisplayEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var iconDisplayDropdownComp))
                    {
                        // 라벨 갱신
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(iconDisplayDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_IconDisplayMode;
                            }
                        }

                        // 드롭다운 옵션 갱신
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(iconDisplayDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                // 현재 값 저장
                                int currentValue = dropdown.value;
                                
                                // 옵션 갱신
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_IconDisplayMode_Disabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_IconDisplayMode_Right));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_IconDisplayMode_Left));
                                
                                // 값 복원 (범위 체크)
                                if (currentValue >= 0 && currentValue < dropdown.options.Count)
                                {
                                    dropdown.value = currentValue;
                                }
                                else
                                {
                                    dropdown.value = (int)IconDisplayMode;
                                }
                            }
                        }
                    }
                }

                // 무기 레벨 제한 드롭다운 갱신
                var levelLimitEntryTransform = tabPanel.transform.Find("GunMaster_LevelLimitMode_Entry");
                if (levelLimitEntryTransform == null)
                {
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_LevelLimitMode_Entry")
                        {
                            levelLimitEntryTransform = child;
                            break;
                        }
                    }
                }

                if (levelLimitEntryTransform != null)
                {
                    var levelLimitEntryInstance = levelLimitEntryTransform.gameObject;
                    if (levelLimitEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var levelLimitDropdownComp))
                    {
                        // 라벨 갱신
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(levelLimitDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_LevelLimitMode;
                            }
                        }

                        // 드롭다운 옵션 갱신
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(levelLimitDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                // 현재 값 저장
                                int currentValue = dropdown.value;
                                
                                // 옵션 갱신
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_LevelLimitMode_Unlimited));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_LevelLimitMode_50));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_LevelLimitMode_100));
                                
                                // 값 복원 (범위 체크)
                                if (currentValue >= 0 && currentValue < dropdown.options.Count)
                                {
                                    dropdown.value = currentValue;
                                }
                                else
                                {
                                    dropdown.value = (int)LevelLimitMode;
                                }
                            }
                        }
                    }
                }

                // 강화 배율 슬라이더 갱신 (정적 필드 직접 사용)
                if (s_enhancementMultiplierSliderUI != null)
                {
                    // 초기값이 0이거나 유효하지 않으면 1.0 사용
                    float value = (EnhancementMultiplier <= 0f || EnhancementMultiplier < 0.1f || EnhancementMultiplier > EnhancementMultiplierMax) ? 1.0f : EnhancementMultiplier;
                    value = Mathf.Clamp(value, 0.1f, EnhancementMultiplierMax);
                    
                    s_enhancementMultiplierSliderUI.SetValue(value);
                    s_enhancementMultiplierSliderUI.SetLabel(L.UI.Option_EnhancementMultiplier);
                }

                // 경험치 획득량 배율 슬라이더 갱신 (정적 필드 직접 사용)
                if (s_experienceMultiplierSliderUI != null)
                {
                    // 초기값이 0이거나 유효하지 않으면 1.0 사용
                    float value = (ExperienceMultiplier <= 0f || ExperienceMultiplier < 0.1f || ExperienceMultiplier > ExperienceMultiplierMax) ? 1.0f : ExperienceMultiplier;
                    value = Mathf.Clamp(value, 0.1f, ExperienceMultiplierMax);
                    
                    s_experienceMultiplierSliderUI.SetValue(value);
                    s_experienceMultiplierSliderUI.SetLabel(L.UI.Option_ExperienceMultiplier);
                }
                
                // K키 단축키 활성화 옵션 갱신
                var enableKKeyEntryTransform = tabPanel.transform.Find("GunMaster_EnableKKeyShortcut_Entry");
                if (enableKKeyEntryTransform == null)
                {
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_EnableKKeyShortcut_Entry")
                        {
                            enableKKeyEntryTransform = child;
                            break;
                        }
                    }
                }

                if (enableKKeyEntryTransform != null)
                {
                    var enableKKeyEntryInstance = enableKKeyEntryTransform.gameObject;
                    if (enableKKeyEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var enableKKeyDropdownComp))
                    {
                        // 라벨 갱신
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(enableKKeyDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_EnableKKeyShortcut;
                            }
                        }

                        // 드롭다운 옵션 갱신
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(enableKKeyDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                // 현재 값 저장
                                int currentValue = dropdown.value;
                                
                                // 옵션 갱신
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                
                                // 값 복원 (범위 체크)
                                if (currentValue >= 0 && currentValue < dropdown.options.Count)
                                {
                                    dropdown.value = currentValue;
                                }
                                else
                                {
                                    dropdown.value = EnableKKeyShortcut ? 1 : 0;
                                }
                            }
                        }
                    }
                }
                
                // H키 단축키 활성화 옵션 갱신
                var enableHKeyEntryTransform = tabPanel.transform.Find("GunMaster_EnableHKeyShortcut_Entry");
                if (enableHKeyEntryTransform == null)
                {
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_EnableHKeyShortcut_Entry")
                        {
                            enableHKeyEntryTransform = child;
                            break;
                        }
                    }
                }

                if (enableHKeyEntryTransform != null)
                {
                    var enableHKeyEntryInstance = enableHKeyEntryTransform.gameObject;
                    if (enableHKeyEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var enableHKeyDropdownComp))
                    {
                        // 라벨 갱신
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(enableHKeyDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_EnableHKeyShortcut;
                            }
                        }

                        // 드롭다운 옵션 갱신
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(enableHKeyDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                // 현재 값 저장
                                int currentValue = dropdown.value;
                                
                                // 옵션 갱신
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                
                                // 값 복원 (범위 체크)
                                if (currentValue >= 0 && currentValue < dropdown.options.Count)
                                {
                                    dropdown.value = currentValue;
                                }
                                else
                                {
                                    dropdown.value = EnableHKeyShortcut ? 1 : 0;
                                }
                            }
                        }
                    }
                }
                
                // 백업 파일 드롭다운 갱신
                var backupEntryTransform = tabPanel.transform.Find("GunMaster_BackupFileDropdown_Entry");
                if (backupEntryTransform == null)
                {
                    // 자식 중에서 찾기
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_BackupFileDropdown_Entry")
                        {
                            backupEntryTransform = child;
                            break;
                        }
                    }
                }
                
                if (backupEntryTransform != null)
                {
                    var backupEntryInstance = backupEntryTransform.gameObject;
                    if (backupEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var backupDropdownComp))
                    {
                        // 라벨 갱신
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(backupDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_BackupList;
                            }
                        }
                        
                        // 드롭다운 가져오기 및 초기화
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(backupDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                s_backupFileDropdown = dropdown;
#if DEBUG
                                UnityEngine.Debug.Log("[GunMaster] RefreshSettingsInTab: 기존 백업 파일 드롭다운 찾아서 초기화 완료");
#endif
                            }
                        }
                    }
                }
                
                // 복원 버튼 갱신
                var restoreEntryTransform = tabPanel.transform.Find("GunMaster_RestoreButton_Entry");
                if (restoreEntryTransform == null)
                {
                    // 자식 중에서 찾기
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_RestoreButton_Entry")
                        {
                            restoreEntryTransform = child;
                            break;
                        }
                    }
                }
                
                if (restoreEntryTransform != null)
                {
                    var restoreEntryInstance = restoreEntryTransform.gameObject;
                    if (restoreEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var restoreDropdownComp))
                    {
                        // 라벨 갱신
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(restoreDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_RestoreFromBackup;
                                label.alignment = TMPro.TextAlignmentOptions.Center;
                            }
                        }
                    }
                }
                
                // 저장 버튼 갱신
                var saveEntryTransform = tabPanel.transform.Find("GunMaster_SaveButton_Entry");
                if (saveEntryTransform == null)
                {
                    // 자식 중에서 찾기
                    for (int i = 0; i < tabPanel.transform.childCount; i++)
                    {
                        var child = tabPanel.transform.GetChild(i);
                        if (child != null && child.name == "GunMaster_SaveButton_Entry")
                        {
                            saveEntryTransform = child;
                            break;
                        }
                    }
                }
                
                if (saveEntryTransform != null)
                {
                    var saveEntryInstance = saveEntryTransform.gameObject;
                    if (saveEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var saveDropdownComp))
                    {
                        // 라벨 갱신
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(saveDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_SaveWithBackup;
                                label.alignment = TMPro.TextAlignmentOptions.Center;
                            }
                        }
                    }
                }
                
                // 백업 파일 목록 새로고침
                RefreshBackupFileList();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.RefreshSettingsInTab 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 탭에 설정 항목 추가 (NumericalStats 모드 패턴)
        /// </summary>
        private static void AddSettingsToTab(GameObject tabPanel, OptionsPanel optionsPanel)
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: AddSettingsToTab 호출됨");
#endif
                if (tabPanel == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: 탭 패널이 null입니다");
                    return;
                }
                
                // 탭 패널이 GunMaster 탭 패널인지 확인 (안전장치)
                if (tabPanel.name != "GunMaster_TabPanel" && !tabPanel.name.Contains("GunMaster"))
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings: 위험! GunMaster 탭 패널이 아닌 탭에 설정 추가 시도 - {tabPanel.name}, 설정 추가 스킵");
#endif
                    return;
                }
                
                // 탭 패널의 부모가 Content인지 확인 (다른 탭의 패널이 아닌지 확인)
                var contentArea = tabPanel.transform.parent;
                if (contentArea == null || contentArea.name != "Content")
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings: 위험! 탭 패널의 부모가 Content가 아님 - {tabPanel.name}, 부모: {contentArea?.name}, 설정 추가 스킵");
#endif
                    return;
                }
                
                // 슬라이더 생성 전에 설정을 다시 로드하여 최신 값 보장
                ReloadSettings();
                
                if (s_optionUIEntryObject == null || s_optionUIDropDown == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: 옵션 UI 프리팹이 초기화되지 않았습니다");
                    return;
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 설정 항목 추가 시작 - TabPanel: {tabPanel.name}, 부모: {contentArea.name}");
#endif

                // 자동 스탯 분배 드롭다운 추가 (NumericalStats 모드 패턴: GetOptionUIEntryInstance 사용)
                var entryInstance = GetOptionUIEntryInstance();
                if (entryInstance == null)
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: entryInstance가 null입니다");
                    return;
                }
                
                // NumericalStats 모드 패턴: 부모 설정만 하고 RectTransform은 원본 프리팹 설정 유지
                entryInstance.transform.SetParent(tabPanel.transform, false);
                entryInstance.transform.localScale = Vector3.one;
                entryInstance.name = "GunMaster_AutoStatAllocation_Entry";

                if (entryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var dropdownComp))
                {
                    // 라벨 설정
                    var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (labelField != null)
                    {
                        var label = labelField.GetValue(dropdownComp) as TextMeshProUGUI;
                        if (label != null)
                        {
                            label.text = L.UI.Option_AutoStatAllocation;
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 라벨 설정 완료 - '{L.UI.Option_AutoStatAllocation}'");
#endif
                        }
                    }

                    // 드롭다운 설정
                    var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (dropdownField != null)
                    {
                        var dropdown = dropdownField.GetValue(dropdownComp) as TMP_Dropdown;
                        if (dropdown != null)
                        {
                            dropdown.options.Clear();
                            dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                            dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                            dropdown.value = AutoStatAllocation ? 1 : 0;
                            
                            dropdown.onValueChanged.RemoveAllListeners();
                            dropdown.onValueChanged.AddListener((value) =>
                            {
                                SetAutoStatAllocation(value == 1);
                            });
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 드롭다운 설정 완료 - 현재 값: {dropdown.value}");
#endif
                        }
                    }
                }
                else
                {
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: OptionsUIEntry_Dropdown 컴포넌트를 찾을 수 없습니다");
                }

                // 1포인트 고정 모드 드롭다운 추가
                var onePointEntryInstance = GetOptionUIEntryInstance();
                if (onePointEntryInstance != null)
                {
                    onePointEntryInstance.transform.SetParent(tabPanel.transform, false);
                    onePointEntryInstance.transform.localScale = Vector3.one;
                    onePointEntryInstance.name = "GunMaster_OnePointPerInvestment_Entry";

                    if (onePointEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var onePointDropdownComp))
                    {
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(onePointDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_OnePointPerInvestment;
                            }
                        }

                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(onePointDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                dropdown.value = OnePointPerInvestment ? 1 : 0;

                                dropdown.onValueChanged.RemoveAllListeners();
                                dropdown.onValueChanged.AddListener((value) =>
                                {
                                    SetOnePointPerInvestment(value == 1);
                                });
                            }
                        }
                    }
                }

                // 아이콘 표시 모드 드롭다운 추가
                var iconDisplayEntryInstance = GetOptionUIEntryInstance();
                if (iconDisplayEntryInstance != null)
                {
                    iconDisplayEntryInstance.transform.SetParent(tabPanel.transform, false);
                    iconDisplayEntryInstance.transform.localScale = Vector3.one;
                    iconDisplayEntryInstance.name = "GunMaster_IconDisplayMode_Entry";

                    if (iconDisplayEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var iconDisplayDropdownComp))
                    {
                        // 라벨 설정
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(iconDisplayDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_IconDisplayMode;
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 아이콘 표시 모드 라벨 설정 완료 - '{L.UI.Option_IconDisplayMode}'");
#endif
                            }
                        }

                        // 드롭다운 설정
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(iconDisplayDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_IconDisplayMode_Disabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_IconDisplayMode_Right));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_IconDisplayMode_Left));
                                dropdown.value = (int)IconDisplayMode;
                                
                                dropdown.onValueChanged.RemoveAllListeners();
                                dropdown.onValueChanged.AddListener((value) =>
                                {
                                    SetIconDisplayMode((ProficiencyIconDisplayMode)value);
                                });
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 아이콘 표시 모드 드롭다운 설정 완료 - 현재 값: {dropdown.value}");
#endif
                            }
                        }
                    }
                }

                // 무기 레벨 제한 드롭다운 추가
                var levelLimitEntryInstance = GetOptionUIEntryInstance();
                if (levelLimitEntryInstance != null)
                {
                    levelLimitEntryInstance.transform.SetParent(tabPanel.transform, false);
                    levelLimitEntryInstance.transform.localScale = Vector3.one;
                    levelLimitEntryInstance.name = "GunMaster_LevelLimitMode_Entry";

                    if (levelLimitEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var levelLimitDropdownComp))
                    {
                        // 라벨 설정
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(levelLimitDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_LevelLimitMode;
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 무기 레벨 제한 라벨 설정 완료 - '{L.UI.Option_LevelLimitMode}'");
#endif
                            }
                        }

                        // 드롭다운 설정
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(levelLimitDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_LevelLimitMode_Unlimited));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_LevelLimitMode_50));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_LevelLimitMode_100));
                                
                                // 저장된 값 로드
                                int loadedLevelLimitValue = OptionsManager.Load("GunMaster_LevelLimitMode", (int)WeaponLevelLimitMode.Unlimited);
                                // 유효 범위 체크
                                if (loadedLevelLimitValue < 0 || loadedLevelLimitValue >= dropdown.options.Count)
                                {
                                    loadedLevelLimitValue = (int)WeaponLevelLimitMode.Unlimited;
                                }
                                dropdown.value = loadedLevelLimitValue;
                                
                                dropdown.onValueChanged.RemoveAllListeners();
                                dropdown.onValueChanged.AddListener((value) =>
                                {
                                    SetLevelLimitMode((WeaponLevelLimitMode)value);
                                });
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 무기 레벨 제한 드롭다운 설정 완료 - 현재 값: {dropdown.value}");
#endif
                            }
                        }
                    }
                }

                // 상태창 열기 단축키 활성화 옵션 추가
                GameObject? statWindowKeyBindingUI = null;
                var enableKKeyEntryInstance = GetOptionUIEntryInstance();
                if (enableKKeyEntryInstance != null)
                {
                    enableKKeyEntryInstance.transform.SetParent(tabPanel.transform, false);
                    enableKKeyEntryInstance.transform.localScale = Vector3.one;
                    enableKKeyEntryInstance.name = "GunMaster_EnableKKeyShortcut_Entry";

                    if (enableKKeyEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var enableKKeyDropdownComp))
                    {
                        // 라벨 설정
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(enableKKeyDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_EnableKKeyShortcut;
                            }
                        }

                        // 드롭다운 설정
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(enableKKeyDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                dropdown.value = EnableKKeyShortcut ? 1 : 0;
                                
                                dropdown.onValueChanged.RemoveAllListeners();
                                dropdown.onValueChanged.AddListener((value) =>
                                {
                                    SetEnableKKeyShortcut(value == 1);
                                    // 키 바인딩 UI 표시/숨김 처리
                                    if (statWindowKeyBindingUI != null)
                                    {
                                        statWindowKeyBindingUI.SetActive(value == 1);
                                    }
                                    // 라벨 텍스트 즉시 업데이트 (다국어 변경 시 바로 반영)
                                    var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                    if (labelField != null)
                                    {
                                        var label = labelField.GetValue(enableKKeyDropdownComp) as TextMeshProUGUI;
                                        if (label != null)
                                        {
                                            label.text = L.UI.Option_EnableKKeyShortcut;
                                        }
                                    }
                                    // 드롭다운 옵션 텍스트도 즉시 업데이트 (다국어 변경 시 바로 반영)
                                    int currentValue = dropdown.value;
                                    dropdown.options.Clear();
                                    dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                    dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                    if (currentValue >= 0 && currentValue < dropdown.options.Count)
                                    {
                                        dropdown.value = currentValue;
                                    }
                                });
                            }
                        }
                    }
                }
                
                // 상태창 단축키 키 바인딩 UI 추가
                statWindowKeyBindingUI = AddKeyBindingUI(tabPanel, optionsPanel);
                if (statWindowKeyBindingUI != null)
                {
                    // 활성화 옵션에 따라 초기 표시 상태 설정
                    statWindowKeyBindingUI.SetActive(EnableKKeyShortcut);
                }
                
                // H키 단축키 활성화 옵션 추가
                var enableHKeyEntryInstance = GetOptionUIEntryInstance();
                if (enableHKeyEntryInstance != null)
                {
                    enableHKeyEntryInstance.transform.SetParent(tabPanel.transform, false);
                    enableHKeyEntryInstance.transform.localScale = Vector3.one;
                    enableHKeyEntryInstance.name = "GunMaster_EnableHKeyShortcut_Entry";

                    if (enableHKeyEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var enableHKeyDropdownComp))
                    {
                        // 라벨 설정
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(enableHKeyDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_EnableHKeyShortcut;
                            }
                        }

                        // 드롭다운 설정
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(enableHKeyDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.options.Clear();
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                dropdown.value = EnableHKeyShortcut ? 1 : 0;
                                
                                dropdown.onValueChanged.RemoveAllListeners();
                                dropdown.onValueChanged.AddListener((value) =>
                                {
                                    SetEnableHKeyShortcut(value == 1);
                                    // 라벨 텍스트 즉시 업데이트 (다국어 변경 시 바로 반영)
                                    var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                                    if (labelField != null)
                                    {
                                        var label = labelField.GetValue(enableHKeyDropdownComp) as TextMeshProUGUI;
                                        if (label != null)
                                        {
                                            label.text = L.UI.Option_EnableHKeyShortcut;
                                        }
                                    }
                                    // 드롭다운 옵션 텍스트도 즉시 업데이트 (다국어 변경 시 바로 반영)
                                    int currentValue = dropdown.value;
                                    dropdown.options.Clear();
                                    dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleDisabled));
                                    dropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.SettingsToggleEnabled));
                                    if (currentValue >= 0 && currentValue < dropdown.options.Count)
                                    {
                                        dropdown.value = currentValue;
                                    }
                                });
                            }
                        }
                    }
                }

                // 강화 배율 슬라이더 추가
                var enhancementEntryInstance = GetOptionUIEntryInstance();
                if (enhancementEntryInstance != null)
                {
                    // entryInstance의 레이아웃 컴포넌트 확인 (LayoutElement, ContentSizeFitter 등)
                    // GetOptionUIEntryInstance()에서 반환된 인스턴스는 프리팹의 모든 컴포넌트를 포함하므로 자동으로 유지됨
                    
                    enhancementEntryInstance.transform.SetParent(tabPanel.transform, false);
                    enhancementEntryInstance.transform.localScale = Vector3.one;
                    enhancementEntryInstance.name = "GunMaster_EnhancementMultiplier_Entry";

                    if (enhancementEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var enhancementDropdownComp))
                    {
                        // 라벨 설정
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(enhancementDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_EnhancementMultiplier;
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 강화 배율 라벨 설정 완료 - '{L.UI.Option_EnhancementMultiplier}'");
#endif
                            }
                        }

                        // 드롭다운 숨기기
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(enhancementDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.gameObject.SetActive(false);
                            }
                        }

                        // 슬라이더 생성 및 설정 (저장된 값을 직접 로드하여 사용)
                        // 저장된 값이 없거나 유효하지 않은 경우에만 기본값 1.0 사용
                        float loadedEnhancementValue = OptionsManager.Load("GunMaster_EnhancementMultiplier", 1.0f);
                        if (loadedEnhancementValue > EnhancementMultiplierMax)
                            loadedEnhancementValue = EnhancementMultiplierMax;
                        // 유효 범위 체크 (0.1~상한)
                        float enhancementValue = (loadedEnhancementValue <= 0f || loadedEnhancementValue < 0.1f || loadedEnhancementValue > EnhancementMultiplierMax) ? 1.0f : loadedEnhancementValue;
                        TextMeshProUGUI? dummyValueText = null; // SliderUI가 내부적으로 관리하므로 사용하지 않음
                        CreateMultiplierSlider(enhancementEntryInstance, enhancementValue, 0.1f, EnhancementMultiplierMax, 
                            (value) => {
                                SetEnhancementMultiplier(value);
                            },
                            ref s_enhancementMultiplierSliderUI, ref dummyValueText);
                    }
                }

                // 경험치 획득량 배율 슬라이더 추가
                var experienceEntryInstance = GetOptionUIEntryInstance();
                if (experienceEntryInstance != null)
                {
                    // entryInstance의 레이아웃 컴포넌트 확인 (LayoutElement, ContentSizeFitter 등)
                    // GetOptionUIEntryInstance()에서 반환된 인스턴스는 프리팹의 모든 컴포넌트를 포함하므로 자동으로 유지됨
                    
                    experienceEntryInstance.transform.SetParent(tabPanel.transform, false);
                    experienceEntryInstance.transform.localScale = Vector3.one;
                    experienceEntryInstance.name = "GunMaster_ExperienceMultiplier_Entry";

                    if (experienceEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var experienceDropdownComp))
                    {
                        // 라벨 설정
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(experienceDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_ExperienceMultiplier;
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 경험치 배율 라벨 설정 완료 - '{L.UI.Option_ExperienceMultiplier}'");
#endif
                            }
                        }

                        // 드롭다운 숨기기
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(experienceDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.gameObject.SetActive(false);
                            }
                        }

                        // 슬라이더 생성 및 설정 (저장된 값을 직접 로드하여 사용)
                        // 저장된 값이 없거나 유효하지 않은 경우에만 기본값 1.0 사용
                        float loadedExperienceValue = OptionsManager.Load("GunMaster_ExperienceMultiplier", 1.0f);
                        if (loadedExperienceValue > ExperienceMultiplierMax)
                            loadedExperienceValue = ExperienceMultiplierMax;
                        // 유효 범위 체크 (0.1~상한)
                        float experienceValue = (loadedExperienceValue <= 0f || loadedExperienceValue < 0.1f || loadedExperienceValue > ExperienceMultiplierMax) ? 1.0f : loadedExperienceValue;
                        TextMeshProUGUI? dummyValueText2 = null; // SliderUI가 내부적으로 관리하므로 사용하지 않음
                        CreateMultiplierSlider(experienceEntryInstance, experienceValue, 0.1f, ExperienceMultiplierMax,
                            (value) => {
                                SetExperienceMultiplier(value);
                            },
                            ref s_experienceMultiplierSliderUI, ref dummyValueText2);
                    }
                }

                // 1. 백업 파일 선택 드롭다운 추가 (다른 옵션들과 동일한 방식)
                var backupEntryInstance = GetOptionUIEntryInstance();
                if (backupEntryInstance != null)
                {
                    backupEntryInstance.transform.SetParent(tabPanel.transform, false);
                    backupEntryInstance.transform.localScale = Vector3.one;
                    backupEntryInstance.name = "GunMaster_BackupFileDropdown_Entry";
                    backupEntryInstance.SetActive(true);

                    if (backupEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var backupDropdownComp))
                    {
                        // 라벨 설정
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(backupDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_BackupList;
                            }
                        }
                        
                        // 드롭다운 가져오기
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(backupDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.options.Clear();
                                s_backupFileDropdown = dropdown;
                                RefreshBackupFileList();
                            }
                        }
                    }
                }

                // 2. 복원 버튼 추가 (백업하기) - 다른 옵션들과 동일한 스타일
                var restoreEntryInstance = GetOptionUIEntryInstance();
                if (restoreEntryInstance != null)
                {
                    restoreEntryInstance.transform.SetParent(tabPanel.transform, false);
                    restoreEntryInstance.transform.localScale = Vector3.one;
                    restoreEntryInstance.name = "GunMaster_RestoreButton_Entry";
                    restoreEntryInstance.SetActive(true);

                    if (restoreEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var restoreDropdownComp))
                    {
                        // 라벨 설정 및 가운데 정렬
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(restoreDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_RestoreFromBackup;
                                label.alignment = TMPro.TextAlignmentOptions.Center;
                            }
                        }
                        
                        // 드롭다운 숨기기
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(restoreDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.gameObject.SetActive(false);
                            }
                        }
                        
                        // 전체 엔트리에 Button 컴포넌트 추가
                        Button button = restoreEntryInstance.GetComponent<Button>();
                        if (button == null)
                        {
                            button = restoreEntryInstance.AddComponent<Button>();
                        }
                        button.onClick.RemoveAllListeners();
                        button.onClick.AddListener(() =>
                        {
                            OnRestoreButtonClick();
                        });
                    }
                }

                // 3. 저장 버튼 추가 (저장하기) - 다른 옵션들과 동일한 스타일
                var saveEntryInstance = GetOptionUIEntryInstance();
                if (saveEntryInstance != null)
                {
                    saveEntryInstance.transform.SetParent(tabPanel.transform, false);
                    saveEntryInstance.transform.localScale = Vector3.one;
                    saveEntryInstance.name = "GunMaster_SaveButton_Entry";
                    saveEntryInstance.SetActive(true);

                    if (saveEntryInstance.TryGetComponent<OptionsUIEntry_Dropdown>(out var saveDropdownComp))
                    {
                        // 라벨 설정 및 가운데 정렬
                        var labelField = typeof(OptionsUIEntry_Dropdown).GetField("label", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (labelField != null)
                        {
                            var label = labelField.GetValue(saveDropdownComp) as TextMeshProUGUI;
                            if (label != null)
                            {
                                label.text = L.UI.Option_SaveWithBackup;
                                label.alignment = TMPro.TextAlignmentOptions.Center;
                            }
                        }
                        
                        // 드롭다운 숨기기
                        var dropdownField = typeof(OptionsUIEntry_Dropdown).GetField("dropdown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (dropdownField != null)
                        {
                            var dropdown = dropdownField.GetValue(saveDropdownComp) as TMP_Dropdown;
                            if (dropdown != null)
                            {
                                dropdown.gameObject.SetActive(false);
                            }
                        }
                        
                        // 전체 엔트리에 Button 컴포넌트 추가
                        Button button = saveEntryInstance.GetComponent<Button>();
                        if (button == null)
                        {
                            button = saveEntryInstance.AddComponent<Button>();
                        }
                        button.onClick.RemoveAllListeners();
                        button.onClick.AddListener(() =>
                        {
                            OnSaveButtonClick();
                        });
                    }
                }

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 설정 항목 추가 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.AddSettingsToTab 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
        
        /// <summary>
        /// 키 바인딩 UI 추가 (ModSetting 방식 참조)
        /// </summary>
        private static GameObject? AddKeyBindingUI(GameObject tabPanel, OptionsPanel optionsPanel)
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: AddKeyBindingUI 시작");
#endif
                // 키 바인딩 시스템이 초기화되지 않았으면 초기화 시도
                if (_keyBindingManager == null || _statWindowHotkeyConfig == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings: 키 바인딩 매니저 또는 설정이 초기화되지 않았습니다. 초기화 시도...");
#endif
                    // 저장된 ModInfo 사용
                    if (_savedModInfo != null)
                    {
                        InitializeKeyBinding(_savedModInfo.Value);
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 저장된 ModInfo로 키 바인딩 시스템 초기화 완료");
#endif
                    }
                    else
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings: 저장된 ModInfo가 없습니다");
#endif
                    }
                    
                    // 초기화 후에도 null이면 스킵
                    if (_keyBindingManager == null || _statWindowHotkeyConfig == null)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning("[GunMaster] ProficiencySettings: 키 바인딩 매니저 또는 설정 초기화 실패. UI 추가 스킵.");
#endif
                        return null;
                    }
                }
                
                // OptionsPanel이 null인지 확인
                if (optionsPanel == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: OptionsPanel이 null입니다");
#endif
                    return null;
                }
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: OptionsPanel 찾음");
#endif
                
                // 이미 생성된 키 바인딩 UI가 있는지 확인
                var existingKeyBindingUI = tabPanel.GetComponentInChildren<KeyBindingUI>();
                if (existingKeyBindingUI != null)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 이미 키 바인딩 UI가 존재합니다. 재사용합니다.");
#endif
                    // 기존 UI를 재사용하되, Setup을 다시 호출하여 최신 값으로 업데이트
                    if (_statWindowHotkeyConfig != null)
                    {
                        // 저장된 값 다시 로드
                        _statWindowHotkeyConfig.LoadValue();
                        // 유효한 키 코드 목록 생성
                        List<KeyCode> validKeyCodes = new List<KeyCode>();
                        foreach (KeyCode keyCode in System.Enum.GetValues(typeof(KeyCode)))
                        {
                            if (keyCode != KeyCode.None && keyCode != KeyCode.Escape)
                            {
                                validKeyCodes.Add(keyCode);
                            }
                        }
                        // ModSetting 방식: Setup 내부에서 UpdateDisplay 호출됨
                        existingKeyBindingUI.Setup(_statWindowHotkeyConfig, _keyBindingManager, validKeyCodes);
#if DEBUG
                        var textField = existingKeyBindingUI.GetType().GetField("text", BindingFlags.NonPublic | BindingFlags.Instance);
                        if (textField != null)
                        {
                            var textComponent = textField.GetValue(existingKeyBindingUI) as TextMeshProUGUI;
                            if (textComponent != null)
                            {
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 기존 UI 재사용 후 text.text = '{textComponent.text}'");
                            }
                        }
#endif
                    }
                    return existingKeyBindingUI.gameObject;
                }
                
                // UIKeybindingEntry 찾기
                var keybindingEntries = optionsPanel.gameObject.GetComponentsInChildren<UIKeybindingEntry>(true);
                if (keybindingEntries == null || keybindingEntries.Length == 0)
                {
#if DEBUG
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: UIKeybindingEntry를 찾을 수 없습니다. 모든 자식 객체 검색 시도...");
                    // 모든 자식 객체 이름 출력
                    var allChildren = optionsPanel.gameObject.GetComponentsInChildren<MonoBehaviour>(true);
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: OptionsPanel 자식 객체 수: {allChildren?.Length ?? 0}");
                    if (allChildren != null && allChildren.Length > 0)
                    {
                        for (int i = 0; i < Math.Min(20, allChildren.Length); i++)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 자식 객체 [{i}]: {allChildren[i].GetType().Name} - {allChildren[i].gameObject.name}");
                        }
                    }
#endif
                    return null;
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: UIKeybindingEntry 찾음 ({keybindingEntries.Length}개)");
                for (int i = 0; i < keybindingEntries.Length; i++)
                {
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: UIKeybindingEntry [{i}]: {keybindingEntries[i].gameObject.name}, 활성화: {keybindingEntries[i].gameObject.activeSelf}");
                }
#endif
                
                var originalKeybindingEntry = keybindingEntries[0];
                
                // 원본 복사 (ModSetting 방식)
                var keybindingClone = UnityEngine.Object.Instantiate(originalKeybindingEntry.gameObject);
                keybindingClone.transform.SetParent(tabPanel.transform, false);
                keybindingClone.transform.localScale = Vector3.one;
                keybindingClone.name = "GunMaster_StatWindowHotkey_Entry";
                
                // 원본에서 필드 가져오기 (GetInstanceField 확장 메서드 사용) - 경로 찾기용
                TextMeshProUGUI? originalLabel = originalKeybindingEntry.GetInstanceField<TextMeshProUGUI>("label");
                Button? originalRebindButton = originalKeybindingEntry.GetInstanceField<Button>("rebindButton");
                Button? originalClearButton = originalKeybindingEntry.GetInstanceField<Button>("clearButton");
                
                // 원본에서 indicator와 text 가져오기 (경로 찾기용) - 리플렉션 사용
                UnityEngine.Object? originalIndicator = null;
                TextMeshProUGUI? originalText = null;
                var indicatorField = originalKeybindingEntry.GetType().GetField("indicator", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (indicatorField != null)
                {
                    originalIndicator = indicatorField.GetValue(originalKeybindingEntry) as UnityEngine.Object;
                    if (originalIndicator != null)
                    {
                        var textField = originalIndicator.GetType().GetField("text", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (textField != null)
                        {
                            originalText = textField.GetValue(originalIndicator) as TextMeshProUGUI;
                        }
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 원본 필드 가져오기 - label: {originalLabel != null}, rebindButton: {originalRebindButton != null}, clearButton: {originalClearButton != null}, indicator: {originalIndicator != null}, text: {originalText != null}");
#endif
                
                // 복사본에서 원본 컴포넌트 먼저 제거 (원본 값이 복사본에 영향을 주지 않도록)
                var copiedComponent = keybindingClone.GetComponent<UIKeybindingEntry>();
                if (copiedComponent != null)
                {
                    UnityEngine.Object.DestroyImmediate(copiedComponent);
                }
                
                // 복사본에서 UI 요소 찾기 (ModSetting 방식: 복사본에서 직접 가져오기)
                TextMeshProUGUI? copiedLabel = null;
                if (originalLabel != null)
                {
                    var labelPath = GetGameObjectPath(originalLabel.transform, originalKeybindingEntry.transform);
                    if (!string.IsNullOrEmpty(labelPath))
                    {
                        copiedLabel = keybindingClone.transform.Find(labelPath)?.GetComponent<TextMeshProUGUI>();
                    }
                }
                
                Button? copiedRebindButton = null;
                if (originalRebindButton != null)
                {
                    var buttonPath = GetGameObjectPath(originalRebindButton.transform, originalKeybindingEntry.transform);
                    if (!string.IsNullOrEmpty(buttonPath))
                    {
                        copiedRebindButton = keybindingClone.transform.Find(buttonPath)?.GetComponent<Button>();
                    }
                }
                
                Button? copiedClearButton = null;
                if (originalClearButton != null)
                {
                    var buttonPath = GetGameObjectPath(originalClearButton.transform, originalKeybindingEntry.transform);
                    if (!string.IsNullOrEmpty(buttonPath))
                    {
                        copiedClearButton = keybindingClone.transform.Find(buttonPath)?.GetComponent<Button>();
                    }
                }
                
                // 복사본에서 indicator 가져오기 (ModSetting 방식) - 리플렉션 사용
                TextMeshProUGUI? copiedText = null;
                
                // 복사본에서 indicator 컴포넌트 찾기 (원본과 같은 타입)
                UnityEngine.Object? copiedIndicator = null;
                if (originalIndicator != null)
                {
                    var indicatorType = originalIndicator.GetType();
                    copiedIndicator = keybindingClone.GetComponent(indicatorType);
                    if (copiedIndicator != null)
                    {
                        // indicator에서 text 가져오기 (indicator 제거 전에)
                        var textField = copiedIndicator.GetType().GetField("text", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (textField != null)
                        {
                            copiedText = textField.GetValue(copiedIndicator) as TextMeshProUGUI;
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: indicator에서 text 가져오기 - text: {copiedText != null}, text GameObject: {copiedText?.gameObject?.name ?? "null"}, 현재 값: '{(copiedText != null ? copiedText.text : "null")}'");
#endif
                            // indicator에서 text를 가져온 직후 텍스트 값을 명시적으로 초기화 (W 값 제거)
                            if (copiedText != null)
                            {
                                copiedText.text = "";
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: indicator에서 가져온 text 초기화 완료 - text.text = '{copiedText.text}'");
#endif
                            }
                        }
                        else
                        {
#if DEBUG
                            UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: indicator의 text 필드를 찾을 수 없습니다");
#endif
                        }
                        
                        // indicator 제거 (ModSetting 방식) - text GameObject는 남아있음
                        UnityEngine.Object.DestroyImmediate(copiedIndicator);
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: indicator 제거 후 text 상태 - text: {copiedText != null}, text GameObject: {copiedText?.gameObject != null}");
#endif
                    }
                    else
                    {
                        // indicator를 찾지 못한 경우, 원본 경로를 사용하여 text 찾기
                        if (originalText != null)
                        {
                            var textPath = GetGameObjectPath(originalText.transform, originalKeybindingEntry.transform);
                            if (!string.IsNullOrEmpty(textPath))
                            {
                                copiedText = keybindingClone.transform.Find(textPath)?.GetComponent<TextMeshProUGUI>();
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 경로로 text 찾기 - path: {textPath}, text: {copiedText != null}");
#endif
                            }
                        }
#if DEBUG
                        if (copiedText == null)
                        {
                            UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: 복사본에서 indicator를 찾을 수 없고, 경로로도 text를 찾을 수 없습니다");
                        }
#endif
                    }
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogError("[GunMaster] ProficiencySettings: InputIndicator 타입을 찾을 수 없습니다");
#endif
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 복사본 UI 요소 찾기 - label: {copiedLabel != null}, rebindButton: {copiedRebindButton != null}, clearButton: {copiedClearButton != null}, text: {copiedText != null}");
#endif
                
                // 원본 UIKeybindingEntry 컴포넌트를 먼저 제거 (텍스트를 덮어쓰는 것을 방지)
                var originalUIKeybindingEntry = keybindingClone.GetComponent<UIKeybindingEntry>();
                if (originalUIKeybindingEntry != null)
                {
                    // 컴포넌트를 완전히 제거
                    UnityEngine.Object.DestroyImmediate(originalUIKeybindingEntry);
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencySettings: 원본 UIKeybindingEntry 컴포넌트 제거 완료");
#endif
                }
                
                // 복사본의 텍스트 초기화 (원본 값 제거) - UIKeybindingEntry 제거 후에 초기화
                if (copiedLabel != null)
                {
                    copiedLabel.text = ""; // Init에서 설정됨
                }
                
                if (copiedText != null)
                {
                    // 원본 텍스트가 W일 수 있으므로 명시적으로 빈 문자열로 초기화
                    // (indicator에서 가져온 경우 이미 초기화했지만, 경로로 찾은 경우를 대비해 다시 초기화)
                    string beforeValue = copiedText.text;
                    copiedText.text = "";
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 복사본 텍스트 초기화 - 이전 값 = '{beforeValue}', 현재 값 = '{copiedText.text}'");
#endif
                }
                
                // 변수 업데이트
                var label = copiedLabel;
                var rebindButton = copiedRebindButton;
                var clearButton = copiedClearButton;
                var text = copiedText;
                
                // KeyBindingUI 컴포넌트 추가
                var keyBindingUI = keybindingClone.AddComponent<KeyBindingUI>();
                
                // KeyBindingUI 초기화
                if (label != null && rebindButton != null && clearButton != null && text != null)
                {
                    keyBindingUI.Init(label, rebindButton, clearButton, text, L.UI.Option_StatWindowHotkey, KeyCode.K);
                    
                    // 유효한 키 코드 목록 생성 (모든 키 코드)
                    List<KeyCode> validKeyCodes = new List<KeyCode>();
                    foreach (KeyCode keyCode in System.Enum.GetValues(typeof(KeyCode)))
                    {
                        if (keyCode != KeyCode.None && keyCode != KeyCode.Escape)
                        {
                            validKeyCodes.Add(keyCode);
                        }
                    }
                    
                    // Setup 호출 (ModSetting 방식: Setup 내부에서 UpdateDisplay 호출됨)
                    keyBindingUI.Setup(_statWindowHotkeyConfig, _keyBindingManager, validKeyCodes);
                    
                    // 텍스트가 올바르게 설정되었는지 확인하고 필요시 강제로 재설정
                    if (text != null)
                    {
                        // Setup 후 텍스트를 강제로 업데이트 (다른 컴포넌트가 덮어쓸 수 있으므로)
                        keyBindingUI.UpdateDisplay();
                        
                        // 프레임 지연 후 다시 한 번 업데이트 (Unity의 UI 업데이트 타이밍 문제 해결)
                        // 코루틴 대신 OnEnable에서 처리하도록 변경
                        // GameObject를 비활성화했다가 다시 활성화하여 OnEnable 트리거
                        if (keybindingClone != null)
                        {
                            keybindingClone.SetActive(false);
                            keybindingClone.SetActive(true);
                        }
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: Setup 후 강제 UpdateDisplay - text.text = '{text.text}'");
#endif
                    }
                    
                    // KeyBindingManager에 모드 키 바인딩 추가
                    _keyBindingManager.AddModKeyBinding(_statWindowHotkeyConfig.ModInfo, _statWindowHotkeyConfig.Key, keyBindingUI);
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencySettings: 키 바인딩 UI 추가 완료 - text.text = '{(text != null ? text.text : "null")}'");
#endif
                    
                    return keybindingClone;
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings: 키 바인딩 UI 요소가 null입니다 - label: {label != null}, rebindButton: {rebindButton != null}, clearButton: {clearButton != null}, text: {text != null}");
#endif
                    return null;
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.AddKeyBindingUI 오류: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }
        
        /// <summary>
        /// GameObject의 경로를 가져옵니다 (루트 기준)
        /// </summary>
        private static string GetGameObjectPath(Transform current, Transform root)
        {
            if (current == root)
                return "";
            if (current.parent == null)
                return current.name;
            
            string path = current.name;
            while (current.parent != null && current.parent != root)
            {
                current = current.parent;
                path = current.name + "/" + path;
            }
            return path;
        }
        
        /// <summary>
        /// 백업 파일 목록 새로고침
        /// </summary>
        /// <param name="forceRefresh">true이면 캐시를 무시하고 항상 새로 가져오기 (백업 파일 생성 후 사용)</param>
        public static void RefreshBackupFileList(bool forceRefresh = false)
        {
            try
            {
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager == null)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] RefreshBackupFileList: dataManager가 null이므로 스킵");
#endif
                    return;
                }
                
                // 슬롯 캐시를 클리어하여 최신 슬롯 정보를 가져오도록 함
                // 슬롯 변경 후 백업 파일 목록을 가져올 때 올바른 슬롯의 파일을 가져오도록 보장
                GunMaster.Helpers.SaveSlotHelper.ClearCache();
                
                // 현재 슬롯 번호를 명시적으로 가져와서 전달 (최신 슬롯 정보 보장)
                // GetBackupFileList 내부에서 슬롯 정보를 업데이트하므로 여기서는 슬롯 번호만 가져옴
                int currentSaveSlot = GunMaster.Helpers.SaveSlotHelper.GetCurrentSaveSlot();
                
                // 슬롯이 변경되었는지 확인
                // s_cachedSlot이 null이거나 현재 슬롯과 다르면 슬롯이 변경된 것으로 간주
                bool slotChanged = !s_cachedSlot.HasValue || s_cachedSlot.Value != currentSaveSlot;
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] RefreshBackupFileList: 현재 슬롯 {currentSaveSlot}의 백업 파일 목록 가져오기 (이전 슬롯: {s_cachedSlot?.ToString() ?? "없음"})");
                if (slotChanged && s_cachedSlot.HasValue)
                {
                    UnityEngine.Debug.Log($"[GunMaster] RefreshBackupFileList: 슬롯 변경 감지 ({s_cachedSlot.Value} -> {currentSaveSlot}), 목록 새로고침");
                }
                else if (!s_cachedSlot.HasValue)
                {
                    UnityEngine.Debug.Log($"[GunMaster] RefreshBackupFileList: 캐시된 슬롯이 없음, 목록 새로고침");
                }
#endif
                
                // 백업 파일 목록 가져오기 (명시적으로 현재 슬롯 전달)
                // forceRefresh가 true이거나 슬롯이 변경되었거나 캐시에 없으면 항상 새로 가져오기
                // 슬롯이 변경되었으면 캐시를 무시하고 항상 새로 가져오기
                if (forceRefresh || slotChanged || !s_backupFileListCache.TryGetValue(currentSaveSlot, out var cachedList) || cachedList == null)
                {
                    s_backupFileList = dataManager.GetBackupFileList(currentSaveSlot);
                    // 슬롯별 목록 캐싱 (복원 시 올바른 목록을 사용하기 위해)
                    s_backupFileListCache[currentSaveSlot] = new List<(string, DateTime, long, bool)>(s_backupFileList);
                    s_cachedSlot = currentSaveSlot;
#if DEBUG
                    if (forceRefresh)
                    {
                        UnityEngine.Debug.Log($"[GunMaster] RefreshBackupFileList: 강제 새로고침 - 슬롯 {currentSaveSlot}의 목록을 새로 가져와서 캐시에 저장 ({s_backupFileList.Count}개)");
                    }
                    else
                    {
                        UnityEngine.Debug.Log($"[GunMaster] RefreshBackupFileList: 슬롯 {currentSaveSlot}의 목록을 새로 가져와서 캐시에 저장 ({s_backupFileList.Count}개)");
                    }
#endif
                }
                else
                {
                    // 캐시에서 가져오기
                    s_backupFileList = new List<(string, DateTime, long, bool)>(cachedList);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] RefreshBackupFileList: 캐시에서 슬롯 {currentSaveSlot}의 목록 사용 ({s_backupFileList.Count}개)");
#endif
                }
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] RefreshBackupFileList: 가져온 백업 파일 수: {s_backupFileList.Count} (슬롯 {currentSaveSlot})");
                if (s_backupFileList.Count > 0)
                {
                    UnityEngine.Debug.Log($"[GunMaster] RefreshBackupFileList: 첫 번째 파일: {s_backupFileList[0].FileName}");
                }
#endif
                
                // 드롭다운이 초기화되어 있으면 옵션 업데이트
                if (s_backupFileDropdown != null)
                {
                    s_backupFileDropdown.options.Clear();
                    
                    if (s_backupFileList.Count == 0)
                    {
                        s_backupFileDropdown.options.Add(new TMP_Dropdown.OptionData(L.UI.Option_NoBackupFiles));
                        s_backupFileDropdown.interactable = false;
                    }
                    else
                    {
                        foreach (var backupFile in s_backupFileList)
                        {
                            // 파일명과 날짜를 표시 (maintenance 파일은 표기 추가)
                            string maintenanceMark = backupFile.IsMaintenance ? $" [{L.UI.Option_BackupMaintenance}]" : "";
                            string displayText = $"{backupFile.BackupTime:yyyy-MM-dd HH:mm:ss}{maintenanceMark}";
                            s_backupFileDropdown.options.Add(new TMP_Dropdown.OptionData(displayText));
                        }
                        s_backupFileDropdown.interactable = true;
                        s_backupFileDropdown.value = 0; // 첫 번째 항목 선택
                    }
                    
                    s_backupFileDropdown.RefreshShownValue();
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] RefreshBackupFileList: s_backupFileDropdown이 null이지만 목록은 캐시에 저장됨");
#endif
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.RefreshBackupFileList 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
        
        /// <summary>
        /// 저장 버튼 클릭 이벤트
        /// </summary>
        private static void OnSaveButtonClick()
        {
            try
            {
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager != null)
                {
                    // 현재 슬롯 번호 가져오기
                    int currentSaveSlot = GunMaster.Helpers.SaveSlotHelper.GetCurrentSaveSlot();
                    
                    // 저장 (백업 생성 포함)
                    dataManager.SaveData(force: true, saveSlot: currentSaveSlot, createBackup: true);
                    
                    // 백업 파일 목록 새로고침 (백업 파일 생성 후이므로 강제 새로고침)
                    RefreshBackupFileList(forceRefresh: true);
                    
                    // 성공 메시지 표시
                    Duckov.UI.NotificationText.Push(L.UI.Option_BackupSaveSuccess);
                }
                else
                {
                    Duckov.UI.NotificationText.Push(L.UI.Option_BackupSaveFailed);
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.OnSaveButtonClick 오류: {ex.Message}\n{ex.StackTrace}");
                
                // 실패 메시지 표시
                Duckov.UI.NotificationText.Push(L.UI.Option_BackupSaveFailed);
            }
        }
        
        /// <summary>
        /// 복원 버튼 클릭 이벤트
        /// </summary>
        private static void OnRestoreButtonClick()
        {
            var modBehaviour = UnityEngine.Object.FindObjectOfType<GunMaster.ModBehaviour>();
            
            try
            {
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager == null)
                {
                    Duckov.UI.NotificationText.Push(L.UI.Option_BackupRestoreFailed);
                    return;
                }
                
                // 현재 슬롯 번호 가져오기 (복원 시 올바른 슬롯의 목록 사용)
                GunMaster.Helpers.SaveSlotHelper.ClearCache();
                int currentSaveSlot = GunMaster.Helpers.SaveSlotHelper.GetCurrentSaveSlot();
                
                // 현재 슬롯의 백업 파일 목록 가져오기 (캐시에서 가져오거나 새로 가져오기)
                List<(string FileName, DateTime BackupTime, long FileSize, bool IsMaintenance)> currentSlotBackupList;
                if (s_backupFileListCache.TryGetValue(currentSaveSlot, out var cachedList) && cachedList != null)
                {
                    currentSlotBackupList = cachedList;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnRestoreButtonClick: 캐시에서 슬롯 {currentSaveSlot}의 백업 파일 목록 사용 ({currentSlotBackupList.Count}개)");
#endif
                }
                else
                {
                    // 캐시에 없으면 새로 가져오기
                    currentSlotBackupList = dataManager.GetBackupFileList(currentSaveSlot);
                    s_backupFileListCache[currentSaveSlot] = new List<(string, DateTime, long, bool)>(currentSlotBackupList);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] OnRestoreButtonClick: 슬롯 {currentSaveSlot}의 백업 파일 목록 새로 가져옴 ({currentSlotBackupList.Count}개)");
#endif
                }
                
                // 선택된 백업 파일 확인
                if (s_backupFileDropdown == null || currentSlotBackupList.Count == 0)
                {
                    // 백업 파일이 없음
                    Duckov.UI.NotificationText.Push(L.UI.Option_NoBackupFiles);
                    return;
                }
                
                int selectedIndex = s_backupFileDropdown.value;
                if (selectedIndex < 0 || selectedIndex >= currentSlotBackupList.Count)
                {
                    Duckov.UI.NotificationText.Push(L.UI.Option_BackupRestoreFailed);
                    return;
                }
                
                // 선택된 백업 파일로 복원 (현재 슬롯의 목록에서 가져오기)
                var selectedBackup = currentSlotBackupList[selectedIndex];
                bool success = dataManager.RestoreFromBackup(selectedBackup.FileName);
                
                // 백업 파일 목록 새로고침 (복원 후 목록이 변경될 수 있음)
                RefreshBackupFileList();
                
                // 결과 메시지 표시
                if (success)
                {
                    Duckov.UI.NotificationText.Push(L.UI.Option_BackupRestoreSuccess);
                }
                else
                {
                    Duckov.UI.NotificationText.Push(L.UI.Option_BackupRestoreFailed);
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencySettings.OnRestoreButtonClick 오류: {ex.Message}\n{ex.StackTrace}");
                
                // 실패 메시지 표시
                Duckov.UI.NotificationText.Push(L.UI.Option_BackupRestoreFailed);
            }
        }
    }
}

