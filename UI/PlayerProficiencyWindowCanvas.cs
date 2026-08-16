using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;
using GunMaster.Settings;
using GunMaster.Systems;
using GunMaster.Systems.PlayerProficiency;
using Duckov.UI.Animations;
using UnityEngine.EventSystems;
using Ducky.Sdk.Localizations;

namespace GunMaster.UI
{
    /// <summary>
    /// 플레이어 귀속 숙련도 UI 창 (UIPanel 기반)
    /// 전체 화면을 차지하는 독립적인 Canvas UI입니다.
    /// </summary>
    public partial class PlayerProficiencyWindowCanvas : UIPanel
    {
        private static PlayerProficiencyWindowCanvas? _instance;
        public static PlayerProficiencyWindowCanvas? Instance => _instance;
        
        // UI 요소들
        private Canvas? _canvas;
        private GameObject? _canvasRoot = null; // UI 루트 Canvas (DontDestroyOnLoad)
        private GameObject? _eventSystemRoot = null; // 모드가 직접 만든 EventSystem (없을 때만 생성)
        private bool _uiRootCreated = false; // UI 루트 생성 여부
        private GameObject? _mainPanel;
        private GameObject? _backgroundPanel;
        private GameObject? _contentContainer; // 사이드바와 메인 컨텐츠를 담는 컨테이너
        private GameObject? _mainContentArea; // 메인 컨텐츠 영역 (헤더 + 그리드)
        private ScrollRect? _weaponScrollRect;
        private GridLayoutGroup? _weaponGrid;
        private TMP_InputField? _searchInput;
        private GameObject? _goalProgressPanel;
        private GameObject? _maxDamagePanel;
        private GameObject? _goalGaugePanel; // 목표 달성률 게이지 패널
        
        // 사이드바 패널들
        private GameObject? _leftSidebarPanel;  // 왼쪽 사이드바 (통계)
        private GameObject? _rightSidebarPanel; // 오른쪽 사이드바 (통계)
        private bool _isLeftSidebarCollapsed = false; // 왼쪽 사이드바 축소 상태
        private Button? _leftSidebarToggleButton; // 왼쪽 사이드바 토글 버튼
        
        // 세부 정보 UI 관련
        private GameObject? _detailViewPanel;   // 세부 정보 패널
        private Item? _selectedWeaponForDetail; // 세부 정보를 표시할 무기
        private int? _selectedWeaponTypeId;     // 세부 정보를 표시할 무기의 TypeID (weapon이 null일 때 사용)
        private GunMaster.Systems.PlayerProficiency.ItemMilestoneStats? _selectedItemStats; // 세부 정보를 표시할 무기의 통계 (weapon이 null일 때 사용)
        private bool _isDetailViewOpen = false; // 세부 정보 뷰가 열려있는지
        
        // 목표 목록 페이지네이션 관련
        private int _currentGoalPage = 0; // 현재 목표 목록 페이지 (0부터 시작)
        private const int GOALS_PER_PAGE = 10; // 페이지당 목표 개수
        private GameObject? _goalPageButtonPanel; // 페이지 버튼 패널
        
        // 무기 카드 페이지네이션 관련
        private int _currentWeaponPage = 0; // 현재 무기 카드 페이지 (0부터 시작)
        private const int WEAPONS_PER_PAGE = 50; // 페이지당 무기 카드 개수
        private GameObject? _weaponPageButtonPanel; // 무기 카드 페이지 버튼 패널
        
        // 툴팁 관련
        private GameObject? _tooltipPanel;      // 툴팁 패널
        private bool _isTooltipVisible = false; // 툴팁 표시 여부
        
        // 탭 버튼들
        private Dictionary<string, Button> _tabButtons = new Dictionary<string, Button>();
        private string _selectedTab = "All";
        private string _searchText = "";
        
        // 무기 카드 프리팹 (런타임 생성)
        private GameObject? _weaponCardPrefab;
        
        // 현재 표시된 무기 카드들
        private List<GameObject> _weaponCardObjects = new List<GameObject>();
        
        // 모든 무기 카드들 (페이지네이션용 - 표시/숨김으로 페이지 제어)
        private List<GameObject> _allWeaponCardObjects = new List<GameObject>();
        
        // 빈 목록 메시지
        private GameObject? _emptyMessageObj;
        
        // Viewport 참조 (빈 메시지용)
        private GameObject? _weaponViewport;
        
        // 목표 아이콘 캐시
        private static Dictionary<GoalType, Sprite?> _goalIconCache = new Dictionary<GoalType, Sprite?>();
        
        // 총기 타입 목록
        private static readonly string[] WEAPON_TYPES = new[]
        {
            "All", "PST", "SMG", "AR", "BR", "SNP", "SHT", "MAG", "PWS", "ARR", "Rocket", "Melee", "ETC"
        };
        
        // 알려진 무기 타입 목록 (ETC 필터링용)
        private static readonly HashSet<string> KNOWN_WEAPON_TYPES = new HashSet<string>
        {
            "PST", "SMG", "AR", "BR", "SNP", "SHT", "MAG", "PWS", "ARR", "Rocket", "Melee"
        };
        
        // 기준 해상도 (1920x1080)
        private const float REFERENCE_WIDTH = 1920f;
        private const float REFERENCE_HEIGHT = 1080f;
        
        // 해상도 스케일 팩터 계산
        private float GetScaleFactor()
        {
            float widthScale = Screen.width / REFERENCE_WIDTH;
            float heightScale = Screen.height / REFERENCE_HEIGHT;
            // 너비와 높이 중 작은 값을 사용하여 UI가 화면 밖으로 나가지 않도록 함
            return Mathf.Min(widthScale, heightScale);
        }
        
        // 폰트 크기 스케일 팩터 (창 크기보다 약간 작게 조정)
        private float GetFontScaleFactor()
        {
            return GetScaleFactor() * 0.9f; // 폰트는 약간 작게 조정
        }
        
        // 스케일 적용된 폰트 크기 계산
        private int GetScaledFontSize(int baseSize)
        {
            return Mathf.RoundToInt(baseSize * GetFontScaleFactor());
        }
        
        // 스케일 적용된 크기 계산
        private float GetScaledSize(float baseSize)
        {
            return baseSize * GetScaleFactor();
        }
        
        // 색상 정의
        private static readonly Color BACKGROUND_COLOR = new Color(0.082f, 0.173f, 0.251f, 0.98f);
        private static readonly Color TAB_NORMAL_COLOR = new Color(0.15f, 0.25f, 0.35f, 0.95f);
        private static readonly Color TAB_ACTIVE_COLOR = new Color(0.25f, 0.40f, 0.55f, 0.95f);
        private static readonly Color TEXT_COLOR = new Color(0.95f, 0.95f, 0.95f, 1f);
        
        private bool _isOpen = false;
        private float _previousTimeScale = 1f; // 이전 Time.timeScale 저장
        private bool _wasCursorLocked = false; // 이전 커서 상태 저장
        
        // 테스트용: 더미 카드 생성 여부 (스크롤 테스트용)
        private const bool ENABLE_TEST_DUMMY_CARDS = false; // 테스트가 끝나면 false로 변경
        private const int TEST_DUMMY_CARD_COUNT = 100; // 생성할 더미 카드 개수
        
        // 폰트 캐시
        private TMPro.TMP_FontAsset? _juaFont = null;
        private const string PreferredFontName = "jua-regular";
        
        // ESC 키 입력 차단을 위한 이벤트 핸들러
        // UIInputManager.OnCancelEarly 이벤트는 Action<UIInputEventData> 타입
        private System.Delegate _cancelEarlyHandlerDelegate;
        
        private void OnCancelEarlyHandler(object eventData)
        {
            if (_isOpen)
            {
                // UI가 열려있으면 ESC 키 입력을 소비하여 일시정지 메뉴가 뜨지 않도록 함
                try
                {
                    var usedProperty = eventData.GetType().GetProperty("Used");
                    if (usedProperty != null)
                    {
                        usedProperty.SetValue(eventData, true);
#if DEBUG
                        Debug.Log("[PlayerProficiency] ESC 키 입력 소비 - 일시정지 메뉴 차단");
#endif
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[PlayerProficiency] OnCancelEarlyHandler 오류: {ex.Message}");
                }
            }
        }
        
        /// <summary>
        /// UI가 열려있는지 확인
        /// </summary>
        public bool IsOpen => _isOpen;
        
        /// <summary>
        /// InputField나 다른 입력 UI 요소가 포커스를 받았는지 확인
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
        /// Update에서 Time.timeScale을 강제로 유지하고 마우스 입력 차단 확인
        /// </summary>
        private void Update()
        {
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
                    if (_isDetailViewOpen)
                    {
                        CloseDetailView();
                    }
                    else
                    {
                        // ESC 키로 메인 UI 닫기
                        Close();
                    }
                }
                return;
            }
            
            // InputField가 포커스를 받았을 때는 다른 키 입력 무시
            if (inputFocused)
                return;
            
            // H 키로 UI 닫기 또는 세부 정보 뷰 닫기
            if (Input.GetKeyDown(KeyCode.H))
            {
                if (_isDetailViewOpen)
                {
                    CloseDetailView();
                }
                else
                {
                    Close();
                }
                return;
            }
            
            // F 키로 UI 닫기 또는 세부 정보 뷰 닫기
            if (Input.GetKeyDown(KeyCode.F))
            {
                if (_isDetailViewOpen)
                {
                    CloseDetailView();
                }
                else
                {
                    Close();
                }
                return;
            }
            
            // UI가 열려있으면 Time.timeScale을 강제로 0으로 유지
            if (Time.timeScale != 0f)
            {
                Debug.LogWarning($"[PlayerProficiency] Time.timeScale이 {Time.timeScale}로 변경됨, 0으로 강제 설정");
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
            
            // 마우스 입력을 직접 차단 (게임의 카메라 회전 방지)
            // Input.GetAxis를 사용하는 시스템들이 마우스 입력을 받지 못하도록 함
            try
            {
                // 마우스 델타를 0으로 설정하여 카메라 회전 방지
                // 이는 Input.GetAxis("Mouse X")와 Input.GetAxis("Mouse Y")를 차단합니다
                // Unity의 Input 시스템은 직접 차단할 수 없으므로, 
                // CharacterMainControl.SetAimPoint 패치를 통해 차단합니다
            }
            catch (Exception ex)
            {
                // 무시
            }
            
            // Canvas 설정 강제 유지 (매 프레임)
            if (_canvas != null)
            {
                // overrideSorting은 false로 유지 (다른 UI와 정상적으로 상호작용)
                if (_canvas.overrideSorting)
                {
                    _canvas.overrideSorting = false;
                }
                
                // sortingOrder는 5000으로 유지 (PauseMenu보다 낮게)
                if (_canvas.sortingOrder != 5000)
                {
                    _canvas.sortingOrder = 5000;
                }
                
            }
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

            // UI 씬은 열 때 생성하고 닫을 때 언로드
            // Awake에서는 초기화만 수행
            gameObject.SetActive(false);
        }
        
        private void OnDestroy()
        {
            // UI 루트 정리
            DestroyUIRoot();
            
            if (_instance == this)
            {
                _instance = null;
            }
        }
        
        /// <summary>
        /// Jua-Regular 폰트 로드 (TMP_FontAsset)
        /// </summary>
        private void LoadJuaFont()
        {
            try
            {
                // 이미 로드되어 있으면 반환
                if (_juaFont != null)
                {
                    return;
                }
                
                // Resources에서 모든 TMP_FontAsset 찾기
                TMPro.TMP_FontAsset[] allFontAssets = Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>();
                
                // Jua-Regular 우선 적용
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
                
                // Jua-Regular를 찾지 못한 경우 첫 번째 폰트 사용
                if (allFontAssets.Length > 0 && allFontAssets[0] != null)
                {
                    _juaFont = allFontAssets[0];
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] 폰트 로드 실패: {ex.Message}");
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
        /// 모든 TextMeshProUGUI에 Jua 폰트 적용
        /// </summary>
        private void ApplyFontToAllTexts()
        {
            if (_juaFont == null)
            {
                LoadJuaFont();
            }
            
            if (_juaFont == null)
                return;
            
            // 메인 패널의 모든 TextMeshProUGUI 찾기
            if (_mainPanel != null)
            {
                TextMeshProUGUI[] allTexts = _mainPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var text in allTexts)
                {
                    if (text != null)
                    {
                        text.font = _juaFont;
                    }
                }
            }
        }
        
        /// <summary>
        /// UI 루트(Canvas) 생성
        ///
        /// [주의] 예전에는 SceneManager.CreateScene() + SetActiveScene() 으로 UI 전용 씬을 만들었으나,
        /// 이 게임은 멀티씬(MultiSceneCore) 구조라 "활성 씬"에 게임 로직이 물려 있다.
        /// (SetActiveByPlayerDistance 의 적 활성화, CharacterSpawnerRoot.relatedScene,
        ///  MultiSceneCore.LoadSubScene 의 활성 씬 변경 감지 등)
        /// 창 하나 띄우려고 활성 씬을 바꾸면 37번 실험 구역에서 적이 안 나오는 버그처럼
        /// 게임 쪽 동작이 깨지므로, 활성 씬은 절대 건드리지 않고 DontDestroyOnLoad Canvas만 사용한다.
        /// </summary>
        private void CreateUIRoot()
        {
            try
            {
                // Canvas 생성 (씬을 만들지 않고 DontDestroyOnLoad로 유지)
                GameObject canvasObj = new GameObject("PlayerProficiencyCanvas");
                DontDestroyOnLoad(canvasObj);
                _canvasRoot = canvasObj;
                _uiRootCreated = true;

                _canvas = canvasObj.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 5000; // PauseMenu(10000)보다 낮게 설정하여 다른 UI와 정상적으로 상호작용
                _canvas.overrideSorting = false; // overrideSorting을 false로 설정하여 다른 Canvas와 정상적으로 상호작용
                
                // CanvasScaler 추가
                CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                
                // GraphicRaycaster 추가
                GraphicRaycaster raycaster = canvasObj.AddComponent<GraphicRaycaster>();
                
                // EventSystem 생성 (버튼 클릭을 위해 필요)
                if (UnityEngine.EventSystems.EventSystem.current == null)
                {
                    GameObject eventSystemObj = new GameObject("EventSystem");
                    DontDestroyOnLoad(eventSystemObj);
                    _eventSystemRoot = eventSystemObj;
                    UnityEngine.EventSystems.EventSystem eventSystem = eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                    eventSystemObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
#if DEBUG
                    Debug.Log("[PlayerProficiency] EventSystem 생성 완료");
#endif
                }
#if DEBUG
                Debug.Log("[PlayerProficiency] UI 루트 Canvas 생성 완료");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] UI 루트 생성 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// UI 루트(Canvas) 파괴
        /// 창을 닫을 때 UI를 통째로 정리한다 (다음에 열 때 다시 생성).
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
                Debug.Log("[PlayerProficiency] UI 루트 정리 완료");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] UI 루트 정리 오류: {ex.Message}");
            }
            finally
            {
                _uiRootCreated = false;
                _canvas = null;
            }
        }

        /// <summary>
        /// 부모가 없는 GameObject가 게임 씬에 남지 않도록 UI 루트와 함께 유지시킨다.
        /// (호출 직후 SetParent로 Canvas 하위에 붙는 경우에는 아무 일도 하지 않는다)
        /// </summary>
        private void MoveToUIRoot(GameObject obj)
        {
            if (obj != null && obj.transform.parent == null)
            {
                DontDestroyOnLoad(obj);
            }
        }
        
        /// <summary>
        /// UI 생성
        /// </summary>
        private void CreateUI()
        {
            if (_canvas == null || !_uiRootCreated)
            {
                Debug.LogError("[PlayerProficiency] Canvas가 없어서 UI를 생성할 수 없습니다.");
                return;
            }
            
            // 전체 화면 배경 패널
            CreateBackgroundPanel();
            
            // 메인 패널
            CreateMainPanel();
            
            // 컨텐츠 컨테이너 생성 (사이드바 + 메인 컨텐츠)
            CreateContentContainer();
            
            // 사이드바 생성 (통계 표시)
            CreateSidebars();
            
            // 메인 컨텐츠 영역 생성 (헤더 + 그리드)
            CreateMainContentArea();
            
            // 헤더 영역 (자유 포인트, 탭, 검색)
            CreateHeaderArea();
            
            // 무기 그리드 영역
            CreateWeaponGridArea();
        }
        
        /// <summary>
        /// UIPanel의 OnOpen 오버라이드
        /// </summary>
        protected override void OnOpen()
        {
#if DEBUG
            Debug.Log("[PlayerProficiency] OnOpen() 호출됨");
#endif
            if (_isOpen)
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] 이미 열려있음, 리턴");
#endif
                return;
            }
            
            // 이전 상태 저장
            if (Time.timeScale > 0f)
            {
                _previousTimeScale = Time.timeScale;
            }
            else
            {
                _previousTimeScale = 1f; // 기본값
            }
            
            _wasCursorLocked = Cursor.lockState == CursorLockMode.Locked;
#if DEBUG
            Debug.Log($"[PlayerProficiency] 이전 Time.timeScale: {_previousTimeScale}, Cursor.lockState: {_wasCursorLocked}");
#endif
            // PauseMenu.onPauseMenuOn 이벤트는 호출하지 않음
            // 이 이벤트는 다른 시스템이 입력을 차단하도록 신호를 보낼 수 있음
            // 대신 Time.timeScale = 0으로 게임을 일시정지하고, 우리의 EventSystem을 사용함
            
            // 게임 일시정지 (강제로 0으로 설정)
            Time.timeScale = 0f;
#if DEBUG
            Debug.Log($"[PlayerProficiency] Time.timeScale을 0으로 설정: {Time.timeScale}");
#endif
            // 마우스 커서 활성화 및 잠금 해제 (강제로)
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            
            // 마우스 입력을 차단하기 위해 Input 시스템 비활성화 시도
            try
            {
                // Input.ResetInputAxes()로 모든 입력 초기화
                Input.ResetInputAxes();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] Input 초기화 오류: {ex.Message}");
            }
            
            _isOpen = true;
            gameObject.SetActive(true);
            
            // ESC 키 입력 차단을 위한 이벤트 구독
            try
            {
                var uiInputManagerType = System.Type.GetType("UIInputManager, Assembly-CSharp");
                if (uiInputManagerType != null)
                {
                    var onCancelEarlyEvent = uiInputManagerType.GetEvent("OnCancelEarly",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (onCancelEarlyEvent != null)
                    {
                        // Action<UIInputEventData> 타입의 델리게이트 생성
                        var uiInputEventDataType = System.Type.GetType("UIInputEventData, Assembly-CSharp");
                        if (uiInputEventDataType != null)
                        {
                            var actionType = typeof(System.Action<>).MakeGenericType(uiInputEventDataType);
                            // 델리게이트 생성: OnCancelEarlyHandler를 래핑
                            var methodInfo = typeof(PlayerProficiencyWindowCanvas).GetMethod(nameof(OnCancelEarlyHandler),
                                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (methodInfo != null)
                            {
                                var handler = System.Delegate.CreateDelegate(actionType, this, methodInfo);
                                _cancelEarlyHandlerDelegate = handler;
                                onCancelEarlyEvent.AddEventHandler(null, handler);
#if DEBUG
                                Debug.Log("[PlayerProficiency] UIInputManager.OnCancelEarly 이벤트 구독 완료");
#endif
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] OnCancelEarly 이벤트 구독 오류: {ex.Message}");
            }
            
            // UI 루트가 없으면 생성 (활성 씬은 건드리지 않는다)
            if (!_uiRootCreated || _canvasRoot == null || _canvas == null)
            {
                CreateUIRoot();

                // UI 루트 생성 후 UI 요소들 생성
                if (_canvas != null)
                {
                    CreateUI();
                    // 모든 TextMeshProUGUI에 폰트 적용
                    ApplyFontToAllTexts();
                }
            }
            
            // Canvas가 활성화된 후 다시 한번 설정 확인
            if (_canvas != null)
            {
                _canvas.enabled = true;
                _canvas.gameObject.SetActive(true);
            }
            
            // Canvas를 최상위로 설정
            if (_canvas != null)
            {
                // overrideSorting을 false로 설정 (다른 UI와 정상적으로 상호작용)
                _canvas.overrideSorting = false;
                _canvas.sortingOrder = 5000; // PauseMenu(10000)보다 낮게 설정
#if DEBUG
                Debug.Log($"[PlayerProficiency] Canvas 설정: renderMode={_canvas.renderMode}, sortingOrder={_canvas.sortingOrder}, overrideSorting={_canvas.overrideSorting}");
#endif
            }
            // 선택된 탭을 기본값 "All"로 리셋 (안전장치)
            _selectedTab = "All";
            
            // UI 생성 후 즉시 새로고침 (All 탭이 기본 선택되어 있으므로)
            RefreshUI();
            
            // 추가로 지연 새로고침도 실행 (레이아웃이 완전히 적용되도록)
            StartCoroutine(DelayedRefreshUI());
#if DEBUG
            Debug.Log("[PlayerProficiency] OnOpen() 완료");
#endif
        }
        /// <summary>
        /// UIPanel의 OnClose 오버라이드
        /// </summary>
        protected override void OnClose()
        {
            if (!_isOpen)
                return;
            
            _isOpen = false;
            gameObject.SetActive(false);
            
            // ESC 키 입력 차단 이벤트 구독 해제
            try
            {
                if (_cancelEarlyHandlerDelegate != null)
                {
                    var uiInputManagerType = System.Type.GetType("UIInputManager, Assembly-CSharp");
                    if (uiInputManagerType != null)
                    {
                        var onCancelEarlyEvent = uiInputManagerType.GetEvent("OnCancelEarly",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                        if (onCancelEarlyEvent != null)
                        {
                            onCancelEarlyEvent.RemoveEventHandler(null, _cancelEarlyHandlerDelegate);
                            _cancelEarlyHandlerDelegate = null;
#if DEBUG
                            Debug.Log("[PlayerProficiency] UIInputManager.OnCancelEarly 이벤트 구독 해제 완료");
#endif
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] OnCancelEarly 이벤트 구독 해제 오류: {ex.Message}");
            }
            
            // 선택된 탭을 기본값 "All"로 리셋
            _selectedTab = "All";
            
            // UI 루트 정리
            DestroyUIRoot();
            
            // PauseMenu.onPauseMenuOff 이벤트는 호출하지 않음
            // 우리가 직접 일시정지를 관리하므로 이 이벤트는 필요 없음
            
            // 게임 재개
            if (_previousTimeScale > 0f)
            {
                Time.timeScale = _previousTimeScale;
            }
            else
            {
                Time.timeScale = 1f; // 기본값으로 복원
            }
            
            // PlayerInput 복원
            // 마우스 커서 원래대로 복원
            if (_wasCursorLocked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
        
        /// <summary>
        /// 창 열기 (외부 호출용)
        /// </summary>
        /// <summary>
        /// 창 열기 (외부 호출용)
        /// </summary>
        public void Open()
        {
#if DEBUG
            Debug.Log("[PlayerProficiency] Open() 호출됨");
#endif
            // 직접 OnOpen 호출 (UIPanel의 internal Open 대신)
            OnOpen();
            
            // FadeGroup이 있으면 Show 호출
            if (fadeGroup != null)
            {
                try
                {
                    fadeGroup.Show();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[PlayerProficiency] FadeGroup.Show 오류: {ex.Message}");
                }
            }
        }
        
        /// <summary>
        /// 창 닫기 (외부 호출용)
        /// </summary>
        public new void Close()
        {
            base.Close(); // Close는 public이므로 직접 호출 가능
        }
        
        /// <summary>
        /// 다른 UI가 열려있는지 확인 (퀘스트 창, 상점 창 등)
        /// </summary>
        private bool IsOtherUIOpen()
        {
            try
            {
                // PauseMenu 확인
                var pauseMenuType = System.Type.GetType("PauseMenu, Assembly-CSharp");
                if (pauseMenuType != null)
                {
                    var instanceProperty = pauseMenuType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance != null)
                        {
                            var shownProperty = instance.GetType().GetProperty("Shown");
                            if (shownProperty != null)
                            {
                                var shown = (bool)(shownProperty.GetValue(instance) ?? false);
                                if (shown)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
                
                // OptionsPanel 확인
                var optionsPanelType = System.Type.GetType("Duckov.Options.UI.OptionsPanel, Assembly-CSharp");
                if (optionsPanelType != null)
                {
                    var instanceProperty = optionsPanelType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance != null)
                        {
                            var gameObjectProperty = instance.GetType().GetProperty("gameObject");
                            if (gameObjectProperty != null)
                            {
                                var gameObject = gameObjectProperty.GetValue(instance) as UnityEngine.GameObject;
                                if (gameObject != null && gameObject.activeSelf)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
                
                // ItemOperationMenu 확인
                var itemOperationMenuType = System.Type.GetType("Duckov.UI.ItemOperationMenu, Assembly-CSharp");
                if (itemOperationMenuType != null)
                {
                    var instanceProperty = itemOperationMenuType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance != null)
                        {
                            var gameObjectProperty = instance.GetType().GetProperty("gameObject");
                            if (gameObjectProperty != null)
                            {
                                var gameObject = gameObjectProperty.GetValue(instance) as UnityEngine.GameObject;
                                if (gameObject != null && gameObject.activeSelf)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
                
                // ItemHoveringUI 확인
                var itemHoveringUIType = System.Type.GetType("Duckov.UI.ItemHoveringUI, Assembly-CSharp");
                if (itemHoveringUIType != null)
                {
                    var instanceProperty = itemHoveringUIType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance != null)
                        {
                            var gameObjectProperty = instance.GetType().GetProperty("gameObject");
                            if (gameObjectProperty != null)
                            {
                                var gameObject = gameObjectProperty.GetValue(instance) as UnityEngine.GameObject;
                                if (gameObject != null && gameObject.activeSelf)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
                
                // 다른 높은 sortingOrder를 가진 Canvas 확인 (우리보다 높은 sortingOrder)
                if (_canvas != null)
                {
                    Canvas[] allCanvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
                    foreach (var canvas in allCanvases)
                    {
                        if (canvas != _canvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                        {
                            // overrideSorting이 true이고 sortingOrder가 우리보다 높으면 다른 UI가 열려있는 것으로 간주
                            if (canvas.overrideSorting && canvas.sortingOrder > _canvas.sortingOrder)
                            {
                                // Canvas가 활성화되어 있고 자식이 있으면 열려있는 것으로 간주
                                if (canvas.gameObject.activeSelf && canvas.transform.childCount > 0)
                                {
                                    return true;
                                }
                            }
                            // overrideSorting이 false이지만 sortingOrder가 우리보다 높고 활성화되어 있으면
                            else if (!canvas.overrideSorting && canvas.sortingOrder > _canvas.sortingOrder)
                            {
                                if (canvas.gameObject.activeSelf && canvas.transform.childCount > 0)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] IsOtherUIOpen 오류: {ex.Message}");
            }
            
            return false;
        }
        
        /// <summary>
        /// 탭 클릭 처리
        /// </summary>
        private void OnTabClicked(string tabType)
        {
            _selectedTab = tabType;
            RefreshTabButtons();
            // RefreshGoalGauge(); // 진행률 게이지 제거됨
            RefreshWeaponGrid();
        }
        
        /// <summary>
        /// 탭 버튼 상태 업데이트
        /// </summary>
        private void RefreshTabButtons()
        {
            foreach (var kvp in _tabButtons)
            {
                string tabType = kvp.Key;
                Button button = kvp.Value;
                
                Image buttonImage = button.GetComponent<Image>();
                if (buttonImage != null)
                {
                    buttonImage.color = tabType == _selectedTab ? TAB_ACTIVE_COLOR : TAB_NORMAL_COLOR;
                }
            }
        }
        
        /// <summary>
        /// UI 새로고침 (지연)
        /// </summary>
        private IEnumerator DelayedRefreshUI()
        {
            // 여러 프레임 대기 (레이아웃이 완전히 적용되도록)
            yield return null;
            yield return null;
            
            RefreshWeaponGrid();
            
            // 추가로 한 프레임 더 대기 후 레이아웃 강제 업데이트
            yield return null;
            
            if (_weaponGrid != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_weaponGrid.transform as RectTransform);
                
                if (_weaponGrid.transform.parent != null)
                {
                    var contentFitter = _weaponGrid.transform.parent.GetComponent<ContentSizeFitter>();
                    if (contentFitter != null)
                    {
                        LayoutRebuilder.ForceRebuildLayoutImmediate(_weaponGrid.transform.parent as RectTransform);
                    }
                }
            }
        }
        
        /// <summary>
        /// 무기 그리드 레이아웃 업데이트 (지연)
        /// </summary>
        private IEnumerator DelayedWeaponGridLayoutUpdate()
        {
            // 한 프레임 대기 (카드가 완전히 생성되도록)
            yield return null;
            
            // VerticalLayoutGroup 레이아웃 강제 업데이트
            if (_weaponGrid != null)
            {
                var gridRect = _weaponGrid.transform as RectTransform;
                if (gridRect != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(gridRect);
                }
                
                // ContentSizeFitter 업데이트
                if (_weaponGrid.transform.parent != null)
                {
                    var contentFitter = _weaponGrid.transform.parent.GetComponent<ContentSizeFitter>();
                    if (contentFitter != null)
                    {
                        var contentRect = _weaponGrid.transform.parent as RectTransform;
                        if (contentRect != null)
                        {
                            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                        }
                    }
                }
            }
            
            // 한 프레임 더 대기 후 다시 업데이트
            yield return null;
            
            if (_weaponGrid != null)
            {
                var gridRect = _weaponGrid.transform as RectTransform;
                if (gridRect != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(gridRect);
                }
            }
        }
        
        /// <summary>
        /// 무기 카드 위치 업데이트
        /// </summary>
        private void UpdateWeaponCardPositions()
        {
            if (_weaponGrid == null)
                return;
            
            // Content의 너비 가져오기
            RectTransform? contentRect = null;
            float contentWidth = 0f;
            if (_weaponGrid.transform.parent != null)
            {
                contentRect = _weaponGrid.transform.parent as RectTransform;
                if (contentRect != null)
                {
                    contentWidth = contentRect.rect.width;
                    if (contentWidth <= 0.01f && contentRect.sizeDelta.x > 0.01f)
                    {
                        contentWidth = contentRect.sizeDelta.x;
                    }
                }
            }
            
            // Content 너비가 없으면 Viewport 너비 사용
            float viewportWidth = 0f;
            if (_weaponScrollRect != null && _weaponScrollRect.viewport != null)
            {
                var viewportRect = _weaponScrollRect.viewport as RectTransform;
                if (viewportRect != null)
                {
                    viewportWidth = viewportRect.rect.width;
                    if (contentWidth <= 0.01f)
                    {
                        contentWidth = viewportWidth;
                    }
                }
            }
            
            // Content의 width를 명시적으로 설정 (Viewport의 width 사용)
            if (contentRect != null && contentRect.rect.width <= 0.01f && viewportWidth > 0.01f)
            {
                // Content의 anchor가 (0,1) ~ (1,1)이므로 sizeDelta는 0으로 유지
                // 대신 레이아웃 업데이트를 강제하여 width가 설정되도록 함
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                
                // 레이아웃 업데이트 후 다시 확인
                if (contentRect.rect.width <= 0.01f)
                {
                    // Content의 width가 여전히 0이면 Grid의 width를 확인
                    var gridRect = _weaponGrid.transform as RectTransform;
                    if (gridRect != null)
                    {
                        Canvas.ForceUpdateCanvases();
                        LayoutRebuilder.ForceRebuildLayoutImmediate(gridRect);
                        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                    }
                }
                
                // 최종적으로 contentWidth 업데이트
                contentWidth = contentRect.rect.width;
                if (contentWidth <= 0.01f)
                {
                    contentWidth = viewportWidth;
                }
            }
            
            // 현재 표시된 카드들만 처리
            for (int i = 0; i < _weaponCardObjects.Count; i++)
            {
                var cardObj = _weaponCardObjects[i];
                if (cardObj == null || !cardObj.activeSelf)
                    continue;
                
                var cardRect = cardObj.GetComponent<RectTransform>();
                if (cardRect == null)
                    continue;
                
                // VerticalLayoutGroup이 자동으로 위치를 조정하므로 수동 위치 설정 제거
                // 대신 레이아웃 업데이트만 강제
                // 카드 위치는 VerticalLayoutGroup이 자동으로 계산함
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardRect);
                
                // 카드 크기 확인 및 설정
                if (cardRect.sizeDelta.y <= 0.01f)
                {
                    cardRect.sizeDelta = new Vector2(cardRect.sizeDelta.x, 140f);
                }
                
                // 카드의 width가 0이면 레이아웃 업데이트 강제
                if (cardRect.rect.width <= 0.01f && contentWidth > 0.01f)
                {
                    // VerticalLayoutGroup이 자동으로 width를 설정하도록 강제 업데이트
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(cardRect);
                    
                    // 여전히 width가 0이면 Content의 width를 확인
                    if (cardRect.rect.width <= 0.01f && contentRect != null)
                    {
                        Canvas.ForceUpdateCanvases();
                        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                        LayoutRebuilder.ForceRebuildLayoutImmediate(cardRect);
                    }
                }
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] UpdateWeaponCardPositions: 카드 {i} - anchoredPosition: {cardRect.anchoredPosition}, sizeDelta: {cardRect.sizeDelta}, rect: {cardRect.rect}, contentWidth: {contentWidth}");
#endif
            }
        }
        
        /// <summary>
        /// UI 새로고침
        /// </summary>
        public void RefreshUI()
        {
            RefreshTabButtons(); // 탭 버튼 상태 업데이트
            // RefreshGoalGauge(); // 진행률 게이지 제거됨
            RefreshWeaponGrid();
            RefreshLeftSidebar();
            
            // 세부 정보 뷰가 열려있으면 새로고침
            if (_isDetailViewOpen && _selectedWeaponForDetail != null)
            {
                RefreshDetailView();
            }
        }
        
        /// <summary>
        /// 무기 카드 클릭 이벤트 핸들러
        /// </summary>
        private void OnWeaponCardClicked(Item weapon)
        {
            _selectedWeaponForDetail = weapon;
            _selectedWeaponTypeId = weapon != null ? weapon.TypeID : null;
            _selectedItemStats = null;
            _isDetailViewOpen = true;
            
            // 세부 정보 UI 표시
            ShowDetailView();
        }
        
        /// <summary>
        /// TypeID와 ItemMilestoneStats로 무기 카드 클릭 처리
        /// </summary>
        private void OnWeaponCardClicked(int typeId, GunMaster.Systems.PlayerProficiency.ItemMilestoneStats itemStats)
        {
            // TypeID로 Item 객체 찾기 시도
            Item? weapon = FindItemByTypeId(typeId);
            
            _selectedWeaponForDetail = weapon;
            _selectedWeaponTypeId = typeId;
            _selectedItemStats = itemStats;
            _isDetailViewOpen = true;
            
            // 세부 정보 UI 표시
            ShowDetailView();
        }
        
    }
    
    /// <summary>
    /// ESC 키 입력 처리 컴포넌트
    /// </summary>
    public class PlayerProficiencyWindowInputHandler : MonoBehaviour
    {
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                var window = PlayerProficiencyWindowCanvas.Instance;
                if (window != null && window.IsOpen)
                {
                    window.Close();
                }
            }
        }
    }
    
    /// <summary>
    /// 레벨 툴팁 핸들러 (최고 레벨 호버 시 경험치 보너스 설명 표시)
    /// </summary>
    public class GoalLevelTooltipHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private int _maxLevel;
        private GameObject? _parentPanel;
        private PlayerProficiencyWindowCanvas? _window;
        private GameObject? _tooltipPanel;
        
        public void Initialize(int maxLevel, GameObject parentPanel, PlayerProficiencyWindowCanvas window)
        {
            _maxLevel = maxLevel;
            _parentPanel = parentPanel;
            _window = window;
        }
        
        public void OnPointerEnter(PointerEventData eventData)
        {
            ShowTooltip();
        }
        
        public void OnPointerExit(PointerEventData eventData)
        {
            HideTooltip();
        }
        
        private void ShowTooltip()
        {
            if (_parentPanel == null || _window == null)
                return;
            
            // 기존 툴팁 제거
            HideTooltip();
            
            // 툴팁 패널 생성 (상세 정보창 위에 표시)
            // Canvas의 최상위 레벨에 생성하여 상세 정보창 위에 표시되도록 함
            Canvas canvas = _parentPanel.GetComponentInParent<Canvas>();
            Transform tooltipParent = canvas != null ? canvas.transform : _parentPanel.transform;
            
            _tooltipPanel = new GameObject("LevelTooltip");
            _tooltipPanel.transform.SetParent(tooltipParent, false);
            
            // 상세 정보창의 위치를 기준으로 툴팁 위치 계산
            RectTransform parentRect = _parentPanel.GetComponent<RectTransform>();
            RectTransform tooltipRect = _tooltipPanel.AddComponent<RectTransform>();
            
            if (parentRect != null && canvas != null && canvas.transform is RectTransform canvasRect)
            {
                // 상세 정보창의 우측 상단 위치를 기준으로 툴팁 위치 설정
                Vector3[] parentCorners = new Vector3[4];
                parentRect.GetWorldCorners(parentCorners);
                // parentCorners[1] = 왼쪽 상단, parentCorners[2] = 오른쪽 상단
                Vector2 worldPos = new Vector2(parentCorners[2].x - 20f, parentCorners[2].y - 20f);
                
                Vector2 localPos;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect, 
                    RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, worldPos),
                    canvas.worldCamera,
                    out localPos);
                
                tooltipRect.anchorMin = new Vector2(0.5f, 0.5f);
                tooltipRect.anchorMax = new Vector2(0.5f, 0.5f);
                tooltipRect.pivot = new Vector2(1f, 1f); // 우측 상단 pivot
                tooltipRect.sizeDelta = new Vector2(300f, 100f);
                tooltipRect.anchoredPosition = localPos;
            }
            else
            {
                // 기본 위치 사용
                tooltipRect.anchorMin = new Vector2(1f, 1f);
                tooltipRect.anchorMax = new Vector2(1f, 1f);
                tooltipRect.sizeDelta = new Vector2(300f, 100f);
                tooltipRect.anchoredPosition = new Vector2(-220f, -50f);
            }
            
            // 툴팁을 가장 위에 표시되도록 설정
            _tooltipPanel.transform.SetAsLastSibling();
            
            Image tooltipImage = _tooltipPanel.AddComponent<Image>();
            tooltipImage.color = new Color(0.05f, 0.1f, 0.15f, 0.98f);
            
            // 툴팁 텍스트
            GameObject textObj = new GameObject("TooltipText");
            textObj.transform.SetParent(_tooltipPanel.transform, false);
            
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = new Vector2(-20f, -20f);
            textRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI tooltipText = textObj.AddComponent<TextMeshProUGUI>();
            int bonusLevel = Mathf.Min(_maxLevel / 2, 60);
            tooltipText.text = string.Format(L.UI.TooltipMaxLevel, _maxLevel) + "\n\n" +
                              L.UI.TooltipExpBonus + "\n" +
                              L.UI.TooltipExpBonusHalf + "\n" +
                              L.UI.TooltipExpBonusMax + "\n" +
                              string.Format(L.UI.TooltipExpBonusCurrent, bonusLevel);
            tooltipText.fontSize = 11;
            tooltipText.color = new Color(0.95f, 0.95f, 0.95f, 1f);
            tooltipText.alignment = TextAlignmentOptions.Left;
            tooltipText.enableWordWrapping = true;
        }
        
        private void HideTooltip()
        {
            if (_tooltipPanel != null)
            {
                Destroy(_tooltipPanel);
                _tooltipPanel = null;
            }
        }
        
        private void OnDestroy()
        {
            HideTooltip();
        }
    }
}
