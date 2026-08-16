using System;
using System.Reflection;
using Duckov.UI;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Ducky.Sdk.Localizations;
using static GunMaster.LK;

namespace GunMaster.Patches
{
    /// <summary>
    /// 숙련도 버튼의 텍스트와 색상을 지속적으로 유지하는 컴포넌트
    /// 게임이 텍스트를 리셋해도 OnEnable에서 다시 설정
    /// </summary>
    public class ProficiencyButtonMaintainer : MonoBehaviour
    {
        private TextMeshProUGUI? _cachedText = null;
        private Image[]? _cachedImages = null;
        private string _proficiencyText = "숙련도";
        private Color _proficiencyColor = new Color(0.980f, 0.922f, 0.843f, 1f);
        private bool _isInitialized = false;

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            // 게임이 텍스트를 리셋했을 수 있으므로 항상 업데이트
            UpdateTextAndColor();
        }

        private void Initialize()
        {
            if (_isInitialized)
                return;

            try
            {
                // 텍스트 가져오기
                _cachedText = gameObject.GetComponentInChildren<TextMeshProUGUI>(true);
                
                // 이미지 가져오기
                _cachedImages = gameObject.GetComponentsInChildren<Image>(true);

                // 로컬라이제이션 텍스트 가져오기
                try
                {
                    _proficiencyText = L.UI.ProficiencyButtonText ?? "숙련도";
                }
                catch
                {
                    _proficiencyText = "숙련도";
                }

                _isInitialized = true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] ProficiencyButtonMaintainer.Initialize 오류: {ex.Message}");
            }
        }

        /// <summary>
        /// 텍스트와 색상 업데이트 (외부에서 호출 가능)
        /// </summary>
        public void UpdateTextAndColor()
        {
            if (!_isInitialized)
                Initialize();

            try
            {
                // 텍스트 찾기 (더 철저하게)
                if (_cachedText == null || _cachedText.gameObject == null)
                {
                    // 모든 자식에서 찾기
                    _cachedText = gameObject.GetComponentInChildren<TextMeshProUGUI>(true);
                    
                    // 찾지 못했으면 직접 자식들을 순회
                    if (_cachedText == null)
                    {
                        for (int i = 0; i < gameObject.transform.childCount; i++)
                        {
                            Transform child = gameObject.transform.GetChild(i);
                            _cachedText = child.GetComponent<TextMeshProUGUI>();
                            if (_cachedText != null)
                                break;
                        }
                    }
                }

                // 텍스트가 없으면 생성 (참조 버튼의 텍스트 설정 복사)
                if (_cachedText == null)
                {
                    // 참조 버튼의 텍스트 찾기 (폰트 등 설정 복사용)
                    TextMeshProUGUI? referenceText = null;
                    Transform? parent = gameObject.transform.parent;
                    if (parent != null)
                    {
                        // 부모의 다른 버튼들에서 텍스트 찾기
                        for (int i = 0; i < parent.childCount; i++)
                        {
                            Transform sibling = parent.GetChild(i);
                            if (sibling != gameObject.transform)
                            {
                                referenceText = sibling.GetComponentInChildren<TextMeshProUGUI>(true);
                                if (referenceText != null)
                                    break;
                            }
                        }
                    }

                    GameObject textObject = new GameObject("Text");
                    textObject.transform.SetParent(gameObject.transform, false);
                    textObject.transform.SetAsLastSibling();
                    
                    RectTransform textRect = textObject.AddComponent<RectTransform>();
                    textRect.anchorMin = Vector2.zero;
                    textRect.anchorMax = Vector2.one;
                    textRect.sizeDelta = Vector2.zero;
                    textRect.anchoredPosition = Vector2.zero;
                    
                    _cachedText = textObject.AddComponent<TextMeshProUGUI>();
                    _cachedText.text = _proficiencyText;
                    
                    // 참조 텍스트가 있으면 설정 복사
                    if (referenceText != null)
                    {
                        _cachedText.font = referenceText.font;
                        _cachedText.fontSize = referenceText.fontSize;
                        _cachedText.fontStyle = referenceText.fontStyle;
                        _cachedText.alignment = referenceText.alignment;
                        _cachedText.color = referenceText.color;
                        _cachedText.enableAutoSizing = referenceText.enableAutoSizing;
                        if (referenceText.enableAutoSizing)
                        {
                            _cachedText.fontSizeMin = referenceText.fontSizeMin;
                            _cachedText.fontSizeMax = referenceText.fontSizeMax;
                        }
                    }
                    else
                    {
                        // 기본 설정
                        _cachedText.fontSize = 14;
                        _cachedText.alignment = TextAlignmentOptions.Center;
                        _cachedText.color = new Color(0.0f, 0.0f, 0.0f, 1.0f);
                    }
                    
                    _cachedText.raycastTarget = false;
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencyButtonMaintainer: 텍스트 GameObject 생성됨 - 폰트: {(_cachedText.font != null ? _cachedText.font.name : "null")}");
#endif
                }

                if (_cachedText != null && _cachedText.gameObject != null)
                {
                    _cachedText.text = _proficiencyText;
                    _cachedText.gameObject.SetActive(true);
                    _cachedText.enabled = true;
                    
                    // 텍스트 색상을 검은색으로 강제 설정
                    _cachedText.color = new Color(0.0f, 0.0f, 0.0f, 1.0f);
                    _cachedText.alpha = 1.0f;
                    
                    // raycastTarget을 false로 설정하여 클릭 이벤트가 Button으로 전달되도록
                    _cachedText.raycastTarget = false;
                    
                    // 텍스트 GameObject의 모든 Graphic 컴포넌트의 raycastTarget도 false로 설정
                    UnityEngine.UI.Graphic[] graphics = _cachedText.gameObject.GetComponents<UnityEngine.UI.Graphic>();
                    foreach (var graphic in graphics)
                    {
                        if (graphic != null)
                        {
                            graphic.raycastTarget = false;
                        }
                    }
                    
                    // CanvasGroup이 있으면 blocksRaycasts를 false로 설정
                    CanvasGroup? canvasGroup = _cachedText.gameObject.GetComponent<CanvasGroup>();
                    if (canvasGroup != null)
                    {
                        canvasGroup.blocksRaycasts = false;
                    }
                    
                    // 텍스트 GameObject를 맨 위로 이동 (렌더링 순서상 가장 마지막에 그려지도록)
                    _cachedText.transform.SetAsLastSibling();
                    
                    // RectTransform 설정
                    RectTransform? textRect = _cachedText.GetComponent<RectTransform>();
                    if (textRect != null)
                    {
                        textRect.anchorMin = Vector2.zero;
                        textRect.anchorMax = Vector2.one;
                        textRect.sizeDelta = Vector2.zero;
                        textRect.anchoredPosition = Vector2.zero;
                    }
                    
                    // Canvas 설정 확인
                    Canvas? canvas = _cachedText.GetComponentInParent<Canvas>();
                    if (canvas == null)
                    {
                        // Canvas가 없으면 부모의 Canvas 사용
                        canvas = gameObject.GetComponentInParent<Canvas>();
                    }
                    
                    if (_cachedText.canvasRenderer != null)
                    {
                        _cachedText.canvasRenderer.SetAlpha(1.0f);
                    }
                    
                    // 텍스트 메시 강제 업데이트
                    _cachedText.ForceMeshUpdate(true, true);
                    
                    // 레이어 확인 및 설정
                    if (_cachedText.gameObject.layer != gameObject.layer)
                    {
                        _cachedText.gameObject.layer = gameObject.layer;
                    }
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencyButtonMaintainer: 텍스트 업데이트 완료 - '{_proficiencyText}', 폰트: {(_cachedText.font != null ? _cachedText.font.name : "null")}, 활성화: {_cachedText.gameObject.activeSelf}, enabled: {_cachedText.enabled}, 색상: {_cachedText.color}, SiblingIndex: {_cachedText.transform.GetSiblingIndex()}");
#endif
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencyButtonMaintainer: 텍스트 컴포넌트를 찾을 수 없습니다.");
#endif
                }

                // 배경 색상 업데이트 (오버레이 Image 추가 방식)
                UpdateButtonColor();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] ProficiencyButtonMaintainer.UpdateTextAndColor 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 버튼 색상 업데이트 (오버레이 Image 추가 방식)
        /// </summary>
        private void UpdateButtonColor()
        {
            try
            {
                // 기존 오버레이 Image 찾기
                Image? overlayImage = gameObject.GetComponent<Image>();
                if (overlayImage == null)
                {
                    // 오버레이 Image가 없으면 생성
                    overlayImage = gameObject.AddComponent<Image>();
                    overlayImage.color = _proficiencyColor;
                    overlayImage.raycastTarget = false; // 클릭 이벤트는 Button이 받도록
                    
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ProficiencyButtonMaintainer: 오버레이 Image 생성됨");
#endif
                }
                else
                {
                    // 기존 Image의 색상 업데이트
                    overlayImage.color = _proficiencyColor;
                    overlayImage.enabled = true;
                }

                // 모든 자식 Image도 업데이트 (배경용)
                if (_cachedImages == null)
                {
                    _cachedImages = gameObject.GetComponentsInChildren<Image>(true);
                }

                if (_cachedImages != null && _cachedImages.Length > 0)
                {
                    foreach (var image in _cachedImages)
                    {
                        if (image != null && image.gameObject != null && image != overlayImage)
                        {
                            // 텍스트 GameObject의 Image는 제외
                            if (_cachedText == null || image.gameObject != _cachedText.gameObject)
                            {
                                image.color = _proficiencyColor;
                                image.enabled = true;
                                
                                // Image의 raycastTarget을 false로 설정
                                image.raycastTarget = false;
                                
                                // Image를 텍스트보다 아래로 이동 (렌더링 순서)
                                if (_cachedText != null && _cachedText.transform != null)
                                {
                                    int textIndex = _cachedText.transform.GetSiblingIndex();
                                    int imageIndex = image.transform.GetSiblingIndex();
                                    if (imageIndex >= textIndex)
                                    {
                                        // Image가 텍스트보다 뒤에 있으면 앞으로 이동
                                        image.transform.SetSiblingIndex(Math.Max(0, textIndex - 1));
                                    }
                                }
                                
                                if (image.canvasRenderer != null)
                                {
                                    image.canvasRenderer.SetAlpha(1.0f);
                                    image.canvasRenderer.SetColor(_proficiencyColor);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] ProficiencyButtonMaintainer.UpdateButtonColor 오류: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// ItemOperationMenu 관련 Harmony 패치 관리 클래스
    /// </summary>
    public static class ItemOperationMenuPatches
    {
        private const string HarmonyId = "GunMaster.ItemOperationMenu";
        private static Harmony? _harmony = null;
        private static bool _patchesApplied = false;

        /// <summary>
        /// 패치 적용
        /// </summary>
        public static void ApplyPatches()
        {
            if (_patchesApplied)
                return;

            try
            {
                _harmony = new Harmony(HarmonyId);
                
                // 시스템 구조에 맞춰 Initialize와 Setup 메서드 패치
                var initializeType = typeof(PatchItemOperationMenuInitialize);
                var setupType = typeof(PatchItemOperationMenuSetup);
                var closeType = typeof(PatchItemOperationMenuClose);
                
                // 각 패치 클래스의 Postfix 메서드를 찾아서 패치
                var initializePostfix = initializeType.GetMethod("Postfix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var setupPostfix = setupType.GetMethod("Postfix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var closePostfix = closeType.GetMethod("Postfix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                
                // Initialize 메서드 패치 (클릭 이벤트 등록)
                if (initializePostfix != null)
                {
                    var originalMethod = typeof(ItemOperationMenu).GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                    if (originalMethod != null)
                    {
                        _harmony.Patch(originalMethod, postfix: new HarmonyMethod(initializePostfix));
                    }
                }
                
                // Setup 메서드 패치 (버튼 활성화/비활성화)
                if (setupPostfix != null)
                {
                    var originalMethod = typeof(ItemOperationMenu).GetMethod("Setup", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                    if (originalMethod != null)
                    {
                        _harmony.Patch(originalMethod, postfix: new HarmonyMethod(setupPostfix));
                    }
                }
                
                if (closePostfix != null)
                {
                    // ItemOperationMenu.Close()는 부모 클래스 ManagedUIElement의 메서드를 패치해야 함
                    // Harmony는 구현되지 않은 메서드를 패치할 수 없으므로, 부모 클래스의 메서드를 직접 패치
                    var managedUIElementType = Type.GetType("Duckov.UI.ManagedUIElement, Assembly-CSharp");
                    if (managedUIElementType != null)
                    {
                        var originalMethod = managedUIElementType.GetMethod("Close", BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                        if (originalMethod != null)
                        {
                            // 부모 클래스의 Close 메서드를 직접 패치
                            _harmony.Patch(originalMethod, postfix: new HarmonyMethod(closePostfix));
                        }
                    }
                }
                
                _patchesApplied = true;

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ItemOperationMenuPatches: Harmony 패치 적용 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ItemOperationMenuPatches.ApplyPatches 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 패치 제거
        /// </summary>
        public static void RemovePatches()
        {
            if (!_patchesApplied || _harmony == null)
                return;

            try
            {
                _harmony.UnpatchAll(HarmonyId);
                _patchesApplied = false;

                // 정리
                PatchItemOperationMenuSetup.Cleanup();

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ItemOperationMenuPatches: Harmony 패치 제거 완료");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ItemOperationMenuPatches.RemovePatches 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }


    /// <summary>
    /// Harmony Patch - ItemOperationMenu.Initialize 후킹
    /// 숙련도 버튼 생성 및 클릭 이벤트 등록
    /// </summary>
    [HarmonyPatch(typeof(ItemOperationMenu), "Initialize")]
    public class PatchItemOperationMenuInitialize
    {
        /// <summary>
        /// Postfix 메서드 - ItemOperationMenu.Initialize 실행 후 호출
        /// </summary>
        static void Postfix(ItemOperationMenu __instance)
        {
            try
            {
                // 숙련도 버튼 찾기 또는 생성
                Button? proficiencyButton = PatchItemOperationMenuSetup.GetOrCreateProficiencyButton(__instance);
                if (proficiencyButton != null)
                {
                    // 기존 리스너 제거 후 새로 등록
                    proficiencyButton.onClick.RemoveAllListeners();
                    proficiencyButton.onClick.AddListener(() => OnProficiencyButtonClick(__instance));
                    
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 숙련도 버튼 클릭 이벤트 등록 완료");
#endif
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] PatchItemOperationMenuInitialize.Postfix 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 숙련도 버튼 클릭 핸들러
        /// </summary>
        private static void OnProficiencyButtonClick(ItemOperationMenu instance)
        {
            // TargetItem 가져오기 (리플렉션 사용)
            Item? targetItem = PatchItemOperationMenuSetup.GetTargetItem(instance);
            if (targetItem != null)
            {
                PatchItemOperationMenuSetup.OnCustomButtonClick(instance, targetItem);
            }
        }
    }

    /// <summary>
    /// Harmony Patch - ItemOperationMenu.Setup 후킹
    /// ItemOperationMenu에 커스텀 버튼 추가 및 활성화/비활성화 처리
    /// </summary>
    [HarmonyPatch(typeof(ItemOperationMenu), "Setup")]
    public class PatchItemOperationMenuSetup
    {
        // 인스턴스별 버튼 캐시 (시스템 구조에 맞춰 한 번만 생성하고 재사용)
        private static System.Collections.Generic.Dictionary<ItemOperationMenu, Button> _proficiencyButtons = 
            new System.Collections.Generic.Dictionary<ItemOperationMenu, Button>();

        /// <summary>
        /// Postfix 메서드 - ItemOperationMenu.Setup 실행 후 호출
        /// 시스템 구조에 맞춰 버튼 활성화/비활성화 처리
        /// </summary>
        /// <param name="__instance">ItemOperationMenu 인스턴스</param>
        static void Postfix(ItemOperationMenu __instance)
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] PatchItemOperationMenuSetup.Postfix 호출됨");
#endif
                if (__instance == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] PatchItemOperationMenuSetup.Postfix: __instance가 null입니다");
#endif
                    return;
                }

                // TargetItem 가져오기
                Item? targetItem = GetTargetItem(__instance);
                if (targetItem == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] PatchItemOperationMenuSetup.Postfix: TargetItem을 찾을 수 없습니다");
#endif
                    return;
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] PatchItemOperationMenuSetup.Postfix: TargetItem 찾음 - itemId: {targetItem.TypeID}, 이름: {targetItem.DisplayName ?? "Unknown"}");
#endif

                // 시스템 구조에 맞춰 버튼 설정
                SetupProficiencyButton(__instance, targetItem);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] PatchItemOperationMenuSetup.Postfix 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 시스템 구조에 맞춰 숙련도 버튼 설정
        /// ItemOperationMenu.Setup()과 동일한 패턴 사용
        /// </summary>
        private static void SetupProficiencyButton(ItemOperationMenu instance, Item item)
        {
            try
            {
                // 숙련도 버튼 가져오기 또는 생성
                Button? proficiencyButton = GetOrCreateProficiencyButton(instance);
                if (proficiencyButton == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] 숙련도 버튼을 찾거나 생성할 수 없습니다.");
#endif
                    return;
                }

                // 시스템 구조에 맞춰 표시 여부 결정 (다른 버튼들과 동일한 패턴)
                bool proficiencyable = ShouldShowProficiencyButton(item);
                
                // 버튼 활성화/비활성화 (다른 버튼들과 동일한 방식)
                proficiencyButton.gameObject.SetActive(proficiencyable);
                
                // 버튼 클릭 가능 여부 설정
                bool isInteractable = IsProficiencyButtonInteractable(item);
                proficiencyButton.interactable = isInteractable;
                
                // Button GameObject 자체의 Image는 raycastTarget을 true로 유지 (클릭을 받기 위해)
                Image? mainImage = proficiencyButton.gameObject.GetComponent<Image>();
                if (mainImage != null)
                {
                    mainImage.raycastTarget = true;
                }
                
                // 자식 요소들은 raycastTarget을 false로 설정 (Button만 클릭을 받도록)
                SetChildrenRaycastTarget(proficiencyButton.gameObject, false);

                // 버튼이 활성화되어 있으면 텍스트와 색상 업데이트 (게임이 리셋했을 수 있으므로)
                if (proficiencyable && proficiencyButton.gameObject != null)
                {
                    UpdateProficiencyButtonAppearance(proficiencyButton.gameObject);
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 숙련도 버튼 설정 완료 - 표시: {proficiencyable}, 상호작용 가능: {proficiencyButton.interactable}");
#endif
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] SetupProficiencyButton 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 숙련도 버튼 외관 업데이트 (텍스트 및 색상)
        /// Setup()에서 호출하여 게임이 리셋한 경우에도 유지
        /// ProficiencyButtonMaintainer 컴포넌트를 통해 업데이트
        /// </summary>
        private static void UpdateProficiencyButtonAppearance(GameObject buttonGameObject)
        {
            try
            {
                if (buttonGameObject == null)
                    return;

                // ProficiencyButtonMaintainer 컴포넌트 찾기
                ProficiencyButtonMaintainer? maintainer = buttonGameObject.GetComponent<ProficiencyButtonMaintainer>();
                if (maintainer != null)
                {
                    maintainer.UpdateTextAndColor();
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] UpdateProficiencyButtonAppearance 오류: {ex.Message}");
            }
        }


        /// <summary>
        /// 숙련도 버튼 가져오기 또는 생성 (시스템 구조에 맞춘 방식)
        /// 런타임에 버튼을 동적으로 생성하고 인스턴스별로 캐시
        /// </summary>
        internal static Button? GetOrCreateProficiencyButton(ItemOperationMenu instance)
        {
            try
            {
                if (instance == null)
                    return null;

                // 이미 생성된 버튼이 있으면 반환
                if (_proficiencyButtons.TryGetValue(instance, out Button? cachedButton) && cachedButton != null)
                {
                    return cachedButton;
                }

                // 리플렉션으로 기존 버튼 필드 찾기 시도 (Unity Inspector에서 할당된 경우)
                var buttonField = typeof(ItemOperationMenu).GetField("btn_Proficiency",
                    BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
                
                if (buttonField != null)
                {
                    var button = buttonField.GetValue(instance) as Button;
                    if (button != null)
                    {
                        _proficiencyButtons[instance] = button;
                        return button;
                    }
                }

                // 버튼 필드가 없으면 런타임에 생성
                Button? newButton = CreateProficiencyButton(instance);
                if (newButton != null)
                {
                    _proficiencyButtons[instance] = newButton;
                }

                return newButton;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] GetOrCreateProficiencyButton 오류: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }

        /// <summary>
        /// 숙련도 버튼 생성 (시스템 구조에 맞춘 방식)
        /// 참조 버튼을 복사하여 생성
        /// </summary>
        private static Button? CreateProficiencyButton(ItemOperationMenu instance)
        {
            try
            {
                // 참조 버튼 찾기 (다른 버튼 중 하나를 참조로 사용)
                Button? referenceButton = GetReferenceButton(instance);
                if (referenceButton == null || referenceButton.gameObject == null)
                            {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] 참조 버튼을 찾을 수 없습니다.");
#endif
                    return null;
                }

                // 참조 버튼의 부모 찾기
                Transform? parent = referenceButton.transform.parent;
                if (parent == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] 버튼 부모를 찾을 수 없습니다.");
#endif
                    return null;
                }

                // 참조 버튼 복사하여 새 버튼 생성
                GameObject buttonGameObject = UnityEngine.Object.Instantiate(referenceButton.gameObject, parent, false);
                buttonGameObject.name = "btn_Proficiency";
                
                // 복사본을 맨 밑에 배치
                buttonGameObject.transform.SetAsLastSibling();

                // Button 컴포넌트 가져오기
                Button? newButton = buttonGameObject.GetComponent<Button>();
                if (newButton == null)
                {
                    UnityEngine.Object.Destroy(buttonGameObject);
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] 복사된 버튼에서 Button 컴포넌트를 찾을 수 없습니다.");
#endif
                    return null;
                }

                // Button의 transition을 None으로 설정하여 색상이 자동으로 변경되지 않도록 함
                newButton.transition = Selectable.Transition.None;
                
                // Button이 클릭 가능하도록 설정
                newButton.interactable = true;
                
                // Button의 targetGraphic이 제대로 설정되어 있는지 확인
                if (newButton.targetGraphic == null)
                {
                    Image? buttonImage = buttonGameObject.GetComponent<Image>();
                    if (buttonImage != null)
                    {
                        // 리플렉션으로 targetGraphic 설정
                        var targetGraphicField = typeof(Selectable).GetField("m_TargetGraphic",
                            BindingFlags.NonPublic | BindingFlags.Instance);
                        if (targetGraphicField != null)
                        {
                            targetGraphicField.SetValue(newButton, buttonImage);
                        }
                    }
                }
                
                // Button GameObject의 모든 자식 요소의 raycastTarget을 false로 설정
                // (Button 자체만 클릭을 받도록)
                SetChildrenRaycastTarget(buttonGameObject, false);

                // 텍스트 찾기 및 설정 (참조 버튼의 텍스트를 복사했으므로 바로 수정)
                TextMeshProUGUI? buttonText = buttonGameObject.GetComponentInChildren<TextMeshProUGUI>(true);
                string proficiencyText = "숙련도";
                try
                {
                    proficiencyText = L.UI.ProficiencyButtonText ?? "숙련도";
                }
                catch
                {
                    proficiencyText = "숙련도";
                }

                // 배경 색상 설정 (Antique White: #FAEBD7) - 텍스트보다 먼저 설정
                Color proficiencyColor = new Color(0.980f, 0.922f, 0.843f, 1f);
                Image[] allImages = buttonGameObject.GetComponentsInChildren<Image>(true);
                if (allImages != null && allImages.Length > 0)
                {
                    foreach (var image in allImages)
                    {
                        if (image != null && image.gameObject != null)
                        {
                            // 텍스트 GameObject의 Image는 제외
                            if (buttonText == null || image.gameObject != buttonText.gameObject)
                            {
                                image.color = proficiencyColor;
                                image.enabled = true;
                                
                                // Image의 raycastTarget을 false로 설정하여 클릭 이벤트는 Button이 받도록
                                image.raycastTarget = false;
                                
                                if (image.canvasRenderer != null)
                                {
                                    image.canvasRenderer.SetAlpha(1.0f);
                                    image.canvasRenderer.SetColor(proficiencyColor);
                                }
                            }
                        }
                    }
                }

                // 텍스트 설정 및 레이어 순서 조정 (텍스트를 맨 위로)
                if (buttonText != null && buttonText.gameObject != null)
                {
                    buttonText.text = proficiencyText;
                    buttonText.gameObject.SetActive(true);
                    buttonText.enabled = true;
                    
                    // 텍스트 색상을 검은색으로 강제 설정
                    buttonText.color = new Color(0.0f, 0.0f, 0.0f, 1.0f);
                    buttonText.alpha = 1.0f;
                    
                    // raycastTarget을 false로 설정하여 클릭 이벤트가 Button으로 전달되도록
                    buttonText.raycastTarget = false;
                    
                    // 텍스트 GameObject의 모든 Graphic 컴포넌트의 raycastTarget도 false로 설정
                    UnityEngine.UI.Graphic[] graphics = buttonText.gameObject.GetComponents<UnityEngine.UI.Graphic>();
                    foreach (var graphic in graphics)
                    {
                        if (graphic != null)
                        {
                            graphic.raycastTarget = false;
                        }
                    }
                    
                    // CanvasGroup이 있으면 blocksRaycasts를 false로 설정
                    CanvasGroup? canvasGroup = buttonText.gameObject.GetComponent<CanvasGroup>();
                    if (canvasGroup != null)
                    {
                        canvasGroup.blocksRaycasts = false;
                    }
                    
                    // 텍스트 GameObject를 맨 위로 이동 (렌더링 순서상 가장 마지막에 그려지도록)
                    buttonText.transform.SetAsLastSibling();
                    
                    // Canvas의 Sort Order 확인 및 조정
                    Canvas? canvas = buttonText.GetComponentInParent<Canvas>();
                    if (canvas != null)
                    {
                        // 텍스트가 올바른 Canvas에 있는지 확인
                        Canvas? buttonCanvas = buttonGameObject.GetComponentInParent<Canvas>();
                        if (buttonCanvas != null && canvas != buttonCanvas)
                        {
                            // 텍스트를 버튼의 Canvas로 이동
                            buttonText.transform.SetParent(buttonGameObject.transform, true);
                        }
                    }
                    
                    buttonText.ForceMeshUpdate(true, true);
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 버튼 텍스트 설정 완료 - '{proficiencyText}', 폰트: {(buttonText.font != null ? buttonText.font.name : "null")}, SiblingIndex: {buttonText.transform.GetSiblingIndex()}");
#endif
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] 버튼 내부에서 TextMeshProUGUI를 찾을 수 없습니다.");
#endif
                }

                // ProficiencyButtonMaintainer 컴포넌트 추가 (게임이 리셋해도 유지)
                ProficiencyButtonMaintainer? maintainer = buttonGameObject.GetComponent<ProficiencyButtonMaintainer>();
                if (maintainer == null)
                {
                    maintainer = buttonGameObject.AddComponent<ProficiencyButtonMaintainer>();
                }
                
                // 최종 확인: Button이 클릭 가능한지 확인
                if (!newButton.interactable)
                {
                    newButton.interactable = true;
                }
                
                // Button GameObject 자체의 Image는 raycastTarget을 true로 유지 (Button이 클릭을 받기 위해)
                Image? mainImage = buttonGameObject.GetComponent<Image>();
                if (mainImage != null)
                {
                    mainImage.raycastTarget = true;
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 숙련도 버튼 생성 완료 - 텍스트: {proficiencyText}, interactable: {newButton.interactable}, targetGraphic: {(newButton.targetGraphic != null ? newButton.targetGraphic.name : "null")}");
#endif
                return newButton;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] CreateProficiencyButton 오류: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }

        /// <summary>
        /// 자식 요소들의 raycastTarget 설정
        /// </summary>
        private static void SetChildrenRaycastTarget(GameObject parent, bool value)
        {
            try
            {
                if (parent == null)
                    return;

                // 모든 자식 요소 찾기
                UnityEngine.UI.Graphic[] allGraphics = parent.GetComponentsInChildren<UnityEngine.UI.Graphic>(true);
                if (allGraphics != null)
                {
                    foreach (var graphic in allGraphics)
                    {
                        if (graphic != null && graphic.gameObject != parent)
                        {
                            graphic.raycastTarget = value;
                        }
                    }
                }
                
                // CanvasGroup도 확인
                CanvasGroup[] allCanvasGroups = parent.GetComponentsInChildren<CanvasGroup>(true);
                if (allCanvasGroups != null)
                {
                    foreach (var canvasGroup in allCanvasGroups)
                    {
                        if (canvasGroup != null && canvasGroup.gameObject != parent)
                        {
                            canvasGroup.blocksRaycasts = value;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] SetChildrenRaycastTarget 오류: {ex.Message}");
            }
        }

        /// <summary>
        /// 참조 버튼 가져오기 (버튼 생성 시 스타일 복사용)
        /// </summary>
        private static Button? GetReferenceButton(ItemOperationMenu instance)
        {
            try
            {
                // 시도할 버튼 필드 이름 목록 (우선순위 순)
                string[] buttonFieldNames = new[]
                {
                    "btn_Use",
                    "btn_Equip",
                    "btn_Dump",
                    "btn_Split",
                    "btn_Modify",
                    "btn_Unload",
                    "btn_Wishlist"
                };

                var instanceType = typeof(ItemOperationMenu);
                
                foreach (string fieldName in buttonFieldNames)
                {
                    try
                    {
                        var buttonField = instanceType.GetField(fieldName,
                            BindingFlags.NonPublic | BindingFlags.Instance);
                        
                        if (buttonField != null)
                        {
                            var button = buttonField.GetValue(instance) as Button;
                            
                            if (button != null && button.gameObject != null && button.transform != null && button.transform.parent != null)
                            {
                                return button;
                            }
                        }
                    }
                    catch
                    {
                        // 개별 버튼 가져오기 실패는 무시하고 다음 버튼 시도
                    }
                }

                return null;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] GetReferenceButton 오류: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }

        /// <summary>
        /// 숙련도 버튼 표시 여부 결정 (시스템 구조에 맞춘 속성)
        /// 다른 버튼들의 Usable, Splittable 등과 동일한 패턴
        /// </summary>
        private static bool ShouldShowProficiencyButton(Item item)
        {
            if (item == null)
                return false;

            try
            {
                // 총기나 근접무기인지 확인
                bool isGun = GunMaster.Helpers.GunHelper.IsGun(item);
                bool isMelee = GunMaster.Helpers.GunHelper.IsMeleeWeapon(item);
                
                return isGun || isMelee;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] ShouldShowProficiencyButton 오류: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 숙련도 버튼 클릭 가능 여부 결정 (시스템 구조에 맞춘 속성)
        /// 다른 버튼들의 UseButtonInteractable 등과 동일한 패턴
        /// </summary>
        private static bool IsProficiencyButtonInteractable(Item item)
        {
            if (item == null)
                return false;

            // 항상 클릭 가능 (필요시 조건 추가 가능)
            return true;
        }

        /// <summary>
        /// ItemOperationMenu의 TargetItem 가져오기 (리플렉션)
        /// </summary>
        internal static Item? GetTargetItem(ItemOperationMenu instance)
        {
            try
            {
                // TargetItem 속성 가져오기
                var targetItemProperty = typeof(ItemOperationMenu).GetProperty("TargetItem",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                
                if (targetItemProperty != null)
                {
                    return targetItemProperty.GetValue(instance) as Item;
                }

                // TargetDisplay를 통해 가져오기
                var targetDisplayField = typeof(ItemOperationMenu).GetField("TargetDisplay",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                
                if (targetDisplayField != null)
                {
                    var targetDisplay = targetDisplayField.GetValue(instance);
                    if (targetDisplay != null)
                    {
                        var targetProperty = targetDisplay.GetType().GetProperty("Target",
                            BindingFlags.Public | BindingFlags.Instance);
                        if (targetProperty != null)
                        {
                            return targetProperty.GetValue(targetDisplay) as Item;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] GetTargetItem 오류: {ex.Message}");
            }

            return null;
        }




        /// <summary>
        /// 커스텀 버튼 클릭 핸들러
        /// 클릭 이벤트 검증 및 숙련도 정보 표시
        /// </summary>
        internal static void OnCustomButtonClick(ItemOperationMenu instance, Item item)
        {
            try
            {
#if DEBUG
                // 클릭 이벤트 검증 로그
                UnityEngine.Debug.Log($"[GunMaster] ===== 숙련도 버튼 클릭 이벤트 발생 =====\n" +
                    $"아이템 ID: {item?.TypeID ?? -1}\n" +
                    $"아이템 이름: {item?.DisplayName ?? "Unknown"}\n" +
                    $"인스턴스: {(instance != null ? "유효" : "null")}");
#endif

                if (item == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] 클릭 이벤트: 아이템이 null입니다.");
#endif
                    return;
                }

                // 총기나 근접무기인지 확인
                if (!GunMaster.Helpers.GunHelper.IsGun(item) && !GunMaster.Helpers.GunHelper.IsMeleeWeapon(item))
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] 클릭 이벤트: 총기나 근접무기가 아닙니다.");
#endif
                    return;
                }

                // 숙련도 정보 표시
                var dataManager = GunMaster.Systems.WeaponProficiencyDataManager.Instance;
                if (dataManager == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] 클릭 이벤트: WeaponProficiencyDataManager가 null입니다.");
#endif
                    return;
                }

                // 런타임 데이터 가져오기 (없으면 초기화)
                var fullData = dataManager.GetRuntimeProficiencyData(item);
                if (fullData == null)
                {
                    // 데이터가 없으면 초기화 (총기나 근접무기인 경우)
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 클릭 이벤트: 숙련도 데이터가 없어 초기화합니다. - 아이템: {item.DisplayName}");
#endif
                    
                    string currentLocation = GunMaster.Helpers.ItemLocationHelper.GetItemLocation(item);
                    fullData = new GunMaster.Systems.WeaponProficiencyFullData
                    {
                        itemId = item.TypeID,
                        uniqueId = $"{item.TypeID}_{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(item)}_{currentLocation}",
                        currentXP = 0,
                        maxXP = int.MaxValue,
                        proficiencyCount = 0,
                        maxProficiencyCount = 100,
                        proficiency = 0f,
                        lastLocationUpdateTime = UnityEngine.Time.timeAsDouble
                    };
                    
                    // 런타임 데이터로 저장
                    dataManager.SaveRuntimeProficiencyData(item, fullData);
                    
                    if (fullData == null)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning("[GunMaster] 클릭 이벤트: 숙련도 데이터 초기화 실패.");
#endif
                        return;
                    }
                }

                // 로켓 타입인지 확인
                bool isRocket = GunMaster.Helpers.GunHelper.IsRocketWeapon(item);
                
                // 경험치로부터 레벨 계산
                int level = GunMaster.Systems.WeaponProficiencySystem.GetLevelFromXP(fullData.currentXP, isRocket);
                
                string message;
                if (level >= 1)
                {
                    int xpForNextLevel = GunMaster.Systems.WeaponProficiencySystem.GetXPForNextLevel(level, isRocket);
                    int currentLevelXP = GunMaster.Systems.WeaponProficiencySystem.GetXPRequiredForLevel(level, isRocket);
                    
                    // 현재 레벨에서의 경험치 계산 (음수 방지)
                    int currentXPInLevel = Math.Max(0, fullData.currentXP - currentLevelXP);
                    
                    message = $"숙련도 레벨: {level}\n경험치: {currentXPInLevel}/{xpForNextLevel}";
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 숙련도 정보 표시 - 레벨: {level}, 경험치: {currentXPInLevel}/{xpForNextLevel}");
#endif
                }
                else
                {
                    // 레벨 0인 경우 (레벨 1 미만)
                    int xpForLevel1 = GunMaster.Systems.WeaponProficiencySystem.GetXPRequiredForLevel(1, isRocket);
                    message = $"숙련도 레벨: 0\n경험치: {fullData.currentXP}/{xpForLevel1}";
                    
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 숙련도 정보 표시 - 레벨: 0, 경험치: {fullData.currentXP}/{xpForLevel1}");
#endif
                }
                
                // 스탯 분배 UI 창 열기
                GunMaster.UI.ProficiencyStatWindow.Instance.Open(item);
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] 스탯 분배 UI 창 열기");
#endif
                // 메뉴 닫기
                if (instance != null)
                {
                    var closeMethod = typeof(ItemOperationMenu).GetMethod("Close",
                        BindingFlags.Public | BindingFlags.Instance);
                    if (closeMethod != null)
                    {
                        closeMethod.Invoke(instance, null);
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] 메뉴 닫기 호출 완료");
#endif
                    }
                    else
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning("[GunMaster] Close 메서드를 찾을 수 없습니다.");
#endif
                    }
                }
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ===== 커스텀 버튼 클릭 이벤트 처리 완료 =====");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] OnCustomButtonClick 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }


        /// <summary>
        /// 정리 - 인스턴스별 버튼 캐시 정리
        /// </summary>
        public static void Cleanup()
        {
            try
            {
                // 버튼 캐시 정리
                _proficiencyButtons.Clear();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] PatchItemOperationMenuSetup.Cleanup 오류: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Harmony Patch - ManagedUIElement.Close 후킹
    /// ItemOperationMenu가 닫힐 때 ProficiencyStatWindow도 닫기
    /// </summary>
    public class PatchItemOperationMenuClose
    {
        /// <summary>
        /// Postfix 메서드 - ManagedUIElement.Close 실행 후 호출
        /// </summary>
        static void Postfix(object __instance)
        {
            try
            {
                // ItemOperationMenu인지 확인
                if (__instance is ItemOperationMenu)
                {
                    // ProficiencyStatWindow가 열려있으면 닫기
                    if (UI.ProficiencyStatWindow.Instance.IsOpen)
                    {
                        UI.ProficiencyStatWindow.Instance.Close();
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] ItemOperationMenu 닫힘으로 인해 ProficiencyStatWindow도 닫힘");
#endif
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] PatchItemOperationMenuClose.Postfix 오류: {ex.Message}");
            }
        }
    }
}

