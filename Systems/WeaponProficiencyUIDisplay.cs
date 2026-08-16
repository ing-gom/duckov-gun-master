using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FX;
using Duckov;
using Duckov.UI;
using Duckov.Utilities;
using ItemStatsSystem;
using GunMaster.Helpers;
using SodaCraft.Localizations;

namespace GunMaster.Systems
{
    /// <summary>
    /// 총기 숙련도 스탯 UI 표시 시스템
    /// ItemHoveringUI 이벤트를 사용하여 스탯 변화량을 표시합니다.
    /// </summary>
    public class WeaponProficiencyUIDisplay
    {
        private static WeaponProficiencyUIDisplay? _instance;
        public static WeaponProficiencyUIDisplay Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new WeaponProficiencyUIDisplay();
                }
                return _instance;
            }
        }

        // 수정된 텍스트 컴포넌트 추적 (복원용) - 아이템 ID별로 관리
        private Dictionary<int, Dictionary<TextMeshProUGUI, string>> _originalTextsByItem = new Dictionary<int, Dictionary<TextMeshProUGUI, string>>();
        
        // 수정된 아이템 이름 텍스트 추적 (복원용)
        private TextMeshProUGUI? _itemNameTextComponent = null;
        private string? _originalItemName = null;
        private int? _currentItemId = null; // 현재 표시 중인 아이템 ID 추적
        
        // 경험치 게이지 표시 여부 추적 (최초 1회만 표시)
        private int? _displayedProficiencyItemId = null;
        
        // 현재 처리 중인지 추적 (중복 실행 방지)
        private bool _isProcessing = false;
        
        // 실행 중인 코루틴 추적 (중단용)
        private Coroutine? _displayNameCoroutine = null;
        private Coroutine? _modifyStatsCoroutine = null;
        
        // 경험치 증가 표시를 위한 변수 (아이템 호버 UI용)
        private Dictionary<int, (int xpGain, float displayTime)> _xpGainDisplay = new Dictionary<int, (int, float)>();
        private const float XP_GAIN_DISPLAY_DURATION = 2.0f; // 경험치 증가 표시 지속 시간 (초)
        
        // 같은 프레임 내 경험치 합산을 위한 변수 (PopText 사용으로 OnGUI 방식 제거)
        private Dictionary<int, (int totalXP, float lastUpdateTime, string weaponName)> _pendingXPGain = new Dictionary<int, (int, float, string)>();
        private const float XP_MERGE_WINDOW = 0.1f; // 0.1초 내 경험치는 합산
        
        // 이전에 표시되었던 아이템 ID (패널이 사라질 때 복원용)
        private int? _previousDisplayedItemId = null;

        // 스탯 이름 패턴 캐시
        private Dictionary<string, int>? _cachedStatNamePatterns = null;
        
        // 변경하면 안 되는 텍스트 패턴 (Var_* 및 Stat_* 값들) - 로컬라이징에서 동적으로 로드
        private HashSet<string>? _protectedTextPatterns = null;
        
        // 보호할 키값 목록 (Var_* 및 Stat_* 키값들 - 로컬라이징에서 가져올 키들)
        // Var_*: 게임 변수 값들 (현재 장탄수, 구경, 출처 등)
        // Stat_*: 강화에서 제외된 스탯들 (치명타율, 폭발 데미지 등)
        // 이동 관련 스탯(MoveSpeedMultiplier, AdsWalkSpeedMultiplier)은 이제 강화 가능하므로 보호 목록에서 제외
        private static readonly string[] ProtectedKeys = new[]
        {
            // Var_* 키값들 (게임 변수)
            "Var_BulletCount",      // 현재 장탄수
            "Var_Caliber",           // 구경
            "Var_ItemFromInfo",      // 출처
            
            // Stat_* 키값들 (강화에서 제외된 스탯들 - ExcludedStats와 동일)
            "Stat_CritRate",                  // 치명타율
            "Stat_ExplosionDamageMultiplier" // 폭발 데미지 배율
        };

        private WeaponProficiencyUIDisplay()
        {
            // 보호된 텍스트 패턴 초기화 (로컬라이징에서 로드)
            LoadProtectedTextPatterns();
        }
        
        
        /// <summary>
        /// 로컬라이징에서 보호된 텍스트 패턴 로드 (Var_* 및 Stat_* 키값들)
        /// </summary>
        private void LoadProtectedTextPatterns()
        {
            _protectedTextPatterns = new HashSet<string>();
            
            foreach (var key in ProtectedKeys)
            {
                // 로컬라이징에서 텍스트 가져오기
                string? localizedText = StatLocalizationHelper.GetGameLocalizedText(key);
                
                if (!string.IsNullOrEmpty(localizedText) && localizedText != key)
                {
                    // 로컬라이즈된 텍스트 추가
                    _protectedTextPatterns.Add(localizedText);
                    
                    // 공백 제거 버전도 추가
                    string noSpaceText = localizedText.Replace(" ", "");
                    if (noSpaceText != localizedText)
                    {
                        _protectedTextPatterns.Add(noSpaceText);
                    }
                    
                    // 백슬래시 제거 버전도 추가
                    string normalizedText = localizedText.Replace("\\", "");
                    if (normalizedText != localizedText)
                    {
                        _protectedTextPatterns.Add(normalizedText);
                    }
                    
}
            }
            
            // ExcludedStats에 있는 스탯들도 보호된 패턴에 추가 (이중 보호)
            // Stat_* 키값으로 변환하여 로컬라이징에서 가져오기
            foreach (int excludedStatHash in StatBoostSystem.ExcludedStats)
            {
                // 스탯 해시를 Stat_* 키값으로 변환 시도
                string? statKey = GetStatKeyFromHash(excludedStatHash);
                if (!string.IsNullOrEmpty(statKey))
                {
                    string? localizedText = StatLocalizationHelper.GetGameLocalizedText(statKey);
                    if (!string.IsNullOrEmpty(localizedText) && localizedText != statKey)
                    {
                        _protectedTextPatterns.Add(localizedText);
                        
                        // 공백 제거 버전도 추가
                        string noSpaceText = localizedText.Replace(" ", "");
                        if (noSpaceText != localizedText)
                        {
                            _protectedTextPatterns.Add(noSpaceText);
                        }
                        
                        // 백슬래시 제거 버전도 추가
                        string normalizedText = localizedText.Replace("\\", "");
                        if (normalizedText != localizedText)
                        {
                            _protectedTextPatterns.Add(normalizedText);
                        }
                        
}
                }
            }
            
        }
        
        /// <summary>
        /// 스탯 증가량 포맷팅 (0.001 미만은 0으로 표시, 0.01 이상은 소수점 2자리)
        /// </summary>
        private string FormatStatBoostValue(float absoluteValue)
        {
            // 0.001 미만의 값은 0으로 간주 (초기화 후 또는 강화가 없는 경우)
            if (absoluteValue < 0.001f)
            {
                return "0";
            }
            // 0.01 미만: 소수점 3자리까지 표시
            if (absoluteValue < 0.01f)
            {
                return absoluteValue.ToString("F3");
            }
            // 0.01 이상: 소수점 2자리까지 표시
            return absoluteValue.ToString("F2");
        }
        
        private string? GetStatKeyFromHash(int statHash)
        {
            // StatLocalizationHelper의 실제 해시 매핑을 사용하여 역으로 검색
            string? statKey = StatLocalizationHelper.GetStatKeyFromHash(statHash);
            if (!string.IsNullOrEmpty(statKey))
            {
                return statKey;
            }
            
            // 폴백: 알려진 스탯 해시 -> Stat_* 키값 매핑 (GetHashCode 사용, 호환성 유지)
            var hashToKeyMap = new Dictionary<int, string>
            {
                { "Damage".GetHashCode(), "Stat_Damage" },
                { "CritDamageFactor".GetHashCode(), "Stat_CritDamageFactor" },
                { "CritRate".GetHashCode(), "Stat_CritRate" },
                { "ReloadTime".GetHashCode(), "Stat_ReloadTime" },
                { "BulletDistance".GetHashCode(), "Stat_BulletDistance" },
                { "BulletSpeed".GetHashCode(), "Stat_BulletSpeed" },
                { "ArmorPiercing".GetHashCode(), "Stat_ArmorPiercing" },
                { "MoveSpeedMultiplier".GetHashCode(), "Stat_MoveSpeedMultiplier" },
                { "AdsWalkSpeedMultiplier".GetHashCode(), "Stat_AdsWalkSpeedMultiplier" },
                { "ShootSpeed".GetHashCode(), "Stat_ShootSpeed" },
                { "Capacity".GetHashCode(), "Stat_Capacity" },
                { "SoundRange".GetHashCode(), "Stat_SoundRange" },
                { "ADSTime".GetHashCode(), "Stat_ADSTime" },
                { "ScatterFactor".GetHashCode(), "Stat_ScatterFactor" },
                { "ScatterFactorADS".GetHashCode(), "Stat_ScatterFactorADS" },
                { "RecoilScaleV".GetHashCode(), "Stat_RecoilScaleV" },
                { "RecoilScaleH".GetHashCode(), "Stat_RecoilScaleH" }
            };
            
            if (hashToKeyMap.TryGetValue(statHash, out statKey))
            {
                return statKey;
            }
            
            return null;
        }

        /// <summary>
        /// 시스템 초기화 및 이벤트 구독
        /// </summary>
        public void Initialize()
        {
            try
            {
                // ItemHoveringUI 이벤트 구독
                ItemHoveringUI.onSetupItem += OnSetupItemHoveringUI;
                ItemHoveringUI.onSetupMeta += OnSetupMeta;

                // 보호된 텍스트 패턴 로드 (Var_* 값들)
                LoadProtectedTextPatterns();
                
                // 스탯 패턴 미리 빌드 및 캐싱
                BuildAndCacheStatPatterns();
                
                // 아이템 패널이 사라질 때를 감지하기 위한 코루틴 시작
                // (Unity MonoBehaviour가 필요하므로 다른 방법 사용)
                // 대신 OnSetupItemHoveringUI에서 이전 아이템 ID를 추적하고,
                // 새로운 아이템이 설정될 때 이전 아이템의 텍스트를 복원

}
            catch (Exception ex)
            {
}
        }

        /// <summary>
        /// 시스템 정리 및 이벤트 구독 해제
        /// </summary>
        public void Cleanup()
        {
            try
            {
                ItemHoveringUI.onSetupItem -= OnSetupItemHoveringUI;
                ItemHoveringUI.onSetupMeta -= OnSetupMeta;
                
                // 수정된 텍스트 복원 (모든 아이템)
                RestoreOriginalTexts(null);
                
}
            catch (Exception ex)
            {
}
        }

        /// <summary>
        /// ItemHoveringUI에 아이템이 설정될 때 호출
        /// </summary>
        private void OnSetupItemHoveringUI(ItemHoveringUI uiInstance, Item item)
        {
            if (item == null || uiInstance == null)
                return;
            
            try
            {
// 이전에 표시되었던 아이템 ID 업데이트
                _previousDisplayedItemId = _currentItemId;
                
                // 새로운 아이템이 설정될 때 이전 아이템의 텍스트를 먼저 복원 (중복 방지)
                if (_previousDisplayedItemId.HasValue && _previousDisplayedItemId.Value != item.TypeID)
                {
                    // 처리 중 플래그 리셋 (이전 코루틴이 중단되도록)
                    _isProcessing = false;
                    
                    // 실행 중인 코루틴 중단
                    if (uiInstance != null && uiInstance.gameObject != null)
                    {
                        if (_displayNameCoroutine != null)
                        {
                            uiInstance.StopCoroutine(_displayNameCoroutine);
                            _displayNameCoroutine = null;
                        }
                        if (_modifyStatsCoroutine != null)
                        {
                            uiInstance.StopCoroutine(_modifyStatsCoroutine);
                            _modifyStatsCoroutine = null;
                        }
                    }
                    
                    // ItemPropertiesDisplay를 다시 초기화하여 이전 아이템의 모든 텍스트를 완전히 제거
                    ResetItemPropertiesDisplay(uiInstance, item);
                    
                    // 이전 아이템의 원본 텍스트 딕셔너리에서 제거 (메모리 정리)
                    if (_originalTextsByItem.ContainsKey(_previousDisplayedItemId.Value))
                    {
                        _originalTextsByItem.Remove(_previousDisplayedItemId.Value);
                    }
                }
                
                // 아이템 표시가 시작될 때 아이템 이름 상태 초기화
                // 이전 총기의 정보가 남아있어서 잘못된 매핑이 발생하는 것을 방지
                ClearItemNameText();
                
                // 이미 처리 중이면 중복 실행 방지
                if (_isProcessing)
                {
return;
                }
                
                // 현재 아이템 ID 업데이트
                _currentItemId = item.TypeID;
                
                // 아이템 이름 정보 초기화
                _itemNameTextComponent = null;
                _originalItemName = null;
                _displayedProficiencyItemId = null; // 새 아이템 호버 시 표시 플래그 초기화
                
                // 무기 이름에 숙련도 표시 (지연 실행 - UI 레이아웃이 완전히 구성될 때까지 대기)
                if (uiInstance != null && uiInstance.gameObject != null)
                {
                    _displayNameCoroutine = uiInstance.StartCoroutine(DisplayProficiencyOnItemNameDelayed(uiInstance, item));
                }
                
                // 스탯 텍스트 수정 코루틴 시작
                if (uiInstance != null && uiInstance.gameObject != null)
                {
                    _modifyStatsCoroutine = uiInstance.StartCoroutine(ModifyStatTextsDelayed(uiInstance, item));
                }
                
                // 경험치 변경은 RefreshItemDisplay를 통해 처리됨 (WeaponProficiencySystem에서 호출)
            }
            catch (Exception ex)
            {
_isProcessing = false;
            }
        }

        /// <summary>
        /// 지연 후 아이템 이름에 숙련도 표시 (UI 레이아웃이 완전히 구성될 때까지 대기)
        /// </summary>
        private IEnumerator DisplayProficiencyOnItemNameDelayed(ItemHoveringUI uiInstance, Item item)
        {
            // 한 프레임 대기 (UI 레이아웃이 초기화될 시간 제공)
            yield return null;
            
            // 아이템이 변경되었는지 확인 (다른 아이템으로 변경되었으면 중단)
            if (item == null || (_currentItemId.HasValue && _currentItemId.Value != item.TypeID))
            {
                yield break;
            }
            
            // 추가로 약간 더 대기 (UI 렌더링 완료 대기)
            yield return new WaitForEndOfFrame();
            
            // 아이템이 변경되었는지 다시 확인
            if (item == null || (_currentItemId.HasValue && _currentItemId.Value != item.TypeID))
            {
                yield break;
            }
            
            // UI 레이아웃이 완전히 구성될 때까지 추가 대기
            yield return new WaitForSeconds(0.05f);
            
            // 아이템이 변경되었는지 다시 확인
            if (item == null || (_currentItemId.HasValue && _currentItemId.Value != item.TypeID))
            {
                yield break;
            }
            
            // 아이템 이름에 숙련도 표시
            DisplayProficiencyOnItemName(uiInstance, item);
        }

        /// <summary>
        /// 지연 후 스탯 텍스트 수정 (ItemPropertiesDisplay.Setup 완료 대기)
        /// </summary>
        private IEnumerator ModifyStatTextsDelayed(ItemHoveringUI uiInstance, Item item)
        {
            // 한 프레임 대기 (게임이 ItemPropertiesDisplay.Setup을 완료하고 보호된 텍스트를 올바른 값으로 업데이트할 시간 제공)
            yield return null;
            
            // 아이템이 변경되었는지 확인 (다른 아이템으로 변경되었으면 중단)
            if (item == null || (_currentItemId.HasValue && _currentItemId.Value != item.TypeID))
            {
                yield break;
            }
            
            // 추가로 약간 더 대기 (UI 렌더링 완료 대기)
            yield return new WaitForEndOfFrame();
            
            // 아이템이 변경되었는지 다시 확인
            if (item == null || (_currentItemId.HasValue && _currentItemId.Value != item.TypeID))
            {
                yield break;
            }
            
            // 보호된 텍스트(현재 장탄수, 출처, 구경)가 게임에서 업데이트될 시간을 더 제공
            // 다른 총기로 전환할 때 보호된 텍스트의 값이 이전 총기의 스탯 값으로 남아있을 수 있으므로
            yield return new WaitForSeconds(0.05f);
            
            // 아이템이 변경되었는지 다시 확인
            if (item == null || (_currentItemId.HasValue && _currentItemId.Value != item.TypeID))
            {
                yield break;
            }
            
            // 스탯 텍스트 수정 (코루틴으로 변경하여 빈 문자열 처리)
            yield return uiInstance.StartCoroutine(ModifyStatTextsCoroutine(uiInstance, item));
            
            // 아이템 이름 표시도 함께 실행 (최종 업데이트)
            // 레벨과 경험치바는 OnSetupItemHoveringUI에서 이미 즉시 표시되었으므로 여기서는 최종 확인만 수행
            DisplayProficiencyOnItemName(uiInstance, item);
        }

        /// <summary>
        /// ItemHoveringUI에 메타데이터가 설정될 때 호출
        /// 아이템 표시가 사라질 때 모든 상태를 초기화
        /// </summary>
        private void OnSetupMeta(ItemHoveringUI uiInstance, ItemMetaData data)
        {
// 메타데이터 설정 시 아이템 이름 상태 초기화
            // 아이템 표시가 사라질 때 이전 총기의 정보가 남아있지 않도록 함
            ClearItemNameText();
            
            _previousDisplayedItemId = _currentItemId; // 이전 아이템 ID 저장
            _currentItemId = null; // 메타데이터로 변경되면 현재 아이템 ID 초기화
            _displayedProficiencyItemId = null; // 표시 완료 플래그 초기화
        }

        /// <summary>
        /// ItemHoveringUI의 모든 스탯 텍스트를 찾아서 수정 (코루틴 버전)
        /// 빈 문자열이 있을 때 값이 표시될 때까지 재시도
        /// </summary>
        private IEnumerator ModifyStatTextsCoroutine(ItemHoveringUI uiInstance, Item item)
        {
if (uiInstance == null || item == null)
            {
_isProcessing = false;
                yield break;
            }
            
            // 현재 아이템이 맞는지 확인 (다른 아이템으로 변경되었으면 중단)
            if (_currentItemId.HasValue && _currentItemId.Value != item.TypeID)
            {
_isProcessing = false;
                yield break;
            }

            // 이미 처리 중이면 중복 실행 방지
            if (_isProcessing)
            {
yield break;
            }

            _isProcessing = true;
            
            // 현재 아이템이 맞는지 확인
            if (_currentItemId.HasValue && _currentItemId.Value != item.TypeID)
            {
                _isProcessing = false;
                yield break;
            }
            
            // 무기인지 확인 (총기 또는 근접 무기)
            if (!GunHelper.IsWeapon(item))
            {
                _isProcessing = false;
                yield break;
            }

            // 숙련도 데이터 가져오기
            var dataManager = WeaponProficiencyDataManager.Instance;
            
            // 먼저 저장된 데이터에서 매칭 시도 (올바른 총기 인스턴스의 데이터를 가져오기 위해)
            var allSavedData = dataManager.GetAllProficiencyData();
            string? matchedUniqueId = null;
            
            // 같은 TypeID의 모든 저장된 데이터를 수집하여 한 번에 매칭 시도
            // (여러 총기 인스턴스가 있을 때 가장 정확한 매칭을 찾기 위해)
            var sameTypeIdUniqueIds = new List<string>();
            foreach (var kvp in allSavedData)
            {
                if (kvp.Value.itemId == item.TypeID)
                {
                    sameTypeIdUniqueIds.Add(kvp.Key);
                }
            }
            
            // 같은 TypeID의 데이터가 있으면 매칭 시도
            if (sameTypeIdUniqueIds.Count > 0)
            {
                // 모든 후보를 한 번에 전달하여 가장 정확한 매칭 찾기
                matchedUniqueId = GunMaster.Helpers.ItemUniqueIdMatcher.FindMatchingUniqueId(
                    item, sameTypeIdUniqueIds, dataManager);
            }
            
            // 매칭된 uniqueId가 있으면 사용, 없으면 새로 생성
            string uniqueId = matchedUniqueId ?? GunMaster.Helpers.ItemUniqueIdHelper.GetUniqueIdWithLocationCheck(item, dataManager);
            
            // 현재 아이템 위치 확인
            string currentLocation = GunMaster.Helpers.ItemLocationHelper.GetItemLocation(item);
            WeaponProficiencyFullData? fullData = null;
            
            // 1단계: 뱃지 부여 시 매핑한 런타임 데이터 확인
            fullData = dataManager.GetRuntimeProficiencyData(item);
            
            // 2단계: 런타임 데이터가 없으면 ItemUniqueIdMatcher로 정확한 매칭 시도
            if (fullData == null && !string.IsNullOrEmpty(matchedUniqueId))
            {
                // 매칭된 uniqueId에서 location 추출
                string matchedLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(matchedUniqueId);
                
                // uniqueId 자체가 location 형식일 수도 있으므로 확인
                if (string.IsNullOrEmpty(matchedLocation) || matchedLocation == "Unknown")
                {
                    // uniqueId가 이미 location 형식인지 확인
                    if (matchedUniqueId.StartsWith("Slot_") || matchedUniqueId.StartsWith("Inv_") || 
                        matchedUniqueId.StartsWith("Storage_") || matchedUniqueId.StartsWith("Container_"))
                    {
                        matchedLocation = matchedUniqueId;
                    }
                    else
                    {
                        // uniqueId에서 location을 추출할 수 없으면 uniqueId를 직접 사용
                        matchedLocation = matchedUniqueId;
                    }
                }
                
                // location 기반 데이터 찾기
                var matchedLocationData = dataManager.GetWeaponProficiencyFullData(matchedLocation);
                if (matchedLocationData != null && matchedLocationData.itemId == item.TypeID)
                {
                    // 위치 기반 데이터를 런타임 객체 주소와 매핑
                    dataManager.MapLocationDataToRuntimeObject(item, matchedLocation);
                    fullData = dataManager.GetRuntimeProficiencyData(item);
                }
            }
            
            // 3단계: 매칭 실패 시 현재 위치의 데이터 확인
            if (fullData == null)
            {
                // 현재 위치의 데이터 찾기
                var locationData = dataManager.GetWeaponProficiencyFullData(currentLocation);
                if (locationData != null && locationData.itemId == item.TypeID)
                {
                    // 위치 기반 데이터를 런타임 객체 주소와 매핑
                    dataManager.MapLocationDataToRuntimeObject(item, currentLocation);
                    fullData = dataManager.GetRuntimeProficiencyData(item);
                }
            }
            
            // 4단계: 여전히 없으면 위치가 정확히 일치하는 데이터만 찾기 (Unknown 제외)
            if (fullData == null)
            {
                // allSavedData는 이미 위에서 선언되었으므로 재사용
                foreach (var kvp in allSavedData)
                {
                    var savedData = kvp.Value;
                    if (savedData != null && savedData.itemId == item.TypeID)
                    {
                        // 저장된 데이터의 위치 추출
                        string savedDataLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(kvp.Key);
                        
                        // 현재 위치와 정확히 일치하는 데이터만 매핑 (Unknown 제외)
                        if (savedDataLocation == currentLocation && savedDataLocation != "Unknown")
                        {
                            dataManager.MapLocationDataToRuntimeObject(item, kvp.Key);
                            fullData = dataManager.GetRuntimeProficiencyData(item);
                            break;
                        }
                    }
                }
            }
            
            // statBoosts가 비어있지만 statBoostsList에는 데이터가 있으면 복원
            if (fullData != null)
            {
if ((fullData.statBoosts == null || fullData.statBoosts.Count == 0) && 
                    fullData.statBoostsList != null && fullData.statBoostsList.Count > 0)
                {
// statBoostsList에서 Dictionary 복원
                    var restoredStatBoosts = new Dictionary<int, float>();
                    foreach (var entry in fullData.statBoostsList)
                    {
                        if (entry != null)
                            restoredStatBoosts[entry.statHash] = entry.value;
                    }
                    fullData.statBoosts = restoredStatBoosts;
                    
                    // originalStats도 복원
                    if ((fullData.originalStats == null || fullData.originalStats.Count == 0) && 
                        fullData.originalStatsList != null && fullData.originalStatsList.Count > 0)
                    {
                        var restoredOriginalStats = new Dictionary<int, float>();
                        foreach (var entry in fullData.originalStatsList)
                        {
                            if (entry != null)
                                restoredOriginalStats[entry.statHash] = entry.value;
                        }
                        fullData.originalStats = restoredOriginalStats;
                    }
                    
                    // 복원된 데이터를 런타임 데이터에 저장
                    dataManager.SaveRuntimeProficiencyData(item, fullData);
                    
}
            }
            
            // randomBoosts와 investedBoosts를 합산하여 statBoosts 업데이트 (두 종류를 합산)
            if (fullData != null)
            {
                if (fullData.statBoosts == null)
                {
                    fullData.statBoosts = new Dictionary<int, float>();
                }
                
                // randomBoosts와 investedBoosts가 모두 있으면 합산하여 업데이트
                bool hasRandomBoosts = fullData.randomBoosts != null && fullData.randomBoosts.Count > 0;
                bool hasInvestedBoosts = fullData.investedBoosts != null && fullData.investedBoosts.Count > 0;
                bool hasExistingStatBoosts = fullData.statBoosts != null && fullData.statBoosts.Count > 0;
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine: 데이터 상태 확인 - itemId={item.TypeID}, statBoosts={fullData.statBoosts?.Count ?? 0}, randomBoosts={fullData.randomBoosts?.Count ?? 0}, investedBoosts={fullData.investedBoosts?.Count ?? 0}");
#endif
                
                // statBoosts가 비어있거나, randomBoosts/investedBoosts가 있으면 합산
                if (!hasExistingStatBoosts && (hasRandomBoosts || hasInvestedBoosts))
                {
                    // 모든 randomBoosts와 investedBoosts를 합산
                    var allStatHashes = new HashSet<int>();
                    if (hasRandomBoosts)
                    {
                        foreach (var kvp in fullData.randomBoosts)
                        {
                            allStatHashes.Add(kvp.Key);
                        }
                    }
                    if (hasInvestedBoosts)
                    {
                        foreach (var kvp in fullData.investedBoosts)
                        {
                            allStatHashes.Add(kvp.Key);
                        }
                    }
                    
                    // 각 스탯에 대해 randomBoosts + investedBoosts 합산
                    foreach (int statHash in allStatHashes)
                    {
                        float randomBoost = (fullData.randomBoosts != null && fullData.randomBoosts.ContainsKey(statHash)) 
                            ? fullData.randomBoosts[statHash] : 0f;
                        float investedBoost = (fullData.investedBoosts != null && fullData.investedBoosts.ContainsKey(statHash)) 
                            ? fullData.investedBoosts[statHash] : 0f;
                        
                        float totalBoost = randomBoost + investedBoost;
                        
                        // 0.001 미만이면 제거, 그 외에는 합산값으로 업데이트
                        if (totalBoost >= 0.001f)
                        {
                            fullData.statBoosts[statHash] = totalBoost;
                        }
                    }
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine: 합산 완료 - itemId={item.TypeID}, 합산 후 statBoosts={fullData.statBoosts?.Count ?? 0}");
#endif
                    
                    // 합산 후 데이터 저장 (statBoosts 업데이트 반영)
                    if (fullData.statBoosts.Count > 0)
                    {
                        dataManager.SaveRuntimeProficiencyData(item, fullData);
                    }
                }
                // statBoosts가 이미 있으면 그대로 사용 (ItemVariablesHelper에서 이미 합산되어 로드된 경우)
            }
            
            if (fullData == null || fullData.statBoosts == null || fullData.statBoosts.Count == 0)
            {
#if DEBUG
                bool isMeleeWeaponCoroutine = GunHelper.IsMeleeWeapon(item);
                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine: statBoosts가 비어있어 리턴 - itemId={item.TypeID}, isMeleeWeapon={isMeleeWeaponCoroutine}, fullData={fullData != null}, statBoosts={fullData?.statBoosts != null}, statBoosts.Count={fullData?.statBoosts?.Count ?? 0}");
#endif
_isProcessing = false;
                yield break;
            }

            // LayoutParent 찾기
            Transform? layoutParent = null;
            try
            {
                var layoutParentProp = typeof(ItemHoveringUI).GetProperty("LayoutParent",
                    BindingFlags.Public | BindingFlags.Instance);
                
                if (layoutParentProp != null)
                {
                    layoutParent = layoutParentProp.GetValue(uiInstance) as Transform;
                }
            }
            catch (Exception ex)
            {
_isProcessing = false;
                yield break;
            }
            
            if (layoutParent == null)
            {
                _isProcessing = false;
                yield break;
            }

            // 모든 TextMeshProUGUI 찾기
            TextMeshProUGUI[] allTextsRaw;
            try
            {
                allTextsRaw = layoutParent.GetComponentsInChildren<TextMeshProUGUI>(true);
            }
            catch (Exception ex)
            {
_isProcessing = false;
                yield break;
            }
            
            if (allTextsRaw == null || allTextsRaw.Length == 0)
            {
                _isProcessing = false;
                yield break;
            }
            
            // 중복된 GameObject 인스턴스 제거 (같은 컴포넌트가 여러 번 포함되는 경우 방지)
            var uniqueTexts = new List<TextMeshProUGUI>();
            var seenGameObjects = new HashSet<UnityEngine.GameObject>();
            
            foreach (var textComp in allTextsRaw)
            {
                if (textComp == null)
                    continue;
                    
                // 같은 GameObject 인스턴스는 한 번만 추가
                if (!seenGameObjects.Contains(textComp.gameObject))
                {
                    uniqueTexts.Add(textComp);
                    seenGameObjects.Add(textComp.gameObject);
                }
            }
            
            TextMeshProUGUI[] allTexts = uniqueTexts.ToArray();
            
// 이전에 수정된 텍스트 복원 (연속 호버 시 중복 방지)
            // 모든 강화 표시가 있는 텍스트를 먼저 복원 (현재 아이템의 텍스트는 나중에 다시 수정됨)
            // 이전 아이템의 정보가 남아있지 않도록 모든 수정된 텍스트를 강제로 복원
            int restoredCount = 0;
            int foundModifiedTextCount = 0;
            
            // 먼저 _originalTextsByItem에서 현재 아이템이 아닌 모든 항목의 텍스트 복원
            var itemsToRestore = new List<int>();
            foreach (var kvp in _originalTextsByItem)
            {
                if (kvp.Key != item.TypeID)
                {
                    itemsToRestore.Add(kvp.Key);
                }
            }
            
            foreach (var itemId in itemsToRestore)
            {
                if (_originalTextsByItem.TryGetValue(itemId, out var originalTexts))
                {
                    foreach (var kvp in originalTexts)
                    {
                        if (kvp.Key != null)
                        {
                            kvp.Key.text = kvp.Value;
                            restoredCount++;
                        }
                    }
                    _originalTextsByItem.Remove(itemId);
                }
            }
            
            // 그 다음 모든 텍스트 컴포넌트에서 강화 표시가 있는 텍스트 복원
            foreach (var textComponent in allTexts)
            {
                if (textComponent == null)
                    continue;
                
                string currentText = textComponent.text ?? "";
                // 이미 수정된 텍스트인지 확인 (강화 표시가 있는 경우)
                if (!string.IsNullOrEmpty(currentText) && 
                    currentText.Contains("<color=") && 
                    (currentText.Contains("(+") || currentText.Contains("(-")))
                {
                    foundModifiedTextCount++;
                    string restoredText = null;
                    
                    // 1단계: _originalTextsByItem에서 원본 텍스트 찾기 (현재 아이템 제외)
                    foreach (var itemDict in _originalTextsByItem)
                    {
                        if (itemDict.Key == item.TypeID)
                            continue; // 현재 아이템은 건너뛰기
                            
                        if (itemDict.Value.TryGetValue(textComponent, out string originalText))
                        {
                            restoredText = originalText;
                            itemDict.Value.Remove(textComponent);
break;
                        }
                    }
                    
                    // 2단계: _originalTextsByItem에 없으면 강화 표시를 제거하여 원본 추출
                    if (restoredText == null)
                    {
                        // <color=...> 태그와 변화량 텍스트 제거
                        restoredText = System.Text.RegularExpressions.Regex.Replace(
                            currentText,
                            @"<color=[^>]*>\([+-][^)]+\)</color>",
                            "").Trim();
                        
                        // 여전히 <color> 태그가 남아있으면 제거
                        restoredText = System.Text.RegularExpressions.Regex.Replace(
                            restoredText,
                            @"<color=[^>]*>|</color>",
                            "").Trim();
                        
}
                    
                    if (restoredText != null && restoredText != currentText)
                    {
                        textComponent.text = restoredText;
                        restoredCount++;
                    }
                }
            }
            
            // 근접 무기인지 확인
            bool isMeleeWeapon = GunHelper.IsMeleeWeapon(item);
            
            // 강화된 스탯 목록 생성
            // 근접 무기는 7개 스탯만 표시, 각 스탯당 1회씩만 반영
            var statsWithBoost = new List<(int statHash, float boostPercent)>();
            var meleeProcessedStatHashes = new HashSet<int>(); // 근접 무기용: 각 스탯당 1회만 처리
            
            foreach (var kvp in fullData.statBoosts)
            {
                // 근접 무기인 경우 7개 스탯만 필터링, 각 스탯당 1회만 처리
                if (isMeleeWeapon)
                {
                    // MeleeWeaponStats에 포함된 스탯만 표시
                    var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                    if (!meleeStats.Contains(kvp.Key))
                    {
                        continue;
                    }
                    
                    // 근접 무기는 각 스탯당 1회씩만 표시 (중복 방지)
                    if (meleeProcessedStatHashes.Contains(kvp.Key))
                    {
                        continue;
                    }
                    
                    meleeProcessedStatHashes.Add(kvp.Key);
                }
                else
                {
                    // 총기인 경우 제외된 스탯은 UI에 표시하지 않음
                    if (StatBoostSystem.ExcludedStats.Contains(kvp.Key))
                        continue;
                }
                
                statsWithBoost.Add((kvp.Key, kvp.Value));
            }
            
            if (statsWithBoost.Count == 0)
            {
                _isProcessing = false;
                yield break;
            }

            // 스탯 이름 패턴 가져오기
            if (_cachedStatNamePatterns == null)
                BuildAndCacheStatPatterns();
            var statNamePatterns = _cachedStatNamePatterns ?? new Dictionary<string, int>();
            
// 처리된 인덱스 추적 (중복 방지)
            HashSet<int> processedIndices = new HashSet<int>();
            
            // 처리된 스탯 해시 추적 (같은 스탯 해시는 한 번만 처리)
            HashSet<int> processedStatHashes = new HashSet<int>();
            
            // DuckBlessingCurse 방식: 보호된 값 인덱스를 사용하지 않음
            // 대신 스탯 이름 매칭 시 보호된 텍스트인지 확인

            // 디버그: 모든 텍스트 컴포넌트 내용 출력
// "대미지"부터 "수직/수평 반동" 사이의 범위 찾기
            int startIndex = -1;
            int endIndex = allTexts.Length;
            string? localizedDamage = StatLocalizationHelper.GetGameLocalizedText("Stat_Damage");
            string? localizedRecoilH = StatLocalizationHelper.GetGameLocalizedText("Stat_RecoilScaleH");    
            
            for (int i = 0; i < allTexts.Length; i++)
            {
                var textComp = allTexts[i];
                if (textComp == null)
                    continue;

                string text = textComp.text?.Trim() ?? "";

                // "대미지" 찾기 (시작 인덱스)
                if (startIndex == -1 && text.Equals(localizedDamage, StringComparison.OrdinalIgnoreCase))
                {
                    startIndex = Math.Max(0, i - 2); // 음수 방지
                }

                // "수직 반동" 또는 "수평 반동" 찾기 (종료 인덱스)
                if (
                    text.Equals(localizedRecoilH, StringComparison.OrdinalIgnoreCase))
                {
                    endIndex = Math.Min(allTexts.Length, i + 1); // 배열 범위 초과 방지
                    break;
                }
            }
            
            // "대미지"를 찾지 못했으면 전체 범위 사용
            if (startIndex == -1)
                startIndex = 0;
            
            // startIndex가 배열 범위를 벗어나지 않도록 보정
            startIndex = Math.Max(0, Math.Min(startIndex, allTexts.Length - 1));
            endIndex = Math.Min(endIndex, allTexts.Length);
            
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine: 검색 범위 - startIndex={startIndex}, endIndex={endIndex}, allTexts.Length={allTexts.Length}, isMeleeWeapon={isMeleeWeapon}");
#endif
            
            // 스탯 이름과 값 매칭 및 수정 (대미지부터 수직/수평 반동 사이만)
            for (int i = startIndex; i < endIndex; i++)
            {
                // 아이템이 변경되었는지 확인
                if (item == null || (_currentItemId.HasValue && _currentItemId.Value != item.TypeID))
                {
                    _isProcessing = false;
                    yield break;
                }
                    
                    if (processedIndices.Contains(i))
                        continue;
                    
                    // DuckBlessingCurse 방식: 보호된 값 인덱스를 사용하지 않음
                    // 대신 스탯 이름이 보호된 텍스트인지 확인

                    var textComponent = allTexts[i];
                    if (textComponent == null)
                        continue;

                    string originalText = textComponent.text?.Trim() ?? "";
                    if (string.IsNullOrEmpty(originalText))
                        continue;
                    
                    // Rich Text 태그 제거 (매칭 전에 정리)
                    string cleanOriginalText = System.Text.RegularExpressions.Regex.Replace(
                        originalText, 
                        @"<[^>]+>", 
                        "").Trim();

                    // 이미 변화량이 추가된 텍스트는 건너뛰기 (중복 방지)
                    if (originalText.Contains("<color=") && (originalText.Contains("(+") || originalText.Contains("(-")))
                    {
                        continue;
                    }
                    
                    // 보호된 텍스트 패턴은 건드리지 않음
                    if (IsProtectedText(originalText, isMeleeWeapon))
                    {
                        continue;
                    }

                    // +2 인덱스부터는 텍스트 매칭 무시 (너무 뒤쪽은 건드리지 않음)
                    if (i >= allTexts.Length - 2)
                        continue;

                    // 스탯 이름 패턴 매칭
                    int? matchedStatHash = null;
                    float? matchedBoost = null;
                    
                    // 정확한 텍스트 매칭 - statsWithBoost에 포함된 스탯만 확인 (강화된 스탯만 처리)
                    foreach (var boostData in statsWithBoost)
                    {
                        // 근접 무기인 경우 MeleeWeaponStats에 포함된 스탯은 제외하지 않음
                        if (isMeleeWeapon)
                        {
                            var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                            if (!meleeStats.Contains(boostData.statHash))
                            {
                                // 근접 무기인데 MeleeWeaponStats에 포함되지 않은 스탯은 건너뛰기
                                continue;
                            }
                        }
                        else
                        {
                            // 총기인 경우 제외된 스탯은 건너뛰기
                            if (StatBoostSystem.ExcludedStats.Contains(boostData.statHash))
                            {
                                continue;
                            }
                        }
                        
                        // 특수 케이스: 탄속과 장전 시간만 특수 처리
                        // BulletSpeed: 로컬라이제이션 + 추가 변형 ("탄속", "탄환 속도", "Bullet Speed" 등)
                        if (boostData.statHash == "BulletSpeed".GetHashCode())
                        {
                            // 로컬라이즈된 이름 먼저 확인
                            string? bulletSpeedKey = GetStatKeyFromHash(boostData.statHash);
                            bool matchedByLocalization = false;
                            if (!string.IsNullOrEmpty(bulletSpeedKey))
                            {
                                string? localizedBulletSpeed = StatLocalizationHelper.GetGameLocalizedText(bulletSpeedKey);
                                if (!string.IsNullOrEmpty(localizedBulletSpeed) && 
                                    (originalText.Equals(localizedBulletSpeed, StringComparison.OrdinalIgnoreCase) ||
                                     cleanOriginalText.Equals(localizedBulletSpeed, StringComparison.OrdinalIgnoreCase)))
                                {
                                    matchedByLocalization = true;
                                }
                            }
                            
                            // 로컬라이제이션 매칭 실패 시 추가 변형 확인
                            if (!matchedByLocalization)
                            {
                                if (originalText.Equals("탄속", StringComparison.OrdinalIgnoreCase) ||
                                    cleanOriginalText.Equals("탄속", StringComparison.OrdinalIgnoreCase) ||
                                    originalText.Equals("Bullet Speed", StringComparison.OrdinalIgnoreCase) ||
                                    originalText.Equals("탄환 속도", StringComparison.OrdinalIgnoreCase) ||
                                    originalText.Equals("탄환속도", StringComparison.OrdinalIgnoreCase))
                                {
                                    matchedStatHash = boostData.statHash;
                                    matchedBoost = boostData.boostPercent;
                                    break;
                                }
                            }
                            else
                            {
                                matchedStatHash = boostData.statHash;
                                matchedBoost = boostData.boostPercent;
                                break;
                            }
                            continue; // 특수 케이스 처리했으므로 다음 스탯으로
                        }
                        
                        // ReloadTime: 로컬라이제이션 + 추가 변형 ("장전 시간", "재장전 시간", "Reload Time" 등)
                        if (boostData.statHash == "ReloadTime".GetHashCode())
                        {
                            // 보호된 패턴이 포함되어 있으면 매칭하지 않음
                            if (!IsProtectedText(originalText, isMeleeWeapon))
                            {
                                // 로컬라이즈된 이름 먼저 확인
                                string? reloadTimeKey = GetStatKeyFromHash(boostData.statHash);
                                bool matchedByLocalization = false;
                                if (!string.IsNullOrEmpty(reloadTimeKey))
                                {
                                    string? localizedReloadTime = StatLocalizationHelper.GetGameLocalizedText(reloadTimeKey);
                                    if (!string.IsNullOrEmpty(localizedReloadTime) && 
                                        (originalText.Equals(localizedReloadTime, StringComparison.OrdinalIgnoreCase) ||
                                         cleanOriginalText.Equals(localizedReloadTime, StringComparison.OrdinalIgnoreCase)))
                                    {
                                        matchedByLocalization = true;
                                    }
                                }
                                
                                // 로컬라이제이션 매칭 실패 시 추가 변형 확인
                                if (!matchedByLocalization)
                                {
                                    if (originalText.Equals("장전 시간", StringComparison.OrdinalIgnoreCase) ||
                                        cleanOriginalText.Equals("장전 시간", StringComparison.OrdinalIgnoreCase) ||
                                        originalText.Equals("재장전 시간", StringComparison.OrdinalIgnoreCase) ||
                                        originalText.Equals("장전시간", StringComparison.OrdinalIgnoreCase) ||
                                        originalText.Equals("재장전시간", StringComparison.OrdinalIgnoreCase) ||
                                        originalText.Equals("Reload Time", StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
                                        break;
                                    }
                                }
                                else
                                {
                                    matchedStatHash = boostData.statHash;
                                    matchedBoost = boostData.boostPercent;
                                    break;
                                }
                            }
                            continue; // 특수 케이스 처리했으므로 다음 스탯으로
                        }
                        
                        // 이동속도 관련 스탯 해시 확인
                        int moveSpeedMultiplierHash = "MoveSpeedMultiplier".GetHashCode();
                        int adsWalkSpeedMultiplierHash = "AdsWalkSpeedMultiplier".GetHashCode();
                        bool isMoveSpeedStat = (boostData.statHash == moveSpeedMultiplierHash || boostData.statHash == adsWalkSpeedMultiplierHash);
                        
                        // 일반 스탯: statNamePatterns에서 스탯 이름 가져오기
                        // 여러 패턴이 있을 수 있으므로 (예: "이동 속도 계수", "이동 속도 배율") 모든 패턴을 확인
                        string? statName = null;
                        if (statNamePatterns.ContainsValue(boostData.statHash))
                        {
                            // 먼저 originalText나 cleanOriginalText와 직접 매칭되는 패턴을 찾기
                            var matchingPattern = statNamePatterns.FirstOrDefault(p => 
                                p.Value == boostData.statHash && 
                                (originalText.Equals(p.Key, StringComparison.OrdinalIgnoreCase) ||
                                 cleanOriginalText.Equals(p.Key, StringComparison.OrdinalIgnoreCase)));
                            
                            if (!string.IsNullOrEmpty(matchingPattern.Key))
                            {
                                statName = matchingPattern.Key;
                            }
                            else
                            {
                                // 직접 매칭이 안 되면 첫 번째 패턴 사용
                                statName = statNamePatterns.FirstOrDefault(p => p.Value == boostData.statHash).Key;
                            }
#if DEBUG
                            if (isMoveSpeedStat)
                            {
                                string boostStatName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash) ?? $"Stat_{boostData.statHash}";
                                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine (첫 번째 루프): {boostStatName} (해시:{boostData.statHash})이 statNamePatterns에서 발견됨: '{statName}'");
                            }
#endif
                        }
                        
                        // 최적화: 대미지 스탯의 경우 관련 텍스트가 포함된 경우에만 매칭 시도
                        bool isDamageStat = boostData.statHash == -2024040277; // Damage 해시
                        
                        if (isDamageStat)
                        {
                            // 대미지 관련 텍스트가 없으면 매칭 시도 건너뛰기
                            if (!originalText.Contains("대미지") && !cleanOriginalText.Contains("대미지") &&
                                !originalText.Contains("Damage") && !cleanOriginalText.Contains("Damage") &&
                                !originalText.Contains("데미지") && !cleanOriginalText.Contains("데미지"))
                            {
                                continue;
                            }
                        }
                        
                        // statNamePatterns에 없으면 StatLocalizationHelper에서 가져오기
                        if (string.IsNullOrEmpty(statName))
                        {
                            statName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash);
#if DEBUG
                            if (isMoveSpeedStat)
                            {
                                string boostStatName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash) ?? $"Stat_{boostData.statHash}";
                                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine (첫 번째 루프): {boostStatName} (해시:{boostData.statHash})이 statNamePatterns에 없어 StatLocalizationHelper에서 가져옴: '{statName}'");
                            }
#endif
                        }
                        
                        if (!string.IsNullOrEmpty(statName) && statName != $"Stat_{boostData.statHash}")
                        {
#if DEBUG
                            if (isMoveSpeedStat)
                            {
                                string boostStatName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash) ?? $"Stat_{boostData.statHash}";
                                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine (첫 번째 루프): {boostStatName} 매칭 시도 - statName='{statName}', originalText='{originalText}', cleanOriginalText='{cleanOriginalText}'");
                            }
#endif
                            if (originalText.Equals(statName, StringComparison.OrdinalIgnoreCase) ||
                                cleanOriginalText.Equals(statName, StringComparison.OrdinalIgnoreCase))
                            {
                                matchedStatHash = boostData.statHash;
                                matchedBoost = boostData.boostPercent;
#if DEBUG
                                if (isMoveSpeedStat)
                                {
                                    string boostStatName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash) ?? $"Stat_{boostData.statHash}";
                                    UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine (첫 번째 루프): {boostStatName} (해시:{boostData.statHash}) 매칭 성공! 강화량: {boostData.boostPercent:F2}%");
                                }
#endif
break;
                            }
#if DEBUG
                            else if (isMoveSpeedStat)
                            {
                                string boostStatName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash) ?? $"Stat_{boostData.statHash}";
                                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine (첫 번째 루프): {boostStatName} 매칭 실패 - statName='{statName}' != originalText='{originalText}' && cleanOriginalText='{cleanOriginalText}'");
                            }
#endif
                        }
                        
                        // statNamePatterns의 모든 패턴을 확인하여 매칭 시도 (한국어 패치 변형 지원)
                        if (matchedStatHash == null && statNamePatterns.ContainsValue(boostData.statHash))
                        {
                            foreach (var patternPair in statNamePatterns)
                            {
                                if (patternPair.Value == boostData.statHash)
                                {
                                    string patternKey = patternPair.Key;
                                    if (originalText.Equals(patternKey, StringComparison.OrdinalIgnoreCase) ||
                                        cleanOriginalText.Equals(patternKey, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
#if DEBUG
                                        if (isMoveSpeedStat)
                                        {
                                            string boostStatName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash) ?? $"Stat_{boostData.statHash}";
                                            UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine (첫 번째 루프): {boostStatName} (해시:{boostData.statHash}) 패턴 매칭 성공! 패턴='{patternKey}', 강화량: {boostData.boostPercent:F2}%");
                                        }
#endif
                                        break;
                                    }
                                }
                            }
                            if (matchedStatHash != null)
                                break;
                        }
                        
                        // 로컬라이제이션된 이름으로도 확인
                        string? statKey = GetStatKeyFromHash(boostData.statHash);
                        if (!string.IsNullOrEmpty(statKey))
                        {
                            string? localizedStatName = StatLocalizationHelper.GetGameLocalizedText(statKey);
                            if (!string.IsNullOrEmpty(localizedStatName) && 
                                (originalText.Equals(localizedStatName, StringComparison.OrdinalIgnoreCase) ||
                                 cleanOriginalText.Equals(localizedStatName, StringComparison.OrdinalIgnoreCase)))
                            {
                                matchedStatHash = boostData.statHash;
                                matchedBoost = boostData.boostPercent;
break;
                            }
                        }
                    }
                    
                    // 정확한 매칭 실패 시 부분 매칭 시도
                    if (!matchedStatHash.HasValue)
                    {
                        if (!IsProtectedText(originalText, isMeleeWeapon))
                        {
                            foreach (var boostData in statsWithBoost)
                            {
                                // 근접 무기인 경우 MeleeWeaponStats에 포함된 스탯은 제외하지 않음
                                if (isMeleeWeapon)
                                {
                                    var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                                    if (!meleeStats.Contains(boostData.statHash))
                                    {
                                        // 근접 무기인데 MeleeWeaponStats에 포함되지 않은 스탯은 건너뛰기
                                        continue;
                                    }
                                }
                                else
                                {
                                    // 총기인 경우 제외된 스탯은 건너뛰기
                                    if (StatBoostSystem.ExcludedStats.Contains(boostData.statHash))
                                        continue;
                                }

                                // 최적화: 대미지 스탯의 경우 관련 텍스트가 포함된 경우에만 부분 매칭 시도
                                bool isDamageStat = boostData.statHash == -2024040277; // Damage 해시
                                if (isDamageStat)
                                {
                                    // 대미지 관련 텍스트가 없으면 부분 매칭 시도 건너뛰기
                                    if (!originalText.Contains("대미지") && !cleanOriginalText.Contains("대미지") &&
                                        !originalText.Contains("Damage") && !cleanOriginalText.Contains("Damage") &&
                                        !originalText.Contains("데미지") && !cleanOriginalText.Contains("데미지"))
                                    {
                                        continue;
                                    }
                                }

                                string statName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash) ?? "";
                                if (!string.IsNullOrEmpty(statName) && statName != $"Stat_{boostData.statHash}")
                                {
                                    string normalizedText = cleanOriginalText.Replace(" ", "").Replace("\\", "");
                                    string normalizedStatName = statName.Replace(" ", "").Replace("\\", "");

                                    if (normalizedText.Equals(normalizedStatName, StringComparison.OrdinalIgnoreCase) ||
                                        originalText.Equals(statName, StringComparison.OrdinalIgnoreCase) ||
                                        cleanOriginalText.Equals(statName, StringComparison.OrdinalIgnoreCase) ||
                                        (normalizedText.Contains(normalizedStatName, StringComparison.OrdinalIgnoreCase) &&
                                         normalizedText.Length <= normalizedStatName.Length + 2))
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
                                        break;
                                    }
                                }
                                
                                // 로컬라이제이션된 이름으로 추가 매칭 시도 (Stat_* 키를 통해)
                                string? statKey = GetStatKeyFromHash(boostData.statHash);
                                if (!string.IsNullOrEmpty(statKey))
                                {
                                    string? localizedStatName = StatLocalizationHelper.GetGameLocalizedText(statKey);
                                    if (!string.IsNullOrEmpty(localizedStatName) && 
                                        localizedStatName != statKey &&
                                        (originalText.Equals(localizedStatName, StringComparison.OrdinalIgnoreCase) ||
                                         cleanOriginalText.Equals(localizedStatName, StringComparison.OrdinalIgnoreCase)))
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
                                        break;
                                    }
                                    
                                    // 정규화된 버전도 비교 (백슬래시 제거, 공백 정규화)
                                    string normalizedLocalized = localizedStatName?.Replace("\\", " ").Replace("  ", " ").Trim() ?? "";
                                    string normalizedOriginal = cleanOriginalText.Replace("\\", " ").Replace("  ", " ").Trim();
                                    if (!string.IsNullOrEmpty(normalizedLocalized) && 
                                        normalizedLocalized != statKey &&
                                        normalizedOriginal.Equals(normalizedLocalized, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    
                    // 스탯 이름이 매칭된 경우, 값 찾기 (DuckBlessingCurse 방식)
                    if (matchedStatHash.HasValue && matchedBoost.HasValue)
                    {
                        // 근접 무기인 경우 MeleeWeaponStats에 포함된 스탯은 제외하지 않음
                        if (isMeleeWeapon)
                        {
                            var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                            if (!meleeStats.Contains(matchedStatHash.Value))
                            {
                                // 근접 무기인데 MeleeWeaponStats에 포함되지 않은 스탯은 건너뛰기
                                continue;
                            }
                        }
                        else
                        {
                            // 총기인 경우 제외된 스탯은 건너뛰기
                            if (StatBoostSystem.ExcludedStats.Contains(matchedStatHash.Value))
                            {
                                continue;
                            }
                        }
                        
                        // 스탯 이름이 매칭되면 바로 처리
                        // 주의: processedStatHashes는 값 텍스트를 성공적으로 찾았을 때만 추가
                        // 스탯 이름만 매칭되고 값 텍스트를 찾지 못한 경우는 다시 시도 가능
                        
                        // 주의: 스탯 이름 인덱스는 값 인덱스를 찾은 후에만 processedIndices에 추가 (값을 찾지 못하면 다시 시도 가능)
                        
                        // 대미지 스탯인지 확인 (디버그 로그용)
                        bool isDamageStat = matchedStatHash.Value == -2024040277; // Damage 해시
                        
                        bool valueFound = false;
                        // 수직/수평 반동의 경우 값 텍스트 확인을 위해 offset 범위 확장
                        int recoilVHash = "RecoilScaleV".GetHashCode();
                        int recoilHHash = "RecoilScaleH".GetHashCode();
                        bool isRecoilStat = matchedStatHash.Value == recoilVHash || matchedStatHash.Value == recoilHHash;
                        
                        // 스탯 이름 다음 인덱스가 값이지만, UI 구조에 따라 1~3까지 확인
                        // (일부 UI에서는 스탯 이름과 값 사이에 다른 텍스트가 있을 수 있음)
                        int maxOffset = 1;
                        
                        // 스탯 이름 다음 인덱스에서 강화율을 고려한 숫자 값 찾기
                        for (int offset = 1; offset <= maxOffset && i + offset < allTexts.Length; offset++)
                        {
                            int checkIndex = i + offset;
                            
                            if (processedIndices.Contains(checkIndex))
                            {
                                // 값 인덱스가 이미 처리되었지만, 다른 스탯 이름일 수 있으므로
                                // 같은 스탯 해시인지 확인
                                // 다른 스탯 해시면 계속 진행 (같은 값 인덱스에 여러 스탯이 있을 수 있음)
                                // 같은 스탯 해시면 이미 처리된 것으로 간주
                                if (processedStatHashes.Contains(matchedStatHash.Value))
                                {
                                    processedIndices.Add(i);
                                    valueFound = true;
                                    break;
                                }
                                // 다른 스탯 해시면 계속 진행 (값 텍스트를 찾을 수 있을 수도 있음)
                            }
                            
                            var valueComponent = allTexts[checkIndex];
                            if (valueComponent == null)
                            {
                                continue;
                            }

                            string valueText = valueComponent.text?.Trim() ?? "";
                            
                            // 빈 문자열이면 건너뛰기
                            if (string.IsNullOrEmpty(valueText))
                            {
                                continue;
                            }
                            
                            // 수직/수평 반동의 경우 값 텍스트가 숫자인지 확인
                            if (isRecoilStat)
                            {
                                string recoilNumberText = Regex.Replace(valueText, @"[+\-%\s]", "").Trim();
                                if (string.IsNullOrEmpty(recoilNumberText) || !Regex.IsMatch(recoilNumberText, @"^[\d.,\-+eE]+$"))
                                {
                                    // 숫자가 아니면 건너뛰기
                                    continue;
                                }
                            }
                            
                            // 이미 수정된 텍스트인 경우 복원 시도 (이전 아이템의 텍스트일 수 있음)
                            if (valueText.Contains("<color=") && (valueText.Contains("(+") || valueText.Contains("(-")))
                            {
                                // 이전 아이템의 텍스트일 수 있으므로 복원 시도
                                string restoredValueText = null;
                                
                                // 1단계: _originalTextsByItem에서 원본 텍스트 찾기
                                foreach (var itemDict in _originalTextsByItem.Values)
                                {
                                    if (itemDict.TryGetValue(valueComponent, out string originalValueText))
                                    {
                                        restoredValueText = originalValueText;
                                        itemDict.Remove(valueComponent);
                                        break;
                                    }
                                }
                                
                                // 2단계: _originalTextsByItem에 없으면 강화 표시를 제거하여 원본 추출
                                if (restoredValueText == null)
                                {
                                    // <color=...> 태그와 변화량 텍스트 제거
                                    restoredValueText = System.Text.RegularExpressions.Regex.Replace(
                                        valueText,
                                        @"<color=[^>]*>\([+-][^)]+\)</color>",
                                        "").Trim();
                                    
                                    // 여전히 <color> 태그가 남아있으면 제거
                                    restoredValueText = System.Text.RegularExpressions.Regex.Replace(
                                        restoredValueText,
                                        @"<color=[^>]*>|</color>",
                                        "").Trim();
                                }
                                
                                if (restoredValueText != null && restoredValueText != valueText)
                                {
                                    valueComponent.text = restoredValueText;
                                    valueText = restoredValueText; // 복원된 텍스트로 업데이트
                                }
                                else
                                {
                                    // 복원할 수 없으면 건너뛰기 (현재 아이템의 텍스트일 수 있음)
                                    // 이미 수정된 텍스트이므로 스탯 이름 인덱스도 처리된 것으로 표시 (중복 방지)
                                    processedIndices.Add(i);
                                    processedIndices.Add(checkIndex); // 값 인덱스도 처리된 것으로 표시
                                    valueFound = true; // 값은 이미 처리되었으므로 찾은 것으로 표시
                                    break;
                                }
                            }

                            // 보호된 텍스트의 값은 절대 건드리지 않음
                            // 이전 텍스트(스탯 이름)가 보호된 패턴인지 확인
                            bool isProtectedValue = false;
                            
                            // 이전 텍스트(스탯 이름)가 보호된 패턴인지 확인
                            // 현재 매칭된 스탯 이름 바로 다음(offset 1)만 확인
                            // 현재 매칭된 스탯 이름과 일치하는 경우는 보호하지 않음 (스탯 이름은 보호 대상이 아님)
                            int prevOffset = 1;
                            if (checkIndex - prevOffset >= 0)
                            {
                                int prevIndex = checkIndex - prevOffset;
                                var prevTextComponent = allTexts[prevIndex];
                                if (prevTextComponent != null)
                                {
                                    string prevText = prevTextComponent.text?.Trim() ?? "";
                                    
                                    // 현재 매칭된 스탯 이름과 일치하는지 확인
                                    string? prevMatchedStatName = StatLocalizationHelper.GetLocalizedStatName(matchedStatHash.Value);
                                    bool isMatchedStatName = false;
                                    if (!string.IsNullOrEmpty(prevMatchedStatName) && prevMatchedStatName != $"Stat_{matchedStatHash.Value}")
                                    {
                                        // Rich Text 태그 제거 후 비교
                                        string cleanPrevText = System.Text.RegularExpressions.Regex.Replace(prevText, @"<[^>]+>", "").Trim();
                                        if (prevText.Equals(prevMatchedStatName, StringComparison.OrdinalIgnoreCase) ||
                                            cleanPrevText.Equals(prevMatchedStatName, StringComparison.OrdinalIgnoreCase))
                                        {
                                            isMatchedStatName = true;
                                        }
                                    }
                                    
                                    // 현재 매칭된 스탯 이름이 아니고 보호된 텍스트인 경우에만 보호
                                    if (!isMatchedStatName)
                                    {
                                        bool isPrevTextProtected = IsProtectedText(prevText, isMeleeWeapon);
                                        if (isPrevTextProtected)
                                        {
                                            isProtectedValue = true;
                                        }
                                    }
                                }
                            }
                            
                            // 값 텍스트 자체가 보호된 패턴인지 확인
                            // 단, 숫자 패턴인 경우는 보호된 텍스트가 아님 (스탯 값이므로)
                            if (!isProtectedValue && !Regex.IsMatch(valueText, @"^[\d.,\-+eE\s%]+$"))
                            {
                                if (IsProtectedText(valueText, isMeleeWeapon))
                                {
                                    isProtectedValue = true;
                                }
                            }
                            
                            if (isProtectedValue)
                            {
                                // 보호된 값이므로 스탯 이름 인덱스도 처리된 것으로 표시 (중복 방지)
                                processedIndices.Add(i);
                                processedIndices.Add(checkIndex); // 값 인덱스도 처리된 것으로 표시
                                valueFound = true; // 값은 보호되었으므로 찾은 것으로 표시
                                break;
                            }
                            
                            // 다른 스탯 이름인지 확인 (숫자가 아닌 텍스트는 건너뛰기)
                            // 스탯 이름 패턴과 일치하는 텍스트는 값이 아니므로 건너뛰기
                            bool isStatName = false;
                            if (!string.IsNullOrEmpty(valueText) && !Regex.IsMatch(valueText, @"^[\d.,\-+eE\s]+$")) // 숫자 패턴이 아니면
                            {
                                // 스탯 이름 패턴과 비교
                                foreach (var patternPair in statNamePatterns)
                                {
                                    string pattern = patternPair.Key;
                                    string normalizedValueText = valueText.Replace(" ", "").Replace("\\", "");
                                    string normalizedPattern = pattern.Replace(" ", "").Replace("\\", "");
                                    
                                    if (normalizedValueText.Equals(normalizedPattern, StringComparison.OrdinalIgnoreCase) ||
                                        valueText.Equals(pattern, StringComparison.OrdinalIgnoreCase))
                                    {
                                        isStatName = true;
                                        break;
                                    }
                                }
                            }
                            
                            if (isStatName)
                            {
                                continue;
                            }

                            // 숫자 추출 시도
                            string numberText = Regex.Replace(valueText, @"[+\-%\s]", "").Trim();
                            
                            if (string.IsNullOrEmpty(numberText) || numberText.Length > 20)
                            {
#if DEBUG
                                if (isDamageStat)
                                {
                                    UnityEngine.Debug.Log($"[GunMaster] 대미지 값 텍스트 건너뛰기: 숫자 텍스트가 비어있거나 너무 김, checkIndex={checkIndex}, valueText='{valueText}', numberText='{numberText}'");
                                }
#endif
                                continue;
                            }
                            
                            if (!Regex.IsMatch(numberText, @"^[\d.,\-+eE]+$"))
                            {
#if DEBUG
                                if (isDamageStat)
                                {
                                    UnityEngine.Debug.Log($"[GunMaster] 대미지 값 텍스트 건너뛰기: 숫자 패턴이 아님, checkIndex={checkIndex}, valueText='{valueText}', numberText='{numberText}'");
                                }
#endif
                                continue;
                            }
                            
                            if (float.TryParse(numberText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float displayedValue))
                            {
                                bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(matchedStatHash.Value);
                                bool isDecreaseStat = StatBoostSystem.DecreaseStats.Contains(matchedStatHash.Value);
                                
                                // 스탯 이름이 매칭되면 무조건 다음 인덱스의 값 텍스트에 강화 수치를 붙임
                                // 값 비교 없이 바로 강화 수치 표시 (여러 아이템 호버 시에도 정상 작동)
                                
                                if (matchedStatHash.Value == "BulletSpeed".GetHashCode() || 
                                    matchedStatHash.Value == -523211827 || 
                                    matchedStatHash.Value == -204060751 ||
                                    matchedStatHash.Value == "BulletDistance".GetHashCode())
                                {
                                    isDecreaseStat = false;
                                }
                                
                                string boostText;
                                
                                // 고정 증가량 스탯인지 확인
                                bool isFixedIncrementStat = StatBoostSystem.FixedIncrementStats.Contains(matchedStatHash.Value);
                                
                                if (isIntegerStat)
                                {
                                    // 정수 스탯은 이미 절대값으로 표시
                                    int boostValue = (int)matchedBoost.Value;
                                    // 0보다 큰 값만 표시
                                    if (boostValue > 0)
                                    {
                                        boostText = $"(+{boostValue})";
                                    }
                                    else
                                    {
                                        boostText = ""; // 0이면 표시하지 않음
                                    }
                                    
}
                                else if (isFixedIncrementStat)
                                {
                                    // 고정 증가량 스탯: statBoosts에 저장된 값이 이미 절대값이므로 직접 사용
                                    // 값이 0.001 미만이면 강화가 없는 것으로 간주하여 표시하지 않음
                                    if (matchedBoost.Value < 0.001f)
                                    {
                                        boostText = ""; // 강화가 없으면 표시하지 않음
                                    }
                                    else
                                    {
                                        string formattedValue = FormatStatBoostValue(matchedBoost.Value);
                                        boostText = $"(+{formattedValue})";
                                    }
                                }
                                else
                                {
                                    // 원본 값을 가져와서 절대값 계산
                                    float originalValue = 0f;
                                    
                                    // 저장된 원본 값이 있으면 사용
                                    if (fullData.originalStats != null && fullData.originalStats.TryGetValue(matchedStatHash.Value, out float storedOrigValue))
                                    {
                                        originalValue = storedOrigValue;
                                    }
                                    
                                    // 원본 값이 없으면 현재 표시된 값을 기반으로 역산
                                    if (originalValue <= 0f)
                                    {
                                        if (isDecreaseStat)
                                        {
                                            // 감소 스탯: displayedValue = originalValue * (1 - boostPercent/100)
                                            // originalValue = displayedValue / (1 - boostPercent/100)
                                            originalValue = displayedValue / (1f - matchedBoost.Value / 100f);
                                        }
                                        else
                                        {
                                            // 증가 스탯: displayedValue = originalValue * (1 + boostPercent/100)
                                            // originalValue = displayedValue / (1 + boostPercent/100)
                                            originalValue = displayedValue / (1f + matchedBoost.Value / 100f);
                                        }
                                    }
                                    
                                    // 절대값 계산
                                    float absoluteValue = originalValue * (matchedBoost.Value / 100f);
                                    
                                    // 0.001 미만이면 표시하지 않음
                                    if (absoluteValue < 0.001f)
                                    {
                                        boostText = ""; // 강화가 없으면 표시하지 않음
                                    }
                                    else
                                    {
                                        // 포맷팅된 값 가져오기
                                        string formattedValue = FormatStatBoostValue(absoluteValue);
                                        
                                        // "0"이면 표시하지 않음
                                        if (formattedValue == "0")
                                        {
                                            boostText = "";
                                        }
                                        else
                                        {
                                            if (isDecreaseStat)
                                            {
                                                // 감소 스탯: 절대 감소량 표시
                                                boostText = $"(-{formattedValue})";
                                            }
                                            else
                                            {
                                                // 증가 스탯: 절대 증가량 표시
                                                boostText = $"(+{formattedValue})";
                                            }
                                        }
                                    }
                                    
}
                                
                                string modifiedValueText = $"{valueText} <color=yellow>{boostText}</color>";
                                
#if DEBUG
                                // 매칭 성공 시 표시되는 텍스트 로그 (isDamageStat는 이미 상위 스코프에서 선언됨)
                                if (isDamageStat)
                                {
                                    string? statKey = GetStatKeyFromHash(matchedStatHash.Value);
                                    string? statName = StatLocalizationHelper.GetLocalizedStatName(matchedStatHash.Value);
                                    UnityEngine.Debug.Log($"[GunMaster] 대미지 UI 텍스트 표시: 원본값='{valueText}', 강화표시='{boostText}', 최종텍스트='{modifiedValueText}', statName='{statName}', statKey='{statKey}'");
                                }
#endif
                                
                                if (!_originalTextsByItem.ContainsKey(item.TypeID))
                                {
                                    _originalTextsByItem[item.TypeID] = new Dictionary<TextMeshProUGUI, string>();
                                }
                                if (!_originalTextsByItem[item.TypeID].ContainsKey(valueComponent))
                                {
                                    _originalTextsByItem[item.TypeID][valueComponent] = valueText;
                                }
                                
                                // 값 텍스트 수정 (DuckBlessingCurse 방식: 단순히 text만 설정, 추가 UI 업데이트 없음)
                                valueComponent.text = modifiedValueText;
                                processedIndices.Add(checkIndex); // 값 인덱스 추가
                                processedIndices.Add(i); // 스탯 이름 인덱스도 추가 (값을 찾았으므로)
                                processedStatHashes.Add(matchedStatHash.Value); // 스탯 해시도 추가 (중복 방지)
                                
                                valueFound = true;
                                break;
                            }
                        }
                        
#if DEBUG
                        if (isDamageStat && !valueFound)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] 대미지 값 텍스트 검색 실패: 스탯이름 인덱스={i}, maxOffset={maxOffset}, allTexts.Length={allTexts.Length}");
                        }
#endif
                        
                        // 값 텍스트를 찾지 못한 경우는 조용히 넘어감 (같은 스탯 이름이 여러 번 나타날 수 있으므로 다음에 다시 시도 가능)
                        
                        // 값 텍스트를 찾지 못한 경우는 조용히 넘어감 (DuckBlessingCurse 방식)
                    }
                }
            
            // DuckBlessingCurse 방식: 추가 UI 업데이트 없음 (텍스트만 설정하면 자동으로 렌더링됨)
            
            _isProcessing = false;
        }
        
        /// <summary>
        /// ItemHoveringUI의 모든 스탯 텍스트를 찾아서 수정 (기존 메서드 - 호환성 유지)
        /// </summary>
        private void ModifyStatTexts(ItemHoveringUI uiInstance, Item item)
        {
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] ModifyStatTexts: 메서드 호출됨 - itemId={item?.TypeID ?? -1}, uiInstance={uiInstance != null}");
#endif
            
            if (uiInstance == null || item == null)
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTexts: uiInstance 또는 item이 null이어서 리턴");
#endif
                _isProcessing = false;
                return;
            }
            
            // 현재 아이템이 맞는지 확인 (다른 아이템으로 변경되었으면 중단)
            // 단, _currentItemId가 아직 설정되지 않았으면 허용 (초기 호출)
            if (_currentItemId.HasValue && _currentItemId.Value != item.TypeID)
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTexts: 아이템 ID 불일치로 리턴 - _currentItemId={_currentItemId.Value}, item.TypeID={item.TypeID}");
#endif
                _isProcessing = false;
                return;
            }

            // 이미 처리 중이면 중복 실행 방지
            if (_isProcessing)
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTexts: 이미 처리 중이어서 리턴");
#endif
                return;
            }

            _isProcessing = true;
            
            try
            {
                // 현재 아이템이 맞는지 확인
                if (_currentItemId.HasValue && _currentItemId.Value != item.TypeID)
                {
                    _isProcessing = false;
                    return;
                }
                
                // 무기인지 확인 (총기 또는 근접 무기)
                if (!GunHelper.IsWeapon(item))
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ModifyStatTexts: 무기가 아니어서 리턴 - itemId={item.TypeID}");
#endif
                    _isProcessing = false;
                    return;
                }

                // 숙련도 데이터 가져오기 (런타임 객체 주소 기반)
                var dataManager = WeaponProficiencyDataManager.Instance;
                
                // 현재 아이템의 위치 정보 가져오기
                string currentLocation = ItemLocationHelper.GetItemLocation(item);
                
                // 먼저 저장된 데이터에서 매칭 시도 (올바른 총기 인스턴스의 데이터를 가져오기 위해)
                var allSavedData = dataManager.GetAllProficiencyData();
                string? matchedUniqueId = null;
                
                // 같은 TypeID의 모든 저장된 데이터를 수집하여 한 번에 매칭 시도
                // (여러 총기 인스턴스가 있을 때 가장 정확한 매칭을 찾기 위해)
                var sameTypeIdUniqueIds = new List<string>();
                foreach (var kvp in allSavedData)
                {
                    if (kvp.Value.itemId == item.TypeID)
                    {
                        sameTypeIdUniqueIds.Add(kvp.Key);
                    }
                }
                
                // 같은 TypeID의 데이터가 있으면 매칭 시도
                if (sameTypeIdUniqueIds.Count > 0)
                {
                    // 모든 후보를 한 번에 전달하여 가장 정확한 매칭 찾기
                    matchedUniqueId = GunMaster.Helpers.ItemUniqueIdMatcher.FindMatchingUniqueId(
                        item, sameTypeIdUniqueIds, dataManager);
                }
                
                // 런타임 객체 주소 기반으로 데이터 가져오기
                var fullData = dataManager.GetRuntimeProficiencyData(item);
                
                // 런타임 데이터를 찾았지만 위치가 변경되었는지 확인
                if (fullData != null)
                {
                    string savedLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(fullData.uniqueId);
                    if (savedLocation != currentLocation)
                    {
                        // 위치가 변경되었으면 위치 정보 업데이트
                        int currentItemAddress = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item);
                        fullData.uniqueId = $"{fullData.itemId}_{currentItemAddress}_{currentLocation}";
                        fullData.lastLocationUpdateTime = Time.timeAsDouble;
                        
                        // 런타임 데이터 저장 (위치 정보 업데이트)
                        dataManager.SaveRuntimeProficiencyData(item, fullData);
                    }
                }
                
                // 런타임 데이터가 없으면 위치 기반 데이터를 찾아서 매핑
                if (fullData == null)
                {
                    // 1단계: 매칭된 uniqueId가 있으면 해당 데이터 사용
                    if (!string.IsNullOrEmpty(matchedUniqueId))
                    {
                        dataManager.MapLocationDataToRuntimeObject(item, matchedUniqueId);
                        fullData = dataManager.GetRuntimeProficiencyData(item);
                    }
                    
                    // 2단계: 매칭 실패 시 현재 위치의 데이터 찾기
                    if (fullData == null)
                    {
                        var locationData = dataManager.GetWeaponProficiencyFullData(currentLocation);
                        if (locationData != null && locationData.itemId == item.TypeID)
                        {
                            // 위치 기반 데이터를 런타임 객체 주소와 매핑
                            dataManager.MapLocationDataToRuntimeObject(item, currentLocation);
                            fullData = dataManager.GetRuntimeProficiencyData(item);
                        }
                    }
                    
                    // 3단계: 여전히 없으면 위치가 일치하는 데이터만 찾기 (Unknown 제외)
                    if (fullData == null)
                    {
                        foreach (var kvp in allSavedData)
                        {
                            var savedData = kvp.Value;
                            if (savedData != null && savedData.itemId == item.TypeID)
                            {
                                // 저장된 데이터의 위치 추출
                                string savedDataLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(kvp.Key);
                                
                                // 현재 위치와 정확히 일치하는 데이터만 매핑 (Unknown 제외)
                                if (savedDataLocation == currentLocation && savedDataLocation != "Unknown")
                                {
                                    dataManager.MapLocationDataToRuntimeObject(item, kvp.Key);
                                    fullData = dataManager.GetRuntimeProficiencyData(item);
                                    break;
                                }
                            }
                        }
                    }
                }
                
                // statBoosts가 비어있지만 statBoostsList에는 데이터가 있으면 복원
                if (fullData != null)
                {
                    if ((fullData.statBoosts == null || fullData.statBoosts.Count == 0) && 
                        fullData.statBoostsList != null && fullData.statBoostsList.Count > 0)
                    {
// statBoostsList에서 Dictionary 복원
                        var restoredStatBoosts = new Dictionary<int, float>();
                        foreach (var entry in fullData.statBoostsList)
                        {
                            if (entry != null)
                                restoredStatBoosts[entry.statHash] = entry.value;
                        }
                        fullData.statBoosts = restoredStatBoosts;
                        
                        // originalStats도 복원
                        if ((fullData.originalStats == null || fullData.originalStats.Count == 0) && 
                            fullData.originalStatsList != null && fullData.originalStatsList.Count > 0)
                        {
                            var restoredOriginalStats = new Dictionary<int, float>();
                            foreach (var entry in fullData.originalStatsList)
                            {
                                if (entry != null)
                                    restoredOriginalStats[entry.statHash] = entry.value;
                            }
                            fullData.originalStats = restoredOriginalStats;
                        }
                        
                        // 복원된 데이터를 런타임 데이터에 저장
                        dataManager.SaveRuntimeProficiencyData(item, fullData);
                        
}
                }
                
                if (fullData == null || fullData.statBoosts == null || fullData.statBoosts.Count == 0)
                {
                    // 강화되지 않은 총기는 텍스트 복원만 하고 리턴
                    // (위에서 이미 RestoreOriginalTexts를 호출했으므로 추가 작업 불필요)
                    // 하지만 UI에 남아있는 다른 총기의 텍스트도 확인해야 함
                    // LayoutParent를 찾아서 모든 텍스트를 확인하고 복원
                    Transform? layoutParentForCleanup = null;
                    var layoutParentPropForCleanup = typeof(ItemHoveringUI).GetProperty("LayoutParent",
                        BindingFlags.Public | BindingFlags.Instance);
                    
                    if (layoutParentPropForCleanup != null)
                    {
                        layoutParentForCleanup = layoutParentPropForCleanup.GetValue(uiInstance) as Transform;
                    }
                    
                    if (layoutParentForCleanup != null)
                    {
                        TextMeshProUGUI[] allTextsForCleanup = layoutParentForCleanup.GetComponentsInChildren<TextMeshProUGUI>(true);
                        if (allTextsForCleanup != null && allTextsForCleanup.Length > 0)
                        {
                            // 모든 텍스트에서 수정된 텍스트 복원
                            foreach (var textComponent in allTextsForCleanup)
                            {
                                if (textComponent == null)
                                    continue;
                                
                                string text = textComponent.text?.Trim() ?? "";
                                if (string.IsNullOrEmpty(text))
                                    continue;
                                
                                // 보호된 텍스트는 건드리지 않음 (기본값 false 사용 - 텍스트 복원 부분이므로 근접 무기 여부와 무관)
                                if (IsProtectedText(text, false))
                                    continue;
                                
                                // 수정된 텍스트가 있으면 복원
                                if (text.Contains("<color=") && (text.Contains("(+") || text.Contains("(-")))
                                {
                                    string cleanedText = System.Text.RegularExpressions.Regex.Replace(
                                        text, 
                                        @"\s*<color=[^>]*>\([+-][^)]*\)</color>", 
                                        "").Trim();
                                    textComponent.text = cleanedText;
                                }
                            }
                        }
                    }
                    
#if DEBUG
                    bool isMeleeWeaponEmpty = GunHelper.IsMeleeWeapon(item);
                    UnityEngine.Debug.Log($"[GunMaster] ModifyStatTexts: statBoosts가 비어있어 리턴 - itemId={item.TypeID}, isMeleeWeapon={isMeleeWeaponEmpty}, fullData={fullData != null}, statBoosts={fullData?.statBoosts != null}, statBoosts.Count={fullData?.statBoosts?.Count ?? 0}");
#endif
                    _isProcessing = false;
                    return;
                }

                // LayoutParent 찾기
                Transform? layoutParent = null;
                    var layoutParentProp = typeof(ItemHoveringUI).GetProperty("LayoutParent",
                        BindingFlags.Public | BindingFlags.Instance);
                
                    if (layoutParentProp != null)
                    {
                        layoutParent = layoutParentProp.GetValue(uiInstance) as Transform;
                }

                if (layoutParent == null)
                {
                    _isProcessing = false;
                    return;
                }

                // 모든 TextMeshProUGUI 찾기
                TextMeshProUGUI[] allTextsRaw = layoutParent.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (allTextsRaw == null || allTextsRaw.Length == 0)
                {
                    _isProcessing = false;
                    return;
                }
                
                // 중복된 GameObject 인스턴스 제거 (같은 컴포넌트가 여러 번 포함되는 경우 방지)
                var uniqueTexts = new List<TextMeshProUGUI>();
                var seenGameObjects = new HashSet<UnityEngine.GameObject>();
                
                foreach (var textComp in allTextsRaw)
                {
                    if (textComp == null)
                        continue;
                        
                    // 같은 GameObject 인스턴스는 한 번만 추가
                    if (!seenGameObjects.Contains(textComp.gameObject))
                    {
                        uniqueTexts.Add(textComp);
                        seenGameObjects.Add(textComp.gameObject);
                    }
                }
                
                TextMeshProUGUI[] allTexts = uniqueTexts.ToArray();
                
// 현재 아이템이 맞는지 다시 확인 (UI 찾는 동안 변경되었을 수 있음)
                if (_currentItemId.HasValue && _currentItemId.Value != item.TypeID)
                {
                    _isProcessing = false;
                    return;
                }
                
                // 이전 아이템의 텍스트 복원 (이전 아이템 정보가 남아있지 않도록)
                // 먼저 _originalTextsByItem에서 현재 아이템이 아닌 모든 항목의 텍스트 복원
                var itemsToRestore = new List<int>();
                foreach (var kvp in _originalTextsByItem)
                {
                    if (kvp.Key != item.TypeID)
                    {
                        itemsToRestore.Add(kvp.Key);
                    }
                }
                
                foreach (var itemId in itemsToRestore)
                {
                    if (_originalTextsByItem.TryGetValue(itemId, out var originalTexts))
                    {
                        foreach (var kvp in originalTexts)
                        {
                            if (kvp.Key != null)
                            {
                                kvp.Key.text = kvp.Value;
                            }
                        }
                        _originalTextsByItem.Remove(itemId);
                    }
                }
                
                // 그 다음 모든 텍스트 컴포넌트에서 강화 표시가 있는 텍스트 복원
                foreach (var textComponent in allTexts)
                {
                    if (textComponent == null)
                        continue;
                    
                    string currentText = textComponent.text ?? "";
                    // 이미 수정된 텍스트인지 확인 (강화 표시가 있는 경우)
                    if (!string.IsNullOrEmpty(currentText) && 
                        currentText.Contains("<color=") && 
                        (currentText.Contains("(+") || currentText.Contains("(-")))
                    {
                        // 강화 표시를 제거하여 원본 추출
                        string restoredText = System.Text.RegularExpressions.Regex.Replace(
                            currentText,
                            @"<color=[^>]*>\([+-][^)]+\)</color>",
                            "").Trim();
                        
                        // 여전히 <color> 태그가 남아있으면 제거
                        restoredText = System.Text.RegularExpressions.Regex.Replace(
                            restoredText,
                            @"<color=[^>]*>|</color>",
                            "").Trim();
                        
                        if (restoredText != currentText && !string.IsNullOrEmpty(restoredText))
                        {
                            textComponent.text = restoredText;
                        }
                    }
                }

                // 스탯 패턴 가져오기
                if (_cachedStatNamePatterns == null)
                    BuildAndCacheStatPatterns();
                var statNamePatterns = _cachedStatNamePatterns ?? new Dictionary<string, int>();

                // 근접 무기인지 확인
                bool isMeleeWeapon = GunHelper.IsMeleeWeapon(item);
                
#if DEBUG
                int currentItemId = item.TypeID;
                UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: 시작 - itemId={currentItemId}, isMeleeWeapon={isMeleeWeapon}, statBoosts 개수={fullData.statBoosts?.Count ?? 0}");
                if (isMeleeWeapon && fullData.statBoosts != null)
                {
                    int debugCritRateHash = "CritRate".GetHashCode();
                    int debugArmorPiercingHash = "ArmorPiercing".GetHashCode();
                    bool hasCritRate = fullData.statBoosts.ContainsKey(debugCritRateHash);
                    bool hasArmorPiercing = fullData.statBoosts.ContainsKey(debugArmorPiercingHash);
                    UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: 근접 무기 - 치명타율 포함: {hasCritRate}, 방어구 관통 포함: {hasArmorPiercing}");
                    if (hasCritRate)
                        UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: 치명타율 강화량: {fullData.statBoosts[debugCritRateHash]:F2}%");
                    if (hasArmorPiercing)
                        UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: 방어구 관통 강화량: {fullData.statBoosts[debugArmorPiercingHash]:F2}%");
                }
#endif
                
                // 강화된 스탯 목록 (제외된 스탯은 UI에 표시하지 않음)
                // 근접 무기는 7개 스탯만 표시, 각 스탯당 1회씩만 반영
                var statsWithBoost = new List<(int statHash, float boostPercent)>();
                var meleeProcessedStatHashes = new HashSet<int>(); // 근접 무기용: 각 스탯당 1회만 처리
                
                foreach (var kvp in fullData.statBoosts)
                {
                    // 근접 무기인 경우 7개 스탯만 필터링, 각 스탯당 1회만 처리
                    if (isMeleeWeapon)
                    {
                        // MeleeWeaponStats에 포함된 스탯만 표시
                        var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                        if (!meleeStats.Contains(kvp.Key))
                        {
                            continue;
                        }
                        
                        // 근접 무기는 각 스탯당 1회씩만 표시 (중복 방지)
                        if (meleeProcessedStatHashes.Contains(kvp.Key))
                        {
                            continue;
                        }
                        
                        meleeProcessedStatHashes.Add(kvp.Key);
                    }
                    else
                    {
                        // 총기인 경우 제외된 스탯은 UI에 표시하지 않음
                        if (StatBoostSystem.ExcludedStats.Contains(kvp.Key))
                        {
                            continue;
                        }
                    }
                    
                    // 디버그 로그용 변수 선언
                    int critRateHash = "CritRate".GetHashCode();
                    int armorPiercingHash = "ArmorPiercing".GetHashCode();
                    bool isCritRateOrArmorPiercing = kvp.Key == critRateHash || kvp.Key == armorPiercingHash;
                    string? statName = StatLocalizationHelper.GetLocalizedStatName(kvp.Key);
                    
                    if (Mathf.Abs(kvp.Value) > 0.01f)
                    {
                        statsWithBoost.Add((kvp.Key, kvp.Value));
#if DEBUG
                        if (isCritRateOrArmorPiercing)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: {statName} (해시:{kvp.Key})이 statsWithBoost에 추가됨, 강화량: {kvp.Value:F2}%");
                        }
#endif
                    }
#if DEBUG
                    else if (isCritRateOrArmorPiercing)
                    {
                        UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: {statName} (해시:{kvp.Key})의 강화량이 너무 작아 제외됨: {kvp.Value:F2}%");
                    }
#endif
                }

#if DEBUG
                int debugCritRateHash3 = "CritRate".GetHashCode();
                int debugArmorPiercingHash3 = "ArmorPiercing".GetHashCode();
                bool hasCritRateInStats = statsWithBoost.Any(s => s.statHash == debugCritRateHash3);
                bool hasArmorPiercingInStats = statsWithBoost.Any(s => s.statHash == debugArmorPiercingHash3);
                UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: statsWithBoost 생성 완료 - 총 {statsWithBoost.Count}개, 치명타율 포함: {hasCritRateInStats}, 방어구 관통 포함: {hasArmorPiercingInStats}");
                if (isMeleeWeapon)
                {
                    foreach (var stat in statsWithBoost)
                    {
                        string statName = StatLocalizationHelper.GetLocalizedStatName(stat.statHash) ?? $"Stat_{stat.statHash}";
                        UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: statsWithBoost 항목 - {statName} (해시:{stat.statHash}), 강화량: {stat.boostPercent:F2}%");
                    }
                }
#endif
                
                if (statsWithBoost.Count == 0)
                {
                    // 강화되지 않은 총기는 텍스트 복원만 하고 리턴
                    // (위에서 이미 텍스트 복원을 했으므로 추가 작업 불필요)
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: statsWithBoost가 비어있어 리턴");
#endif
                    _isProcessing = false;
                    return;
                }

// 텍스트 처리
                HashSet<int> processedIndices = new HashSet<int>();
                
                // DuckBlessingCurse 방식: 보호된 값 인덱스를 사용하지 않음
                // 대신 스탯 이름 매칭 시 보호된 텍스트인지 확인

                // 처리된 스탯 해시 추적 (같은 스탯 해시는 한 번만 처리)
                HashSet<int> processedStatHashes = new HashSet<int>();
                
                // "대미지"부터 "수직/수평 반동" 사이의 범위 찾기
                int startIndex = -1;
                int endIndex = allTexts.Length;
                string? localizedDamage = StatLocalizationHelper.GetGameLocalizedText("Stat_Damage");
                string? localizedRecoilH = StatLocalizationHelper.GetGameLocalizedText("Stat_RecoilScaleH");    
                
                for (int idx = 0; idx < allTexts.Length; idx++)
                {
                    var textComp = allTexts[idx];
                    if (textComp == null)
                        continue;

                    string text = textComp.text?.Trim() ?? "";

                    // "대미지" 찾기 (시작 인덱스)
                    if (startIndex == -1 && text.Equals(localizedDamage, StringComparison.OrdinalIgnoreCase))
                    {
                        startIndex = Math.Max(0, idx - 2); // 음수 방지
                    }

                    // "수직 반동" 또는 "수평 반동" 찾기 (종료 인덱스)
                    if (text.Equals(localizedRecoilH, StringComparison.OrdinalIgnoreCase))
                    {
                        endIndex = Math.Min(allTexts.Length, idx + 1); // 배열 범위 초과 방지
                        break;
                    }
                }
                
                // "대미지"를 찾지 못했으면 전체 범위 사용
                if (startIndex == -1)
                    startIndex = 0;
                
                // startIndex가 배열 범위를 벗어나지 않도록 보정
                startIndex = Math.Max(0, Math.Min(startIndex, allTexts.Length - 1));
                endIndex = Math.Min(endIndex, allTexts.Length);
                
            // 스탯 이름과 값 매칭 및 수정 (대미지부터 수직/수평 반동 사이만)
            for (int i = startIndex; i < endIndex; i++)
            {
                    if (processedIndices.Contains(i))
                    {
#if DEBUG
                        var textComp = allTexts[i];
                        if (textComp != null)
                        {
                            string text = textComp.text?.Trim() ?? "";
                            if (text.Contains("이동") || text.Contains("조준 이동"))
                            {
                                UnityEngine.Debug.Log($"[GunMaster] ModifyStatTextsCoroutine: 이미 처리된 인덱스 건너뛰기 - index={i}, text='{text}'");
                            }
                        }
#endif
                        continue;
                    }
                    
                    // DuckBlessingCurse 방식: 보호된 값 인덱스를 사용하지 않음
                    // 대신 스탯 이름이 보호된 텍스트인지 확인

                    var textComponent = allTexts[i];
                    if (textComponent == null)
                        continue;

                    string originalText = textComponent.text?.Trim() ?? "";
                    if (string.IsNullOrEmpty(originalText))
                        continue;
                    
                    // Rich Text 태그 제거 (매칭 전에 정리)
                    string cleanOriginalText = System.Text.RegularExpressions.Regex.Replace(
                        originalText, 
                        @"<[^>]+>", 
                        "").Trim();

                    // 이미 변화량이 추가된 텍스트는 건너뛰기 (중복 방지)
                    if (originalText.Contains("<color=") && (originalText.Contains("(+") || originalText.Contains("(-")))
                    {
                        continue;
                    }
                    
                    // 보호된 텍스트 패턴은 건드리지 않음 (Var_* 값들 - 로컬라이징에서 로드)
                    if (IsProtectedText(originalText, isMeleeWeapon))
                    {
                        continue;
                    }
                    
                    // 스탯 이름 패턴 매칭
                    int? matchedStatHash = null;
                    float? matchedBoost = null;
                    
                    // 정확한 텍스트 매칭 - statsWithBoost에 포함된 스탯만 확인 (강화된 스탯만 처리)
                    foreach (var boostData in statsWithBoost)
                    {
                        // 이동속도 관련 스탯 해시 확인
                        int moveSpeedMultiplierHash = "MoveSpeedMultiplier".GetHashCode();
                        int adsWalkSpeedMultiplierHash = "AdsWalkSpeedMultiplier".GetHashCode();
                        bool isMoveSpeedStat = (boostData.statHash == moveSpeedMultiplierHash || boostData.statHash == adsWalkSpeedMultiplierHash);
                        
                        // 근접 무기인 경우 MeleeWeaponStats에 포함된 스탯은 제외하지 않음
                        if (isMeleeWeapon)
                        {
                            var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                            if (!meleeStats.Contains(boostData.statHash))
                            {
                                // 근접 무기인데 MeleeWeaponStats에 포함되지 않은 스탯은 건너뛰기
                                continue;
                            }
                        }
                        else
                        {
                            // 총기인 경우 제외된 스탯은 건너뛰기
                            if (StatBoostSystem.ExcludedStats.Contains(boostData.statHash))
                                continue;
                        }
                        
                        // statNamePatterns에서 스탯 이름 가져오기
                        // 여러 패턴이 있을 수 있으므로 (예: "이동 속도 계수", "이동 속도 배율") 모든 패턴을 확인
                        string? statName = null;
                        if (statNamePatterns.ContainsValue(boostData.statHash))
                        {
                            // 먼저 originalText나 cleanOriginalText와 직접 매칭되는 패턴을 찾기
                            var matchingPattern = statNamePatterns.FirstOrDefault(p => 
                                p.Value == boostData.statHash && 
                                (originalText.Equals(p.Key, StringComparison.OrdinalIgnoreCase) ||
                                 cleanOriginalText.Equals(p.Key, StringComparison.OrdinalIgnoreCase)));
                            
                            if (!string.IsNullOrEmpty(matchingPattern.Key))
                            {
                                statName = matchingPattern.Key;
                            }
                            else
                            {
                                // 직접 매칭이 안 되면 첫 번째 패턴 사용
                                statName = statNamePatterns.FirstOrDefault(p => p.Value == boostData.statHash).Key;
                            }
                        }
                        
                        // statNamePatterns에 없으면 StatLocalizationHelper에서 가져오기
                        if (string.IsNullOrEmpty(statName))
                        {
                            statName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash);
                        }
                        
                        if (!string.IsNullOrEmpty(statName) && statName != $"Stat_{boostData.statHash}")
                        {
                            if (originalText.Equals(statName, StringComparison.OrdinalIgnoreCase) ||
                                cleanOriginalText.Equals(statName, StringComparison.OrdinalIgnoreCase))
                            {
                                matchedStatHash = boostData.statHash;
                                matchedBoost = boostData.boostPercent;
break;
                            }
                        }
                        
                        // statNamePatterns의 모든 패턴을 확인하여 매칭 시도 (한국어 패치 변형 지원)
                        if (matchedStatHash == null && statNamePatterns.ContainsValue(boostData.statHash))
                        {
                            foreach (var patternPair in statNamePatterns)
                            {
                                if (patternPair.Value == boostData.statHash)
                                {
                                    string patternKey = patternPair.Key;
                                    if (originalText.Equals(patternKey, StringComparison.OrdinalIgnoreCase) ||
                                        cleanOriginalText.Equals(patternKey, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
                                        break;
                                    }
                                }
                            }
                            if (matchedStatHash != null)
                                break;
                        }
                        
                        // 로컬라이제이션된 이름으로도 확인
                        string? statKey = GetStatKeyFromHash(boostData.statHash);
                        if (!string.IsNullOrEmpty(statKey))
                        {
                            string? localizedStatName = StatLocalizationHelper.GetGameLocalizedText(statKey);
                            if (!string.IsNullOrEmpty(localizedStatName) && 
                                localizedStatName != statKey &&
                                (originalText.Equals(localizedStatName, StringComparison.OrdinalIgnoreCase) ||
                                 cleanOriginalText.Equals(localizedStatName, StringComparison.OrdinalIgnoreCase)))
                            {
                                matchedStatHash = boostData.statHash;
                                matchedBoost = boostData.boostPercent;
break;
                            }
                        }
                    }
                    
                    // 정확한 매칭 실패 시 부분 매칭 시도 (Stat_XXXXX 스탯들을 위해)
                    // 단, 보호된 텍스트 패턴이 포함된 경우는 매칭하지 않음
                    if (!matchedStatHash.HasValue)
                    {
                        // 보호된 텍스트 패턴이 포함되어 있으면 부분 매칭 시도하지 않음
                        if (!IsProtectedText(originalText, isMeleeWeapon))
                        {
                            foreach (var boostData in statsWithBoost)
                            {
                                string statName = StatLocalizationHelper.GetLocalizedStatName(boostData.statHash) ?? "";
                                if (!string.IsNullOrEmpty(statName) && statName != $"Stat_{boostData.statHash}")
                                {
                                    // 부분 매칭 시도 (공백 무시)
                                    // 단, 정확한 매칭 또는 단어 경계를 고려한 매칭만 허용
                                    string normalizedText = originalText.Replace(" ", "").Replace("\\", "");
                                    string normalizedStatName = statName.Replace(" ", "").Replace("\\", "");
                                    
                                    // 정확한 매칭 또는 단어 경계를 고려한 매칭
                                    if (normalizedText.Equals(normalizedStatName, StringComparison.OrdinalIgnoreCase) ||
                                        originalText.Equals(statName, StringComparison.OrdinalIgnoreCase) ||
                                        (normalizedText.Contains(normalizedStatName, StringComparison.OrdinalIgnoreCase) && 
                                         normalizedText.Length <= normalizedStatName.Length + 2)) // 약간의 여유만 허용
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
break;
                                    }
                                }
                                
                                // 로컬라이제이션된 이름으로 추가 매칭 시도 (Stat_* 키를 통해)
                                string? statKey = GetStatKeyFromHash(boostData.statHash);
                                if (!string.IsNullOrEmpty(statKey))
                                {
                                    string? localizedStatName = StatLocalizationHelper.GetGameLocalizedText(statKey);
                                    if (!string.IsNullOrEmpty(localizedStatName) && 
                                        localizedStatName != statKey &&
                                        originalText.Equals(localizedStatName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
                                        break;
                                    }
                                    
                                    // 정규화된 버전도 비교 (백슬래시 제거, 공백 정규화)
                                    string normalizedLocalized = localizedStatName?.Replace("\\", " ").Replace("  ", " ").Trim() ?? "";
                                    string normalizedOriginal = originalText.Replace("\\", " ").Replace("  ", " ").Trim();
                                    if (!string.IsNullOrEmpty(normalizedLocalized) && 
                                        normalizedLocalized != statKey &&
                                        normalizedOriginal.Equals(normalizedLocalized, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
                                        break;
                                    }
                                }
                                
                                // 특수 케이스: 탄창 용량 매칭 (Capacity)
                                // Capacity: 로컬라이제이션 + 추가 변형 ("탄창 용량", "용량", "Capacity" 등)
                                if (StatBoostSystem.IntegerStats.Contains(boostData.statHash) && boostData.statHash == "Capacity".GetHashCode())
                                {
                                    // 로컬라이즈된 이름 먼저 확인
                                    string? capacityKey = GetStatKeyFromHash(boostData.statHash);
                                    bool matchedByLocalization = false;
                                    string? localizedCapacity = null;
                                    if (!string.IsNullOrEmpty(capacityKey))
                                    {
                                        localizedCapacity = StatLocalizationHelper.GetGameLocalizedText(capacityKey);
                                        if (!string.IsNullOrEmpty(localizedCapacity) && 
                                            originalText.Equals(localizedCapacity, StringComparison.OrdinalIgnoreCase))
                                        {
                                            matchedByLocalization = true;
                                        }
                                    }
                                    
                                    // 로컬라이제이션 매칭 실패 시 추가 변형 확인
                                    if (!matchedByLocalization)
                                    {
                                        if (originalText.Equals("Capacity", StringComparison.OrdinalIgnoreCase) ||
                                            originalText.Equals("탄창 용량", StringComparison.OrdinalIgnoreCase) ||
                                            originalText.Equals("탄창용량", StringComparison.OrdinalIgnoreCase) ||
                                            originalText.Equals("용량", StringComparison.OrdinalIgnoreCase) ||
                                            originalText.Contains("Capacity", StringComparison.OrdinalIgnoreCase) ||
                                            originalText.Contains("탄창", StringComparison.OrdinalIgnoreCase))
                                        {
                                            matchedStatHash = boostData.statHash;
                                            matchedBoost = boostData.boostPercent;
break;
                                        }
                                    }
                                    else
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
break;
                                    }
                                }
                                
                                // 특수 케이스: 탄속 매칭 (한글 버전 추가 패치 변형 지원)
                                // BulletSpeed: 로컬라이제이션 + 추가 변형 ("탄속", "탄환 속도", "Bullet Speed" 등)
                                if (boostData.statHash == "BulletSpeed".GetHashCode())
                                {
                                    // 로컬라이즈된 이름 먼저 확인
                                    string? bulletSpeedKey = GetStatKeyFromHash(boostData.statHash);
                                    bool matchedByLocalization = false;
                                    if (!string.IsNullOrEmpty(bulletSpeedKey))
                                    {
                                        string? localizedBulletSpeed = StatLocalizationHelper.GetGameLocalizedText(bulletSpeedKey);
                                        if (!string.IsNullOrEmpty(localizedBulletSpeed) && 
                                            originalText.Equals(localizedBulletSpeed, StringComparison.OrdinalIgnoreCase))
                                        {
                                            matchedByLocalization = true;
                                        }
                                    }
                                    
                                    // 로컬라이제이션 매칭 실패 시 추가 변형 확인 (한글 패치 변형)
                                    if (!matchedByLocalization)
                                    {
                                        if (originalText.Equals("탄속", StringComparison.OrdinalIgnoreCase) ||
                                            originalText.Equals("Bullet Speed", StringComparison.OrdinalIgnoreCase) ||
                                            originalText.Equals("탄환 속도", StringComparison.OrdinalIgnoreCase) ||
                                            originalText.Equals("탄환속도", StringComparison.OrdinalIgnoreCase))
                                        {
                                            matchedStatHash = boostData.statHash;
                                            matchedBoost = boostData.boostPercent;
                                            break;
                                        }
                                    }
                                    else
                                    {
                                        matchedStatHash = boostData.statHash;
                                        matchedBoost = boostData.boostPercent;
                                        break;
                                    }
                                }
                                
                                // 특수 케이스: 장전 시간 매칭 (한글 버전 추가 패치 변형 지원)
                                // ReloadTime: 로컬라이제이션 + 추가 변형 ("장전 시간", "재장전 시간", "Reload Time" 등)
                                // 단, "현재 장전량" 같은 보호된 텍스트는 제외
                                if (boostData.statHash == "ReloadTime".GetHashCode())
                                {
                                    // 보호된 패턴이 포함되어 있으면 매칭하지 않음
                                    if (!IsProtectedText(originalText, isMeleeWeapon))
                                    {
                                        // 로컬라이즈된 이름 먼저 확인
                                        string? reloadTimeKey = GetStatKeyFromHash(boostData.statHash);
                                        bool matchedByLocalization = false;
                                        if (!string.IsNullOrEmpty(reloadTimeKey))
                                        {
                                            string? localizedReloadTime = StatLocalizationHelper.GetGameLocalizedText(reloadTimeKey);
                                            if (!string.IsNullOrEmpty(localizedReloadTime) && 
                                                originalText.Equals(localizedReloadTime, StringComparison.OrdinalIgnoreCase))
                                            {
                                                matchedByLocalization = true;
                                            }
                                        }
                                        
                                        // 로컬라이제이션 매칭 실패 시 추가 변형 확인 (한글 패치 변형)
                                        if (!matchedByLocalization)
                                        {
                                            if (originalText.Equals("장전 시간", StringComparison.OrdinalIgnoreCase) ||
                                                originalText.Equals("재장전 시간", StringComparison.OrdinalIgnoreCase) ||
                                                originalText.Equals("장전시간", StringComparison.OrdinalIgnoreCase) ||
                                                originalText.Equals("재장전시간", StringComparison.OrdinalIgnoreCase) ||
                                                originalText.Equals("Reload Time", StringComparison.OrdinalIgnoreCase))
                                            {
                                                matchedStatHash = boostData.statHash;
                                                matchedBoost = boostData.boostPercent;
                                                break;
                                            }
                                        }
                                        else
                                        {
                                            matchedStatHash = boostData.statHash;
                                            matchedBoost = boostData.boostPercent;
                                            break;
                                        }
                                    }
                                }
                            }
                        }
                    }
                    
                    
                    // 스탯 이름이 매칭된 경우, 값 찾기 (DuckBlessingCurse 방식)
                    if (matchedStatHash.HasValue && matchedBoost.HasValue)
                    {
                        // 근접 무기인 경우 MeleeWeaponStats에 포함된 스탯은 제외하지 않음
                        if (isMeleeWeapon)
                        {
                            var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                            if (!meleeStats.Contains(matchedStatHash.Value))
                            {
                                // 근접 무기인데 MeleeWeaponStats에 포함되지 않은 스탯은 건너뛰기
                                continue;
                            }
                        }
                        else
                        {
                            // 총기인 경우 제외된 스탯은 건너뛰기
                            if (StatBoostSystem.ExcludedStats.Contains(matchedStatHash.Value))
                                continue;
                        }
                        
                        // 스탯 이름이 매칭되면 바로 처리
                        // 같은 스탯 해시는 한 번만 처리 (중복 방지)
                        // 주의: processedStatHashes는 값 텍스트를 성공적으로 찾았을 때만 추가
                        // 스탯 이름만 매칭되고 값 텍스트를 찾지 못한 경우는 다시 시도 가능
                        // 같은 스탯 해시가 이미 처리되었는지 확인 (값 텍스트를 찾았을 때만 체크)
                        
                        bool valueFound = false;
                        // 수직/수평 반동의 경우 값 텍스트 확인
                        int recoilVHash = "RecoilScaleV".GetHashCode();
                        int recoilHHash = "RecoilScaleH".GetHashCode();
                        bool isRecoilStat = matchedStatHash.Value == recoilVHash || matchedStatHash.Value == recoilHHash;
                        
                        // 스탯 이름 다음 인덱스가 값이지만, UI 구조에 따라 1~3까지 확인
                        int maxOffset = 1;
                        
                        // 현재 텍스트와 다음 몇 개의 텍스트에서 숫자 값 찾기
                        for (int offset = 1; offset <= maxOffset && i + offset < allTexts.Length; offset++)
                        {
                            int checkIndex = i + offset;
                        
                        // 이미 처리된 인덱스는 건너뛰기
                        if (processedIndices.Contains(checkIndex))
                        {
                            // 값 인덱스가 이미 처리되었지만, 다른 스탯 이름일 수 있으므로
                            // 같은 스탯 해시인지 확인
                            // 다른 스탯 해시면 계속 진행 (같은 값 인덱스에 여러 스탯이 있을 수 있음)
                            // 같은 스탯 해시면 이미 처리된 것으로 간주
                            if (processedStatHashes.Contains(matchedStatHash.Value))
                            {
                                processedIndices.Add(i);
                                valueFound = true;
                                break;
                            }
                            // 다른 스탯 해시면 계속 진행 (값 텍스트를 찾을 수 있을 수도 있음)
                        }
                        
                        var valueComponent = allTexts[checkIndex];
                        if (valueComponent == null)
                            continue;

                        string valueText = valueComponent.text?.Trim() ?? "";
                        
                        if (string.IsNullOrEmpty(valueText))
                            continue;
                        
                        // 수직/수평 반동의 경우 값 텍스트가 숫자인지 확인
                        if (isRecoilStat)
                        {
                            string recoilNumberText = Regex.Replace(valueText, @"[+\-%\s]", "").Trim();
                            if (string.IsNullOrEmpty(recoilNumberText) || !Regex.IsMatch(recoilNumberText, @"^[\d.,\-+eE]+$"))
                            {
                                // 숫자가 아니면 건너뛰기
                                continue;
                            }
                        }
                        
                        // 이미 수정된 텍스트는 건너뛰기 (중복 방지)
                        if (valueText.Contains("<color=") && (valueText.Contains("(+") || valueText.Contains("(-")))
                            continue;

                        // 보호된 값 인덱스인지 확인 (가장 먼저 확인)
                        // DuckBlessingCurse 방식: 보호된 값 인덱스를 사용하지 않음
                        // 대신 이전 텍스트가 보호된 텍스트인지 확인
                        bool isProtectedValue = false;
                        
                        // 이전 텍스트(스탯 이름)가 보호된 패턴인지 확인 (offset 1~3까지)
                        // 예: "현재 장탄수", "출처", "구경" 다음의 값은 절대 건드리지 않음
                        for (int prevOffset = 1; prevOffset <= 3 && checkIndex - prevOffset >= 0; prevOffset++)
                        {
                            int prevIndex = checkIndex - prevOffset;
                            var prevTextComponent = allTexts[prevIndex];
                            if (prevTextComponent != null)
                            {
                                string prevText = prevTextComponent.text?.Trim() ?? "";
                                if (IsProtectedText(prevText, isMeleeWeapon))
                                {
                                    isProtectedValue = true;
                                    break;
                                }
                            }
                        }
                        
                        // 값 텍스트 자체가 보호된 패턴인지 확인
                        // 단, 숫자 패턴인 경우는 보호된 텍스트가 아님 (스탯 값이므로)
                        if (!isProtectedValue && !Regex.IsMatch(valueText, @"^[\d.,\-+eE\s%]+$"))
                        {
                            if (IsProtectedText(valueText, isMeleeWeapon))
                            {
                                isProtectedValue = true;
                            }
                        }
                        
                        if (isProtectedValue)
                        {
continue;
                        }
                        
                        // 제외된 스탯의 값 텍스트도 건너뛰기
                        // 이전 텍스트가 제외된 스탯인지 확인
                        if (!isProtectedValue)
                        {
                            for (int prevOffset = 1; prevOffset <= 3 && checkIndex - prevOffset >= 0; prevOffset++)
                            {
                                int prevIndex = checkIndex - prevOffset;
                                var prevTextComponent = allTexts[prevIndex];
                                if (prevTextComponent != null)
                                {
                                    string prevText = prevTextComponent.text?.Trim() ?? "";
                                    // 이전 텍스트가 제외된 스탯의 로컬라이즈된 이름인지 확인
                                    foreach (var excludedStatHash in StatBoostSystem.ExcludedStats)
                                    {
                                        string? excludedStatKey = GetStatKeyFromHash(excludedStatHash);
                                        if (!string.IsNullOrEmpty(excludedStatKey))
                                        {
                                            string? excludedStatName = StatLocalizationHelper.GetGameLocalizedText(excludedStatKey);
                                            if (!string.IsNullOrEmpty(excludedStatName) && 
                                                prevText.Equals(excludedStatName, StringComparison.OrdinalIgnoreCase))
                                            {
                                                isProtectedValue = true;
                                                break;
                                            }
                                        }
                                    }
                                    if (isProtectedValue)
                                        break;
                                }
                            }
                        }
                        
                        // 보호된 값이면 건너뛰기
                        if (isProtectedValue)
                        {
// 보호된 값이므로 스탯 이름 인덱스도 처리된 것으로 표시 (중복 방지)
                            processedIndices.Add(i);
                            processedIndices.Add(checkIndex); // 값 인덱스도 처리된 것으로 표시
                            valueFound = true; // 값은 보호되었으므로 찾은 것으로 표시
                            break;
                        }

                        // 이미 수정된 텍스트는 먼저 복원 (이전 총기의 수정된 텍스트일 수 있음)
                        if (valueText.Contains("<color=") && (valueText.Contains("(+") || valueText.Contains("(-")))
                        {
                            // 이전에 수정된 텍스트인 경우 원본으로 복원 시도
                            // <color=...> 태그와 변화량 텍스트 제거
                            string cleanedText = System.Text.RegularExpressions.Regex.Replace(
                                valueText, 
                                @"\s*<color=[^>]*>\([+-][^)]*\)</color>", 
                                "").Trim();
                            
                            // 원본 텍스트로 저장 (복원용) - 아이템 ID별로 관리
                            if (!_originalTextsByItem.ContainsKey(item.TypeID))
                            {
                                _originalTextsByItem[item.TypeID] = new Dictionary<TextMeshProUGUI, string>();
                            }
                            if (!_originalTextsByItem[item.TypeID].ContainsKey(valueComponent))
                            {
                                _originalTextsByItem[item.TypeID][valueComponent] = cleanedText;
                            }
                            
                            // 원본 텍스트로 복원
                            valueComponent.text = cleanedText;
                            valueText = cleanedText;
                        }

                            // 숫자 추출 시도 (다양한 형식 지원)
                            // 값 텍스트가 실제로 숫자인지 확인 (보호된 텍스트나 다른 스탯 이름이 아닌지)
                            string numberText = Regex.Replace(valueText, @"[+\-%\s]", "").Trim();
                            
                            // 빈 문자열이거나 너무 긴 경우 건너뛰기
                            if (string.IsNullOrEmpty(numberText) || numberText.Length > 20)
                                continue;
                            
                            // 숫자가 아닌 문자만 포함된 경우 건너뛰기 (예: "N/A", "∞", 스탯 이름 등)
                            if (!Regex.IsMatch(numberText, @"^[\d.,\-+eE]+$"))
                                continue;
                            
                            bool hasPercent = valueText.Contains("%");
                            
                            if (float.TryParse(numberText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float displayedValue))
                            {
                                // 정수 단위 스탯인지 확인 (Capacity 등)
                                bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(matchedStatHash.Value);
                                
                                // 감소 스탯인지 확인 (ReloadTime, ScatterFactor, RecoilScale 등)
                                bool isDecreaseStat = StatBoostSystem.DecreaseStats.Contains(matchedStatHash.Value);
                                
                                // BulletSpeed와 BulletDistance는 증가 스탯이므로 명시적으로 처리
                                // (해시코드 매핑 오류 방지)
                                // -523211827: BulletSpeed (로그에서 확인됨), -204060751: BulletDistance (둘 다 증가 스탯)
                                if (matchedStatHash.Value == "BulletSpeed".GetHashCode() || 
                                    matchedStatHash.Value == -523211827 || 
                                    matchedStatHash.Value == -204060751 ||
                                    matchedStatHash.Value == "BulletDistance".GetHashCode())
                                {
                                    isDecreaseStat = false; // BulletSpeed와 BulletDistance는 항상 증가 스탯
                                }
                                
                                // 값 텍스트에 변화량 추가 (절대값으로 표시)
                                string boostText;
                                
                                // 고정 증가량 스탯인지 확인
                                bool isFixedIncrementStat = StatBoostSystem.FixedIncrementStats.Contains(matchedStatHash.Value);
                                
                                if (isIntegerStat)
                                {
                                    // 정수 단위 스탯 (Capacity): +1, +2 등으로 표시 (이미 절대값)
                                    int boostValue = (int)matchedBoost.Value;
                                    // 0보다 큰 값만 표시
                                    if (boostValue > 0)
                                    {
                                        boostText = $"(+{boostValue})";
                                    }
                                    else
                                    {
                                        boostText = ""; // 0이면 표시하지 않음
                                    }
}
                                else if (isFixedIncrementStat)
                                {
                                    // 고정 증가량 스탯: statBoosts에 저장된 값이 이미 절대값이므로 직접 사용
                                    // 값이 0.001 미만이면 강화가 없는 것으로 간주하여 표시하지 않음
                                    if (matchedBoost.Value < 0.001f)
                                    {
                                        boostText = ""; // 강화가 없으면 표시하지 않음
                                    }
                                    else
                                    {
                                        string formattedValue = FormatStatBoostValue(matchedBoost.Value);
                                        boostText = $"(+{formattedValue})";
                                    }
                                }
                                else
                                {
                                    // 원본 값을 가져와서 절대값 계산
                                    float originalValue = 0f;
                                    if (fullData.originalStats != null && fullData.originalStats.TryGetValue(matchedStatHash.Value, out float origValueFromDict))
                                    {
                                        originalValue = origValueFromDict;
                                }
                                    // 원본 값이 없으면 0으로 유지 (이미 fullData.originalStats에서 확인했으므로)
                                    
                                    // 원본 값이 여전히 0이면 현재 표시된 값을 기반으로 역산
                                    if (originalValue <= 0f)
                                    {
                                        if (isDecreaseStat)
                                        {
                                            // 감소 스탯: displayedValue = originalValue * (1 - boostPercent/100)
                                            // originalValue = displayedValue / (1 - boostPercent/100)
                                            originalValue = displayedValue / (1f - matchedBoost.Value / 100f);
                                        }
                                        else
                                        {
                                            // 증가 스탯: displayedValue = originalValue * (1 + boostPercent/100)
                                            // originalValue = displayedValue / (1 + boostPercent/100)
                                            originalValue = displayedValue / (1f + matchedBoost.Value / 100f);
                                        }
                                    }
                                    
                                    // 절대값 계산
                                    float absoluteValue = originalValue * (matchedBoost.Value / 100f);
                                    
                                    // 0.001 미만이면 표시하지 않음
                                    if (absoluteValue < 0.001f)
                                    {
                                        boostText = ""; // 강화가 없으면 표시하지 않음
                                    }
                                    else
                                    {
                                        // 포맷팅된 값 가져오기
                                        string formattedValue = FormatStatBoostValue(absoluteValue);
                                        
                                        // "0"이면 표시하지 않음
                                        if (formattedValue == "0")
                                        {
                                            boostText = "";
                                        }
                                        else
                                        {
                                            if (isDecreaseStat)
                                            {
                                                // 감소 스탯: 절대 감소량 표시
                                                boostText = $"(-{formattedValue})";
                                            }
                                            else
                                            {
                                                // 증가 스탯: 절대 증가량 표시
                                                boostText = $"(+{formattedValue})";
                                            }
                                        }
                                    }
                                }
                                
                                // boostText가 비어있으면 강화 표시 없이 원본 값만 표시
                                string modifiedValueText = string.IsNullOrEmpty(boostText) 
                                    ? valueText 
                                    : $"{valueText} <color=yellow>{boostText}</color>";
                                
                                // 원본 텍스트 저장 (복원용) - 아이템 ID별로 관리
                                if (!_originalTextsByItem.ContainsKey(item.TypeID))
                                {
                                    _originalTextsByItem[item.TypeID] = new Dictionary<TextMeshProUGUI, string>();
                                }
                                if (!_originalTextsByItem[item.TypeID].ContainsKey(valueComponent))
                                {
                                    _originalTextsByItem[item.TypeID][valueComponent] = valueText;
                                }
                                
                                // 값 텍스트 수정 (DuckBlessingCurse 방식: 단순히 text만 설정, 추가 UI 업데이트 없음)
                                valueComponent.text = modifiedValueText;
                                processedIndices.Add(checkIndex); // 값 인덱스 추가
                                processedIndices.Add(i); // 스탯 이름 인덱스도 추가 (값을 찾았으므로)
                                processedStatHashes.Add(matchedStatHash.Value); // 스탯 해시도 추가 (중복 방지)
                                
valueFound = true;
                                break;
                            }
                            
                            // 값 텍스트를 찾지 못한 경우는 조용히 넘어감 (DuckBlessingCurse 방식)
                        }
                        
                        // 값 텍스트를 찾지 못한 경우는 조용히 넘어감
                        if (!valueFound)
                        {
}
                    }
                }
            }
            catch (Exception ex)
            {
}
            finally
            {
                _isProcessing = false;
            }
        }

        /// <summary>
        /// 아이템 이름 텍스트만 초기화 (숙련도 표시 제거)
        /// </summary>
        private void ClearItemNameText()
        {
            try
            {
                // 아이템 이름 복원
                if (_itemNameTextComponent != null && _originalItemName != null)
                {
                    // 숙련도 표시 제거 (정규식으로 +숫자 패턴 제거)
                    string textToRestore = System.Text.RegularExpressions.Regex.Replace(
                        _itemNameTextComponent.text ?? "", 
                        @"\s*\+\d+\s*$", 
                        "").Trim();
                    
                    // 줄바꿈으로 추가된 경험치 게이지 제거
                    if (textToRestore.Contains("\n"))
                    {
                        string[] lines = textToRestore.Split('\n');
                        // 마지막 줄이 게이지 형태인지 확인 ([로 시작하고 %로 끝남)
                        if (lines.Length > 1 && lines[lines.Length - 1].Contains("[") && lines[lines.Length - 1].Contains("%"))
                        {
                            textToRestore = string.Join("\n", lines, 0, lines.Length - 1);
                        }
                    }
                    
                    // 원본 이름이 비어있으면 저장된 원본 사용
                    if (string.IsNullOrEmpty(textToRestore))
                    {
                        textToRestore = _originalItemName;
                    }
                    
                    _itemNameTextComponent.text = textToRestore;
                }
                
                _itemNameTextComponent = null;
                _originalItemName = null;
            }
            catch (Exception ex)
            {
}
        }

        /// <summary>
        /// UI의 모든 수정된 텍스트를 초기화 (사용 안 함 - 스탯 디스플레이 비활성화)
        /// </summary>
        private void ClearAllModifiedTexts(ItemHoveringUI uiInstance)
        {
            // 스탯 디스플레이 기능이 비활성화되어 있으므로 아이템 이름만 초기화
            ClearItemNameText();
        }
        
        /// <summary>
        /// ItemPropertiesDisplay를 다시 초기화하여 이전 아이템의 모든 텍스트를 완전히 제거
        /// </summary>
        private void ResetItemPropertiesDisplay(ItemHoveringUI uiInstance, Item item)
        {
            if (uiInstance == null || item == null)
                return;
            
            try
            {
                // itemProperties 필드 찾기 (리플렉션)
                var itemPropertiesField = typeof(ItemHoveringUI).GetField("itemProperties",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                
                if (itemPropertiesField != null)
                {
                    var itemProperties = itemPropertiesField.GetValue(uiInstance);
                    if (itemProperties != null)
                    {
                        // Setup 메서드 찾기
                        var setupMethod = itemProperties.GetType().GetMethod("Setup",
                            BindingFlags.Public | BindingFlags.Instance);
                        
                        if (setupMethod != null)
                        {
                            // Setup(item) 호출하여 ItemPropertiesDisplay를 완전히 초기화
                            setupMethod.Invoke(itemProperties, new object[] { item });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // 오류 발생 시 조용히 넘어감
            }
        }
        
        /// <summary>
        /// UI의 모든 텍스트에서 강화 표시 제거 (아이템 변경 시 이전 총기의 정보가 남아있지 않도록)
        /// </summary>
        private void RemoveAllStatBoostsFromUI(ItemHoveringUI uiInstance)
        {
            if (uiInstance == null)
                return;
            
            try
            {
                // LayoutParent 찾기
                Transform? layoutParent = null;
                var layoutParentProp = typeof(ItemHoveringUI).GetProperty("LayoutParent",
                    BindingFlags.Public | BindingFlags.Instance);
                
                if (layoutParentProp != null)
                {
                    layoutParent = layoutParentProp.GetValue(uiInstance) as Transform;
                }
                
                if (layoutParent == null)
                    return;
                
                // 모든 TextMeshProUGUI 찾기
                TextMeshProUGUI[] allTexts = layoutParent.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (allTexts == null || allTexts.Length == 0)
                    return;
                
                // 모든 텍스트에서 강화 표시 제거
                foreach (var textComp in allTexts)
                {
                    if (textComp == null)
                        continue;
                    
                    string text = textComp.text ?? "";
                    if (string.IsNullOrEmpty(text))
                        continue;
                    
                    // 원본 텍스트 저장 (복원용)
                    // _originalTextsByItem에서 원본을 찾아서 복원 시도
                    string originalText = text;
                    bool foundOriginal = false;
                    
                    // 모든 아이템의 원본 텍스트에서 찾기
                    foreach (var itemDict in _originalTextsByItem.Values)
                    {
                        if (itemDict.TryGetValue(textComp, out string savedOriginal))
                        {
                            originalText = savedOriginal;
                            foundOriginal = true;
                            break;
                        }
                    }
                    
                    // 원본을 찾지 못했으면 현재 텍스트에서 강화 표시만 제거
                    if (!foundOriginal)
                    {
                        // 강화 표시 패턴 제거: <color=yellow>(+...)</color> 또는 <color=yellow>(-...)</color>
                        // 다양한 패턴 지원: <color=yellow>, <color=#FFFF00>, <color=#ffff00> 등
                        originalText = System.Text.RegularExpressions.Regex.Replace(
                            text,
                            @"\s*<color[^>]*>\([+-][^)]+\)</color>",
                            "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                        
                        // <color> 태그가 남아있으면 제거 (빈 태그)
                        originalText = System.Text.RegularExpressions.Regex.Replace(
                            originalText,
                            @"<color=[^>]*></color>",
                            "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                        
                        // 공백이 여러 개면 하나로 정리
                        originalText = System.Text.RegularExpressions.Regex.Replace(
                            originalText,
                            @"\s+",
                            " ").Trim();
                    }
                    
                    // 텍스트가 변경되었으면 업데이트
                    if (originalText != text)
                    {
                        textComp.text = originalText;
                    }
                }
            }
            catch (Exception ex)
            {
                // 오류 발생 시 조용히 넘어감
            }
        }

        /// <summary>
        /// 원본 텍스트 복원 (현재 아이템 또는 특정 아이템)
        /// </summary>
        private void RestoreOriginalTexts(int? itemId = null)
        {
            // 복원할 아이템 ID 결정 (지정되지 않으면 현재 아이템)
            int targetItemId = itemId ?? _currentItemId ?? -1;
            
            if (targetItemId == -1)
            {
                // 아이템 ID가 없으면 모든 텍스트 복원 (안전장치)
                foreach (var itemDict in _originalTextsByItem.Values)
                {
                    foreach (var kvp in itemDict)
                    {
                        if (kvp.Key != null)
                        {
                            // 원본 텍스트로 복원
                            kvp.Key.text = kvp.Value;
                        }
                    }
                }
                _originalTextsByItem.Clear();
            }
            else
            {
                // 특정 아이템의 텍스트만 복원
                if (_originalTextsByItem.TryGetValue(targetItemId, out var originalTexts))
                {
                    foreach (var kvp in originalTexts)
                    {
                        if (kvp.Key != null)
                        {
                            // 원본 텍스트로 복원
                            kvp.Key.text = kvp.Value;
                        }
                    }
                    _originalTextsByItem.Remove(targetItemId);
                }
            }
            
            // 아이템 이름 복원
            if (_itemNameTextComponent != null && _originalItemName != null)
            {
                // 숙련도 표시 제거 (정규식으로 +숫자 패턴 제거)
                string textToRestore = System.Text.RegularExpressions.Regex.Replace(
                    _itemNameTextComponent.text ?? "", 
                    @"\s*\+\d+\s*$", 
                    "").Trim();
                
                // 원본 이름이 비어있으면 저장된 원본 사용
                if (string.IsNullOrEmpty(textToRestore))
                {
                    textToRestore = _originalItemName;
                }
                
                _itemNameTextComponent.text = textToRestore;
}
            
            // 아이템 이름 관련 정보만 초기화 (현재 아이템 ID는 유지)
            _itemNameTextComponent = null;
            _originalItemName = null;
        }


        /// <summary>
        /// 외부에서 호출 가능한 UI 새로고침 메서드 (경험치 변경 시 호출)
        /// </summary>
        public void RefreshItemDisplay(ItemHoveringUI uiInstance, Item item)
        {
            if (uiInstance == null || item == null)
                return;
            
            // 경험치 변경 시 표시 플래그 초기화하여 다시 표시 가능하도록 함
            if (_displayedProficiencyItemId.HasValue && _displayedProficiencyItemId.Value == item.TypeID)
            {
                _displayedProficiencyItemId = null;
            }
            
            // 경험치 게이지와 숙련도 표시 업데이트
            DisplayProficiencyOnItemName(uiInstance, item);
        }
        
        /// <summary>
        /// 레벨 상승 표시 (PopText를 사용하여 데미지 표시와 같은 레이어에 표시)
        /// </summary>
        public void ShowLevelUp(int itemId, int newLevel, List<(int statHash, float boostPercent)>? boostedStats = null)
        {
            if (newLevel <= 0)
                return;
            
            try
            {
                var player = CharacterMainControl.Main;
                if (player == null || player.transform == null)
                    return;
                
                // 플레이어 위치 위에 표시 (데미지 표시와 동일한 높이: damagePoint + Vector3.up * 2f)
                Vector3 displayPosition = player.transform.position + Vector3.up * 2f;
                
                // 레벨업 텍스트 (다국어 지원)
                string levelUpText = GetLocalizedLevelUpText();
                string displayText = $"{levelUpText} Lv.{newLevel}";
                
                // 강화된 스탯 정보 추가
                if (boostedStats != null && boostedStats.Count > 0)
                {
                    // 첫 번째 강화된 스탯 정보 표시
                    var firstBoost = boostedStats[0];
                    string statName = StatLocalizationHelper.GetLocalizedStatName(firstBoost.statHash) ?? $"Stat_{firstBoost.statHash}";
                    string boostSymbol;
                    
                    // 감소 스탯인지 확인
                    bool isDecreaseStat = StatBoostSystem.DecreaseStats.Contains(firstBoost.statHash);
                    
                    if (isDecreaseStat)
                    {
                        boostSymbol = "▼";
                    }
                    else
                    {
                        boostSymbol = "▲";
                    }
                    
                    displayText += $" → {statName} {boostSymbol}";
                    
                    // 여러 스탯이 강화된 경우 표시
                    if (boostedStats.Count > 1)
                    {
                        displayText += $" (+{boostedStats.Count - 1})";
                    }
                }
                
                // 레벨업 색상 (시안색, 크리티컬 데미지와 동일한 스타일)
                Color levelUpColor = Color.cyan;
                
                // 레벨업 크기 (크리티컬 데미지와 동일하게)
                float levelUpSize = 1.2f;
                
                // 크리티컬 스프라이트 가져오기
                Sprite critSprite = null;
                if (GameplayDataSettings.UIStyle != null)
                {
                    critSprite = GameplayDataSettings.UIStyle.CritPopSprite;
                }
                
                // PopText로 표시 (크리티컬 데미지와 동일한 방식: 크리티컬 스프라이트 사용)
                PopText.Pop(displayText, displayPosition, levelUpColor, levelUpSize, critSprite);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ShowLevelUp 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 경험치 증가량 표시 (PopText를 사용하여 데미지 표시와 같은 레이어에 표시)
        /// 같은 프레임 내 여러 경험치는 합산하여 표시
        /// </summary>
        public void ShowXPGain(int itemId, int xpAmount)
        {
            if (xpAmount <= 0)
                return;
            
            float currentTime = Time.time;
            
            // 같은 아이템에 대해 짧은 시간 내 경험치가 추가되면 합산
            if (_pendingXPGain.TryGetValue(itemId, out var pending))
            {
                float timeSinceLastUpdate = currentTime - pending.lastUpdateTime;
                
                // 0.1초 내 경험치는 합산
                if (timeSinceLastUpdate < XP_MERGE_WINDOW)
                {
                    _pendingXPGain[itemId] = (pending.totalXP + xpAmount, currentTime, "");
                    return; // 합산만 하고 표시는 나중에
                }
                else
                {
                    // 시간이 지났으면 이전 경험치를 표시
                    ShowXPGainPopText(pending.totalXP);
                }
            }
            
            // 새로운 경험치를 대기 목록에 추가
            _pendingXPGain[itemId] = (xpAmount, currentTime, "");
        }
        
        /// <summary>
        /// 합산된 경험치를 PopText로 표시 (데미지 표시와 동일한 스타일)
        /// </summary>
        private void ShowXPGainPopText(int xpAmount)
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player == null || player.transform == null)
                    return;
                
                // 플레이어 위치 위에 표시 (데미지 표시와 동일한 높이: damagePoint + Vector3.up * 2f)
                Vector3 displayPosition = player.transform.position + Vector3.up * 2f;
                
                // 경험치 텍스트 (노란색, 데미지 표시와 유사한 스타일)
                string displayText = $"+{xpAmount} XP";
                Color xpColor = Color.yellow;
                
                // 경험치 크기 (일반 데미지와 동일한 크기)
                float xpSize = 1.0f;
                
                // PopText로 표시 (데미지 표시와 동일한 방식)
                PopText.Pop(displayText, displayPosition, xpColor, xpSize, null);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ShowXPGainPopText 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 대기 중인 경험치를 주기적으로 표시 (OnGUI에서 호출)
        /// </summary>
        private void FlushPendingXPGain()
        {
            float currentTime = Time.time;
            var itemsToFlush = new List<int>();
            
            foreach (var kvp in _pendingXPGain)
            {
                float timeSinceLastUpdate = currentTime - kvp.Value.lastUpdateTime;
                if (timeSinceLastUpdate >= XP_MERGE_WINDOW)
                {
                    ShowXPGainPopText(kvp.Value.totalXP);
                    itemsToFlush.Add(kvp.Key);
                }
            }
            
            foreach (var itemId in itemsToFlush)
            {
                _pendingXPGain.Remove(itemId);
            }
        }
        
        /// <summary>
        /// OnGUI - 대기 중인 경험치를 주기적으로 표시하기 위해 호출
        /// (PopText를 사용하므로 실제 UI 렌더링은 하지 않음)
        /// </summary>
        public void OnGUI()
        {
            // 대기 중인 경험치를 주기적으로 표시
            FlushPendingXPGain();
        }

        /// <summary>
        /// 레벨업 텍스트를 다국어로 가져오기
        /// </summary>
        private string GetLocalizedLevelUpText()
        {
            try
            {
                // 게임의 LocalizationManager를 통해 "레벨업!" 텍스트 가져오기 시도
                string? localizedText = StatLocalizationHelper.GetGameLocalizedText("LevelUp");
                if (!string.IsNullOrEmpty(localizedText))
                {
                    return localizedText;
                }
                
                // LocalizationManager에서 가져오지 못했으면 언어별 기본값 사용
                SystemLanguage currentLanguage = SodaCraft.Localizations.LocalizationManager.CurrentLanguage;
                return currentLanguage switch
                {
                    SystemLanguage.Korean => "레벨업!",
                    SystemLanguage.English => "Level Up!",
                    SystemLanguage.Japanese => "レベルアップ!",
                    SystemLanguage.ChineseSimplified => "升级！",
                    SystemLanguage.ChineseTraditional => "升級！",
                    SystemLanguage.Russian => "Повышение уровня!",
                    SystemLanguage.German => "Level Aufstieg!",
                    SystemLanguage.French => "Niveau Supérieur!",
                    SystemLanguage.Spanish => "¡Subir de Nivel!",
                    SystemLanguage.Portuguese => "Subir de Nível!",
                    SystemLanguage.Italian => "Salita di Livello!",
                    _ => "Level Up!" // 기본값 (영어)
                };
            }
            catch (Exception ex)
            {
return "Level Up!"; // 오류 시 기본값
            }
        }
        
        /// <summary>
        /// 무기 이름 옆에 숙련도 표시 (+숙련도)
        /// </summary>
        private void DisplayProficiencyOnItemName(ItemHoveringUI uiInstance, Item item)
        {
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: 메서드 호출됨 - itemId={item?.TypeID ?? -1}, uiInstance={uiInstance != null}");
#endif
            
            if (uiInstance == null || item == null)
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: uiInstance 또는 item이 null이어서 리턴");
#endif
                return;
            }
            
            // 현재 아이템이 맞는지 확인 (다른 아이템으로 변경되었으면 중단)
            // 단, _currentItemId가 아직 설정되지 않았으면 허용 (초기 호출)
            if (_currentItemId.HasValue && _currentItemId.Value != item.TypeID)
            {
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] DisplayProficiencyOnItemName: 아이템 ID 불일치로 리턴 - _currentItemId={_currentItemId.Value}, item.TypeID={item.TypeID}");
#endif
                return;
            }
            
            // 최초 1회만 표시하도록 체크 (같은 아이템에 대해 중복 호출 방지)
            // 단, 다른 아이템으로 변경되었거나 경험치가 변경된 경우에는 다시 표시
            if (_displayedProficiencyItemId.HasValue && _displayedProficiencyItemId.Value == item.TypeID)
            {
                // 이미 표시된 아이템이면 경험치 변경 여부만 확인
                var dataManager = WeaponProficiencyDataManager.Instance;
                var fullData = dataManager.GetRuntimeProficiencyData(item);
                
                // 경험치나 레벨이 변경되지 않았으면 중복 표시 방지
                if (fullData != null && _itemNameTextComponent != null)
                {
                    string currentText = _itemNameTextComponent.text ?? "";
                    // 이미 경험치 게이지가 표시되어 있으면 업데이트만 수행 (중복 추가 방지)
                    if (currentText.Contains("[") && currentText.Contains("%"))
                    {
                        return; // 이미 표시되어 있으면 중복 호출 방지
                    }
                }
            }
            
            try
            {
                // 무기인지 확인 (총기 또는 근접 무기)
                if (!GunHelper.IsWeapon(item))
                    return;

                // 숙련도 데이터 가져오기 (런타임 객체 주소 기반)
                var dataManager = WeaponProficiencyDataManager.Instance;
                
                // 현재 아이템의 위치 정보 가져오기
                string currentLocation = ItemLocationHelper.GetItemLocation(item);
                int currentItemAddress = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item);
                
                // 런타임 객체 주소 기반으로 데이터 가져오기
                var fullData = dataManager.GetRuntimeProficiencyData(item);
                
                // 런타임 데이터를 찾았지만 위치가 변경되었는지 확인
                if (fullData != null)
                {
                    string savedLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(fullData.uniqueId);
                    if (savedLocation != currentLocation)
                    {
                        // 위치가 변경되었으면 위치 정보 업데이트
                        fullData.uniqueId = $"{fullData.itemId}_{currentItemAddress}_{currentLocation}";
                        fullData.lastLocationUpdateTime = Time.timeAsDouble;
                        
                        // 런타임 데이터 저장 (위치 정보 업데이트)
                        dataManager.SaveRuntimeProficiencyData(item, fullData);
                        
}
                }
                
                // 런타임 데이터가 없으면 위치 기반 데이터를 찾아서 매핑
                if (fullData == null)
                {
                    // 1단계: 현재 위치의 데이터 찾기
                    var locationData = dataManager.GetWeaponProficiencyFullData(currentLocation);
                    if (locationData != null && locationData.itemId == item.TypeID)
                    {
                        // 위치 기반 데이터를 런타임 객체 주소와 매핑
                        dataManager.MapLocationDataToRuntimeObject(item, currentLocation);
                        fullData = dataManager.GetRuntimeProficiencyData(item);
                        
}
                    
                    // 2단계: 현재 위치에서 찾지 못했으면 모든 저장된 데이터에서 TypeID로 검색
                    if (fullData == null)
                    {
                        var allSavedData = dataManager.GetAllProficiencyData();
                        foreach (var kvp in allSavedData)
                        {
                            var savedData = kvp.Value;
                            if (savedData != null && savedData.itemId == item.TypeID)
                            {
                                // 저장된 데이터의 위치 추출
                                string savedDataLocation = ItemUniqueIdMatcher.ExtractLocationFromUniqueId(kvp.Key);
                                
                                // 현재 위치와 일치하는 데이터를 찾았으면 매핑
                                if (savedDataLocation == currentLocation || savedDataLocation == "Unknown")
                                {
                                    dataManager.MapLocationDataToRuntimeObject(item, kvp.Key);
                                    fullData = dataManager.GetRuntimeProficiencyData(item);
                                    
break;
                                }
                            }
                        }
                    }
                }
                
                // statBoosts가 비어있지만 statBoostsList에는 데이터가 있으면 복원
                if (fullData != null)
                {
                    if ((fullData.statBoosts == null || fullData.statBoosts.Count == 0) && 
                        fullData.statBoostsList != null && fullData.statBoostsList.Count > 0)
                    {
// statBoostsList에서 Dictionary 복원
                        var restoredStatBoosts = new Dictionary<int, float>();
                        foreach (var entry in fullData.statBoostsList)
                        {
                            if (entry != null)
                                restoredStatBoosts[entry.statHash] = entry.value;
                        }
                        fullData.statBoosts = restoredStatBoosts;
                        
                        // originalStats도 복원
                        if ((fullData.originalStats == null || fullData.originalStats.Count == 0) && 
                            fullData.originalStatsList != null && fullData.originalStatsList.Count > 0)
                        {
                            var restoredOriginalStats = new Dictionary<int, float>();
                            foreach (var entry in fullData.originalStatsList)
                            {
                                if (entry != null)
                                    restoredOriginalStats[entry.statHash] = entry.value;
                            }
                            fullData.originalStats = restoredOriginalStats;
                        }
                        
                        // 복원된 데이터를 런타임 데이터에 저장
                        dataManager.SaveRuntimeProficiencyData(item, fullData);
                        
}
                }
                
                if (fullData == null)
                    return;
                
                // 경험치가 있으면 게이지 표시 (경험치가 0이어도 표시)
                // 숙련도가 0이어도 경험치가 있으면 표시

                // LayoutParent 찾기
                Transform? layoutParent = null;
                var layoutParentProp = typeof(ItemHoveringUI).GetProperty("LayoutParent", 
                    BindingFlags.Public | BindingFlags.Instance);
                
                if (layoutParentProp != null)
                {
                    layoutParent = layoutParentProp.GetValue(uiInstance) as Transform;
                }

                if (layoutParent == null)
                    return;

                // UI 레이아웃이 완전히 구성되도록 강제 업데이트
                // Canvas와 LayoutRebuilder를 강제로 업데이트하여 텍스트 위치가 정확하게 계산되도록 함
                UnityEngine.Canvas.ForceUpdateCanvases();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(layoutParent.GetComponent<RectTransform>());
                
                // 레이아웃 업데이트 후 약간의 지연을 주어 텍스트가 완전히 설정되도록 함
                // 하지만 동기적으로 처리해야 하므로 추가 프레임 대기는 하지 않음
                
                // 모든 TextMeshProUGUI 찾기
                TextMeshProUGUI[] allTextsRaw = layoutParent.GetComponentsInChildren<TextMeshProUGUI>(true);
                if (allTextsRaw == null || allTextsRaw.Length == 0)
                    return;
                
                // 중복된 GameObject 인스턴스 제거 (같은 컴포넌트가 여러 번 포함되는 경우 방지)
                var uniqueTexts = new List<TextMeshProUGUI>();
                var seenGameObjects = new HashSet<UnityEngine.GameObject>();
                
                foreach (var textComp in allTextsRaw)
                {
                    if (textComp == null)
                        continue;
                        
                    // 같은 GameObject 인스턴스는 한 번만 추가
                    if (!seenGameObjects.Contains(textComp.gameObject))
                    {
                        uniqueTexts.Add(textComp);
                        seenGameObjects.Add(textComp.gameObject);
                    }
                }
                
                TextMeshProUGUI[] allTexts = uniqueTexts.ToArray();

                // 아이템 이름 찾기 (맨 위에 있는 텍스트를 우선적으로 찾기)
                // UI 구조상 아이템 이름은 보통 맨 위에 위치하므로, Transform의 순서를 고려
                TextMeshProUGUI? itemNameText = null;
                float maxFontSize = 0f;
                string itemDisplayName = item.DisplayName ?? "";
                
// Transform의 sibling index를 기준으로 정렬하여 맨 위 텍스트부터 확인
                var sortedTexts = allTexts
                    .Where(t => t != null)
                    .OrderByDescending(t => 
                    {
                        // Transform의 위치를 기준으로 정렬 (Y 좌표가 클수록 = 위쪽, 음수일 때는 덜 음수인 것이 위쪽)
                        RectTransform rect = t.GetComponent<RectTransform>();
                        if (rect != null)
                        {
                            return rect.anchoredPosition.y; // Y 좌표가 클수록(덜 음수일수록) 위쪽이므로 내림차순 정렬
                        }
                        return 0;
                    })
                    .ThenBy(t => t.transform.GetSiblingIndex()) // Y 좌표가 같으면 sibling index로 정렬
                    .ToList();
                
// 먼저 DisplayName과 정확히 일치하는 텍스트를 모든 텍스트에서 찾기 (Y 좌표 정렬과 무관하게)
                // UI 레이아웃이 완전히 구성되기 전에는 Y 좌표가 정확하지 않을 수 있으므로, DisplayName 일치를 우선 검색
if (!string.IsNullOrEmpty(itemDisplayName))
                {
                    foreach (var text in allTexts)
                    {
                        if (text == null) continue;

                        string textContent = text.text?.Trim() ?? "";
                        if (string.IsNullOrEmpty(textContent)) continue;

                        // Rich Text 태그 제거하여 비교
                        string cleanedText = System.Text.RegularExpressions.Regex.Replace(textContent, "<.*?>", "");
                        cleanedText = cleanedText.Trim();
                        
                        // 숙련도 표시 제거 (Lv.숫자, +숫자 패턴, 경험치 게이지 등)
                        // 이미 숙련도 표시가 추가된 텍스트도 DisplayName으로 시작하면 일치로 간주
                        string textWithoutProficiency = cleanedText;
                        // Lv.숫자 패턴 제거
                        textWithoutProficiency = System.Text.RegularExpressions.Regex.Replace(textWithoutProficiency, @"\s*Lv\.\d+\s*", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        // +숫자 패턴 제거
                        textWithoutProficiency = System.Text.RegularExpressions.Regex.Replace(textWithoutProficiency, @"\s*\(\+\d+\)\s*", " ");
                        // 경험치 게이지 제거 ([숫자%] 패턴)
                        textWithoutProficiency = System.Text.RegularExpressions.Regex.Replace(textWithoutProficiency, @"\s*\[[^\]]*\]\s*", " ");
                        // █ 패턴 제거
                        textWithoutProficiency = System.Text.RegularExpressions.Regex.Replace(textWithoutProficiency, @"\s*█+\s*", " ");
                        textWithoutProficiency = textWithoutProficiency.Trim();

                        // DisplayName과 정확히 일치하거나, DisplayName으로 시작하는 텍스트 찾기
                        if (textWithoutProficiency.Equals(itemDisplayName, StringComparison.OrdinalIgnoreCase) ||
                            textWithoutProficiency.StartsWith(itemDisplayName, StringComparison.OrdinalIgnoreCase))
                        {
                            itemNameText = text;
break; // 정확히 일치하는 텍스트를 찾았으면 즉시 종료
                        }
}
                }

                // DisplayName과 일치하는 텍스트를 찾지 못했으면 맨 위에 있는 가장 큰 폰트 크기의 텍스트 사용
                if (itemNameText == null)
                {
foreach (var text in sortedTexts)
                    {
                        if (text == null) continue;

                        string textContent = text.text?.Trim() ?? "";
                        if (string.IsNullOrEmpty(textContent)) continue;

                        // Rich Text 태그 제거
                        string cleanedText = System.Text.RegularExpressions.Regex.Replace(textContent, "<.*?>", "");
                        cleanedText = cleanedText.Trim();
                        
                        // 이미 숙련도 표시가 추가된 텍스트는 건너뛰기
                        if (cleanedText.Contains("Lv.") || (cleanedText.Contains("(+") && cleanedText.Contains(")")))
                        {
continue;
                        }

                        // 맨 위에 있는 가장 큰 폰트 크기의 텍스트를 아이템 이름으로 간주
                        if (text.fontSize > maxFontSize)
                        {
                            maxFontSize = text.fontSize;
                            itemNameText = text;
}
                    }
                }

                // 아이템 이름을 찾지 못했으면 맨 위에 있는 첫 번째 비어있지 않은 텍스트 사용
                if (itemNameText == null)
                {
foreach (var text in sortedTexts)
                    {
                        if (text != null && !string.IsNullOrEmpty(text.text?.Trim()))
                        {
                            itemNameText = text;
                            RectTransform rect = text.GetComponent<RectTransform>();
                            float yPos = rect != null ? rect.anchoredPosition.y : 0f;
                            int siblingIndex = text.transform.GetSiblingIndex();
                            string textContent = text.text?.Trim() ?? "";
                            string cleanedText = System.Text.RegularExpressions.Regex.Replace(textContent, "<.*?>", "").Trim();
break;
                        }
                    }
                }

                if (itemNameText == null)
                {
// 아이템 이름을 찾지 못한 경우, 모든 텍스트 컴포넌트에서 경험치 게이지 제거 (잘못된 위치에 추가된 것 방지)
                    foreach (var textComp in allTexts)
                    {
                        if (textComp == null) continue;
                        
                        string text = textComp.text ?? "";
                        if (string.IsNullOrEmpty(text)) continue;
                        
                        // 경험치 게이지 패턴 확인 ([숫자%] 또는 █ 패턴)
                        bool hasGauge = (text.Contains("[") && text.Contains("%")) || text.Contains("█");
                        
                        if (hasGauge)
                        {
                            // 줄바꿈으로 분리
                            string[] lines = text.Split('\n');
                            List<string> cleanedLines = new List<string>();
                            
                            foreach (string line in lines)
                            {
                                // 경험치 게이지 줄인지 확인 ([ 와 % 포함 또는 █ 포함)
                                string trimmedLine = line.Trim();
                                bool isGaugeLine = (trimmedLine.Contains("[") && trimmedLine.Contains("%")) || trimmedLine.Contains("█");
                                
                                if (!isGaugeLine)
                                {
                                    cleanedLines.Add(line);
                                }
                            }
                            
                            // 경험치 게이지가 제거된 텍스트로 업데이트
                            if (cleanedLines.Count < lines.Length)
                            {
                                textComp.text = string.Join("\n", cleanedLines);
}
                        }
                    }
                    return;
                }
// 다른 아이템을 열었는지 확인
                bool isDifferentItem = _currentItemId.HasValue && _currentItemId.Value != item.TypeID;
                
                // 다른 아이템인 경우에만 이전 아이템 이름 복원
                // 같은 아이템이면 텍스트 컴포넌트가 달라도 복원하지 않음 (다른 텍스트를 찾는 중일 수 있음)
                if (isDifferentItem)
                {
                    // 이전 아이템 이름 복원 (게이지와 숙련도 표시 제거)
                    if (_itemNameTextComponent != null && _originalItemName != null)
                    {
                        // 저장된 원본 이름으로 복원
                        _itemNameTextComponent.text = _originalItemName;
}
                    
                    // 현재 아이템 정보 저장
                    _itemNameTextComponent = itemNameText;
                    _currentItemId = item.TypeID;
                    
                    // 원본 이름 저장 (아이템의 DisplayName을 우선 사용, 더 안정적)
                    // DisplayName을 사용하면 텍스트를 읽고 수정할 필요가 없어 깜빡임 방지
                    _originalItemName = item.DisplayName ?? "";
                    
                    // DisplayName이 비어있으면 현재 텍스트에서 추출 (최후의 수단)
                    // 하지만 이 경우 텍스트가 이미 올바르게 설정되어 있을 수 있으므로 주의
                    if (string.IsNullOrEmpty(_originalItemName))
                    {
                        string currentText = itemNameText.text ?? "";
                        // 텍스트가 비어있지 않고 이미 숙련도/게이지가 포함되어 있으면
                        // 원본 추출을 시도하지 않고 나중에 처리
                        if (!string.IsNullOrEmpty(currentText) && 
                            (currentText.Contains("Lv.") || currentText.Contains("[") || currentText.Contains("█")))
                        {
                            // 이미 올바른 텍스트가 설정되어 있으므로 원본 추출을 건너뛰고
                            // 나중에 텍스트 비교 로직에서 처리
                            // 원본 이름은 DisplayName을 사용하거나 빈 문자열로 설정
                            _originalItemName = item.DisplayName ?? "";
                        }
                        else
                        {
                            // 게이지 제거
                            currentText = System.Text.RegularExpressions.Regex.Replace(currentText, @"\s*\[[^\]]*\]\s*", " ");
                            currentText = System.Text.RegularExpressions.Regex.Replace(currentText, @"\s*<size=[^>]*>.*?</size>\s*", " ");
                            // 숙련도 표시 제거 (Lv.숫자 또는 +숫자 패턴)
                            _originalItemName = System.Text.RegularExpressions.Regex.Replace(
                                currentText, 
                                @"\s*(Lv\.\d+|\+\d+)\s*$", 
                                "").Trim();
                        }
                    }
                }
                // 같은 아이템인 경우
                else
                {
                    // 현재 아이템 정보 저장 (아직 저장되지 않았거나 텍스트 컴포넌트가 다른 경우)
                    if (_itemNameTextComponent != itemNameText || !_currentItemId.HasValue)
                    {
                        _itemNameTextComponent = itemNameText;
                        _currentItemId = item.TypeID;
                        
                        // 원본 이름이 아직 저장되지 않았으면 저장
                        if (string.IsNullOrEmpty(_originalItemName))
                        {
                            _originalItemName = item.DisplayName ?? "";
                        }
                    }
                    // 이미 원본 이름이 저장되어 있으면 그대로 사용 (중복 추출 방지)
                }
                
                // 현재 아이템이 맞는지 확인
                bool isCurrentItem = _currentItemId.HasValue && _currentItemId.Value == item.TypeID;
                
                // 현재 아이템이고 숙련도 표시가 없거나 다른 숙련도가 표시된 경우 업데이트
                if (isCurrentItem)
                {
                    // Rich Text 활성화 (텍스트 크기 태그 사용을 위해)
                    itemNameText.richText = true;
                    
                    // 원본 이름 가져오기 (이미 저장된 원본이 있으면 사용)
                    string baseName = _originalItemName ?? "";
                    
                    // 원본 이름이 비어있으면 아이템의 DisplayName을 우선 사용
                    if (string.IsNullOrEmpty(baseName))
                    {
                        baseName = item.DisplayName ?? "";
                        _originalItemName = baseName; // 저장 (다음 호출 시 재사용)
                    }
                    
                    // 현재 텍스트에서 기존 경험치 게이지와 레벨 정보 제거 (중복 방지)
                    string currentText = itemNameText.text ?? "";
                    string cleanBaseName = baseName;
                    
                    // 현재 텍스트에 이미 경험치 게이지나 레벨이 포함되어 있으면 제거
                    if (!string.IsNullOrEmpty(currentText))
                    {
                        // 줄바꿈으로 분리
                        string[] lines = currentText.Split('\n');
                        if (lines.Length > 0)
                        {
                            string firstLine = lines[0];
                            // Rich Text 태그 제거
                            string cleanedFirstLine = System.Text.RegularExpressions.Regex.Replace(firstLine, "<.*?>", "");
                            // 레벨 표시 제거 (Lv. 패턴)
                            cleanedFirstLine = System.Text.RegularExpressions.Regex.Replace(cleanedFirstLine, @"\s*Lv\.\d+", "");
                            // 경험치 증가 표시 제거 (+숫자 패턴)
                            cleanedFirstLine = System.Text.RegularExpressions.Regex.Replace(cleanedFirstLine, @"\s*\+?\d+", "");
                            // 공백 정리
                            cleanedFirstLine = cleanedFirstLine.Trim();
                            
                            // 원본 이름과 비교하여 일치하면 사용 (더 정확)
                            if (!string.IsNullOrEmpty(cleanedFirstLine) && 
                                (cleanedFirstLine.Equals(baseName, StringComparison.OrdinalIgnoreCase) ||
                                 cleanedFirstLine.Contains(baseName) || baseName.Contains(cleanedFirstLine)))
                            {
                                cleanBaseName = baseName; // 원본 이름 사용
                            }
                        }
                    }
                    
                    // 최종 텍스트 구성 (한 번에 완성)
                    string finalText = cleanBaseName;
                    
                    // 숙련도 표시 추가 (숙련도가 0보다 클 때만)
                    if (fullData.proficiencyCount > 0)
                    {
                        // 레벨에 따른 색상 결정 (25레벨 단위)
                        string levelColor = GetLevelColor(fullData.proficiencyCount);
                        finalText = $"{finalText} <color={levelColor}>Lv.{fullData.proficiencyCount}</color>";
                    }
                    
                    // 경험치 게이지 표시 (아이템 이름 아래, 경험치가 있으면 항상 표시)
                    // 경험치가 0이어도 표시하되, 숙련도가 0이면 숙련도 표시는 하지 않음
                    if (fullData != null && (fullData.currentXP > 0 || fullData.proficiencyCount > 0))
                    {
                        string gaugeText = GetXPGaugeText(fullData, itemNameText.fontSize, item);
                        
                        // 경험치 증가 표시 추가 (일시적으로 표시)
                        string xpGainText = "";
                        if (_xpGainDisplay.TryGetValue(item.TypeID, out var xpGainInfo))
                        {
                            float elapsed = Time.time - xpGainInfo.displayTime;
                            if (elapsed < XP_GAIN_DISPLAY_DURATION)
                            {
                                // 페이드 효과 계산
                                float alpha = 1.0f;
                                if (elapsed > XP_GAIN_DISPLAY_DURATION - 0.5f)
                                {
                                    alpha = (XP_GAIN_DISPLAY_DURATION - elapsed) / 0.5f;
                                }
                                
                                // 경험치 증가량 표시 (노란색, 크게)
                                int gain = xpGainInfo.xpGain;
                                xpGainText = $" <color=yellow><size=120%>+{gain}</size></color>";
                            }
                            else
                            {
                                // 표시 시간이 지나면 제거
                                _xpGainDisplay.Remove(item.TypeID);
                            }
                        }
                        
                        // 최종 텍스트 구성 (게이지를 다음 행에 표시)
                        // 이미 경험치 게이지가 포함되어 있지 않은 경우에만 추가
                        finalText = $"{finalText}{xpGainText}\n{gaugeText}";
                    }
                    
                    // 현재 텍스트와 최종 텍스트를 정확히 비교하여 변경이 있을 때만 업데이트 (깜빡임 방지)
                    // 텍스트가 정확히 일치하는지 확인 (줄바꿈과 공백 정규화)
                    // Rich Text 태그 내부의 공백 차이는 무시하되, 줄바꿈은 유지
                    string normalizedCurrent = currentText.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
                    string normalizedFinal = finalText.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
                    
                    // 중복 경험치 게이지 확인 (여러 개의 게이지가 있는지 확인)
                    int currentGaugeCount = System.Text.RegularExpressions.Regex.Matches(normalizedCurrent, @"\[.*?%\]|█+").Count;
                    bool hasDuplicateGauge = currentGaugeCount > 1;
                    
                    // 현재 텍스트에 이미 레벨과 경험치바가 포함되어 있는지 확인
                    bool hasLevelAndGauge = normalizedCurrent.Contains("Lv.") && (normalizedCurrent.Contains("[") || normalizedCurrent.Contains("█"));
                    bool finalHasLevelAndGauge = normalizedFinal.Contains("Lv.") && (normalizedFinal.Contains("[") || normalizedFinal.Contains("█"));
                    
                    // 중복 게이지가 있으면 무조건 업데이트 (중복 제거)
                    if (hasDuplicateGauge)
                    {
                        // Rich Text 활성화 (텍스트 크기 태그 사용을 위해)
                        itemNameText.richText = true;
                        itemNameText.text = finalText;
                        itemNameText.ForceMeshUpdate();
                        Canvas.ForceUpdateCanvases();
                        return;
                    }
                    
                    // 이미 레벨과 경험치바가 표시되어 있고 최종 텍스트도 레벨과 경험치바를 포함하면
                    // 텍스트가 완전히 일치하지 않아도 업데이트하지 않음 (깜빡임 방지)
                    // 단, 아이템 이름이 일치하는지 확인
                    if (hasLevelAndGauge && finalHasLevelAndGauge && !string.IsNullOrEmpty(baseName))
                    {
                        // 현재 텍스트에 아이템 이름이 포함되어 있는지 확인
                        if (normalizedCurrent.Contains(baseName))
                        {
                            // 레벨과 경험치바가 이미 표시되어 있고 아이템 이름도 일치하면 업데이트하지 않음
                            return;
                        }
                    }
                    
                    // 텍스트가 일치하지 않거나 비어있으면 업데이트
                    // 한 번에 모든 텍스트를 설정하여 렌더링이 동시에 이루어지도록 함
                    if (normalizedCurrent != normalizedFinal || string.IsNullOrEmpty(currentText))
                    {
                        // Rich Text 활성화 (텍스트 크기 태그 사용을 위해)
                        itemNameText.richText = true;
                        
                        // 텍스트를 한 번에 설정 (아이템 이름 + 숙련도 + 게이지가 모두 포함된 완전한 텍스트)
                        // 이렇게 하면 레이아웃이 한 번만 재조정되어 깜빡임이 방지됨
                        // Canvas를 강제로 업데이트하여 레이아웃이 즉시 반영되도록 함
                        itemNameText.text = finalText;
                        
                        // 레이아웃 그룹이 있으면 강제로 업데이트하여 깜빡임 방지
                        var layoutGroup = itemNameText.GetComponentInParent<UnityEngine.UI.LayoutGroup>();
                        if (layoutGroup != null)
                        {
                            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(layoutGroup.GetComponent<RectTransform>());
                        }
                        
                        // Canvas를 강제로 업데이트하여 텍스트가 즉시 렌더링되도록 함
                        UnityEngine.Canvas.ForceUpdateCanvases();
                        
                        // 표시 완료 플래그 설정 (최초 1회만 표시)
                        _displayedProficiencyItemId = item.TypeID;
                        
                        // 아이템 이름 텍스트에 경험치 게이지를 추가한 후, 다른 텍스트 컴포넌트에서 경험치 게이지 제거
                        // 이렇게 하면 맨 아래나 다른 위치에 추가된 경험치 게이지를 제거할 수 있습니다
                        // Transform의 sibling index를 기준으로 정렬하여 위에서 아래로 확인
                        var sortedAllTexts = allTexts
                            .Where(t => t != null)
                            .OrderBy(t => 
                            {
                                RectTransform rect = t.GetComponent<RectTransform>();
                                if (rect != null)
                                {
                                    return -rect.anchoredPosition.y; // Y 좌표가 클수록 위쪽이므로 음수로 정렬
                                }
                                return 0;
                            })
                            .ThenBy(t => t.transform.GetSiblingIndex()) // Y 좌표가 같으면 sibling index로 정렬
                            .ToList();
                        
                        foreach (var textComp in sortedAllTexts)
                        {
                            if (textComp == null || textComp == itemNameText) continue; // 아이템 이름 텍스트는 제외
                            
                            string text = textComp.text ?? "";
                            if (string.IsNullOrEmpty(text)) continue;
                            
                            // 경험치 게이지 패턴 확인 ([숫자%] 또는 █ 패턴)
                            bool hasGauge = (text.Contains("[") && text.Contains("%")) || text.Contains("█");
                            
                            if (hasGauge)
                            {
                                // 줄바꿈으로 분리
                                string[] lines = text.Split('\n');
                                List<string> cleanedLines = new List<string>();
                                
                                foreach (string line in lines)
                                {
                                    // 경험치 게이지 줄인지 확인 ([ 와 % 포함 또는 █ 포함)
                                    string trimmedLine = line.Trim();
                                    bool isGaugeLine = (trimmedLine.Contains("[") && trimmedLine.Contains("%")) || trimmedLine.Contains("█");
                                    
                                    if (!isGaugeLine)
                                    {
                                        cleanedLines.Add(line);
                                    }
                                }
                                
                                // 경험치 게이지가 제거된 텍스트로 업데이트
                                if (cleanedLines.Count < lines.Length)
                                {
                                    textComp.text = string.Join("\n", cleanedLines);
}
                            }
                        }
                    }
                    
}
}
            catch (Exception ex)
            {
}
        }
        
        /// <summary>
        /// 경험치 게이지 텍스트 생성 (재사용 가능)
        /// 레벨 스케일링 시스템을 사용하여 정확한 진행도 계산
        /// </summary>
        /// <summary>
        /// 레벨에 따른 색상 반환 (25레벨 단위)
        /// </summary>
        /// <param name="level">현재 레벨</param>
        /// <returns>Rich Text 색상 태그</returns>
        private string GetLevelColor(int level)
        {
            if (level <= 25)
            {
                // 1-25레벨: 기본 색상 (흰색)
                return "white";
            }
            else if (level <= 50)
            {
                // 26-50레벨: 초록색 (일반 강화)
                return "#00FF00"; // 밝은 초록색
            }
            else if (level <= 75)
            {
                // 51-75레벨: 파란색 (희귀 강화)
                return "#0080FF"; // 밝은 파란색
            }
            else if (level <= 100)
            {
                // 76-100레벨: 보라색 (영웅 강화)
                return "#8000FF"; // 밝은 보라색
            }
            else
            {
                // 100+레벨: 금색 (전설 강화)
                return "#FFD700"; // 금색
            }
        }
        
        private string GetXPGaugeText(WeaponProficiencyFullData fullData, float baseFontSize = 0f, Item? item = null)
        {
            // null 체크 및 유효성 검사
            if (fullData == null || fullData.currentXP < 0)
            {
                return ""; // 데이터가 없으면 빈 문자열 반환 (깜빡임 방지)
            }
            
            // 로켓 타입인지 확인
            bool isRocket = item != null && GunHelper.IsRocketWeapon(item);
            
            // 레벨 스케일링 시스템을 사용하여 진행도 계산
            int currentLevel = fullData.proficiencyCount;
            int currentXP = fullData.currentXP;
            
            // 현재 레벨까지 필요한 경험치
            int currentLevelRequiredXP = WeaponProficiencySystem.GetXPRequiredForLevel(currentLevel, isRocket);
            
            // 다음 레벨까지 필요한 경험치
            int nextLevelRequiredXP = WeaponProficiencySystem.GetXPRequiredForLevel(currentLevel + 1, isRocket);
            
            // 현재 레벨에서의 경험치 (현재 경험치 - 현재 레벨까지 필요한 경험치)
            int currentLevelXP = currentXP - currentLevelRequiredXP;
            
            // 다음 레벨까지 필요한 경험치 (다음 레벨까지 필요한 총 경험치 - 현재 레벨까지 필요한 총 경험치)
            int xpForNextLevel = nextLevelRequiredXP - currentLevelRequiredXP;
            
            // 진행도 계산 (0~100%)
            int percent = xpForNextLevel > 0 ? (int)((currentLevelXP / (float)xpForNextLevel) * 100f) : 0;
            percent = Mathf.Clamp(percent, 0, 100);
            
            // 게이지 바 설정 (중간에 텍스트 삽입)
            const int totalBarLength = 16; // 전체 바 길이 (텍스트 제외)
            
            // 채워진 블록 수 계산
            int filledBlocks = (int)((percent / 100f) * totalBarLength);
            filledBlocks = Mathf.Clamp(filledBlocks, 0, totalBarLength);
            
            // 텍스트를 중간에 배치하기 위해 앞부분과 뒷부분으로 나눔
            // 앞부분: 채워진 부분
            // 중간: 텍스트
            // 뒷부분: 빈 부분
            int frontLength = totalBarLength / 2; // 앞부분 길이 (8칸)
            int backLength = totalBarLength - frontLength; // 뒷부분 길이 (8칸)
            
            // 앞부분: 채워진 블록과 빈 블록 조합
            int frontFilled = Mathf.Min(filledBlocks, frontLength);
            int frontEmpty = frontLength - frontFilled;
            string frontPart = new string('█', frontFilled) + new string('░', frontEmpty);
            
            // 뒷부분: 나머지 채워진 블록과 빈 블록
            int backFilled = Mathf.Max(0, filledBlocks - frontLength);
            int backEmpty = backLength - backFilled;
            string backPart = new string('█', backFilled) + new string('░', backEmpty);
            
            // 텍스트 생성: 항상 퍼센트로 표시
            string percentText = $"{percent}%";
            
            // 게이지 바 생성 (중간에 텍스트 삽입)
            // 형태: [████░░░░10%░░░░░░] 또는 [████████50%░░░░░░]
            // 전체 게이지 바의 크기를 줄이기 위해 <size> 태그로 감싸기
            // 개행 방지를 위해 공백을 최소화
            string gaugeBar = $"[{frontPart}{percentText}{backPart}]";
            
            // 전체 게이지 바 크기를 50%로 줄임 (블록 문자와 텍스트 모두) - 크게 줄임
            // 중첩된 태그를 피하기 위해 한 번만 <size> 태그 사용
            float gaugeScale = baseFontSize > 0 ? baseFontSize * 0.5f : 0;
            if (gaugeScale > 0)
            {
                return $"<size={gaugeScale}>{gaugeBar}</size>";
            }
            else
            {
                return $"<size=50%>{gaugeBar}</size>";
            }
        }
        

        /// <summary>
        /// 스탯 이름 패턴 빌드 및 캐싱
        /// DuckBlessingCurse의 BuildStatNamePatterns 방식을 벤치마킹합니다.
        /// Stat_* 키를 사용하여 게임 로컬라이제이션에서 직접 가져옵니다.
        /// </summary>
        private void BuildAndCacheStatPatterns()
        {
            // 언어가 변경되었을 수 있으므로 항상 다시 빌드
            // (게임 중 언어 변경 대응)
            _cachedStatNamePatterns = new Dictionary<string, int>();
            
            // StatLocalizationHelper 캐시 리셋 및 재초기화 (언어 변경 대응)
            StatLocalizationHelper.ResetCache();
            StatLocalizationHelper.Initialize();
            
            // 주요 Stat_* 키값들 (게임 로컬라이제이션에서 사용)
            // 이동 관련 스탯(MoveSpeedMultiplier, AdsWalkSpeedMultiplier)은 이제 강화 가능하므로 UI에 표시됨
            // CritRate와 ArmorPiercing은 총기에서는 제외되지만 근접 무기에서는 표시됨
            var statKeys = new[]
            {
                "Stat_Damage",
                "Stat_CritDamageFactor",
                "Stat_CritRate",              // 근접 무기에서 사용됨
                "Stat_ReloadTime",
                "Stat_BulletDistance",
                "Stat_BulletSpeed",
                "Stat_ArmorPiercing",         // 근접 무기에서 사용됨
                "Stat_MoveSpeedMultiplier",   // 이동 속도 배율 (이제 강화 가능)
                "Stat_AdsWalkSpeedMultiplier", // 조준 이동 배율 (이제 강화 가능)
                "Stat_ShootSpeed",            // 발사 속도
                "Stat_Capacity",              // 탄창 용량
                "Stat_SoundRange",             // 소리 범위
                "Stat_ADSTime",                // 조준 시간
                "Stat_ScatterFactor",          // 지향사격 탄퍼짐
                "Stat_ScatterFactorADS",       // 조준 탄퍼짐
                "Stat_RecoilScaleV",           // 수직 반동
                "Stat_RecoilScaleH",           // 수평 반동
                // 근접 무기 전용 스탯
                "Stat_AttackSpeed",            // 공격 속도
                "Stat_AttackRange",            // 공격 범위
                "Stat_BleedChance"             // 출혈 확률
            };
            
            // 각 Stat_* 키에 대해 해시와 로컬라이즈된 이름 가져오기
            foreach (var statKey in statKeys)
            {
                int? statHash = StatLocalizationHelper.GetStatHashFromStatKey(statKey);
                if (statHash.HasValue)
                {
                    // 제외된 스탯은 UI 패턴에 추가하지 않음
                    // 단, 근접 무기 전용 스탯(CritRate, ArmorPiercing)은 제외하지 않음
                    var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                    bool isMeleeStat = meleeStats.Contains(statHash.Value);
                    int critRateHash = "CritRate".GetHashCode();
                    int armorPiercingHash = "ArmorPiercing".GetHashCode();
                    bool isCritRateOrArmorPiercing = (statHash.Value == critRateHash || statHash.Value == armorPiercingHash);
                    
                    if (!isMeleeStat && StatBoostSystem.ExcludedStats.Contains(statHash.Value))
                    {
#if DEBUG
                        if (isCritRateOrArmorPiercing)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] BuildAndCacheStatPatterns: {statKey} (해시:{statHash.Value})이 ExcludedStats에 포함되어 제외됨 (isMeleeStat={isMeleeStat})");
                        }
#endif
                        continue;
                    }
                    
#if DEBUG
                    if (isCritRateOrArmorPiercing)
                    {
                        UnityEngine.Debug.Log($"[GunMaster] BuildAndCacheStatPatterns: {statKey} (해시:{statHash.Value}) 처리 중, isMeleeStat={isMeleeStat}");
                    }
#endif
                    
                    // StatLocalizationHelper를 사용하여 게임 로컬라이제이션에서 직접 가져오기
                    string? localizedName = StatLocalizationHelper.GetGameLocalizedText(statKey);
                    
                    // 로컬라이제이션 실패 시 GetLocalizedStatName으로 재시도
                    if (string.IsNullOrEmpty(localizedName) || localizedName == statKey)
                    {
                        localizedName = StatLocalizationHelper.GetLocalizedStatName(statHash.Value);
                    }
                    
                    if (!string.IsNullOrEmpty(localizedName) && localizedName != statKey)
                        {
                            // 이동속도 관련 스탯 해시 확인
                            int moveSpeedMultiplierHash = "MoveSpeedMultiplier".GetHashCode();
                            int adsWalkSpeedMultiplierHash = "AdsWalkSpeedMultiplier".GetHashCode();
                            bool isMoveSpeedStat = (statHash.Value == moveSpeedMultiplierHash || statHash.Value == adsWalkSpeedMultiplierHash);
                            
#if DEBUG
                            if (isCritRateOrArmorPiercing || isMoveSpeedStat)
                            {
                                UnityEngine.Debug.Log($"[GunMaster] BuildAndCacheStatPatterns: {statKey} (해시:{statHash.Value})의 로컬라이즈된 이름: '{localizedName}'");
                            }
#endif
                            // 로컬라이즈된 이름을 패턴으로 추가 (중복 방지)
                            if (!_cachedStatNamePatterns.ContainsKey(localizedName))
                            {
                                _cachedStatNamePatterns[localizedName] = statHash.Value;
#if DEBUG
                                if (isCritRateOrArmorPiercing || isMoveSpeedStat)
                                {
                                    UnityEngine.Debug.Log($"[GunMaster] BuildAndCacheStatPatterns: {statKey} (해시:{statHash.Value}) 패턴 추가됨: '{localizedName}' -> {statHash.Value}");
                                }
#endif
                            }
#if DEBUG
                            else if (isCritRateOrArmorPiercing || isMoveSpeedStat)
                            {
                                UnityEngine.Debug.Log($"[GunMaster] BuildAndCacheStatPatterns: {statKey} (해시:{statHash.Value}) 패턴이 이미 존재함: '{localizedName}'");
                            }
#endif
                            
                            // 백슬래시를 공백으로 변환한 버전도 추가
                            string normalizedName = localizedName.Replace("\\", " ").Replace("  ", " ").Trim();
                            if (normalizedName != localizedName && !_cachedStatNamePatterns.ContainsKey(normalizedName))
                            {
                                _cachedStatNamePatterns[normalizedName] = statHash.Value;
                            }
                            
                            // 공백 제거 버전도 추가
                            string noSpaceName = localizedName.Replace(" ", "");
                            if (noSpaceName != localizedName && !_cachedStatNamePatterns.ContainsKey(noSpaceName))
                            {
                                _cachedStatNamePatterns[noSpaceName] = statHash.Value;
                            }
                            
                            // 특수 케이스: 한국어 패치 변형 추가
                            // 탄속 (한글 패치로 "탄환 속도"가 "탄속"으로 표시될 수 있음)
                            if (statKey == "Stat_BulletSpeed")
                            {
                                if (!_cachedStatNamePatterns.ContainsKey("탄속"))
                                {
                                    _cachedStatNamePatterns["탄속"] = statHash.Value;
                                }
                            }
                            
                            // 특수 케이스: 장전 시간 (한글 패치로 "재장전 시간"이 "장전 시간"으로 표시될 수 있음)
                            if (statKey == "Stat_ReloadTime")
                            {
                                if (!_cachedStatNamePatterns.ContainsKey("장전 시간"))
                                {
                                    _cachedStatNamePatterns["장전 시간"] = statHash.Value;
                                }
                                if (!_cachedStatNamePatterns.ContainsKey("장전시간"))
                                {
                                    _cachedStatNamePatterns["장전시간"] = statHash.Value;
                                }
                            }
                            
                            // 특수 케이스: 이동 속도 계수/배율 (한글 패치 변형 지원)
                            if (statKey == "Stat_MoveSpeedMultiplier")
                            {
                                // "이동 속도 배율" 추가 (한국어 패치 변형)
                                if (!_cachedStatNamePatterns.ContainsKey("이동 속도 배율"))
                                {
                                    _cachedStatNamePatterns["이동 속도 배율"] = statHash.Value;
                                }
                                if (!_cachedStatNamePatterns.ContainsKey("이동속도배율"))
                                {
                                    _cachedStatNamePatterns["이동속도배율"] = statHash.Value;
                                }
                            }
                            
                            // 특수 케이스: 조준 이동 계수/배율 (한글 패치 변형 지원)
                            if (statKey == "Stat_AdsWalkSpeedMultiplier")
                            {
                                // "조준 이동 배율" 추가 (한국어 패치 변형)
                                if (!_cachedStatNamePatterns.ContainsKey("조준 이동 배율"))
                                {
                                    _cachedStatNamePatterns["조준 이동 배율"] = statHash.Value;
                                }
                                if (!_cachedStatNamePatterns.ContainsKey("조준이동배율"))
                                {
                                    _cachedStatNamePatterns["조준이동배율"] = statHash.Value;
                                }
                            }
                            
}
                }
            }
            
            // Stat_XXXXX 해시코드를 실제 스탯 이름으로 매핑 (추가 스탯들)
            // 알려진 해시코드들을 실제 스탯 이름으로 매핑
            var additionalStatMappings = new Dictionary<int, string>
            {
                { "ShootSpeed".GetHashCode(), "ShootSpeed" },     // 발사 속도 (해시: -557192952, 로그에서 확인됨)
                { "Capacity".GetHashCode(), "Capacity" },         // 탄창 용량 (해시: -889815702, 로그에서 확인됨)
                { -523211827, "BulletSpeed" },       // 탄속 (해시: -523211827, 로그에서 확인됨)
                { -204060751, "BulletDistance" },    // 사거리 (해시: -204060751)
                { "CritRate".GetHashCode(), "CritRate" },          // 치명타율 (근접 무기에서 사용)
                { 1627796656, "CritDamageFactor" },  // 치명타 대미지 배율 (해시: 1627796656, 로그에서 확인됨)
                { "ArmorPiercing".GetHashCode(), "ArmorPiercing" },   // 방어구 관통 레벨 (근접 무기에서 사용)
                { 2001524914, "SoundRange" },        // 소리 범위 (해시: 2001524914, 로그에서 확인됨)
                // 근접 무기 전용 스탯
                { "AttackSpeed".GetHashCode(), "AttackSpeed" },   // 공격 속도
                { "AttackRange".GetHashCode(), "AttackRange" },   // 공격 범위
                { "BleedChance".GetHashCode(), "BleedChance" }    // 출혈 확률
            };
            
            foreach (var mapping in additionalStatMappings)
            {
                int statHash = mapping.Key;
                string statName = mapping.Value;
                string statKey = $"Stat_{statName}";
                
                // StatLocalizationHelper를 통해 로컬라이즈된 이름 가져오기
                string? localizedName = StatLocalizationHelper.GetLocalizedStatName(statHash);
                if (string.IsNullOrEmpty(localizedName))
                {
                    // 직접 Stat_* 키로 시도
                    int? hashFromKey = StatLocalizationHelper.GetStatHashFromStatKey(statKey);
                    if (hashFromKey.HasValue && hashFromKey.Value == statHash)
                    {
                        localizedName = StatLocalizationHelper.GetGameLocalizedText(statKey);
                    }
                }
                
                if (!string.IsNullOrEmpty(localizedName) && localizedName != statKey)
                {
                    // 제외된 스탯은 UI 패턴에 추가하지 않음
                    // 단, 근접 무기 전용 스탯(CritRate, ArmorPiercing)은 제외하지 않음
                    var meleeStats = StatBoostSystem.GetMeleeWeaponStats();
                    bool isMeleeStat = meleeStats.Contains(statHash);
                    if (!isMeleeStat && StatBoostSystem.ExcludedStats.Contains(statHash))
                        continue;
                    
                    // 중복 방지: 이미 추가된 키는 건너뛰기
                    if (!_cachedStatNamePatterns.ContainsKey(localizedName))
                    {
                        _cachedStatNamePatterns[localizedName] = statHash;
                    }
                    
                    // 공백 제거 버전도 추가
                    string noSpaceName = localizedName.Replace(" ", "");
                    if (noSpaceName != localizedName && !_cachedStatNamePatterns.ContainsKey(noSpaceName))
                    {
                        _cachedStatNamePatterns[noSpaceName] = statHash;
                    }
                    
}
            }
            
}
        
        /// <summary>
        /// 텍스트가 보호된 패턴인지 확인 (Var_* 값들)
        /// </summary>
        private bool IsProtectedText(string text, bool isMeleeWeapon = false)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            
            // 보호된 패턴이 로드되지 않았으면 다시 로드
            if (_protectedTextPatterns == null || _protectedTextPatterns.Count == 0)
            {
                LoadProtectedTextPatterns();
            }
            
            if (_protectedTextPatterns == null || _protectedTextPatterns.Count == 0)
                return false;
            
            // 보호된 패턴 확인 (정확한 매칭 우선, 그 다음 부분 매칭)
            string trimmedText = text.Trim();
            
            // 근접 무기인 경우 Stat_CritRate와 Stat_ArmorPiercing는 보호 목록에서 제외
            HashSet<string> excludedPatterns = null;
            if (isMeleeWeapon)
            {
                excludedPatterns = new HashSet<string>();
                // Stat_CritRate와 Stat_ArmorPiercing의 로컬라이제이션된 이름을 가져와서 제외 목록에 추가
                string? critRateKey = "Stat_CritRate";
                string? armorPiercingKey = "Stat_ArmorPiercing";
                string? critRateLocalized = StatLocalizationHelper.GetGameLocalizedText(critRateKey);
                string? armorPiercingLocalized = StatLocalizationHelper.GetGameLocalizedText(armorPiercingKey);
                
                if (!string.IsNullOrEmpty(critRateLocalized))
                {
                    excludedPatterns.Add(critRateLocalized.Trim());
                    excludedPatterns.Add(critRateLocalized.Replace(" ", "").Trim());
                }
                if (!string.IsNullOrEmpty(armorPiercingLocalized))
                {
                    excludedPatterns.Add(armorPiercingLocalized.Trim());
                    excludedPatterns.Add(armorPiercingLocalized.Replace(" ", "").Trim());
                }
            }
            
            // 정확한 매칭 확인
            foreach (var protectedPattern in _protectedTextPatterns)
            {
                // 근접 무기인 경우 제외 목록에 있는 패턴은 건너뛰기
                if (excludedPatterns != null && excludedPatterns.Contains(protectedPattern))
                    continue;
                    
                if (trimmedText.Equals(protectedPattern, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            
            // 부분 매칭 확인 (보호된 패턴이 텍스트에 포함되어 있는지)
            foreach (var protectedPattern in _protectedTextPatterns)
            {
                // 근접 무기인 경우 제외 목록에 있는 패턴은 건너뛰기
                if (excludedPatterns != null && excludedPatterns.Contains(protectedPattern))
                    continue;
                    
                if (trimmedText.Contains(protectedPattern, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            
            return false;
        }
    }
}

