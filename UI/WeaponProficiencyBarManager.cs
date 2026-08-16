using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Duckov;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;
using GunMaster.Settings;

namespace GunMaster.UI
{
    /// <summary>
    /// 무기 숙련도 경험치 바를 관리하는 Manager 클래스
    /// HealthBarManager와 동일한 구조로 경험치 바를 생성하고 관리합니다.
    /// </summary>
    public class WeaponProficiencyBarManager : MonoBehaviour
    {
        private static WeaponProficiencyBarManager? _instance;
        
        /// <summary>
        /// 싱글톤 인스턴스
        /// </summary>
        public static WeaponProficiencyBarManager? Instance => _instance;
        
        // PrefabPool 대신 런타임 생성 사용 (현재 구조 유지)
        // 필요시 나중에 PrefabPool로 전환 가능
        private WeaponProficiencyBar? _currentBar = null;
        private GameObject? _barGameObject = null;
        private Canvas? _worldCanvas = null;
        
        // HealthBarManager와 동일한 패턴을 위한 이벤트
        public static event Action<Item>? OnRequestProficiencyBar;
        
        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            UnregisterStaticEvents();
            RegisterStaticEvents();
            
            // Canvas 찾기
            FindOrCreateCanvas();
            
            // 무기 변경 이벤트 구독 (CharacterMainControl의 슬롯 변경 이벤트)
            SubscribeToWeaponChangeEvents();
        }
        
        private void OnDestroy()
        {
            UnregisterStaticEvents();
            UnsubscribeFromWeaponChangeEvents();
            
            if (_instance == this)
            {
                _instance = null;
            }
        }
        
        private void RegisterStaticEvents()
        {
            OnRequestProficiencyBar += WeaponProficiencyBarManager_OnRequestProficiencyBar;
            ProficiencySettings.OnIconDisplayModeChanged += OnIconDisplayModeChanged;
        }
        
        private void UnregisterStaticEvents()
        {
            OnRequestProficiencyBar -= WeaponProficiencyBarManager_OnRequestProficiencyBar;
            ProficiencySettings.OnIconDisplayModeChanged -= OnIconDisplayModeChanged;
        }
        
        /// <summary>
        /// 아이콘 표시 모드 변경 이벤트 핸들러
        /// </summary>
        private void OnIconDisplayModeChanged(ProficiencyIconDisplayMode mode)
        {
            if (mode == ProficiencyIconDisplayMode.Disabled)
            {
                // 비활성화면 현재 바 제거
                if (_currentBar != null)
                {
                    ReleaseBar(_currentBar);
                }
            }
            else
            {
                // 활성화면 현재 바의 위치 업데이트
                if (_currentBar != null)
                {
                    _currentBar.RefreshOffset();
                }
            }
        }
        
        /// <summary>
        /// 활성화된 경험치 바 찾기 (HealthBarManager.GetActiveHealthBar와 동일한 패턴)
        /// </summary>
        public WeaponProficiencyBar? GetActiveProficiencyBar(Item? weapon)
        {
            // weapon이 null이면 현재 활성화된 바 반환
            if (weapon == null)
            {
                return _currentBar;
            }
            
            // 현재 활성화된 바가 있고 target이 일치하면 반환
            if (_currentBar != null && _currentBar.target == weapon)
            {
                return _currentBar;
            }
            
            return null;
        }
        
        /// <summary>
        /// 무기에 대한 경험치 바 생성 (HealthBarManager.CreateHealthBarFor와 동일한 패턴)
        /// </summary>
        private WeaponProficiencyBar? CreateProficiencyBarFor(Item weapon)
        {
            if (weapon == null)
            {
                return null;
            }
            
            // 아이콘 표시 모드 확인
            if (ProficiencySettings.IconDisplayMode == ProficiencyIconDisplayMode.Disabled)
            {
                return null; // 아이콘 표시 비활성화
            }
            
            // 이미 활성화된 바가 있으면 생성하지 않음
            if (GetActiveProficiencyBar(weapon) != null)
            {
                return null;
            }
            
            // 기존 바 제거
            if (_currentBar != null)
            {
                ReleaseBar(_currentBar);
            }
            
            // Canvas 확인
            if (_worldCanvas == null || _worldCanvas.gameObject == null)
            {
                FindOrCreateCanvas();
                if (_worldCanvas == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] Canvas를 찾을 수 없어 경험치 바를 생성할 수 없습니다.");
#endif
                    return null;
                }
            }
            
            try
            {
                // 바 GameObject 생성
                _barGameObject = new GameObject("WeaponProficiencyBar");
                _barGameObject.transform.SetParent(_worldCanvas.transform, false);
                
                // RectTransform 설정 (아이콘 크기 - 정사각형)
                RectTransform rectTransform = _barGameObject.AddComponent<RectTransform>();
                rectTransform.sizeDelta = new Vector2(60f, 60f); // 아이콘 크기 (정사각형, 1.5배)
                rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                rectTransform.pivot = new Vector2(0.5f, 0.5f);
                
                // WeaponProficiencyBar 컴포넌트 추가
                _currentBar = _barGameObject.AddComponent<WeaponProficiencyBar>();
                
                // UI 요소 생성
                CreateBarUIElements(_currentBar);
                
                // 무기 설정 (HealthBar.Setup과 동일한 패턴)
                _currentBar.Setup(weapon, () =>
                {
                    // 해제 콜백 (PrefabPool.Release와 동일한 역할)
                    ReleaseBar(_currentBar);
                });
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] WeaponProficiencyBar 생성 완료 - 무기: {weapon?.DisplayName ?? "Unknown"}");
#endif
                
                return _currentBar;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] WeaponProficiencyBarManager.CreateProficiencyBarFor 오류: {ex.Message}\n{ex.StackTrace}");
#endif
                ReleaseBar(_currentBar);
                return null;
            }
        }
        
        /// <summary>
        /// 경험치 바 UI 요소 생성
        /// 무기 아이콘 기반 경험치 바: 아이콘 위에 경험치가 차오르는 형태
        /// </summary>
        private void CreateBarUIElements(WeaponProficiencyBar bar)
        {
            if (bar == null || _barGameObject == null)
                return;
            
            // 아이콘 컨테이너 (체력바 왼쪽 또는 오른쪽에 배치)
            GameObject iconContainerObj = new GameObject("IconContainer");
            iconContainerObj.transform.SetParent(_barGameObject.transform, false);
            RectTransform iconContainerRect = iconContainerObj.AddComponent<RectTransform>();
            iconContainerRect.anchorMin = new Vector2(0f, 0f);
            iconContainerRect.anchorMax = new Vector2(1f, 1f);
            iconContainerRect.sizeDelta = Vector2.zero;
            iconContainerRect.offsetMin = Vector2.zero;
            iconContainerRect.offsetMax = Vector2.zero;
            
            // 아이콘 배경 (어두운 버전 - 전체 아이콘)
            GameObject iconBgObj = new GameObject("IconBackground");
            iconBgObj.transform.SetParent(iconContainerObj.transform, false);
            RectTransform iconBgRect = iconBgObj.AddComponent<RectTransform>();
            iconBgRect.anchorMin = Vector2.zero;
            iconBgRect.anchorMax = new Vector2(1f, 1f);
            iconBgRect.sizeDelta = Vector2.zero;
            UnityEngine.UI.Image iconBgImage = iconBgObj.AddComponent<UnityEngine.UI.Image>();
            iconBgImage.color = new Color(0.2f, 0.2f, 0.2f, 0.8f); // 어두운 배경
            // 아이콘은 나중에 설정됨
            
            // Follow Fill (부드러운 애니메이션용, 어두운 금색)
            GameObject followFillObj = new GameObject("FollowFill");
            followFillObj.transform.SetParent(iconContainerObj.transform, false);
            RectTransform followFillRect = followFillObj.AddComponent<RectTransform>();
            followFillRect.anchorMin = Vector2.zero;
            followFillRect.anchorMax = new Vector2(1f, 1f);
            followFillRect.sizeDelta = Vector2.zero;
            UnityEngine.UI.Image followFillImage = followFillObj.AddComponent<UnityEngine.UI.Image>();
            followFillImage.color = new Color(0.7f, 0.55f, 0f, 0.6f); // 어두운 금색
            followFillImage.type = UnityEngine.UI.Image.Type.Filled;
            followFillImage.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical; // 아래에서 위로
            followFillImage.fillOrigin = 0; // 아래에서 시작
            followFillImage.fillAmount = 0f; // 초기값 0 (경험치가 없음)
            // 아이콘은 나중에 설정됨
            
            // 게이지 Fill (금색 - 현재 레벨 경험치)
            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(iconContainerObj.transform, false);
            RectTransform fillRect = fillObj.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.sizeDelta = Vector2.zero;
            UnityEngine.UI.Image fillImage = fillObj.AddComponent<UnityEngine.UI.Image>();
            fillImage.color = new Color(1f, 0.88f, 0.3f, 1f); // 밝은 금색
            fillImage.type = UnityEngine.UI.Image.Type.Filled;
            fillImage.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical; // 아래에서 위로
            fillImage.fillOrigin = 0; // 아래에서 시작
            fillImage.fillAmount = 0f; // 초기값 0 (경험치가 없음)
            // 아이콘은 나중에 설정됨
            
            // 레벨 텍스트 (아이콘 위에 표시)
            GameObject levelTextObj = new GameObject("LevelText");
            levelTextObj.transform.SetParent(iconContainerObj.transform, false);
            RectTransform levelTextRect = levelTextObj.AddComponent<RectTransform>();
            levelTextRect.anchorMin = new Vector2(0.5f, 1f); // 위쪽 중앙
            levelTextRect.anchorMax = new Vector2(0.5f, 1f); // 위쪽 중앙
            levelTextRect.pivot = new Vector2(0.5f, 0f); // 아래쪽 중앙 (텍스트가 아래로 확장)
            levelTextRect.sizeDelta = new Vector2(60f, 30f);
            levelTextRect.anchoredPosition = new Vector2(0f, 5f); // 아이콘 위에 배치 (5픽셀 간격)
            TextMeshProUGUI levelTextComponent = levelTextObj.AddComponent<TextMeshProUGUI>();
            levelTextComponent.text = "LV.0";
            levelTextComponent.fontSize = 18;
            levelTextComponent.alignment = TextAlignmentOptions.Center;
            levelTextComponent.color = Color.white;
            levelTextComponent.fontStyle = FontStyles.Bold;
            
            // 게임 기본 폰트 로드 및 적용
            LoadGameFont(levelTextComponent);
            
            // 텍스트가 아이콘 위에 잘 보이도록 그림자 효과 추가
            var shadow = levelTextObj.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1f, -1f);
            
            // 리플렉션을 사용하여 private 필드 설정
            var iconBgImageField = typeof(WeaponProficiencyBar).GetField("iconBackgroundImage", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            iconBgImageField?.SetValue(bar, iconBgImage);
            
            var fillField = typeof(WeaponProficiencyBar).GetField("fill", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            fillField?.SetValue(bar, fillImage);
            
            var followFillField = typeof(WeaponProficiencyBar).GetField("followFill", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            followFillField?.SetValue(bar, followFillImage);
            
            var levelTextField = typeof(WeaponProficiencyBar).GetField("levelText", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            levelTextField?.SetValue(bar, levelTextComponent);
        }
        
        /// <summary>
        /// 게임 기본 폰트 로드 및 적용
        /// </summary>
        private void LoadGameFont(TextMeshProUGUI textComponent)
        {
            if (textComponent == null)
                return;
                
            try
            {
                // GameplayDataSettings에서 폰트 가져오기 시도
                var gameplayDataSettingsType = System.Type.GetType("GameplayDataSettings, Assembly-CSharp");
                if (gameplayDataSettingsType != null)
                {
                    // 방법 1: UIStyle을 통해 접근
                    var uiStyleProperty = gameplayDataSettingsType.GetProperty("UIStyle", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (uiStyleProperty != null)
                    {
                        var uiStyle = uiStyleProperty.GetValue(null);
                        if (uiStyle != null)
                        {
                            // TemplateTextUGUI에서 폰트 가져오기 시도
                            var templateTextProperty = uiStyle.GetType().GetProperty("TemplateTextUGUI");
                            if (templateTextProperty != null)
                            {
                                var templateText = templateTextProperty.GetValue(uiStyle) as TextMeshProUGUI;
                                if (templateText != null && templateText.font != null)
                                {
                                    // 게임 기본 폰트 적용
                                    textComponent.font = templateText.font;
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] 게임 기본 폰트 적용 성공 (UIStyle): {templateText.font.name}");
#endif
                                    return;
                                }
                            }
                        }
                    }
                    
                    // 방법 2: Default를 통해 직접 접근
                    var defaultProperty = gameplayDataSettingsType.GetProperty("Default", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (defaultProperty != null)
                    {
                        var instance = defaultProperty.GetValue(null);
                        if (instance != null)
                        {
                            // uiStyleData 필드 접근
                            var uiStyleDataField = instance.GetType().GetField("uiStyleData", 
                                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (uiStyleDataField != null)
                            {
                                var uiStyleData = uiStyleDataField.GetValue(instance);
                                if (uiStyleData != null)
                                {
                                    // TemplateTextUGUI 속성 접근
                                    var templateTextProperty = uiStyleData.GetType().GetProperty("TemplateTextUGUI");
                                    if (templateTextProperty != null)
                                    {
                                        var templateText = templateTextProperty.GetValue(uiStyleData) as TextMeshProUGUI;
                                        if (templateText != null && templateText.font != null)
                                        {
                                            textComponent.font = templateText.font;
#if DEBUG
                                            UnityEngine.Debug.Log($"[GunMaster] 게임 기본 폰트 적용 성공 (Default): {templateText.font.name}");
#endif
                                            return;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                
                // 방법 3: 활성화된 HealthBar에서 폰트 가져오기
                var healthBarManagerType = System.Type.GetType("Duckov.UI.HealthBarManager, TeamSoda.Duckov.Core");
                if (healthBarManagerType != null)
                {
                    var instanceProperty = healthBarManagerType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var healthBarManager = instanceProperty.GetValue(null);
                        if (healthBarManager != null)
                        {
                            // PrefabPool의 ActiveEntries에서 첫 번째 HealthBar 가져오기
                            var prefabPoolProperty = healthBarManagerType.GetProperty("PrefabPool", 
                                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (prefabPoolProperty != null)
                            {
                                var prefabPool = prefabPoolProperty.GetValue(healthBarManager);
                                if (prefabPool != null)
                                {
                                    var activeEntriesProperty = prefabPool.GetType().GetProperty("ActiveEntries");
                                    if (activeEntriesProperty != null)
                                    {
                                        var activeEntries = activeEntriesProperty.GetValue(prefabPool);
                                        if (activeEntries != null)
                                        {
                                            // IEnumerable이므로 FirstOrDefault 시도
                                            var enumerableType = typeof(System.Linq.Enumerable);
                                            var firstOrDefaultMethod = enumerableType.GetMethod("FirstOrDefault", 
                                                new System.Type[] { typeof(System.Collections.IEnumerable) });
                                            if (firstOrDefaultMethod != null)
                                            {
                                                var firstHealthBar = firstOrDefaultMethod.Invoke(null, new object[] { activeEntries });
                                                if (firstHealthBar != null)
                                                {
                                                    // nameText 필드 가져오기
                                                    var nameTextField = firstHealthBar.GetType().GetField("nameText", 
                                                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                                                    if (nameTextField != null)
                                                    {
                                                        var nameText = nameTextField.GetValue(firstHealthBar) as TextMeshProUGUI;
                                                        if (nameText != null && nameText.font != null)
                                                        {
                                                            textComponent.font = nameText.font;
#if DEBUG
                                                            UnityEngine.Debug.Log($"[GunMaster] 게임 기본 폰트 적용 성공 (HealthBar): {nameText.font.name}");
#endif
                                                            return;
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] 게임 폰트 로드 실패: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 경험치 바 해제 (PrefabPool.Release와 동일한 역할)
        /// </summary>
        public void ReleaseBar(WeaponProficiencyBar? bar)
        {
            if (bar != null)
            {
                bar.Release();
            }
            
            if (_barGameObject != null)
            {
                Destroy(_barGameObject);
                _barGameObject = null;
            }
            
            if (_currentBar == bar)
            {
                _currentBar = null;
            }
        }
        
        /// <summary>
        /// 이벤트 핸들러 (HealthBarManager.Health_OnRequestHealthBar와 동일한 패턴)
        /// </summary>
        private void WeaponProficiencyBarManager_OnRequestProficiencyBar(Item weapon)
        {
            WeaponProficiencyBar? activeBar = GetActiveProficiencyBar(weapon);
            if (activeBar != null)
            {
                activeBar.RefreshOffset();
            }
            else
            {
                CreateProficiencyBarFor(weapon);
            }
        }
        
        /// <summary>
        /// 경험치 바 요청 (HealthBarManager.RequestHealthBar와 동일한 패턴)
        /// </summary>
        public static void RequestProficiencyBar(Item weapon)
        {
            if (Instance != null)
            {
                Instance.CreateProficiencyBarFor(weapon);
            }
        }
        
        /// <summary>
        /// Canvas 찾기 또는 생성
        /// </summary>
        private void FindOrCreateCanvas()
        {
            // HealthBarManager가 사용하는 Canvas 찾기
            var healthBarManagerType = System.Type.GetType("Duckov.UI.HealthBarManager, TeamSoda.Duckov.Core");
            if (healthBarManagerType != null)
            {
                var healthBarManager = UnityEngine.Object.FindObjectOfType(healthBarManagerType) as MonoBehaviour;
                if (healthBarManager != null && healthBarManager.transform != null)
                {
                    // HealthBarManager의 부모 Canvas 찾기
                    Transform current = healthBarManager.transform;
                    int depth = 0;
                    while (current != null && depth < 20)
                    {
                        Canvas? canvas = current.GetComponent<Canvas>();
                        if (canvas != null)
                        {
                            _worldCanvas = canvas;
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] HealthBarManager의 Canvas 찾음: {canvas.name}");
#endif
                            return;
                        }
                        current = current.parent;
                        depth++;
                    }
                }
            }
            
            // Canvas를 찾지 못했으면 새로 생성
            GameObject canvasObj = new GameObject("WeaponProficiencyBarCanvas");
            _worldCanvas = canvasObj.AddComponent<Canvas>();
            _worldCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            
            // CanvasScaler 추가
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            
            // GraphicRaycaster 추가
            canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            
            DontDestroyOnLoad(canvasObj);
        }
        
        /// <summary>
        /// 무기 변경 이벤트 구독 (ItemAgentHolder의 OnHoldAgentChanged 이벤트)
        /// 무기를 들었을 때만 경험치 바를 표시합니다.
        /// </summary>
        private void SubscribeToWeaponChangeEvents()
        {
            try
            {
                // 플레이어가 준비될 때까지 대기 후 이벤트 구독
                StartCoroutine(SubscribeToWeaponChangeEventsCoroutine());
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] 무기 변경 이벤트 구독 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 무기 변경 이벤트 구독 코루틴
        /// </summary>
        private System.Collections.IEnumerator SubscribeToWeaponChangeEventsCoroutine()
        {
            // 플레이어가 준비될 때까지 대기
            int maxWaitFrames = 60;
            int waitFrame = 0;
            
            while (CharacterMainControl.Main == null && waitFrame < maxWaitFrames)
            {
                yield return null;
                waitFrame++;
            }
            
            var player = CharacterMainControl.Main;
            if (player == null || player.agentHolder == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] 플레이어를 찾을 수 없어 무기 변경 이벤트를 구독할 수 없습니다.");
#endif
                yield break;
            }
            
                // ItemAgentHolder의 OnHoldAgentChanged 이벤트 구독
                try
                {
                    var agentHolder = player.agentHolder;
                    if (agentHolder != null)
                    {
                        // 직접 이벤트 구독 (리플렉션 사용)
                        var onHoldAgentChangedEvent = typeof(ItemAgentHolder).GetEvent("OnHoldAgentChanged");
                        if (onHoldAgentChangedEvent != null)
                        {
                            // Action<DuckovItemAgent> 타입의 핸들러 생성
                            System.Action<DuckovItemAgent> handler = OnHoldAgentChanged;
                            
                            // 이벤트에 핸들러 추가
                            var addMethod = onHoldAgentChangedEvent.GetAddMethod();
                            if (addMethod != null)
                            {
                                addMethod.Invoke(agentHolder, new object[] { handler });
                                
                                // 현재 들고 있는 무기가 있으면 경험치 바 요청
                                if (agentHolder.CurrentHoldItemAgent != null)
                                {
                                    var currentItem = agentHolder.CurrentHoldItemAgent.Item;
                                    if (currentItem != null && GunHelper.IsWeapon(currentItem))
                                    {
                                        if (ShouldShowProficiencyBar(player))
                                        {
                                            RequestProficiencyBar(currentItem);
                                        }
                                    }
                                }
                                
#if DEBUG
                                UnityEngine.Debug.Log("[GunMaster] ItemAgentHolder.OnHoldAgentChanged 이벤트 구독 완료");
#endif
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 무기 변경 이벤트 구독 오류: {ex.Message}");
#endif
                }
        }
        
        /// <summary>
        /// 무기 변경 이벤트 구독 해제
        /// </summary>
        private void UnsubscribeFromWeaponChangeEvents()
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.agentHolder == null)
                    return;
                
                var agentHolder = player.agentHolder;
                if (agentHolder != null)
                {
                    var onHoldAgentChangedEvent = typeof(ItemAgentHolder).GetEvent("OnHoldAgentChanged");
                    if (onHoldAgentChangedEvent != null)
                    {
                        // Action<DuckovItemAgent> 타입의 핸들러 생성
                        System.Action<DuckovItemAgent> handler = OnHoldAgentChanged;
                        
                        // 이벤트에서 핸들러 제거
                        var removeMethod = onHoldAgentChangedEvent.GetRemoveMethod();
                        if (removeMethod != null)
                        {
                            removeMethod.Invoke(agentHolder, new object[] { handler });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] 무기 변경 이벤트 구독 해제 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 무기를 들었을 때 호출되는 이벤트 핸들러
        /// </summary>
        private void OnHoldAgentChanged(DuckovItemAgent? agent)
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player == null)
                    return;
                
                // 현재 들고 있는 무기 확인
                Item? currentWeapon = null;
                if (agent != null)
                {
                    currentWeapon = agent.Item;
                }
                
                // 무기를 들었고 무기인 경우 경험치 바 요청
                if (currentWeapon != null && GunHelper.IsWeapon(currentWeapon))
                {
                    if (ShouldShowProficiencyBar(player))
                    {
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] 무기를 들었습니다: {currentWeapon.DisplayName}, 경험치 바 요청");
#endif
                        RequestProficiencyBar(currentWeapon);
                    }
                }
                else
                {
                    // 무기를 내려놓았으면 경험치 바 제거
                    if (_currentBar != null)
                    {
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] 무기를 내려놓았습니다, 경험치 바 제거");
#endif
                        ReleaseBar(_currentBar);
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] OnHoldAgentChanged 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 경험치 바를 표시해야 하는지 확인 (HealthBar의 showHealthBar 상태 기반)
        /// </summary>
        private bool ShouldShowProficiencyBar(CharacterMainControl character)
        {
            try
            {
                // Health 타입 찾기
                var healthType = System.Type.GetType("Health, TeamSoda.Duckov.Core");
                if (healthType == null)
                    return true; // Health를 찾을 수 없으면 기본적으로 표시
                
                // Character의 Health 컴포넌트 찾기
                var healthComponent = character.GetComponent(healthType);
                if (healthComponent == null)
                    return true;
                
                // showHealthBar 속성 읽기
                var showHealthBarProperty = healthType.GetProperty("showHealthBar");
                if (showHealthBarProperty == null)
                    return true;
                
                var showHealthBarValue = showHealthBarProperty.GetValue(healthComponent);
                if (showHealthBarValue is bool boolValue)
                {
                    return boolValue;
                }
                
                return true;
            }
            catch
            {
                return true; // 오류 발생 시 기본적으로 표시
            }
        }
    }
}
