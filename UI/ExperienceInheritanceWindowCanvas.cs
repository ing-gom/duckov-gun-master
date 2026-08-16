using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;
using GunMaster.Systems;
using UnityEngine.EventSystems;
using Ducky.Sdk.Localizations;

namespace GunMaster.UI
{
    /// <summary>
    /// 경험치 이전(상속) 전용 UI 창
    /// PlayerProficiencyWindowCanvas와 유사한 구조로 마우스 입력 방지 및 전체 화면 UI 구현
    /// </summary>
    public class ExperienceInheritanceWindowCanvas : UIPanel
    {
        private static ExperienceInheritanceWindowCanvas? _instance;
        public static ExperienceInheritanceWindowCanvas? Instance => _instance;
        
        // UI 요소들
        private Canvas? _canvas;
        private GameObject? _canvasRoot = null; // UI 루트 Canvas (DontDestroyOnLoad)
        private GameObject? _eventSystemRoot = null; // 모드가 직접 만든 EventSystem (없을 때만 생성)
        private bool _uiRootCreated = false; // UI 루트 생성 여부
        private GameObject? _mainPanel;
        private GameObject? _backgroundPanel;
        
        // 좌측 무기 목록
        private ScrollRect? _weaponScrollRect;
        private GridLayoutGroup? _weaponGrid;
        private List<GameObject> _weaponCardObjects = new List<GameObject>();
        
        // 필터 버튼 이미지 참조 (선택 상태 표시용)
        private Image? _filterInventoryImage;
        private Image? _filterAllImage;
        
        // 우측 이전 패널
        private GameObject? _sourceSlotPanel; // 소스 무기 슬롯
        private GameObject? _targetSlotPanel; // 대상 무기 슬롯
        private GameObject? _previewPanel; // 미리보기 패널
        private Button? _transferButton; // 상속시키기 버튼
        private Button? _resetButton; // 선택 초기화 버튼
        private GameObject? _sourceSlotIconObj; // 소스 슬롯 아이콘
        private GameObject? _targetSlotIconObj; // 타겟 슬롯 아이콘
        
        // 선택된 무기
        private Item? _selectedSourceWeapon;
        private Item? _selectedTargetWeapon;
        
        // 전승 완료 상태 (전승 후 선택을 유지하기 위함)
        private bool _transferCompleted = false;
        
        // F 키 디버그 로그 출력 제어
        private bool _fKeyDebugLogged = false;
        
        // UI가 열린 직후 F 키 입력 무시 (F 키로 열 때 바로 닫히는 것 방지)
        private float _openTime = 0f;
        private const float F_KEY_IGNORE_DURATION = 0.5f; // 0.5초 동안 F 키 입력 무시 (상호작용으로 열 때 F키가 눌려있는 상태 방지)
        
        // UI가 닫힌 직후 F 키 입력 무시 (F 키로 닫을 때 바로 다시 열리는 것 방지)
        private float _closeTime = 0f;
        private bool _closedByFKey = false; // F 키로 닫았는지 여부
        private const float F_KEY_IGNORE_AFTER_CLOSE_DURATION = 0.3f; // 0.3초 동안 F 키 입력 무시
        
        // F 키 입력 중복 처리 방지 플래그 (OnGUI에서 처리했으면 Update에서 무시)
        private bool _fKeyProcessedThisFrame = false;
        
        // 선택 모드 (Source: 소스 선택, Target: 대상 선택)
        private enum SelectionMode { Source, Target }
        private SelectionMode _selectionMode = SelectionMode.Source;
        
        // 정렬 모드
        private enum SortMode { LevelHigh, LevelLow }
        private SortMode _sortMode = SortMode.LevelHigh;
        
        // 필터 모드
        private enum FilterMode { InventoryOnly, All }
        private FilterMode _filterMode = FilterMode.All;
        
        // 무기 카드와 Item 매핑
        private Dictionary<GameObject, Item> _weaponCardToItemMap = new Dictionary<GameObject, Item>();
        
        // 데이터 매니저
        private WeaponProficiencyDataManager _dataManager;
        private WeaponProficiencySystem? _proficiencySystem;
        
        // 기준 해상도 (1920x1080)
        private const float REFERENCE_WIDTH = 1920f;
        private const float REFERENCE_HEIGHT = 1080f;
        
        // 색상 정의
        private static readonly Color BACKGROUND_COLOR = new Color(0.082f, 0.173f, 0.251f, 0.98f);
        private static readonly Color TEXT_COLOR = new Color(0.95f, 0.95f, 0.95f, 1f);
        private static readonly Color SLOT_NORMAL_COLOR = new Color(0.2f, 0.3f, 0.4f, 0.8f);
        private static readonly Color SLOT_HIGHLIGHT_COLOR = new Color(0.3f, 0.5f, 0.7f, 0.9f);
        private static readonly Color TRANSFER_BUTTON_COLOR = new Color(0.2f, 0.5f, 0.8f, 1f); // 파란색 계열
        private static readonly Color CLOSE_BUTTON_COLOR = new Color(0.7f, 0.3f, 0.3f, 1f); // 어두운 빨간색
        private static readonly Color RESET_BUTTON_COLOR = new Color(0.4f, 0.4f, 0.4f, 1f); // 회색 계열
        private static readonly Color WEAPON_CARD_BACKGROUND_COLOR = new Color(0.35f, 0.45f, 0.55f, 1f); // 무기 카드 배경색 (밝은 회색-파란색)
        private static readonly Color WEAPON_CARD_SOURCE_SELECTED_COLOR = new Color(0.9f, 0.6f, 0.3f, 1f); // 소스 선택된 무기 카드 배경색 (주황색)
        private static readonly Color WEAPON_CARD_TARGET_SELECTED_COLOR = new Color(0.5f, 0.7f, 0.9f, 1f); // 대상 선택된 무기 카드 배경색 (밝은 파란색)
        private static readonly Color CONTENT_BACKGROUND_COLOR = new Color(0.15f, 0.2f, 0.25f, 0.8f); // Content 영역 배경색
        private static readonly Color VIEWPORT_BACKGROUND_COLOR = new Color(0.1f, 0.15f, 0.2f, 0.6f); // Viewport 배경색
        private static readonly Color CHECKBOX_COLOR = new Color(0.3f, 0.8f, 0.3f, 1f); // 체크박스 색상 (녹색)
        private static readonly Color TRANSFER_BUTTON_DISABLED_COLOR = new Color(0.15f, 0.25f, 0.35f, 0.7f);
        
        private bool _isOpen = false;
        private float _previousTimeScale = 1f; // 이전 Time.timeScale 저장
        private bool _wasCursorLocked = false; // 이전 커서 상태 저장
        
        // 폰트 캐시
        private TMPro.TMP_FontAsset? _juaFont = null;
        private const string PreferredFontName = "jua-regular";
        
        /// <summary>
        /// UI가 열려있는지 확인
        /// </summary>
        public bool IsOpen => _isOpen;
        
        // 해상도 스케일 팩터 계산
        private float GetScaleFactor()
        {
            float widthScale = Screen.width / REFERENCE_WIDTH;
            float heightScale = Screen.height / REFERENCE_HEIGHT;
            return Mathf.Min(widthScale, heightScale);
        }
        
        // 스케일 적용된 크기 계산
        private float GetScaledSize(float baseSize)
        {
            return baseSize * GetScaleFactor();
        }
        
        // 스케일 적용된 폰트 크기 계산
        private int GetScaledFontSize(int baseSize)
        {
            return Mathf.RoundToInt(baseSize * GetScaleFactor() * 0.9f);
        }
        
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
            
            _dataManager = WeaponProficiencyDataManager.Instance;
            _proficiencySystem = WeaponProficiencySystem.Instance;
            gameObject.SetActive(false);
        }
        
        private void OnEnable()
        {
            // OnEnable은 너무 일찍 호출될 수 있으므로 여기서는 상태만 확인하고 초기화는 하지 않음
            // 실제 초기화는 Open() 메서드에서 수행
        }
        
        private void OnDestroy()
        {
            DestroyUIRoot();
            
            if (_instance == this)
            {
                _instance = null;
            }
        }
        
        /// <summary>
        /// 상속 버튼 상태 업데이트 (비활성화 시 색상도 변경)
        /// </summary>
        private void UpdateTransferButtonState(bool enabled)
        {
            if (_transferButton == null)
                return;

            _transferButton.interactable = enabled && !_transferCompleted; // 전승 완료 시 비활성화

            var image = _transferButton.GetComponent<Image>();
            if (image != null)
            {
                image.color = (enabled && !_transferCompleted) ? TRANSFER_BUTTON_COLOR : TRANSFER_BUTTON_DISABLED_COLOR;
            }
            
            
            // 버튼 텍스트 색상도 변경
            Transform buttonTextTransform = _transferButton.transform.Find("Text");
            if (buttonTextTransform != null)
            {
                TextMeshProUGUI buttonText = buttonTextTransform.GetComponent<TextMeshProUGUI>();
                if (buttonText != null)
                {
                    buttonText.color = (enabled && !_transferCompleted) ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f);
                }
            }
        }
        
        /// <summary>
        /// Update에서 Time.timeScale을 강제로 유지하고 마우스 입력 차단 확인
        /// </summary>
        private void Update()
        {
            // F 키 중복 처리 방지 플래그 리셋 (매 프레임 시작 시)
            _fKeyProcessedThisFrame = false;

            if (!_isOpen)
                return;
            
            // InputField가 포커스를 받았을 때는 ESC 키만 처리하고 나머지는 무시
            bool inputFocused = IsInputFieldFocused();
            
            // ESC 키는 항상 처리 (InputField에서도 ESC로 포커스 해제 가능)
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (inputFocused)
                {
                    // InputField 포커스 해제
                    if (EventSystem.current != null)
                    {
                        EventSystem.current.SetSelectedGameObject(null);
                    }
                }
                else
                {
                    Close();
                }
                return;
            }
            
            // F 키 처리는 OnGUI()에서만 수행하여 중복 처리 방지
            // Update()에서는 F 키 입력을 처리하지 않음 (OnGUI가 Time.timeScale=0일 때도 작동하므로)
            
            // UI가 열려있으면 Time.timeScale을 강제로 0으로 유지
            if (Time.timeScale != 0f)
            {
                Time.timeScale = 0f;
            }
            
            // 마우스 커서가 잠겨있으면 해제
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            
            // UI가 열려있을 때 EventSystem이 모든 키 입력을 처리하도록 보장
            if (EventSystem.current != null)
            {
                // EventSystem이 활성화되어 있는지 확인
                if (!EventSystem.current.enabled)
                {
                    EventSystem.current.enabled = true;
                }
                
                // StandaloneInputModule이 활성화되어 있는지 확인
                var inputModule = EventSystem.current.GetComponent<StandaloneInputModule>();
                if (inputModule != null && !inputModule.enabled)
                {
                    inputModule.enabled = true;
                }
            }
        }
        
        private void OnGUI()
        {
            // Time.timeScale이 0일 때도 키 입력을 감지하기 위한 백업 방법
            if (!_isOpen)
                return;
            
            Event e = Event.current;
            if (e != null)
            {
                // ESC 키 또는 F 키 감지
                if (e.type == EventType.KeyDown)
                {
                    if (e.keyCode == KeyCode.Escape)
                    {
                        Close();
                        e.Use();
                        return;
                    }
                    
                    if (e.keyCode == KeyCode.F)
                    {
                        // 이미 이 프레임에서 처리했으면 무시 (중복 처리 방지)
                        if (_fKeyProcessedThisFrame)
                        {
                            e.Use();
                            return;
                        }
                        
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: F 키 입력 감지 (OnGUI)");
#endif
                        // UI가 열린 직후 F 키 입력 무시 (F 키로 열 때 바로 닫히는 것 방지)
                        float timeSinceOpen = Time.unscaledTime - _openTime;
                        if (timeSinceOpen < F_KEY_IGNORE_DURATION)
                        {
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: F 키 입력 무시 (OnGUI, 열린 지 {timeSinceOpen:F3}초 경과)");
#endif
                            _fKeyProcessedThisFrame = true; // 처리 플래그 설정
                            e.Use(); // 이벤트 소비하여 다른 곳으로 전파되지 않도록 함
                            return;
                        }
                        
                        // 입력 필드에 포커스가 있으면 무시
                        bool inputFocused = IsInputFieldFocused();
                        if (!inputFocused)
                        {
#if DEBUG
                            UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: F 키로 UI 닫기 (OnGUI)");
#endif
                            _fKeyProcessedThisFrame = true; // 처리 플래그 설정
                            Close(closedByFKey: true); // F 키로 닫았음을 표시
                            e.Use();
                            return;
                        }
                        else
                        {
#if DEBUG
                            UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: InputField에 포커스가 있어서 F 키 입력 무시 (OnGUI)");
#endif
                            _fKeyProcessedThisFrame = true; // 처리 플래그 설정
                            e.Use(); // 이벤트 소비하여 다른 곳으로 전파되지 않도록 함
                        }
                    }
                }
            }
        }
        
        /// <summary>
        /// 입력 필드에 포커스가 있는지 확인
        /// </summary>
        private bool IsInputFieldFocused()
        {
            if (EventSystem.current == null)
                return false;
            
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null)
                return false;
            
            // TMP_InputField나 InputField가 포커스를 받았는지 확인
            return selected.GetComponent<TMP_InputField>() != null || 
                   selected.GetComponent<UnityEngine.UI.InputField>() != null;
        }
        
        /// <summary>
        /// UI 열기
        /// </summary>
        public void Open()
        {
            // UI가 열려있다고 표시되어 있지만 실제로 UI가 없는 경우 초기화
            if (_isOpen)
            {
                bool uiExists = (_mainPanel != null && _mainPanel.activeSelf) || 
                               (_backgroundPanel != null && _backgroundPanel.activeSelf);
                
                if (!uiExists)
                {
                    // UI가 실제로 없는데 _isOpen이 true인 경우 초기화 (씬 전환 등으로 UI가 파괴된 경우)
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: UI가 파괴되었습니다. 상태를 초기화하고 다시 생성합니다.");
#endif
                    _isOpen = false;
                    _closedByFKey = false;
                    _closeTime = 0f;
                    _mainPanel = null;
                    _backgroundPanel = null;
                    _canvas = null;
                    _uiRootCreated = false;
                }
                else
                {
                    // UI가 실제로 열려있으면 중복 열기 방지
                    return;
                }
            }
            
            // UI가 닫힌 직후 F 키 입력 무시 (F 키로 닫을 때만 적용, 버튼으로 닫았을 때는 무시하지 않음)
            if (_closedByFKey)
            {
                float timeSinceClose = Time.unscaledTime - _closeTime;
                if (timeSinceClose < F_KEY_IGNORE_AFTER_CLOSE_DURATION)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: UI 닫힌 직후 F 키 입력 무시 (닫힌 지 {timeSinceClose:F3}초 경과, {F_KEY_IGNORE_AFTER_CLOSE_DURATION}초까지 무시)");
#endif
                    return;
                }
            }
            
            try
            {
                _isOpen = true;
                
                // UI 열린 시간 기록 (F 키 입력 무시를 위해)
                _openTime = Time.unscaledTime;
                
                // F 키 중복 처리 방지 플래그 초기화
                _fKeyProcessedThisFrame = false;
                
                // 이전 Time.timeScale 저장
                _previousTimeScale = Time.timeScale;
                _wasCursorLocked = Cursor.lockState == CursorLockMode.Locked;
                
                // GameObject 활성화 (Update()가 호출되도록)
                gameObject.SetActive(true);
                
                // 게임 일시정지
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                
                // UI 루트 생성 (루트가 파괴되었으면 재생성, 활성 씬은 건드리지 않는다)
                if (!_uiRootCreated || _canvasRoot == null)
                {
                    CreateUIRoot();
                }

                // Canvas가 null이면 재생성
                if (_canvas == null)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: Canvas가 null입니다. UI 루트를 재생성합니다.");
#endif
                    _uiRootCreated = false;
                    CreateUIRoot();
                }
                
                // UI 생성
                if (_mainPanel == null)
                {
                    CreateUI();
                }
                
                // Canvas와 UI가 제대로 생성되었는지 확인
                if (_canvas == null || _mainPanel == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogError("[GunMaster] ExperienceInheritanceWindow: UI 생성 실패 - Canvas나 MainPanel이 null입니다.");
#endif
                    Close();
                    return;
                }
                
                // UI 활성화
                if (_backgroundPanel != null)
                {
                    _backgroundPanel.SetActive(true);
                }
                if (_mainPanel != null)
                {
                    _mainPanel.SetActive(true);
                }
                
                // 무기 목록 새로고침
                RefreshWeaponList();
                
                // 선택 초기화
                _selectedSourceWeapon = null;
                _selectedTargetWeapon = null;
                _transferCompleted = false; // 전승 완료 상태 초기화
                UpdatePreview();

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: UI 열림");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow 열기 오류: {ex.Message}\n{ex.StackTrace}");
#endif
                Close();
            }
        }
        
        /// <summary>
        /// UI 닫기
        /// </summary>
        /// <param name="closedByFKey">F 키로 닫았는지 여부 (기본값: false)</param>
        public void Close(bool closedByFKey = false)
        {
            if (!_isOpen)
                return;
            
            try
            {
                _isOpen = false;
                
                // 선택 초기화 (전승 무기 선택 및 전승 대상 무기 선택 초기화)
                _selectedSourceWeapon = null;
                _selectedTargetWeapon = null;
                _selectionMode = SelectionMode.Source; // 소스 선택 모드로 초기화
                _transferCompleted = false; // 전승 완료 상태 초기화
                
                // 미리보기 텍스트 초기화
                if (_previewPanel != null)
                {
                    // PreviewText는 _previewPanel의 직접 자식
                    Transform previewTextTransform = _previewPanel.transform.Find("PreviewText");
                    if (previewTextTransform != null)
                    {
                        TextMeshProUGUI previewText = previewTextTransform.GetComponent<TextMeshProUGUI>();
                        if (previewText != null)
                        {
                            previewText.text = "";
                            previewText.color = TEXT_COLOR; // 흰색으로 복원
                        }
                    }
                }
                
                // UI 비활성화
                if (_mainPanel != null)
                {
                    _mainPanel.SetActive(false);
                }
                
                // 백그라운드 패널 비활성화
                if (_backgroundPanel != null)
                {
                    _backgroundPanel.SetActive(false);
                }
                
                // 게임 재개
                Time.timeScale = _previousTimeScale;
                if (_wasCursorLocked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                
                // GameObject 비활성화 (Update()가 호출되지 않도록)
                gameObject.SetActive(false);
                
                // F 키로 닫았을 때만 닫힌 시간 기록 (F 키 입력 무시를 위해)
                _closedByFKey = closedByFKey;
                if (closedByFKey)
                {
                    _closeTime = Time.unscaledTime;
                }
                else
                {
                    // 버튼으로 닫았을 때는 무시 시간을 초기화하여 바로 다시 열 수 있도록 함
                    _closeTime = 0f;
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: UI 닫힘 (F키로 닫음: {closedByFKey})");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow 닫기 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// UI 루트(Canvas) 생성
        ///
        /// [주의] 예전에는 SceneManager.CreateScene() + SetActiveScene() 으로 UI 전용 씬을 만들었으나,
        /// 이 게임은 멀티씬(MultiSceneCore) 구조라 "활성 씬"에 게임 로직이 물려 있다.
        /// 창을 띄우려고 활성 씬을 바꾸면 적 활성화(SetActiveByPlayerDistance) 등이 깨지므로,
        /// 활성 씬은 절대 건드리지 않고 DontDestroyOnLoad Canvas만 사용한다.
        /// </summary>
        private void CreateUIRoot()
        {
            try
            {
                // 이전에 만든 루트가 파괴된 상태면 초기화
                if (_uiRootCreated && _canvasRoot == null)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: 기존 UI 루트가 파괴되었습니다. 초기화합니다.");
#endif
                    _uiRootCreated = false;
                    _canvas = null;
                    _mainPanel = null;
                    _backgroundPanel = null;
                }

                // Canvas 생성 (씬을 만들지 않고 DontDestroyOnLoad로 유지)
                GameObject canvasObj = new GameObject("ExperienceInheritanceCanvas");
                DontDestroyOnLoad(canvasObj);
                _canvasRoot = canvasObj;
                _uiRootCreated = true;

                _canvas = canvasObj.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 5000;
                _canvas.overrideSorting = false;

                // CanvasScaler 추가
                CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;

                // GraphicRaycaster 추가
                GraphicRaycaster raycaster = canvasObj.AddComponent<GraphicRaycaster>();

                // EventSystem 생성 (버튼 클릭을 위해 필요)
                if (EventSystem.current == null)
                {
                    GameObject eventSystemObj = new GameObject("EventSystem");
                    DontDestroyOnLoad(eventSystemObj);
                    _eventSystemRoot = eventSystemObj;
                    EventSystem eventSystem = eventSystemObj.AddComponent<EventSystem>();
                    eventSystemObj.AddComponent<StandaloneInputModule>();
                }
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: UI 루트 Canvas 생성 완료");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: UI 루트 생성 오류: {ex.Message}
{ex.StackTrace}");
#endif
            }
        }

        /// <summary>
        /// UI 루트(Canvas) 파괴
        /// </summary>
        private void DestroyUIRoot()
        {
            try
            {
                if (_eventSystemRoot != null)
                {
                    Destroy(_eventSystemRoot);
                    _eventSystemRoot = null;
                }

                if (_canvasRoot != null)
                {
                    Destroy(_canvasRoot);
                    _canvasRoot = null;
                }
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: UI 루트 정리 완료");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ExperienceInheritanceWindow: UI 루트 정리 오류: {ex.Message}");
#endif
            }
            finally
            {
                _uiRootCreated = false;
                _canvas = null;
            }
        }

        /// <summary>
        /// UI 생성
        /// </summary>
        private void CreateUI()
        {
            if (_canvas == null)
                return;
            
            try
            {
                // 배경 패널 생성
                _backgroundPanel = new GameObject("BackgroundPanel");
                _backgroundPanel.transform.SetParent(_canvas.transform, false);
                RectTransform bgRect = _backgroundPanel.AddComponent<RectTransform>();
                bgRect.anchorMin = Vector2.zero;
                bgRect.anchorMax = Vector2.one;
                bgRect.sizeDelta = Vector2.zero;
                
                Image bgImage = _backgroundPanel.AddComponent<Image>();
                bgImage.color = new Color(0f, 0f, 0f, 0.7f); // 반투명 검은색 배경
                bgImage.raycastTarget = true; // 클릭 차단
                
                // 메인 패널 생성
                _mainPanel = new GameObject("MainPanel");
                _mainPanel.transform.SetParent(_canvas.transform, false);
                RectTransform mainRect = _mainPanel.AddComponent<RectTransform>();
                mainRect.anchorMin = new Vector2(0.1f, 0.1f);
                mainRect.anchorMax = new Vector2(0.9f, 0.9f);
                mainRect.sizeDelta = Vector2.zero;
                
                Image mainImage = _mainPanel.AddComponent<Image>();
                mainImage.color = BACKGROUND_COLOR;
                mainImage.sprite = CreateRoundedSprite(100, 100, 20); // 둥근 모서리 스프라이트
                mainImage.type = Image.Type.Sliced;
                
                // 제목 생성
                CreateTitle();
                
                // 좌측 무기 목록 생성
                CreateWeaponList();
                
                // 우측 이전 패널 생성
                CreateTransferPanel();
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ExperienceInheritanceWindow: UI 생성 완료");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: UI 생성 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 제목 생성
        /// </summary>
        private void CreateTitle()
        {
            if (_mainPanel == null)
                return;
            
            // 제목 패널
            GameObject titlePanel = new GameObject("TitlePanel");
            titlePanel.transform.SetParent(_mainPanel.transform, false);
            RectTransform titleRect = titlePanel.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0.9f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.sizeDelta = Vector2.zero;
            
            // 제목 텍스트
            GameObject titleTextObj = new GameObject("TitleText");
            titleTextObj.transform.SetParent(titlePanel.transform, false);
            RectTransform titleTextRect = titleTextObj.AddComponent<RectTransform>();
            titleTextRect.anchorMin = Vector2.zero;
            titleTextRect.anchorMax = Vector2.one;
            titleTextRect.sizeDelta = Vector2.zero;
            titleTextRect.offsetMin = new Vector2(20f, 0f);
            titleTextRect.offsetMax = new Vector2(-20f, 0f);
            
            TextMeshProUGUI titleText = titleTextObj.AddComponent<TextMeshProUGUI>();
            titleText.text = L.UI.ExperienceInheritanceTitle;
            titleText.fontSize = GetScaledFontSize(36);
            titleText.color = TEXT_COLOR;
            titleText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(titleText);
            
            // 닫기 버튼 (메인 패널 내부 우측 상단에 위치)
            GameObject closeButtonObj = new GameObject("CloseButton");
            closeButtonObj.transform.SetParent(_mainPanel.transform, false);
            RectTransform closeButtonRect = closeButtonObj.AddComponent<RectTransform>();
            closeButtonRect.anchorMin = new Vector2(0.95f, 0.95f);
            closeButtonRect.anchorMax = new Vector2(1f, 1f);
            closeButtonRect.sizeDelta = Vector2.zero;
            closeButtonRect.offsetMin = new Vector2(-70f, -50f);
            closeButtonRect.offsetMax = new Vector2(-10f, -10f);
            
            Image closeButtonImage = closeButtonObj.AddComponent<Image>();
            closeButtonImage.color = CLOSE_BUTTON_COLOR;
            closeButtonImage.sprite = CreateRoundedSprite(100, 100, 10);
            closeButtonImage.type = Image.Type.Sliced; // 둥근 모서리를 위한 타입
            
            Button closeButton = closeButtonObj.AddComponent<Button>();
            closeButton.onClick.AddListener(() => Close(closedByFKey: false));
            
            GameObject closeButtonTextObj = new GameObject("Text");
            closeButtonTextObj.transform.SetParent(closeButtonObj.transform, false);
            RectTransform closeButtonTextRect = closeButtonTextObj.AddComponent<RectTransform>();
            closeButtonTextRect.anchorMin = Vector2.zero;
            closeButtonTextRect.anchorMax = Vector2.one;
            closeButtonTextRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI closeButtonText = closeButtonTextObj.AddComponent<TextMeshProUGUI>();
            closeButtonText.text = L.UI.ExperienceInheritanceCloseButton;
            closeButtonText.fontSize = GetScaledFontSize(20);
            closeButtonText.color = Color.white;
            closeButtonText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(closeButtonText);
            
            // 상속시키기 버튼 (메인 패널 하단에 배치)
            CreateTransferButton(_mainPanel);
            
            // 선택 초기화 버튼 (메인 패널 하단에 배치)
            CreateResetButton(_mainPanel);
        }
        
        /// <summary>
        /// 좌측 무기 목록 생성
        /// </summary>
        private void CreateWeaponList()
        {
            if (_mainPanel == null)
                return;
            
            // 좌측 패널 (그리드 4열 650px + 스크롤바 20px이 들어가도록 52% 사용)
            GameObject leftPanel = new GameObject("LeftPanel");
            leftPanel.transform.SetParent(_mainPanel.transform, false);
            RectTransform leftRect = leftPanel.AddComponent<RectTransform>();
            leftRect.anchorMin = new Vector2(0f, 0.1f);
            leftRect.anchorMax = new Vector2(0.52f, 0.9f);
            leftRect.sizeDelta = Vector2.zero;
            leftRect.offsetMin = new Vector2(10f, 10f);
            leftRect.offsetMax = new Vector2(-5f, -10f);
            
            Image leftImage = leftPanel.AddComponent<Image>();
            leftImage.color = new Color(0.15f, 0.2f, 0.25f, 0.9f); // 더 밝고 불투명하게
            leftImage.sprite = CreateRoundedSprite(100, 100, 15);
            leftImage.type = Image.Type.Sliced;
            
            // 안내 텍스트
            GameObject infoTextObj = new GameObject("InfoText");
            infoTextObj.transform.SetParent(leftPanel.transform, false);
            RectTransform infoTextRect = infoTextObj.AddComponent<RectTransform>();
            infoTextRect.anchorMin = new Vector2(0f, 0.9f);
            infoTextRect.anchorMax = new Vector2(1f, 1f);
            infoTextRect.sizeDelta = Vector2.zero;
            infoTextRect.offsetMin = new Vector2(10f, 0f);
            infoTextRect.offsetMax = new Vector2(-10f, -5f);
            
            TextMeshProUGUI infoText = infoTextObj.AddComponent<TextMeshProUGUI>();
            infoText.text = L.UI.ExperienceInheritanceSourceInfo30;
            infoText.fontSize = GetScaledFontSize(18);
            infoText.color = TEXT_COLOR;
            infoText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(infoText);
            
            // 정렬 및 필터 버튼 영역 (한 줄에 4개 버튼)
            GameObject buttonPanelObj = new GameObject("ButtonPanel");
            buttonPanelObj.transform.SetParent(leftPanel.transform, false);
            RectTransform buttonPanelRect = buttonPanelObj.AddComponent<RectTransform>();
            buttonPanelRect.anchorMin = new Vector2(0f, 0.85f);
            buttonPanelRect.anchorMax = new Vector2(1f, 0.9f);
            buttonPanelRect.sizeDelta = Vector2.zero;
            buttonPanelRect.offsetMin = new Vector2(10f, 0f);
            buttonPanelRect.offsetMax = new Vector2(-10f, 0f);
            
            // 레벨 높은순 버튼 (1/4)
            GameObject sortHighObj = new GameObject("SortHighButton");
            sortHighObj.transform.SetParent(buttonPanelObj.transform, false);
            RectTransform sortHighRect = sortHighObj.AddComponent<RectTransform>();
            sortHighRect.anchorMin = new Vector2(0f, 0f);
            sortHighRect.anchorMax = new Vector2(0.25f, 1f);
            sortHighRect.sizeDelta = Vector2.zero;
            sortHighRect.offsetMax = new Vector2(-3f, 0f);
            
            Image sortHighImage = sortHighObj.AddComponent<Image>();
            sortHighImage.color = TRANSFER_BUTTON_COLOR;
            sortHighImage.sprite = CreateRoundedSprite(100, 100, 5);
            sortHighImage.type = Image.Type.Sliced;
            
            Button sortHighButton = sortHighObj.AddComponent<Button>();
            sortHighButton.onClick.AddListener(() => OnSortButtonClicked(SortMode.LevelHigh));
            
            GameObject sortHighTextObj = new GameObject("Text");
            sortHighTextObj.transform.SetParent(sortHighObj.transform, false);
            RectTransform sortHighTextRect = sortHighTextObj.AddComponent<RectTransform>();
            sortHighTextRect.anchorMin = Vector2.zero;
            sortHighTextRect.anchorMax = Vector2.one;
            sortHighTextRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI sortHighText = sortHighTextObj.AddComponent<TextMeshProUGUI>();
            sortHighText.text = L.UI.ExperienceInheritanceSortHigh;
            sortHighText.fontSize = GetScaledFontSize(12);
            sortHighText.color = Color.white;
            sortHighText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(sortHighText);
            
            // 레벨 낮은순 버튼 (2/4)
            GameObject sortLowObj = new GameObject("SortLowButton");
            sortLowObj.transform.SetParent(buttonPanelObj.transform, false);
            RectTransform sortLowRect = sortLowObj.AddComponent<RectTransform>();
            sortLowRect.anchorMin = new Vector2(0.25f, 0f);
            sortLowRect.anchorMax = new Vector2(0.5f, 1f);
            sortLowRect.sizeDelta = Vector2.zero;
            sortLowRect.offsetMin = new Vector2(3f, 0f);
            sortLowRect.offsetMax = new Vector2(-3f, 0f);
            
            Image sortLowImage = sortLowObj.AddComponent<Image>();
            sortLowImage.color = TRANSFER_BUTTON_COLOR;
            sortLowImage.sprite = CreateRoundedSprite(100, 100, 5);
            sortLowImage.type = Image.Type.Sliced;
            
            Button sortLowButton = sortLowObj.AddComponent<Button>();
            sortLowButton.onClick.AddListener(() => OnSortButtonClicked(SortMode.LevelLow));
            
            GameObject sortLowTextObj = new GameObject("Text");
            sortLowTextObj.transform.SetParent(sortLowObj.transform, false);
            RectTransform sortLowTextRect = sortLowTextObj.AddComponent<RectTransform>();
            sortLowTextRect.anchorMin = Vector2.zero;
            sortLowTextRect.anchorMax = Vector2.one;
            sortLowTextRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI sortLowText = sortLowTextObj.AddComponent<TextMeshProUGUI>();
            sortLowText.text = L.UI.ExperienceInheritanceSortLow;
            sortLowText.fontSize = GetScaledFontSize(12);
            sortLowText.color = Color.white;
            sortLowText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(sortLowText);
            
            // 인벤토리만 버튼 (3/4)
            GameObject filterInventoryObj = new GameObject("FilterInventoryButton");
            filterInventoryObj.transform.SetParent(buttonPanelObj.transform, false);
            RectTransform filterInventoryRect = filterInventoryObj.AddComponent<RectTransform>();
            filterInventoryRect.anchorMin = new Vector2(0.5f, 0f);
            filterInventoryRect.anchorMax = new Vector2(0.75f, 1f);
            filterInventoryRect.sizeDelta = Vector2.zero;
            filterInventoryRect.offsetMin = new Vector2(3f, 0f);
            filterInventoryRect.offsetMax = new Vector2(-3f, 0f);
            
            Image filterInventoryImage = filterInventoryObj.AddComponent<Image>();
            _filterInventoryImage = filterInventoryImage;
            filterInventoryImage.color = (_filterMode == FilterMode.InventoryOnly) ? SLOT_HIGHLIGHT_COLOR : TRANSFER_BUTTON_COLOR;
            filterInventoryImage.sprite = CreateRoundedSprite(100, 100, 5);
            filterInventoryImage.type = Image.Type.Sliced;
            
            Button filterInventoryButton = filterInventoryObj.AddComponent<Button>();
            filterInventoryButton.onClick.AddListener(() => OnFilterButtonClicked(FilterMode.InventoryOnly));
            
            GameObject filterInventoryTextObj = new GameObject("Text");
            filterInventoryTextObj.transform.SetParent(filterInventoryObj.transform, false);
            RectTransform filterInventoryTextRect = filterInventoryTextObj.AddComponent<RectTransform>();
            filterInventoryTextRect.anchorMin = Vector2.zero;
            filterInventoryTextRect.anchorMax = Vector2.one;
            filterInventoryTextRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI filterInventoryText = filterInventoryTextObj.AddComponent<TextMeshProUGUI>();
            filterInventoryText.text = L.UI.ExperienceInheritanceFilterInventoryOnly;
            filterInventoryText.fontSize = GetScaledFontSize(12);
            filterInventoryText.color = Color.white;
            filterInventoryText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(filterInventoryText);
            
            // 전체 버튼 (4/4)
            GameObject filterAllObj = new GameObject("FilterAllButton");
            filterAllObj.transform.SetParent(buttonPanelObj.transform, false);
            RectTransform filterAllRect = filterAllObj.AddComponent<RectTransform>();
            filterAllRect.anchorMin = new Vector2(0.75f, 0f);
            filterAllRect.anchorMax = new Vector2(1f, 1f);
            filterAllRect.sizeDelta = Vector2.zero;
            filterAllRect.offsetMin = new Vector2(3f, 0f);
            
            Image filterAllImage = filterAllObj.AddComponent<Image>();
            _filterAllImage = filterAllImage;
            filterAllImage.color = (_filterMode == FilterMode.All) ? SLOT_HIGHLIGHT_COLOR : TRANSFER_BUTTON_COLOR;
            filterAllImage.sprite = CreateRoundedSprite(100, 100, 5);
            filterAllImage.type = Image.Type.Sliced;
            
            Button filterAllButton = filterAllObj.AddComponent<Button>();
            filterAllButton.onClick.AddListener(() => OnFilterButtonClicked(FilterMode.All));
            
            GameObject filterAllTextObj = new GameObject("Text");
            filterAllTextObj.transform.SetParent(filterAllObj.transform, false);
            RectTransform filterAllTextRect = filterAllTextObj.AddComponent<RectTransform>();
            filterAllTextRect.anchorMin = Vector2.zero;
            filterAllTextRect.anchorMax = Vector2.one;
            filterAllTextRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI filterAllText = filterAllTextObj.AddComponent<TextMeshProUGUI>();
            filterAllText.text = L.UI.ExperienceInheritanceFilterAll;
            filterAllText.fontSize = GetScaledFontSize(12);
            filterAllText.color = Color.white;
            filterAllText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(filterAllText);
            
            // 스크롤 뷰
            GameObject scrollViewObj = new GameObject("ScrollView");
            scrollViewObj.transform.SetParent(leftPanel.transform, false);
            RectTransform scrollViewRect = scrollViewObj.AddComponent<RectTransform>();
            scrollViewRect.anchorMin = new Vector2(0f, 0f);
            scrollViewRect.anchorMax = new Vector2(1f, 0.8f);
            scrollViewRect.sizeDelta = Vector2.zero;
            scrollViewRect.offsetMin = new Vector2(10f, 10f);
            scrollViewRect.offsetMax = new Vector2(-10f, -10f);
            
            Image scrollViewImage = scrollViewObj.AddComponent<Image>();
            scrollViewImage.color = new Color(0.1f, 0.15f, 0.2f, 0.8f); // 더 밝고 불투명하게
            
            _weaponScrollRect = scrollViewObj.AddComponent<ScrollRect>();
            _weaponScrollRect.horizontal = false;
            _weaponScrollRect.vertical = true;
            
            // Viewport
            GameObject viewportObj = new GameObject("Viewport");
            viewportObj.transform.SetParent(scrollViewObj.transform, false);
            RectTransform viewportRect = viewportObj.AddComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.sizeDelta = Vector2.zero;
            
            Image viewportImage = viewportObj.AddComponent<Image>();
            viewportImage.color = VIEWPORT_BACKGROUND_COLOR; // 배경색 추가
            Mask mask = viewportObj.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            
            _weaponScrollRect.viewport = viewportRect;
            
            // 뷰포트 오른쪽에 스크롤바 공간(20px) 확보 — 그리드가 스크롤바에 가려지지 않도록
            viewportRect.offsetMax = new Vector2(-20f, viewportRect.offsetMax.y);
            
            // 스크롤 뷰 영역 조정 (정렬 버튼 공간 확보)
            scrollViewRect.anchorMax = new Vector2(1f, 0.85f);
            
            // Content
            GameObject contentObj = new GameObject("Content");
            contentObj.transform.SetParent(viewportObj.transform, false);
            RectTransform contentRect = contentObj.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = new Vector2(0f, 0f); // 초기 크기 설정
            
            // Content 배경 추가
            Image contentImage = contentObj.AddComponent<Image>();
            contentImage.color = CONTENT_BACKGROUND_COLOR;
            
            _weaponGrid = contentObj.AddComponent<GridLayoutGroup>();
            // 셀/스페이싱은 기준 해상도(1920x1080) 값 사용. CanvasScaler가 전체를 스케일하므로
            // GetScaledSize를 쓰면 이중 스케일되어 4K에서 그리드가 뷰포트 밖으로 넘침.
            _weaponGrid.cellSize = new Vector2(150f, 120f);
            _weaponGrid.spacing = new Vector2(10f, 10f);
            _weaponGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _weaponGrid.constraintCount = 4; // 한 줄에 4개씩 표시
            _weaponGrid.padding = new RectOffset(10, 10, 10, 10);
            
            ContentSizeFitter contentFitter = contentObj.AddComponent<ContentSizeFitter>();
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            
            _weaponScrollRect.content = contentRect;
            
            // 스크롤바
            GameObject scrollbarObj = new GameObject("Scrollbar");
            scrollbarObj.transform.SetParent(scrollViewObj.transform, false);
            RectTransform scrollbarRect = scrollbarObj.AddComponent<RectTransform>();
            scrollbarRect.anchorMin = new Vector2(1f, 0f);
            scrollbarRect.anchorMax = new Vector2(1f, 1f);
            scrollbarRect.sizeDelta = new Vector2(20f, 0f);
            scrollbarRect.anchoredPosition = Vector2.zero;
            
            Scrollbar scrollbar = scrollbarObj.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            
            Image scrollbarBg = scrollbarObj.AddComponent<Image>();
            scrollbarBg.color = new Color(0.2f, 0.2f, 0.2f, 0.5f);
            
            GameObject scrollbarHandleObj = new GameObject("Handle");
            scrollbarHandleObj.transform.SetParent(scrollbarObj.transform, false);
            RectTransform scrollbarHandleRect = scrollbarHandleObj.AddComponent<RectTransform>();
            scrollbarHandleRect.anchorMin = Vector2.zero;
            scrollbarHandleRect.anchorMax = Vector2.one;
            scrollbarHandleRect.sizeDelta = Vector2.zero;
            
            Image scrollbarHandle = scrollbarHandleObj.AddComponent<Image>();
            scrollbarHandle.color = new Color(0.5f, 0.5f, 0.5f, 1f);
            
            scrollbar.targetGraphic = scrollbarHandle;
            scrollbar.handleRect = scrollbarHandleRect;
            
            _weaponScrollRect.verticalScrollbar = scrollbar;
        }
        
        /// <summary>
        /// 우측 이전 패널 생성
        /// </summary>
        private void CreateTransferPanel()
        {
            if (_mainPanel == null)
                return;
            
            // 우측 패널 (좌측 패널 52%와 맞춤)
            GameObject rightPanel = new GameObject("RightPanel");
            rightPanel.transform.SetParent(_mainPanel.transform, false);
            RectTransform rightRect = rightPanel.AddComponent<RectTransform>();
            rightRect.anchorMin = new Vector2(0.52f, 0.1f);
            rightRect.anchorMax = new Vector2(1f, 0.85f); // 버튼 공간을 위해 하단 여백 확보
            rightRect.sizeDelta = Vector2.zero;
            rightRect.offsetMin = new Vector2(5f, 10f);
            rightRect.offsetMax = new Vector2(-10f, -10f);
            
            Image rightImage = rightPanel.AddComponent<Image>();
            rightImage.color = new Color(0.15f, 0.2f, 0.25f, 0.9f); // 더 밝고 불투명하게
            rightImage.sprite = CreateRoundedSprite(100, 100, 15);
            rightImage.type = Image.Type.Sliced;
            
            // 소스 슬롯
            CreateSourceSlot(rightPanel);
            
            // 대상 슬롯
            CreateTargetSlot(rightPanel);
            
            // 미리보기 패널
            CreatePreviewPanel(rightPanel);
        }
        
        /// <summary>
        /// 소스 슬롯 생성
        /// </summary>
        private void CreateSourceSlot(GameObject parent)
        {
            // 소스 슬롯 패널
            _sourceSlotPanel = new GameObject("SourceSlotPanel");
            _sourceSlotPanel.transform.SetParent(parent.transform, false);
            RectTransform sourceRect = _sourceSlotPanel.AddComponent<RectTransform>();
            sourceRect.anchorMin = new Vector2(0f, 0.7f);
            sourceRect.anchorMax = new Vector2(1f, 0.9f);
            sourceRect.sizeDelta = Vector2.zero;
            sourceRect.offsetMin = new Vector2(20f, 10f);
            sourceRect.offsetMax = new Vector2(-20f, -10f);
            
            Image sourceImage = _sourceSlotPanel.AddComponent<Image>();
            sourceImage.color = SLOT_NORMAL_COLOR;
            
            // 라벨
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(_sourceSlotPanel.transform, false);
            RectTransform labelRect = labelObj.AddComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0.8f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI labelText = labelObj.AddComponent<TextMeshProUGUI>();
            labelText.text = L.UI.ExperienceInheritanceSourceLabel;
            labelText.fontSize = GetScaledFontSize(20);
            labelText.color = TEXT_COLOR;
            labelText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(labelText);
            
            // 슬롯 내용 (런타임에 업데이트)
            GameObject slotContentObj = new GameObject("SlotContent");
            slotContentObj.transform.SetParent(_sourceSlotPanel.transform, false);
            RectTransform slotContentRect = slotContentObj.AddComponent<RectTransform>();
            slotContentRect.anchorMin = new Vector2(0f, 0f);
            slotContentRect.anchorMax = new Vector2(1f, 0.8f);
            slotContentRect.sizeDelta = Vector2.zero;
            
            // 아이콘 (왼쪽)
            _sourceSlotIconObj = new GameObject("Icon");
            _sourceSlotIconObj.transform.SetParent(slotContentObj.transform, false);
            RectTransform iconRect = _sourceSlotIconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0f);
            iconRect.anchorMax = new Vector2(0.25f, 1f);
            iconRect.sizeDelta = Vector2.zero;
            iconRect.offsetMin = new Vector2(10f, 5f);
            iconRect.offsetMax = new Vector2(-5f, -5f);
            
            Image iconImage = _sourceSlotIconObj.AddComponent<Image>();
            iconImage.color = Color.white;
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            _sourceSlotIconObj.SetActive(false);
            
            // 버튼 제거 - 정보 표시용으로만 사용
        }
        
        /// <summary>
        /// 대상 슬롯 생성
        /// </summary>
        private void CreateTargetSlot(GameObject parent)
        {
            // 대상 슬롯 패널
            _targetSlotPanel = new GameObject("TargetSlotPanel");
            _targetSlotPanel.transform.SetParent(parent.transform, false);
            RectTransform targetRect = _targetSlotPanel.AddComponent<RectTransform>();
            targetRect.anchorMin = new Vector2(0f, 0.5f);
            targetRect.anchorMax = new Vector2(1f, 0.7f);
            targetRect.sizeDelta = Vector2.zero;
            targetRect.offsetMin = new Vector2(20f, 10f);
            targetRect.offsetMax = new Vector2(-20f, -10f);
            
            Image targetImage = _targetSlotPanel.AddComponent<Image>();
            targetImage.color = SLOT_NORMAL_COLOR;
            
            // 라벨
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(_targetSlotPanel.transform, false);
            RectTransform labelRect = labelObj.AddComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0.8f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI labelText = labelObj.AddComponent<TextMeshProUGUI>();
            labelText.text = L.UI.ExperienceInheritanceTargetLabel;
            labelText.fontSize = GetScaledFontSize(20);
            labelText.color = TEXT_COLOR;
            labelText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(labelText);
            
            // 슬롯 내용 (런타임에 업데이트)
            GameObject slotContentObj = new GameObject("SlotContent");
            slotContentObj.transform.SetParent(_targetSlotPanel.transform, false);
            RectTransform slotContentRect = slotContentObj.AddComponent<RectTransform>();
            slotContentRect.anchorMin = new Vector2(0f, 0f);
            slotContentRect.anchorMax = new Vector2(1f, 0.8f);
            slotContentRect.sizeDelta = Vector2.zero;
            
            // 아이콘 (왼쪽)
            _targetSlotIconObj = new GameObject("Icon");
            _targetSlotIconObj.transform.SetParent(slotContentObj.transform, false);
            RectTransform iconRect = _targetSlotIconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0f);
            iconRect.anchorMax = new Vector2(0.25f, 1f);
            iconRect.sizeDelta = Vector2.zero;
            iconRect.offsetMin = new Vector2(10f, 5f);
            iconRect.offsetMax = new Vector2(-5f, -5f);
            
            Image iconImage = _targetSlotIconObj.AddComponent<Image>();
            iconImage.color = Color.white;
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            _targetSlotIconObj.SetActive(false);
            
            // 버튼 제거 - 정보 표시용으로만 사용
        }
        
        /// <summary>
        /// 미리보기 패널 생성
        /// </summary>
        private void CreatePreviewPanel(GameObject parent)
        {
            // 미리보기 패널
            _previewPanel = new GameObject("PreviewPanel");
            _previewPanel.transform.SetParent(parent.transform, false);
            RectTransform previewRect = _previewPanel.AddComponent<RectTransform>();
            previewRect.anchorMin = new Vector2(0f, 0.22f); // 미리보기 패널을 위로 이동
            previewRect.anchorMax = new Vector2(1f, 0.48f); // 미리보기 패널을 위로 이동
            previewRect.sizeDelta = Vector2.zero;
            previewRect.offsetMin = new Vector2(20f, 10f);
            previewRect.offsetMax = new Vector2(-20f, -10f);
            
            Image previewImage = _previewPanel.AddComponent<Image>();
            previewImage.color = new Color(0.15f, 0.2f, 0.25f, 0.8f);
            
            // 미리보기 텍스트 (런타임에 업데이트) - 스크롤 뷰 없이 직접 표시
            GameObject previewTextObj = new GameObject("PreviewText");
            previewTextObj.transform.SetParent(_previewPanel.transform, false);
            RectTransform previewTextRect = previewTextObj.AddComponent<RectTransform>();
            previewTextRect.anchorMin = Vector2.zero;
            previewTextRect.anchorMax = Vector2.one;
            previewTextRect.sizeDelta = Vector2.zero;
            previewTextRect.offsetMin = new Vector2(15f, 15f);
            previewTextRect.offsetMax = new Vector2(-15f, -15f);
            
            TextMeshProUGUI previewText = previewTextObj.AddComponent<TextMeshProUGUI>();
            previewText.text = "";
            previewText.fontSize = GetScaledFontSize(16);
            previewText.color = TEXT_COLOR;
            previewText.alignment = TextAlignmentOptions.TopLeft;
            previewText.enableWordWrapping = true;
            previewText.raycastTarget = false;
            ApplyFontToText(previewText);
        }
        
        /// <summary>
        /// 상속시키기 버튼 생성
        /// </summary>
        private void CreateTransferButton(GameObject parent)
        {
            // 버튼 (메인 패널 하단에 배치)
            GameObject buttonObj = new GameObject("TransferButton");
            buttonObj.transform.SetParent(parent.transform, false);
            RectTransform buttonRect = buttonObj.AddComponent<RectTransform>();
            // 메인 패널 기준으로 하단 오른쪽에 배치 (더 오른쪽으로 이동)
            buttonRect.anchorMin = new Vector2(0.6f, 0.02f);
            buttonRect.anchorMax = new Vector2(0.75f, 0.08f);
            buttonRect.sizeDelta = Vector2.zero;
            
            Image buttonImage = buttonObj.AddComponent<Image>();
            buttonImage.color = TRANSFER_BUTTON_COLOR;
            buttonImage.sprite = CreateRoundedSprite(100, 100, 15);
            buttonImage.type = Image.Type.Sliced; // 둥근 모서리를 위한 타입
            
            _transferButton = buttonObj.AddComponent<Button>();
            _transferButton.onClick.AddListener(() => OnTransferButtonClicked());
            
            // 버튼 텍스트
            GameObject buttonTextObj = new GameObject("Text");
            buttonTextObj.transform.SetParent(buttonObj.transform, false);
            RectTransform buttonTextRect = buttonTextObj.AddComponent<RectTransform>();
            buttonTextRect.anchorMin = Vector2.zero;
            buttonTextRect.anchorMax = Vector2.one;
            buttonTextRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI buttonText = buttonTextObj.AddComponent<TextMeshProUGUI>();
            buttonText.text = L.UI.ExperienceInheritanceTransfer;
            buttonText.fontSize = GetScaledFontSize(24);
            buttonText.color = Color.white;
            buttonText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(buttonText);
            
            UpdateTransferButtonState(false);
        }
        
        /// <summary>
        /// 선택 초기화 버튼 생성
        /// </summary>
        private void CreateResetButton(GameObject parent)
        {
            // 버튼 (메인 패널 하단에 배치)
            GameObject buttonObj = new GameObject("ResetButton");
            buttonObj.transform.SetParent(parent.transform, false);
            RectTransform buttonRect = buttonObj.AddComponent<RectTransform>();
            // 메인 패널 기준으로 하단 오른쪽에 배치 (전송 버튼 옆, 간격 추가)
            buttonRect.anchorMin = new Vector2(0.8f, 0.02f); // 간격을 두고 더 오른쪽으로 이동
            buttonRect.anchorMax = new Vector2(0.95f, 0.08f); // 간격을 두고 더 오른쪽으로 이동
            buttonRect.sizeDelta = Vector2.zero;
            
            Image buttonImage = buttonObj.AddComponent<Image>();
            buttonImage.color = RESET_BUTTON_COLOR;
            buttonImage.sprite = CreateRoundedSprite(100, 100, 15);
            buttonImage.type = Image.Type.Sliced; // 둥근 모서리를 위한 타입
            
            _resetButton = buttonObj.AddComponent<Button>();
            _resetButton.onClick.AddListener(() => OnResetButtonClicked());
            
            // 버튼 텍스트
            GameObject buttonTextObj = new GameObject("Text");
            buttonTextObj.transform.SetParent(buttonObj.transform, false);
            RectTransform buttonTextRect = buttonTextObj.AddComponent<RectTransform>();
            buttonTextRect.anchorMin = Vector2.zero;
            buttonTextRect.anchorMax = Vector2.one;
            buttonTextRect.sizeDelta = Vector2.zero;
            
            TextMeshProUGUI buttonText = buttonTextObj.AddComponent<TextMeshProUGUI>();
            buttonText.text = L.UI.ExperienceInheritanceReset;
            buttonText.fontSize = GetScaledFontSize(20);
            buttonText.color = Color.white;
            buttonText.alignment = TextAlignmentOptions.Center;
            ApplyFontToText(buttonText);
        }
        
        /// <summary>
        /// Jua-Regular 폰트 로드
        /// </summary>
        private void LoadJuaFont()
        {
            try
            {
                if (_juaFont != null)
                    return;
                
                TMPro.TMP_FontAsset[] allFontAssets = Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>();
                
                foreach (var fontAsset in allFontAssets)
                {
                    if (fontAsset == null)
                        continue;
                    
                    if (fontAsset.name.ToLower().Contains(PreferredFontName))
                    {
                        _juaFont = fontAsset;
                        return;
                    }
                }
                
                if (allFontAssets.Length > 0 && allFontAssets[0] != null)
                {
                    _juaFont = allFontAssets[0];
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ExperienceInheritanceWindow: 폰트 로드 실패: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// TextMeshProUGUI에 Jua 폰트 적용
        /// </summary>
        private void ApplyFontToText(TextMeshProUGUI textComponent)
        {
            if (textComponent == null)
                return;
            
            if (_juaFont == null)
            {
                LoadJuaFont();
            }
            
            if (_juaFont != null)
            {
                textComponent.font = _juaFont;
            }
        }
        
        
        /// <summary>
        /// 무기 목록 새로고침
        /// 처음부터 모든 무기를 표시하되, 30레벨 이상만 활성화하고 맨 위에 표시
        /// </summary>
        private void RefreshWeaponList()
        {
            if (_weaponGrid == null)
                return;
            
            // 기존 카드 제거
            foreach (var card in _weaponCardObjects)
            {
                if (card != null)
                {
                    UnityEngine.Object.Destroy(card);
                }
            }
            _weaponCardObjects.Clear();
            _weaponCardToItemMap.Clear();
            
            try
            {
                // 모든 무기 가져오기
                List<Item> allWeapons = GetAllWeapons();
                
                List<Item> sortedWeapons;
                
                if (_selectionMode == SelectionMode.Target)
                {
                    // 대상 선택 모드: 모든 무기를 하나로 통합 정렬
                    sortedWeapons = SortWeapons(allWeapons);
                }
                else
                {
                    // 소스 선택 모드: 30레벨 이상과 미만으로 분리하여 정렬
                    List<Item> highLevelWeapons = new List<Item>();
                    List<Item> lowLevelWeapons = new List<Item>();
                    
                    foreach (var weapon in allWeapons)
                    {
                        var fullData = _dataManager.GetRuntimeProficiencyData(weapon);
                        if (fullData != null && fullData.proficiencyCount >= 30)
                        {
                            highLevelWeapons.Add(weapon);
                        }
                        else
                        {
                            lowLevelWeapons.Add(weapon);
                        }
                    }
                    
                    // 각 그룹 내에서 정렬 적용
                    highLevelWeapons = SortWeapons(highLevelWeapons);
                    lowLevelWeapons = SortWeapons(lowLevelWeapons);
                    
                    // 30레벨 이상을 먼저, 그 다음 나머지
                    sortedWeapons = new List<Item>();
                    sortedWeapons.AddRange(highLevelWeapons);
                    sortedWeapons.AddRange(lowLevelWeapons);
                }
                
                // 무기 카드 생성
                foreach (var weapon in sortedWeapons)
                {
                    CreateWeaponCard(weapon);
                }
                
                // 레이아웃 강제 업데이트
                if (_weaponGrid != null && _weaponGrid.transform.parent != null)
                {
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(_weaponGrid.transform.parent as RectTransform);
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(_weaponGrid.transform as RectTransform);
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: 무기 목록 새로고침 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 소스 무기 목록 가져오기 (30레벨 이상만)
        /// </summary>
        private List<Item> GetSourceWeapons()
        {
            List<Item> sourceWeapons = new List<Item>();
            
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return sourceWeapons;
                
                // 인벤토리에서 무기 수집 (30레벨 이상만)
                if (player.CharacterItem.Inventory != null)
                {
                    var inventoryContent = player.CharacterItem.Inventory.Content;
                    if (inventoryContent != null)
                    {
                        foreach (var item in inventoryContent)
                        {
                            if (item != null && GunHelper.IsEquippableWeapon(item))
                            {
                                var fullData = _dataManager.GetRuntimeProficiencyData(item);
                                // 30레벨 이상만 표시
                                if (fullData != null && fullData.proficiencyCount >= 30)
                                {
                                    sourceWeapons.Add(item);
                                }
                            }
                        }
                    }
                }
                
                // 슬롯에서 무기 수집 (30레벨 이상만)
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && GunHelper.IsEquippableWeapon(slot.Content))
                        {
                            var fullData = _dataManager.GetRuntimeProficiencyData(slot.Content);
                            // 30레벨 이상만 표시
                            if (fullData != null && fullData.proficiencyCount >= 30)
                            {
                                sourceWeapons.Add(slot.Content);
                            }
                        }
                    }
                }
                
                // 창고에서 무기 수집 (30레벨 이상만)
                var allItems = UnityEngine.Object.FindObjectsOfType<Item>(true);
                foreach (var item in allItems)
                {
                    if (item == null || !GunHelper.IsEquippableWeapon(item))
                        continue;
                    
                    // 이미 추가된 아이템인지 확인 (중복 방지)
                    if (sourceWeapons.Contains(item))
                        continue;
                    
                    // 창고에 있는 아이템인지 확인
                    string location = ItemLocationHelper.GetItemLocation(item);
                    if (location != "Unknown" && (location.StartsWith("Storage_") || location.StartsWith("Container_")))
                    {
                        var fullData = _dataManager.GetRuntimeProficiencyData(item);
                        // 30레벨 이상만 표시
                        if (fullData != null && fullData.proficiencyCount >= 30)
                        {
                            sourceWeapons.Add(item);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: 소스 무기 목록 가져오기 오류: {ex.Message}");
#endif
            }
            
            return sourceWeapons;
        }
        
        /// <summary>
        /// 모든 무기 목록 가져오기 (대상 선택용)
        /// 필터 모드에 따라 인벤토리만 또는 전체(인벤토리+창고)를 반환
        /// </summary>
        private List<Item> GetAllWeapons()
        {
            List<Item> allWeapons = new List<Item>();
            
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return allWeapons;
                
                // 인벤토리에서 무기 수집
                if (player.CharacterItem.Inventory != null)
                {
                    var inventoryContent = player.CharacterItem.Inventory.Content;
                    if (inventoryContent != null)
                    {
                        foreach (var item in inventoryContent)
                        {
                            if (item != null && GunHelper.IsEquippableWeapon(item))
                            {
                                allWeapons.Add(item);
                            }
                        }
                    }
                }
                
                // 슬롯에서 무기 수집
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && GunHelper.IsEquippableWeapon(slot.Content))
                        {
                            allWeapons.Add(slot.Content);
                        }
                    }
                }
                
                // 필터 모드가 "전체"일 때만 창고에서 무기 수집
                if (_filterMode == FilterMode.All)
                {
                    var allItems = UnityEngine.Object.FindObjectsOfType<Item>(true);
                    foreach (var item in allItems)
                    {
                        if (item == null || !GunHelper.IsEquippableWeapon(item))
                            continue;
                        
                        // 이미 추가된 아이템인지 확인 (중복 방지)
                        if (allWeapons.Contains(item))
                            continue;
                        
                        // 창고에 있는 아이템인지 확인
                        string location = ItemLocationHelper.GetItemLocation(item);
                        if (location != "Unknown" && (location.StartsWith("Storage_") || location.StartsWith("Container_")))
                        {
                            allWeapons.Add(item);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: 모든 무기 목록 가져오기 오류: {ex.Message}");
#endif
            }
            
            return allWeapons;
        }
        
        /// <summary>
        /// 무기 카드 생성
        /// </summary>
        private void CreateWeaponCard(Item weapon)
        {
            if (_weaponGrid == null || weapon == null)
                return;
            
            try
            {
                GameObject cardObj = new GameObject($"WeaponCard_{weapon.TypeID}");
                cardObj.transform.SetParent(_weaponGrid.transform, false);
                
                RectTransform cardRect = cardObj.AddComponent<RectTransform>();
                // GridLayoutGroup이 자동으로 크기를 조정하지만, 명시적으로 설정
                cardRect.sizeDelta = _weaponGrid.cellSize;
                cardRect.anchorMin = new Vector2(0f, 1f);
                cardRect.anchorMax = new Vector2(0f, 1f);
                cardRect.pivot = new Vector2(0f, 1f);
                
                // 카드 자체에 배경 Image 추가 (가장 먼저)
                Image cardBackgroundImage = cardObj.AddComponent<Image>();
                cardBackgroundImage.color = WEAPON_CARD_BACKGROUND_COLOR;
                cardBackgroundImage.sprite = CreateRoundedSprite(100, 100, 8);
                cardBackgroundImage.type = Image.Type.Sliced;
                cardBackgroundImage.raycastTarget = true; // 레이캐스트 활성화
                
                // Button을 카드 자체에 추가 (배경 클릭도 가능하도록)
                Button cardButton = cardObj.AddComponent<Button>();
                
                // 30레벨 이상인지 확인하여 버튼 활성화/비활성화
                var fullData = _dataManager.GetRuntimeProficiencyData(weapon);
                bool isHighLevel = fullData != null && fullData.proficiencyCount >= 30;
                cardButton.interactable = isHighLevel || _selectionMode == SelectionMode.Target;
                
                cardButton.onClick.AddListener(() => OnWeaponCardClicked(weapon));
                
                // 체크박스 (왼쪽 위) - 패딩 추가
                GameObject checkboxObj = new GameObject("Checkbox");
                checkboxObj.transform.SetParent(cardObj.transform, false);
                RectTransform checkboxRect = checkboxObj.AddComponent<RectTransform>();
                checkboxRect.anchorMin = new Vector2(0f, 1f);
                checkboxRect.anchorMax = new Vector2(0f, 1f);
                checkboxRect.pivot = new Vector2(0f, 1f);
                float checkboxSize = GetScaledSize(20f);
                float padding = GetScaledSize(5f);
                checkboxRect.sizeDelta = new Vector2(checkboxSize, checkboxSize);
                checkboxRect.anchoredPosition = new Vector2(padding, -padding);
                
                Image checkboxImage = checkboxObj.AddComponent<Image>();
                checkboxImage.color = CHECKBOX_COLOR;
                // 완전한 원형을 만들기 위해 corner radius를 크기的一半으로 설정
                checkboxImage.sprite = CreateRoundedSprite(100, 100, 50);
                checkboxImage.type = Image.Type.Sliced;
                checkboxImage.raycastTarget = false; // 클릭 이벤트는 카드가 받음
                
                // 체크마크 (선택 시에만 표시)
                GameObject checkmarkObj = new GameObject("Checkmark");
                checkmarkObj.transform.SetParent(checkboxObj.transform, false);
                RectTransform checkmarkRect = checkmarkObj.AddComponent<RectTransform>();
                checkmarkRect.anchorMin = Vector2.zero;
                checkmarkRect.anchorMax = Vector2.one;
                checkmarkRect.sizeDelta = Vector2.zero;
                checkmarkRect.offsetMin = new Vector2(2f, 2f);
                checkmarkRect.offsetMax = new Vector2(-2f, -2f);
                
                TextMeshProUGUI checkmarkText = checkmarkObj.AddComponent<TextMeshProUGUI>();
                checkmarkText.text = "✓";
                checkmarkText.fontSize = GetScaledFontSize(16);
                checkmarkText.color = Color.white;
                checkmarkText.alignment = TextAlignmentOptions.Center;
                checkmarkObj.SetActive(false); // 초기에는 숨김
                
                // 무기 아이콘 (우측 위)
                GameObject iconObj = new GameObject("Icon");
                iconObj.transform.SetParent(cardObj.transform, false);
                RectTransform iconRect = iconObj.AddComponent<RectTransform>();
                iconRect.anchorMin = new Vector2(0.7f, 0.7f);
                iconRect.anchorMax = new Vector2(1f, 1f);
                iconRect.sizeDelta = Vector2.zero;
                iconRect.offsetMin = new Vector2(-5f, -5f);
                iconRect.offsetMax = new Vector2(-5f, -5f);
                
                Image iconImage = iconObj.AddComponent<Image>();
                Sprite? iconSprite = GetWeaponIcon(weapon);
                if (iconSprite != null)
                {
                    iconImage.sprite = iconSprite;
                    iconImage.color = Color.white;
                    iconImage.type = Image.Type.Simple;
                    iconImage.preserveAspect = true;
                }
                else
                {
                    // 아이콘이 없으면 숨김
                    iconObj.SetActive(false);
                }
                
                // 무기 이름 및 레벨
                GameObject nameObj = new GameObject("Name");
                nameObj.transform.SetParent(cardObj.transform, false);
                RectTransform nameRect = nameObj.AddComponent<RectTransform>();
                nameRect.anchorMin = new Vector2(0f, 0f);
                nameRect.anchorMax = new Vector2(0.95f, 0.7f); // 아이콘 영역 제외
                nameRect.sizeDelta = Vector2.zero;
                nameRect.offsetMin = new Vector2(5f, 5f);
                nameRect.offsetMax = new Vector2(-5f, -5f);
                
                // fullData와 isHighLevel은 이미 위에서 선언됨 (1279-1280줄)
                int level = fullData?.proficiencyCount ?? 0;
                
                TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
                nameText.text = $"{GetWeaponName(weapon)}\nLv.{level}";
                nameText.fontSize = GetScaledFontSize(16);
                // 30레벨 미만은 회색으로 표시
                nameText.color = isHighLevel || _selectionMode == SelectionMode.Target ? TEXT_COLOR : new Color(0.5f, 0.5f, 0.5f, 1f);
                nameText.alignment = TextAlignmentOptions.Left;
                nameText.enableWordWrapping = true;
                ApplyFontToText(nameText);
                
                // 카드와 무기 매핑 저장
                _weaponCardToItemMap[cardObj] = weapon;
                
                _weaponCardObjects.Add(cardObj);
                
                // 초기 선택 상태 업데이트
                UpdateWeaponCardSelection(cardObj, weapon);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: 무기 카드 생성 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 정렬 버튼 클릭 처리
        /// </summary>
        private void OnSortButtonClicked(SortMode mode)
        {
            _sortMode = mode;
            RefreshWeaponList();
        }
        
        /// <summary>
        /// 필터 버튼 클릭 처리
        /// </summary>
        private void OnFilterButtonClicked(FilterMode mode)
        {
            _filterMode = mode;
            
            // 필터 버튼 색상 업데이트 (선택 상태 표시)
            if (_filterInventoryImage != null)
            {
                _filterInventoryImage.color = (_filterMode == FilterMode.InventoryOnly) ? SLOT_HIGHLIGHT_COLOR : TRANSFER_BUTTON_COLOR;
            }
            if (_filterAllImage != null)
            {
                _filterAllImage.color = (_filterMode == FilterMode.All) ? SLOT_HIGHLIGHT_COLOR : TRANSFER_BUTTON_COLOR;
            }
            
            RefreshWeaponList();
        }
        
        /// <summary>
        /// 무기 목록 정렬
        /// </summary>
        private List<Item> SortWeapons(List<Item> weapons)
        {
            if (weapons == null || weapons.Count == 0)
                return weapons;
            
            var sorted = new List<Item>(weapons);
            
            if (_sortMode == SortMode.LevelHigh)
            {
                sorted.Sort((a, b) =>
                {
                    var dataA = _dataManager.GetRuntimeProficiencyData(a);
                    var dataB = _dataManager.GetRuntimeProficiencyData(b);
                    int levelA = dataA?.proficiencyCount ?? 0;
                    int levelB = dataB?.proficiencyCount ?? 0;
                    return levelB.CompareTo(levelA); // 높은순
                });
            }
            else if (_sortMode == SortMode.LevelLow)
            {
                sorted.Sort((a, b) =>
                {
                    var dataA = _dataManager.GetRuntimeProficiencyData(a);
                    var dataB = _dataManager.GetRuntimeProficiencyData(b);
                    int levelA = dataA?.proficiencyCount ?? 0;
                    int levelB = dataB?.proficiencyCount ?? 0;
                    return levelA.CompareTo(levelB); // 낮은순
                });
            }
            
            return sorted;
        }
        
        /// <summary>
        /// 무기 이름 가져오기
        /// </summary>
        private string GetWeaponName(Item weapon)
        {
            if (weapon == null)
                return "Unknown";
            
            try
            {
                // Item.DisplayName 사용 (public 속성)
                if (!string.IsNullOrEmpty(weapon.DisplayName))
                {
                    return weapon.DisplayName;
                }
            }
            catch { }
            
            return $"Weapon_{weapon.TypeID}";
        }
        
        /// <summary>
        /// 무기 아이콘 가져오기
        /// </summary>
        private Sprite? GetWeaponIcon(Item weapon)
        {
            if (weapon == null)
                return null;
            
            Sprite? iconSprite = null;
            
            try
            {
                // 방법 1: Item 클래스에서 직접 Icon 속성 가져오기
                try
                {
                    var itemIconProperty = weapon.GetType().GetProperty("Icon");
                    if (itemIconProperty != null)
                    {
                        iconSprite = itemIconProperty.GetValue(weapon) as Sprite;
                    }
                }
                catch (Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ExperienceInheritanceWindow: Item.Icon 접근 오류: {ex.Message}");
#endif
                }
                
                // 방법 2: ItemMetaData.icon 필드에서 직접 가져오기
                if (iconSprite == null)
                {
                    var metaData = ItemAssetsCollection.GetMetaData(weapon.TypeID);
                    // ItemMetaData는 struct이므로 null 체크 대신 id > 0으로 확인
                    if (metaData.id > 0)
                    {
                        iconSprite = metaData.icon;
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ExperienceInheritanceWindow: 무기 아이콘 가져오기 오류: {ex.Message}");
#endif
            }
            
            return iconSprite;
        }
        
        /// <summary>
        /// 무기 카드 클릭 처리
        /// </summary>
        private void OnWeaponCardClicked(Item weapon)
        {
            if (weapon == null)
                return;
            
            // 소스 무기를 다시 클릭하면 항상 해제
            if (weapon == _selectedSourceWeapon)
            {
                _selectedSourceWeapon = null;
                // 소스가 해제되면 대상도 함께 해제
                _selectedTargetWeapon = null;
                _selectionMode = SelectionMode.Source; // 소스 선택 모드로 복귀
                RefreshWeaponList(); // 소스 모드로 돌아가므로 30레벨 이상만 표시
                UpdateSourceSlot();
                UpdateTargetSlot();
                UpdateAllWeaponCards();
                UpdatePreview();
                return;
            }
            
            // 전승 완료 상태에서 새 무기를 선택하면 전승 완료 상태 해제
            // 새로운 아이템 선택 시 전승 결과 텍스트를 초기화하고 일반 미리보기로 전환
            if (_transferCompleted)
            {
                _transferCompleted = false;
                // 전승 결과 텍스트 초기화 (일반 미리보기로 전환)
                // PreviewText는 _previewPanel의 직접 자식
                Transform previewTextTransform = _previewPanel?.transform.Find("PreviewText");
                if (previewTextTransform != null)
                {
                    TextMeshProUGUI previewText = previewTextTransform.GetComponent<TextMeshProUGUI>();
                    if (previewText != null)
                    {
                        previewText.text = ""; // 전승 결과 텍스트 초기화
                        previewText.color = TEXT_COLOR; // 흰색으로 복원
                    }
                }
            }
            
            // 현재 선택 모드에 따라 소스 또는 대상 선택
            if (_selectionMode == SelectionMode.Source)
            {
                // 소스 선택: 30레벨 이상만 선택 가능
                var fullData = _dataManager.GetRuntimeProficiencyData(weapon);
                if (fullData == null || fullData.proficiencyCount < 30)
                {
                    // 30레벨 미만 무기는 선택 불가
                    return;
                }
                
                // 소스 선택
                _selectedSourceWeapon = weapon;
                // 소스 선택 후 자동으로 대상 선택 모드로 전환
                _selectionMode = SelectionMode.Target;
                RefreshWeaponList(); // 대상 모드로 전환하므로 모든 무기 표시
                UpdateSourceSlot();
                UpdateAllWeaponCards();
            }
            else if (_selectionMode == SelectionMode.Target)
            {
                // 대상 선택 (소스와 다른 무기만 선택 가능, 레벨 제한 없음)
                if (weapon == _selectedSourceWeapon)
                {
                    // 소스와 같은 무기는 선택 불가
                    return;
                }
                
                if (_selectedTargetWeapon == weapon)
                {
                    // 같은 무기를 다시 클릭하면 선택 해제
                    _selectedTargetWeapon = null;
                }
                else
                {
                    _selectedTargetWeapon = weapon;
                }
                UpdateTargetSlot();
                UpdateAllWeaponCards();
            }
            
            UpdatePreview();
        }
        
        /// <summary>
        /// 모든 무기 카드의 선택 상태 업데이트
        /// </summary>
        private void UpdateAllWeaponCards()
        {
            foreach (var cardObj in _weaponCardObjects)
            {
                if (_weaponCardToItemMap.TryGetValue(cardObj, out var weapon))
                {
                    UpdateWeaponCardSelection(cardObj, weapon);
                }
            }
        }
        
        /// <summary>
        /// 모든 무기 카드의 레벨 텍스트 업데이트
        /// </summary>
        private void UpdateAllWeaponCardLevels()
        {
            foreach (var cardObj in _weaponCardObjects)
            {
                if (_weaponCardToItemMap.TryGetValue(cardObj, out var weapon))
                {
                    // Name 오브젝트 찾기
                    Transform nameTransform = cardObj.transform.Find("Name");
                    if (nameTransform != null)
                    {
                        TextMeshProUGUI nameText = nameTransform.GetComponent<TextMeshProUGUI>();
                        if (nameText != null)
                        {
                            var fullData = _dataManager.GetRuntimeProficiencyData(weapon);
                            int level = fullData?.proficiencyCount ?? 0;
                            bool isHighLevel = fullData != null && fullData.proficiencyCount >= 30;
                            
                            nameText.text = $"{GetWeaponName(weapon)}\nLv.{level}";
                            // 30레벨 미만은 회색으로 표시
                            nameText.color = isHighLevel || _selectionMode == SelectionMode.Target ? TEXT_COLOR : new Color(0.5f, 0.5f, 0.5f, 1f);
                        }
                    }
                    
                    // 버튼 활성화 상태도 업데이트
                    Button cardButton = cardObj.GetComponent<Button>();
                    if (cardButton != null)
                    {
                        var fullData = _dataManager.GetRuntimeProficiencyData(weapon);
                        bool isHighLevel = fullData != null && fullData.proficiencyCount >= 30;
                        cardButton.interactable = isHighLevel || _selectionMode == SelectionMode.Target;
                    }
                }
            }
        }
        
        /// <summary>
        /// 무기 카드의 선택 상태 업데이트
        /// </summary>
        private void UpdateWeaponCardSelection(GameObject cardObj, Item weapon)
        {
            if (cardObj == null || weapon == null)
                return;
            
            Image cardImage = cardObj.GetComponent<Image>();
            if (cardImage == null)
                return;
            
            // 선택 상태 확인 (소스와 대상 모두 확인)
            bool isSourceSelected = weapon == _selectedSourceWeapon;
            bool isTargetSelected = weapon == _selectedTargetWeapon;
            bool isSelected = isSourceSelected || isTargetSelected;
            
            // 배경색 변경 (소스와 대상 구분)
            if (isSourceSelected)
            {
                cardImage.color = WEAPON_CARD_SOURCE_SELECTED_COLOR; // 주황색
            }
            else if (isTargetSelected)
            {
                cardImage.color = WEAPON_CARD_TARGET_SELECTED_COLOR; // 파란색
            }
            else
            {
                cardImage.color = WEAPON_CARD_BACKGROUND_COLOR; // 기본색
            }
            
            // 체크마크 표시/숨김
            Transform checkboxTransform = cardObj.transform.Find("Checkbox");
            if (checkboxTransform != null)
            {
                Transform checkmarkTransform = checkboxTransform.Find("Checkmark");
                if (checkmarkTransform != null)
                {
                    checkmarkTransform.gameObject.SetActive(isSelected);
                }
            }
        }
        
        /// <summary>
        /// 소스 슬롯 업데이트
        /// </summary>
        private void UpdateSourceSlot()
        {
            if (_sourceSlotPanel == null)
                return;
            
            // 아이콘 업데이트
            if (_sourceSlotIconObj != null)
            {
                Image iconImage = _sourceSlotIconObj.GetComponent<Image>();
                if (iconImage != null && _selectedSourceWeapon != null)
                {
                    Sprite? iconSprite = GetWeaponIcon(_selectedSourceWeapon);
                    if (iconSprite != null)
                    {
                        iconImage.sprite = iconSprite;
                        iconImage.color = Color.white;
                        _sourceSlotIconObj.SetActive(true);
                    }
                    else
                    {
                        _sourceSlotIconObj.SetActive(false);
                    }
                }
                else
                {
                    _sourceSlotIconObj.SetActive(false);
                }
            }
            
            // 기존 내용 제거 (아이콘 제외)
            Transform slotContent = _sourceSlotPanel.transform.Find("SlotContent");
            if (slotContent != null)
            {
                foreach (Transform child in slotContent)
                {
                    if (child.gameObject != _sourceSlotIconObj) // 아이콘은 제외
                    {
                        UnityEngine.Object.Destroy(child.gameObject);
                    }
                }
            }
            else
            {
                slotContent = new GameObject("SlotContent").transform;
                slotContent.SetParent(_sourceSlotPanel.transform, false);
                RectTransform slotContentRect = slotContent.gameObject.AddComponent<RectTransform>();
                slotContentRect.anchorMin = new Vector2(0f, 0f);
                slotContentRect.anchorMax = new Vector2(1f, 0.8f);
                slotContentRect.sizeDelta = Vector2.zero;
            }
            
            if (_selectedSourceWeapon != null)
            {
                var fullData = _dataManager.GetRuntimeProficiencyData(_selectedSourceWeapon);
                int level = fullData?.proficiencyCount ?? 0;
                int xp = fullData?.currentXP ?? 0;
                
                // 무기 정보 표시 (아이콘 오른쪽)
                GameObject infoObj = new GameObject("Info");
                infoObj.transform.SetParent(slotContent, false);
                RectTransform infoRect = infoObj.AddComponent<RectTransform>();
                infoRect.anchorMin = new Vector2(0.25f, 0f); // 아이콘 영역 제외
                infoRect.anchorMax = new Vector2(1f, 1f);
                infoRect.sizeDelta = Vector2.zero;
                
                TextMeshProUGUI infoText = infoObj.AddComponent<TextMeshProUGUI>();
                infoText.text = $"{GetWeaponName(_selectedSourceWeapon)}\nLv.{level} ({xp} XP)";
                infoText.fontSize = GetScaledFontSize(20);
                infoText.color = TEXT_COLOR;
                infoText.alignment = TextAlignmentOptions.Center;
                ApplyFontToText(infoText);
                
                // 슬롯 색상 변경
                Image slotImage = _sourceSlotPanel.GetComponent<Image>();
                if (slotImage != null)
                {
                    slotImage.color = SLOT_HIGHLIGHT_COLOR;
                }
            }
            else
            {
                // 빈 슬롯 메시지 (아이콘 오른쪽)
                GameObject emptyObj = new GameObject("Empty");
                emptyObj.transform.SetParent(slotContent, false);
                RectTransform emptyRect = emptyObj.AddComponent<RectTransform>();
                emptyRect.anchorMin = new Vector2(0.25f, 0f); // 아이콘 영역 제외
                emptyRect.anchorMax = new Vector2(1f, 1f);
                emptyRect.sizeDelta = Vector2.zero;
                
                TextMeshProUGUI emptyText = emptyObj.AddComponent<TextMeshProUGUI>();
                emptyText.text = L.UI.ExperienceInheritanceSourceEmpty;
                emptyText.fontSize = GetScaledFontSize(18);
                emptyText.color = new Color(0.7f, 0.7f, 0.7f, 1f);
                emptyText.alignment = TextAlignmentOptions.Center;
                ApplyFontToText(emptyText);
                
                // 슬롯 색상 복원
                Image slotImage = _sourceSlotPanel.GetComponent<Image>();
                if (slotImage != null)
                {
                    slotImage.color = SLOT_NORMAL_COLOR;
                }
            }
        }
        
        /// <summary>
        /// 대상 슬롯 업데이트
        /// </summary>
        private void UpdateTargetSlot()
        {
            if (_targetSlotPanel == null)
                return;
            
            // 아이콘 업데이트
            if (_targetSlotIconObj != null)
            {
                Image iconImage = _targetSlotIconObj.GetComponent<Image>();
                if (iconImage != null && _selectedTargetWeapon != null)
                {
                    Sprite? iconSprite = GetWeaponIcon(_selectedTargetWeapon);
                    if (iconSprite != null)
                    {
                        iconImage.sprite = iconSprite;
                        iconImage.color = Color.white;
                        _targetSlotIconObj.SetActive(true);
                    }
                    else
                    {
                        _targetSlotIconObj.SetActive(false);
                    }
                }
                else
                {
                    _targetSlotIconObj.SetActive(false);
                }
            }
            
            // 기존 내용 제거 (아이콘 제외)
            Transform slotContent = _targetSlotPanel.transform.Find("SlotContent");
            if (slotContent != null)
            {
                foreach (Transform child in slotContent)
                {
                    if (child.gameObject != _targetSlotIconObj) // 아이콘은 제외
                    {
                        UnityEngine.Object.Destroy(child.gameObject);
                    }
                }
            }
            else
            {
                slotContent = new GameObject("SlotContent").transform;
                slotContent.SetParent(_targetSlotPanel.transform, false);
                RectTransform slotContentRect = slotContent.gameObject.AddComponent<RectTransform>();
                slotContentRect.anchorMin = new Vector2(0f, 0f);
                slotContentRect.anchorMax = new Vector2(1f, 0.8f);
                slotContentRect.sizeDelta = Vector2.zero;
            }
            
            if (_selectedTargetWeapon != null)
            {
                var fullData = _dataManager.GetRuntimeProficiencyData(_selectedTargetWeapon);
                int level = fullData?.proficiencyCount ?? 0;
                int xp = fullData?.currentXP ?? 0;
                
                // 무기 정보 표시 (아이콘 오른쪽)
                GameObject infoObj = new GameObject("Info");
                infoObj.transform.SetParent(slotContent, false);
                RectTransform infoRect = infoObj.AddComponent<RectTransform>();
                infoRect.anchorMin = new Vector2(0.25f, 0f); // 아이콘 영역 제외
                infoRect.anchorMax = new Vector2(1f, 1f);
                infoRect.sizeDelta = Vector2.zero;
                
                TextMeshProUGUI infoText = infoObj.AddComponent<TextMeshProUGUI>();
                infoText.text = $"{GetWeaponName(_selectedTargetWeapon)}\nLv.{level} ({xp} XP)";
                infoText.fontSize = GetScaledFontSize(20);
                infoText.color = TEXT_COLOR;
                infoText.alignment = TextAlignmentOptions.Center;
                ApplyFontToText(infoText);
                
                // 슬롯 색상 변경
                Image slotImage = _targetSlotPanel.GetComponent<Image>();
                if (slotImage != null)
                {
                    slotImage.color = SLOT_HIGHLIGHT_COLOR;
                }
            }
            else
            {
                // 빈 슬롯 메시지 (아이콘 오른쪽)
                GameObject emptyObj = new GameObject("Empty");
                emptyObj.transform.SetParent(slotContent, false);
                RectTransform emptyRect = emptyObj.AddComponent<RectTransform>();
                emptyRect.anchorMin = new Vector2(0.25f, 0f); // 아이콘 영역 제외
                emptyRect.anchorMax = new Vector2(1f, 1f);
                emptyRect.sizeDelta = Vector2.zero;
                
                TextMeshProUGUI emptyText = emptyObj.AddComponent<TextMeshProUGUI>();
                // 소스가 선택되지 않았으면 안내 메시지 표시
                if (_selectedSourceWeapon == null)
                {
                    emptyText.text = L.UI.ExperienceInheritanceTargetEmptyFirst;
                }
                else
                {
                    emptyText.text = L.UI.ExperienceInheritanceTargetEmptySelect;
                }
                emptyText.fontSize = GetScaledFontSize(18);
                emptyText.color = new Color(0.7f, 0.7f, 0.7f, 1f);
                emptyText.alignment = TextAlignmentOptions.Center;
                ApplyFontToText(emptyText);
                
                // 슬롯 색상 복원
                Image slotImage = _targetSlotPanel.GetComponent<Image>();
                if (slotImage != null)
                {
                    slotImage.color = SLOT_NORMAL_COLOR;
                }
            }
        }
        
        /// <summary>
        /// 소스 슬롯 클릭 처리
        /// </summary>
        // 슬롯 버튼 제거됨 - 정보 표시용으로만 사용
        
        /// <summary>
        /// 미리보기 업데이트
        /// </summary>
        private void UpdatePreview()
        {
            if (_previewPanel == null)
                return;
            
            // PreviewText는 _previewPanel의 직접 자식
            Transform previewTextTransform = _previewPanel.transform.Find("PreviewText");
            if (previewTextTransform == null)
                return;
            
            TextMeshProUGUI previewText = previewTextTransform.GetComponent<TextMeshProUGUI>();
            if (previewText == null)
                return;
            
            // 전승 완료 상태면 결과를 표시하고 종료
            // 전승 결과 텍스트는 새로운 아이템이 선택되기 전까지 유지됨
            if (_transferCompleted)
            {
                // 전승 완료 상태일 때는 전승 결과 텍스트를 유지 (새로운 아이템 선택 전까지)
                // UpdatePreview()는 호출되지 않으므로 전승 결과 텍스트가 유지됨
                UpdateTransferButtonState(false);
                return;
            }
            
            if (_selectedSourceWeapon == null || _selectedTargetWeapon == null)
            {
                previewText.text = L.UI.ExperienceInheritanceSelectAll;
                previewText.color = TEXT_COLOR; // 흰색
                UpdateTransferButtonState(false);
                return;
            }
            
            try
            {
                var sourceData = _dataManager.GetRuntimeProficiencyData(_selectedSourceWeapon);
                
                if (sourceData == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: sourceData가 null입니다.");
#endif
                    previewText.text = L.UI.ExperienceInheritancePreviewError;
                    previewText.color = TEXT_COLOR; // 흰색
                    UpdateTransferButtonState(false);
                    return;
                }
                
                // targetData가 null이면 새로 생성
                var targetData = _dataManager.GetRuntimeProficiencyData(_selectedTargetWeapon);
                if (targetData == null)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: targetData가 null이어서 새로 생성합니다.");
#endif
                    // 새로 WeaponProficiencyFullData 생성
                    targetData = new WeaponProficiencyFullData
                    {
                        itemId = _selectedTargetWeapon.TypeID,
                        uniqueId = "",
                        proficiency = 0f,
                        proficiencyCount = 0,
                        currentXP = 0,
                        currentStage = ProficiencyStage.None,
                        statPoints = 0,
                        freePointsUsed = 0,
                        autoStatAllocationMode = -1
                    };
                    
                    // 데이터 매니저에 저장
                    _dataManager.SaveRuntimeProficiencyData(_selectedTargetWeapon, targetData);
                }
                
                // 이전 비율 계산 (미리보기용 - 평균값)
                float transferRatio = CalculateTransferRatio(_selectedSourceWeapon, _selectedTargetWeapon, isPreview: true);
                int transferredXP = Mathf.RoundToInt(sourceData.currentXP * transferRatio);
                
                // 대상 무기의 새로운 경험치
                int newTargetXP = targetData.currentXP + transferredXP;
                
                // 대상 무기의 새로운 레벨 계산
                bool isTargetRocket = GunHelper.IsRocketWeapon(_selectedTargetWeapon);
                int newTargetLevel = GetLevelFromXP(newTargetXP, isTargetRocket);
                
                // 미리보기 텍스트 생성 (평균값 표시)
                string ratioText = $"{transferRatio * 100:F1}%";
                
                // 경고 텍스트 결정
                string warningText = GetTransferWarningText(_selectedSourceWeapon, _selectedTargetWeapon);
                
                previewText.text = $"{L.UI.ExperienceInheritancePreviewTitleNew}\n\n" +
                    $"{L.UI.ExperienceInheritancePreviewSourceLabel}: {GetWeaponName(_selectedSourceWeapon)} (Lv.{sourceData.proficiencyCount}, {sourceData.currentXP} XP)\n" +
                    $"{L.UI.ExperienceInheritancePreviewTargetLabel}: {GetWeaponName(_selectedTargetWeapon)} (Lv.{targetData.proficiencyCount}, {targetData.currentXP} XP)\n\n" +
                    $"{L.UI.ExperienceInheritancePreviewTransferLabel}: +{transferredXP} ({L.UI.ExperienceInheritanceExpectedValue}: {ratioText})\n" +
                    $"{L.UI.ExperienceInheritancePreviewAfterLabel}: Lv.{newTargetLevel} ({newTargetXP} XP)\n\n" +
                    $"{warningText}\n\n" +
                    $"{L.UI.ExperienceInheritancePreviewWarningNew}";
                
                previewText.color = TEXT_COLOR; // 흰색으로 표시
                
                // 버튼 활성화
                UpdateTransferButtonState(true);
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: 미리보기 업데이트 오류: {ex.Message}");
#endif
                previewText.text = L.UI.ExperienceInheritancePreviewError;
                previewText.color = TEXT_COLOR; // 흰색
                UpdateTransferButtonState(false);
            }
        }
        
        /// <summary>
        /// 이전 비율 계산 (확률 기반)
        /// </summary>
        /// <param name="source">소스 무기</param>
        /// <param name="target">대상 무기</param>
        /// <param name="isPreview">미리보기 여부 (true: 평균값, false: 확률 적용)</param>
        private float CalculateTransferRatio(Item source, Item target, bool isPreview = false)
        {
            if (source == null || target == null)
                return 0f;
            
            // 같은 TypeID면: 100% 고정 (손실 없음)
            if (source.TypeID == target.TypeID)
            {
                return 1.0f; // 미리보기/실제 모두 100%
            }
            
            // 같은 무기 종류면: 기본 70%, 대성공 시 100%
            string? sourceType = GunHelper.GetWeaponType(source);
            string? targetType = GunHelper.GetWeaponType(target);
            
            if (sourceType != null && targetType != null && sourceType == targetType)
            {
                if (isPreview)
                {
                    // 미리보기: 평균값 (70% 기본, 60% 확률 대성공 100%) = 0.4 * 0.7 + 0.6 * 1.0 = 0.88
                    return 0.88f;
                }
                // 실제 전송: 60% 확률 대성공(100%), 40% → 70%
                return UnityEngine.Random.Range(0f, 1f) < 0.60f ? 1.0f : 0.7f;
            }
            
            // 다른 종류: 기본 50%, 대성공 시 100%
            if (isPreview)
            {
                // 미리보기: 평균값 (50% 기본, 30% 확률 대성공 100%) = 0.7 * 0.5 + 0.3 * 1.0 = 0.65
                return 0.65f;
            }
            // 실제 전송: 30% 확률 대성공(100%), 70% → 50%
            return UnityEngine.Random.Range(0f, 1f) < 0.30f ? 1.0f : 0.5f;
        }
        
        /// <summary>
        /// 경험치로부터 레벨 계산
        /// </summary>
        private int GetLevelFromXP(int xp, bool isRocket)
        {
            // WeaponProficiencySystem의 GetLevelFromXP 사용
            return WeaponProficiencySystem.GetLevelFromXP(xp, isRocket);
        }
        
        /// <summary>
        /// 레벨업 시 획득하는 스텟 포인트 계산
        /// - 기본: 1포인트
        /// - 10레벨 단위 (10, 20, 30, 40, 50, 60, 70, 80, 90, 100...): 추가 2포인트
        /// </summary>
        /// <param name="level">레벨업 후 레벨</param>
        /// <returns>획득 포인트</returns>
        private int GetStatPointsForLevelUp(int level)
        {
            int points = 1; // 기본 1포인트
            
            // 10레벨 단위 보너스
            if (level % 10 == 0)
            {
                points += 2; // 추가 2포인트
            }
            
            return points;
        }
        
        /// <summary>
        /// 전승 경고 텍스트 생성
        /// </summary>
        private string GetTransferWarningText(Item source, Item target)
        {
            if (source == null || target == null)
                return "";
            
            // 같은 TypeID면
            if (source.TypeID == target.TypeID)
            {
                return L.UI.ExperienceInheritanceWarningSameWeapon;
            }
            
            // 같은 무기 종류면
            string? sourceType = GunHelper.GetWeaponType(source);
            string? targetType = GunHelper.GetWeaponType(target);
            
            if (sourceType != null && targetType != null && sourceType == targetType)
            {
                return L.UI.ExperienceInheritanceWarningSameType;
            }
            
            // 다른 종류면
            return L.UI.ExperienceInheritanceWarningDifferent;
        }
        
        /// <summary>
        /// 선택 초기화 버튼 클릭 처리
        /// </summary>
        private void OnResetButtonClicked()
        {
            _selectedSourceWeapon = null;
            _selectedTargetWeapon = null;
            _selectionMode = SelectionMode.Source; // 소스 선택 모드로 리셋
            _transferCompleted = false; // 전승 완료 상태 초기화
            
            RefreshWeaponList(); // 소스 모드로 돌아가므로 30레벨 이상만 표시
            UpdateSourceSlot();
            UpdateTargetSlot();
            UpdateAllWeaponCards();
            UpdatePreview();
        }
        
        /// <summary>
        /// 상속시키기 버튼 클릭 처리
        /// </summary>
        private void OnTransferButtonClicked()
        {
            if (_selectedSourceWeapon == null || _selectedTargetWeapon == null)
                return;
            
            // 확인 팝업 (간단한 버전 - 바로 실행)
            // TODO: 실제 확인 팝업 구현
            
            TransferExperience();
        }
        
        /// <summary>
        /// 경험치 이전 실행
        /// </summary>
        private void TransferExperience()
        {
            if (_selectedSourceWeapon == null || _selectedTargetWeapon == null)
                return;
            
            try
            {
                var sourceData = _dataManager.GetRuntimeProficiencyData(_selectedSourceWeapon);
                
                if (sourceData == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogError("[GunMaster] ExperienceInheritanceWindow: sourceData를 불러올 수 없습니다.");
#endif
                    return;
                }
                
                // targetData가 null이면 새로 생성
                var targetData = _dataManager.GetRuntimeProficiencyData(_selectedTargetWeapon);
                if (targetData == null)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: targetData가 null이어서 새로 생성합니다.");
#endif
                    // 새로 WeaponProficiencyFullData 생성
                    targetData = new WeaponProficiencyFullData
                    {
                        itemId = _selectedTargetWeapon.TypeID,
                        uniqueId = "",
                        proficiency = 0f,
                        proficiencyCount = 0,
                        currentXP = 0,
                        currentStage = ProficiencyStage.None,
                        statPoints = 0,
                        freePointsUsed = 0,
                        autoStatAllocationMode = -1
                    };
                }
                
                // 초기화 전 값 저장 (결과 표시용)
                int sourceLevelBefore = sourceData.proficiencyCount;
                int sourceXPBefore = sourceData.currentXP;
                int targetLevelBefore = targetData.proficiencyCount;
                int targetXPBefore = targetData.currentXP;
                
                // 이전 비율 계산 (실제 전송용 - 확률 적용)
                float transferRatio = CalculateTransferRatio(_selectedSourceWeapon, _selectedTargetWeapon, isPreview: false);
                int transferredXP = Mathf.RoundToInt(sourceData.currentXP * transferRatio);
                
                // 100% 전승 여부 확인 (대성공)
                bool isPerfectTransfer = transferRatio >= 0.999f;
                
                // 대상 무기에 경험치 추가
                int newTargetXP = targetData.currentXP + transferredXP;
                targetData.currentXP = newTargetXP;
                
                // 대상 무기의 레벨 재계산
                bool isTargetRocket = GunHelper.IsRocketWeapon(_selectedTargetWeapon);
                int newTargetLevel = GetLevelFromXP(newTargetXP, isTargetRocket);
                targetData.proficiencyCount = newTargetLevel;
                
                
                // 대상 무기 데이터 저장
                _dataManager.SaveRuntimeProficiencyData(_selectedTargetWeapon, targetData);
                
                // 대상 무기의 데이터가 제대로 저장되었는지 확인
                var refreshedTargetData = _dataManager.GetRuntimeProficiencyData(_selectedTargetWeapon);
                if (refreshedTargetData != null)
                {
                    // 데이터가 제대로 저장되었는지 확인
                }
                
                // 레벨이 올랐다면 스탯 포인트 계산 및 마일스톤 기록관에 알림
                // 참고: 스탯 값은 스탯 포인트를 투자할 때만 변경되므로, 경험치 전승으로 레벨이 올라가도 스탯 값은 변경되지 않음
                if (newTargetLevel > targetLevelBefore)
                {
                    // 전승으로 올라간 레벨들에 대한 스탯 포인트 계산
                    int totalPointsGained = 0;
                    for (int level = targetLevelBefore + 1; level <= newTargetLevel; level++)
                    {
                        int points = GetStatPointsForLevelUp(level);
                        totalPointsGained += points;
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: 레벨 {level} 스탯 포인트 획득 - {points}포인트 (누적: {totalPointsGained})");
#endif
                    }
                    
                    // 스탯 포인트 추가 (최신 데이터 사용)
                    if (refreshedTargetData != null)
                    {
                        refreshedTargetData.statPoints += totalPointsGained;
                        // 포인트가 추가된 데이터 저장
                        _dataManager.SaveRuntimeProficiencyData(_selectedTargetWeapon, refreshedTargetData);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: 전승으로 인한 스탯 포인트 추가 - 이전 레벨: {targetLevelBefore}, 새 레벨: {newTargetLevel}, 획득 포인트: {totalPointsGained}, 현재 포인트: {refreshedTargetData.statPoints}");
#endif
                    }
                    else
                    {
                        // refreshedTargetData가 null이면 targetData에 추가
                        targetData.statPoints += totalPointsGained;
                        _dataManager.SaveRuntimeProficiencyData(_selectedTargetWeapon, targetData);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: 전승으로 인한 스탯 포인트 추가 (targetData 사용) - 이전 레벨: {targetLevelBefore}, 새 레벨: {newTargetLevel}, 획득 포인트: {totalPointsGained}, 현재 포인트: {targetData.statPoints}");
#endif
                    }
                    
                    try
                    {
                        var playerProficiencySystem = GunMaster.Systems.PlayerProficiency.PlayerProficiencySystem.Instance;
                        if (playerProficiencySystem != null)
                        {
                            playerProficiencySystem.OnWeaponLevelUp(_selectedTargetWeapon, newTargetLevel, targetLevelBefore);
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: 마일스톤 기록관에 레벨업 알림 - 무기: {GetWeaponName(_selectedTargetWeapon)}, 레벨: {targetLevelBefore} → {newTargetLevel}");
#endif
                        }
                    }
                    catch (Exception levelUpNotifyEx)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] ExperienceInheritanceWindow: 레벨업 알림 오류 (무시됨): {levelUpNotifyEx.Message}");
#endif
                    }
                }
                
                // 소스 무기 스탯을 원본 값으로 복원
                if (sourceData.originalStats != null && sourceData.originalStats.Count > 0)
                {
                    foreach (var originalStat in sourceData.originalStats)
                    {
                        int statHash = originalStat.Key;
                        float originalValue = originalStat.Value;
                        
                        var stat = _selectedSourceWeapon.GetStat(statHash);
                        if (stat != null)
                        {
                            // 원본 값으로 복원
                            stat.BaseValue = originalValue;
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: 소스 무기 스탯 복원 - statHash={statHash}, 원본값={originalValue:F2}");
#endif
                        }
                    }
                }
                
                // 소스 무기 초기화
                // Item.variables에서 기존 데이터 삭제 (완전히 초기화하기 위함)
                GunMaster.Helpers.ItemVariablesHelper.RemoveProficiencyData(_selectedSourceWeapon);
                
                // 새로운 초기화된 데이터 생성
                sourceData.currentXP = 0;
                sourceData.proficiencyCount = 0;
                sourceData.proficiency = 0f; // proficiency도 초기화
                sourceData.currentStage = ProficiencyStage.None; // stage도 초기화
                sourceData.statBoosts = null;
                sourceData.statBoostsList = null;
                sourceData.randomBoosts = null;
                sourceData.investedBoosts = null;
                sourceData.statPoints = 0;
                sourceData.investedStatPoints = null;
                sourceData.freePointsUsed = 0;
                sourceData.originalStats = null; // originalStats도 초기화
                sourceData.originalStatsList = null;
                
                // uniqueId는 유지 (아이템 식별을 위해)
                if (string.IsNullOrEmpty(sourceData.uniqueId))
                {
                    string? existingUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(_selectedSourceWeapon);
                    if (string.IsNullOrEmpty(existingUniqueId))
                    {
                        existingUniqueId = GunMaster.Helpers.ItemVariablesHelper.GenerateUniqueId();
                        GunMaster.Helpers.ItemVariablesHelper.SetUniqueId(_selectedSourceWeapon, existingUniqueId);
                    }
                    sourceData.uniqueId = existingUniqueId;
                }
                
                // 소스 무기 데이터 저장 (여러 번 시도)
                _dataManager.SaveRuntimeProficiencyData(_selectedSourceWeapon, sourceData);
                
                // Item.variables에 직접 저장 (강제 저장)
                GunMaster.Helpers.ItemVariablesHelper.SaveProficiencyData(_selectedSourceWeapon, sourceData, null, null);
                
                // 저장 후 확인 및 재시도
                var verifySourceData = _dataManager.GetRuntimeProficiencyData(_selectedSourceWeapon);
                if (verifySourceData != null)
                {
                    if (verifySourceData.currentXP != 0 || verifySourceData.proficiencyCount != 0)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] ExperienceInheritanceWindow: 소스 무기 초기화 확인 실패 - currentXP: {verifySourceData.currentXP}, proficiencyCount: {verifySourceData.proficiencyCount}, 재시도합니다.");
#endif
                        // Item.variables에서 다시 삭제하고 재저장
                        GunMaster.Helpers.ItemVariablesHelper.RemoveProficiencyData(_selectedSourceWeapon);
                        verifySourceData.currentXP = 0;
                        verifySourceData.proficiencyCount = 0;
                        verifySourceData.proficiency = 0f;
                        verifySourceData.currentStage = ProficiencyStage.None;
                        _dataManager.SaveRuntimeProficiencyData(_selectedSourceWeapon, verifySourceData);
                        GunMaster.Helpers.ItemVariablesHelper.SaveProficiencyData(_selectedSourceWeapon, verifySourceData, null, null);
                    }
                }
                
                // 소스 무기 초기화 후 마일스톤 데이터가 여전히 유지되는지 확인
                try
                {
                    var dataManager = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.Instance;
                    if (dataManager != null)
                    {
                        var data = dataManager.GetData();
                        string sourceWeaponId = _selectedSourceWeapon.TypeID.ToString();
                        
                        // 소스 무기의 마일스톤 데이터가 여전히 존재하는지 확인
                        if (data?.milestoneStats?.itemStats != null && data.milestoneStats.itemStats.ContainsKey(sourceWeaponId))
                        {
                            var sourceMilestoneStats = data.milestoneStats.itemStats[sourceWeaponId];
                            // 마일스톤 데이터가 유지되고 있음 (정상)
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: 소스 무기 초기화 후 마일스톤 데이터 확인 - weaponId={sourceWeaponId}, maxLevel={sourceMilestoneStats.maxLevel}, 마일스톤 데이터가 정상적으로 유지됩니다.");
#endif
                        }
                        else
                        {
                            // 마일스톤 데이터가 없으면 경고 (이 경우 문제가 있을 수 있음)
#if DEBUG
                            UnityEngine.Debug.LogWarning($"[GunMaster] ExperienceInheritanceWindow: 소스 무기 초기화 후 마일스톤 데이터가 없음 - weaponId={sourceWeaponId}, 이는 정상적이지 않을 수 있습니다.");
#endif
                        }
                    }
                }
                catch (Exception milestoneVerifyEx)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ExperienceInheritanceWindow: 마일스톤 데이터 확인 오류 (무시됨): {milestoneVerifyEx.Message}");
#endif
                }
                
                // 무기 카드의 레벨 표시를 즉시 업데이트
                UpdateAllWeaponCardLevels();
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] ExperienceInheritanceWindow: 경험치 이전 완료 - 소스: {GetWeaponName(_selectedSourceWeapon)} ({transferredXP} XP 이전), 대상: {GetWeaponName(_selectedTargetWeapon)} (Lv.{newTargetLevel})");
#endif
                
                // 전승 결과 텍스트 표시 (선택이 초기화되기 전에 무기 이름 저장)
                string sourceWeaponName = GetWeaponName(_selectedSourceWeapon);
                string targetWeaponName = GetWeaponName(_selectedTargetWeapon);
                ShowTransferResultInPreview(sourceLevelBefore, targetLevelBefore, newTargetLevel, transferredXP, transferRatio, sourceWeaponName, targetWeaponName, isPerfectTransfer);
                
                // 전승 완료 상태로 설정
                _transferCompleted = true;
                
                // 소스 무기 선택 취소 (왼쪽 슬롯 비우기) - 대상 무기도 초기화
                _selectedSourceWeapon = null;
                _selectedTargetWeapon = null;
                _selectionMode = SelectionMode.Source; // 소스 선택 모드로 전환
                
                // UI 업데이트
                UpdateSourceSlot();
                UpdateTargetSlot();
                UpdateAllWeaponCards();
                RefreshWeaponList(); // 소스 모드로 전환하므로 30레벨 이상만 표시
                UpdateTransferButtonState(false); // 전승하기 버튼 비활성화
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ExperienceInheritanceWindow: 경험치 이전 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 전승 결과를 미리보기 패널에 표시 (초록색)
        /// </summary>
        private void ShowTransferResultInPreview(int sourceLevelBefore, int targetLevelBefore, int targetLevelAfter, 
            int transferredXP, float ratio, string sourceWeaponName, string targetWeaponName, bool isPerfectTransfer)
        {
            if (_previewPanel == null)
                return;
            
            // PreviewText는 _previewPanel의 직접 자식
            Transform previewTextTransform = _previewPanel.transform.Find("PreviewText");
            if (previewTextTransform == null)
                return;
            
            TextMeshProUGUI previewText = previewTextTransform.GetComponent<TextMeshProUGUI>();
            if (previewText == null)
                return;
            
            string ratioText = $"{ratio * 100:F1}%";
            
            // 대성공인 경우
            if (isPerfectTransfer)
            {
                previewText.text = $"✓ {L.UI.ExperienceInheritanceGreatSuccess}!\n\n" +
                    $"{L.UI.ExperienceInheritancePreviewSourceLabel}: {sourceWeaponName}\n" +
                    $"  {L.UI.ExperienceInheritanceLevelLabel}: {sourceLevelBefore} → 0 ({L.UI.ExperienceInheritanceResetStatus})\n" +
                    $"  {L.UI.ExperienceInheritanceTransferredXP}: {transferredXP} XP ({ratioText})\n\n" +
                    $"{L.UI.ExperienceInheritancePreviewTargetLabel}: {targetWeaponName}\n" +
                    $"  {L.UI.ExperienceInheritanceLevelLabel}: {targetLevelBefore} → {targetLevelAfter}\n" +
                    $"  {L.UI.ExperienceInheritanceReceivedXP}: +{transferredXP} XP\n\n" +
                    $"{L.UI.ExperienceInheritancePerfectTransfer}";
            }
            else
            {
                previewText.text = $"✓ {L.UI.ExperienceInheritanceCompleted}!\n\n" +
                    $"{L.UI.ExperienceInheritancePreviewSourceLabel}: {sourceWeaponName}\n" +
                    $"  {L.UI.ExperienceInheritanceLevelLabel}: {sourceLevelBefore} → 0 ({L.UI.ExperienceInheritanceResetStatus})\n" +
                    $"  {L.UI.ExperienceInheritanceTransferredXP}: {transferredXP} XP ({ratioText})\n\n" +
                    $"{L.UI.ExperienceInheritancePreviewTargetLabel}: {targetWeaponName}\n" +
                    $"  {L.UI.ExperienceInheritanceLevelLabel}: {targetLevelBefore} → {targetLevelAfter}\n" +
                    $"  {L.UI.ExperienceInheritanceReceivedXP}: +{transferredXP} XP";
            }
            
            previewText.color = new Color(0.3f, 0.8f, 0.3f, 1f); // 녹색으로 표시
        }
        
        /// <summary>
        /// 둥근 모서리 스프라이트 생성
        /// </summary>
        private Sprite CreateRoundedSprite(int width, int height, int borderRadius)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];
            
            float radius = borderRadius;
            float radiusSquared = radius * radius;
            
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float distance = 0f;
                    bool isCorner = false;
                    
                    // 좌상단 모서리
                    if (x < radius && y < radius)
                    {
                        float dx = radius - x;
                        float dy = radius - y;
                        distance = Mathf.Sqrt(dx * dx + dy * dy);
                        isCorner = true;
                    }
                    // 우상단 모서리
                    else if (x >= width - radius && y < radius)
                    {
                        float dx = (x - (width - radius));
                        float dy = radius - y;
                        distance = Mathf.Sqrt(dx * dx + dy * dy);
                        isCorner = true;
                    }
                    // 좌하단 모서리
                    else if (x < radius && y >= height - radius)
                    {
                        float dx = radius - x;
                        float dy = (y - (height - radius));
                        distance = Mathf.Sqrt(dx * dx + dy * dy);
                        isCorner = true;
                    }
                    // 우하단 모서리
                    else if (x >= width - radius && y >= height - radius)
                    {
                        float dx = (x - (width - radius));
                        float dy = (y - (height - radius));
                        distance = Mathf.Sqrt(dx * dx + dy * dy);
                        isCorner = true;
                    }
                    
                    if (isCorner && distance > radius)
                    {
                        pixels[y * width + x] = Color.clear; // 투명
                    }
                    else
                    {
                        pixels[y * width + x] = Color.white; // 불투명
                    }
                }
            }
            
            texture.SetPixels(pixels);
            texture.Apply();
            
            // 스프라이트 생성 (9-slice를 위한 border 설정)
            int border = borderRadius;
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }
    }
}
