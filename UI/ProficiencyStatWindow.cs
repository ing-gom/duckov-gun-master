using System;
using System.Collections.Generic;
using UnityEngine;
using Duckov.Economy;
using ItemStatsSystem;
using GunMaster.Systems;
using GunMaster.Helpers;
using GunMaster.Settings;
using Ducky.Sdk.Localizations;

namespace GunMaster.UI
{
    /// <summary>
    /// 숙련도 스탯 분배 UI 창
    /// </summary>
    public class ProficiencyStatWindow
    {
        private bool _isOpen = false;
        private Item? _currentItem = null;
        private Vector2 _windowPosition;
        private Vector2 _scrollPosition;
        
        // 기준 해상도 (1920x1080)
        private const float REFERENCE_WIDTH = 1920f;
        private const float REFERENCE_HEIGHT = 1080f;
        
        // 창 크기 및 위치 (기준 해상도 기준)
        private const float BASE_WINDOW_WIDTH = 850f; // 500 -> 850으로 증가
        private const float BASE_WINDOW_HEIGHT = 700f;
        private const float BASE_BUTTON_HEIGHT = 40f;
        private const float BASE_BUTTON_SPACING = 8f;
        private const float BASE_PADDING = 15f;
        private const float BASE_BORDER_RADIUS = 12f;
        private const float BASE_BUTTON_BORDER_RADIUS = 8f;
        
        // 해상도 스케일 팩터 계산
        private float GetScaleFactor()
        {
            float widthScale = Screen.width / REFERENCE_WIDTH;
            float heightScale = Screen.height / REFERENCE_HEIGHT;
            // 너비와 높이 중 작은 값을 사용하여 UI가 화면 밖으로 나가지 않도록 함
            return Mathf.Min(widthScale, heightScale);
        }
        
        // 스케일 적용된 값들
        private float WINDOW_WIDTH => BASE_WINDOW_WIDTH * GetScaleFactor();
        private float WINDOW_HEIGHT => BASE_WINDOW_HEIGHT * GetScaleFactor();
        private float BUTTON_HEIGHT => BASE_BUTTON_HEIGHT * GetScaleFactor();
        private float BUTTON_SPACING => BASE_BUTTON_SPACING * GetScaleFactor();
        private float PADDING => BASE_PADDING * GetScaleFactor();
        private float BORDER_RADIUS => BASE_BORDER_RADIUS * GetScaleFactor();
        private float BUTTON_BORDER_RADIUS => BASE_BUTTON_BORDER_RADIUS * GetScaleFactor();
        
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
        
        // 호버 툴팁 관련
        private int? _hoveredStatHash = null;
        private Vector2 _tooltipPosition = Vector2.zero;
        private bool _isResetButtonHovered = false;
        
        // 색상 정의
        private static readonly Color BACKGROUND_COLOR = new Color(0.082f, 0.173f, 0.251f, 0.98f); // #152C40
        private static readonly Color BUTTON_NORMAL_COLOR = new Color(0.15f, 0.25f, 0.35f, 0.95f);
        private static readonly Color BUTTON_HOVER_COLOR = new Color(0.20f, 0.32f, 0.45f, 0.95f);
        private static readonly Color BUTTON_ACTIVE_COLOR = new Color(0.25f, 0.40f, 0.55f, 0.95f);
        private static readonly Color BUTTON_DISABLED_COLOR = new Color(0.10f, 0.15f, 0.20f, 0.7f);
        private static readonly Color TEXT_COLOR = new Color(0.95f, 0.95f, 0.95f, 1f);
        private static readonly Color HEADER_TEXT_COLOR = new Color(1f, 1f, 1f, 1f);
        private static readonly Color BORDER_COLOR = new Color(0.2f, 0.3f, 0.4f, 0.9f);
        
        // 텍스처 캐시
        private Dictionary<string, Texture2D> _roundedBackgroundTextures = new Dictionary<string, Texture2D>();
        private Texture2D? _windowBackgroundTexture = null;
        
        // 게임 폰트 캐시
        private Font? _gameFont = null;
        private const string PreferredFontName = "jua-regular";
        
        private static ProficiencyStatWindow? _instance;
        public static ProficiencyStatWindow Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new ProficiencyStatWindow();
                }
                return _instance;
            }
        }
        
        /// <summary>
        /// 초기화 (ModBehaviour에서 호출)
        /// </summary>
        public void Initialize()
        {
            // 설정 변경 이벤트 구독
            ProficiencySettings.OnAutoStatAllocationChanged += OnAutoStatAllocationChanged;
            
            // 게임 폰트 로드 시도
            LoadGameFont();
        }
        
        /// <summary>
        /// 게임 폰트 로드 (Jua-Regular 우선)
        /// </summary>
        private void LoadGameFont()
        {
            try
            {
                // 이미 로드되어 있으면 반환
                if (_gameFont != null)
                {
                    return;
                }
                
                // Resources에서 모든 폰트 찾기
                Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
                
                // Jua-Regular 우선 적용
                foreach (var font in allFonts)
                {
                    if (font == null)
                        continue;
                    
                    if (font.name.ToLower().Contains(PreferredFontName))
                    {
                        _gameFont = font;
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] ProficiencyStatWindow: Jua-Regular 폰트 로드 성공: {_gameFont.name}");
#endif
                        return;
                    }
                }
                
                // Jua-Regular를 찾지 못한 경우 첫 번째 폰트 사용
                if (allFonts.Length > 0 && allFonts[0] != null)
                {
                    _gameFont = allFonts[0];
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] ProficiencyStatWindow: Jua-Regular 폰트를 찾지 못해 기본 폰트 사용: {_gameFont.name}");
#endif
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] ProficiencyStatWindow: 사용 가능한 폰트를 찾을 수 없습니다.");
#endif
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ProficiencyStatWindow 게임 폰트 로드 실패: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 자동 스탯 분배 설정 변경 이벤트 핸들러
        /// </summary>
        private void OnAutoStatAllocationChanged(bool value)
        {
            // UI 업데이트는 OnGUI에서 자동으로 반영됨
        }
        
        /// <summary>
        /// 창 열기
        /// </summary>
        public void Open(Item item)
        {
            if (item == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] ProficiencyStatWindow.Open: 아이템이 null입니다.");
#endif
                return;
            }
            
            _currentItem = item;
            _isOpen = true;
            
            // 화면 중앙에서 약간 아래로 창 배치
            _windowPosition = new Vector2(
                (Screen.width - WINDOW_WIDTH) / 2f,
                (Screen.height - WINDOW_HEIGHT) / 2f + 50f // 50픽셀 아래로 이동
            );
            
            _scrollPosition = Vector2.zero;
            
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] ProficiencyStatWindow 열림 - 아이템: {item.DisplayName}");
#endif
        }
        
        /// <summary>
        /// 창 닫기
        /// </summary>
        public void Close()
        {
            _isOpen = false;
            _currentItem = null;
#if DEBUG
            UnityEngine.Debug.Log("[GunMaster] ProficiencyStatWindow 닫힘");
#endif
        }
        
        /// <summary>
        /// 정리 (이벤트 구독 해제)
        /// </summary>
        public void Cleanup()
        {
            ProficiencySettings.OnAutoStatAllocationChanged -= OnAutoStatAllocationChanged;
        }
        
        /// <summary>
        /// 창이 열려있는지 확인
        /// </summary>
        public bool IsOpen => _isOpen;
        
        /// <summary>
        /// OnGUI에서 호출하여 UI 렌더링
        /// </summary>
        public void OnGUI()
        {
            if (!_isOpen || _currentItem == null)
                return;
            
            try
            {
                // 인벤토리나 ItemOperationMenu가 닫혔는지 확인
                CheckAndCloseIfNeeded();
                
                if (!_isOpen)
                    return;
                
                // ESC 키 확인 (OnGUI 레벨에서)
                if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
                {
                    Close();
                    Event.current.Use();
                    return;
                }
                
                // Tab 키 확인 (인벤토리 닫힘 감지)
                if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Tab)
                {
                    Close();
                    Event.current.Use();
                    return;
                }
                
                // 창 배경 그리기 (둥근 모서리)
                Rect windowRect = new Rect(_windowPosition.x, _windowPosition.y, WINDOW_WIDTH, WINDOW_HEIGHT);
                DrawRoundedBackground(windowRect.x, windowRect.y, WINDOW_WIDTH, WINDOW_HEIGHT, BORDER_RADIUS, BACKGROUND_COLOR);
                
                // 테두리 그리기
                DrawRoundedBorder(windowRect.x, windowRect.y, WINDOW_WIDTH, WINDOW_HEIGHT, BORDER_RADIUS, BORDER_COLOR, 2f);
                
                // 창 스타일 설정 (투명 배경으로 설정하여 커스텀 배경이 보이도록)
                GUIStyle windowStyle = new GUIStyle(GUI.skin.window);
                windowStyle.normal.background = CreateSolidColorTexture(new Color(0f, 0f, 0f, 0f)); // 투명 배경
                windowStyle.onNormal.background = windowStyle.normal.background;
                windowStyle.hover.background = windowStyle.normal.background;
                windowStyle.active.background = windowStyle.normal.background;
                windowStyle.focused.background = windowStyle.normal.background;
                windowStyle.border = new RectOffset(0, 0, 0, 0); // 테두리 제거
                
                // 창 그리기
                windowRect = GUI.Window(0, windowRect, DrawWindow, "", windowStyle);
                _windowPosition = new Vector2(windowRect.x, windowRect.y);
                
                // 창 영역 내부의 마우스 이벤트를 차단하여 뒤쪽 요소에 전달되지 않도록 함
                if (windowRect.Contains(Event.current.mousePosition))
                {
                    // 마우스 이벤트 차단
                    if (Event.current.type == EventType.MouseDown || 
                        Event.current.type == EventType.MouseUp || 
                        Event.current.type == EventType.MouseDrag ||
                        Event.current.type == EventType.MouseMove ||
                        Event.current.type == EventType.ScrollWheel)
                    {
                        Event.current.Use();
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencyStatWindow.OnGUI 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 인벤토리나 ItemOperationMenu가 닫혔는지 확인하고 창 닫기
        /// </summary>
        private void CheckAndCloseIfNeeded()
        {
            try
            {
                // ItemOperationMenu.Instance를 확인하여 메뉴가 닫혔는지 확인
                var itemOperationMenuType = Type.GetType("Duckov.UI.ItemOperationMenu, Assembly-CSharp");
                if (itemOperationMenuType != null)
                {
                    var instanceProperty = itemOperationMenuType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance == null)
                        {
                            // ItemOperationMenu가 닫혔으면 창도 닫기
                            Close();
                            return;
                        }
                        
                        // GameObject가 비활성화되었는지 확인
                        var gameObjectProperty = instance.GetType().GetProperty("gameObject");
                        if (gameObjectProperty != null)
                        {
                            var gameObject = gameObjectProperty.GetValue(instance) as UnityEngine.GameObject;
                            if (gameObject != null && !gameObject.activeSelf)
                            {
                                Close();
                                return;
                            }
                        }
                    }
                }
                
                // 인벤토리 UI가 닫혔는지 확인 (ItemHoveringUI 또는 다른 인벤토리 UI)
                var itemHoveringUIType = Type.GetType("Duckov.UI.ItemHoveringUI, Assembly-CSharp");
                if (itemHoveringUIType != null)
                {
                    var instanceProperty = itemHoveringUIType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance == null)
                        {
                            // 인벤토리 UI가 닫혔으면 창도 닫기
                            Close();
                            return;
                        }
                        
                        // GameObject가 비활성화되었는지 확인
                        var gameObjectProperty = instance.GetType().GetProperty("gameObject");
                        if (gameObjectProperty != null)
                        {
                            var gameObject = gameObjectProperty.GetValue(instance) as UnityEngine.GameObject;
                            if (gameObject != null && !gameObject.activeSelf)
                            {
                                Close();
                                return;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] CheckAndCloseIfNeeded 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 단색 텍스처 생성 (배경용)
        /// </summary>
        private Texture2D CreateSolidColorTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
        
        /// <summary>
        /// 둥근 모서리를 가진 배경을 그립니다.
        /// </summary>
        private void DrawRoundedBackground(float x, float y, float width, float height, float cornerRadius, Color backgroundColor)
        {
            // 텍스처 키 생성 (크기와 반경 기반)
            string textureKey = $"{width:F0}_{height:F0}_{cornerRadius:F0}_{backgroundColor.GetHashCode()}";
            
            // 텍스처 캐시 확인
            if (!_roundedBackgroundTextures.ContainsKey(textureKey))
            {
                _roundedBackgroundTextures[textureKey] = CreateRoundedBackgroundTexture((int)width, (int)height, cornerRadius, backgroundColor);
            }
            
            Texture2D bgTexture = _roundedBackgroundTextures[textureKey];
            if (bgTexture != null)
            {
                Rect backgroundRect = new Rect(x, y, width, height);
                GUI.DrawTexture(backgroundRect, bgTexture);
            }
        }
        
        /// <summary>
        /// 둥근 모서리를 가진 테두리를 그립니다.
        /// </summary>
        private void DrawRoundedBorder(float x, float y, float width, float height, float cornerRadius, Color borderColor, float borderWidth)
        {
            // 테두리 텍스처 키 생성
            string borderKey = $"border_{width:F0}_{height:F0}_{cornerRadius:F0}_{borderWidth:F0}_{borderColor.GetHashCode()}";
            
            // 테두리 텍스처 캐시 확인
            if (!_roundedBackgroundTextures.ContainsKey(borderKey))
            {
                _roundedBackgroundTextures[borderKey] = CreateRoundedBorderTexture((int)width, (int)height, cornerRadius, borderColor, borderWidth);
            }
            
            Texture2D borderTexture = _roundedBackgroundTextures[borderKey];
            if (borderTexture != null)
            {
                Rect borderRect = new Rect(x, y, width, height);
                GUI.DrawTexture(borderRect, borderTexture);
            }
        }
        
        /// <summary>
        /// 둥근 모서리를 가진 테두리 텍스처를 생성합니다.
        /// </summary>
        private Texture2D CreateRoundedBorderTexture(int width, int height, float cornerRadius, Color borderColor, float borderWidth)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];
            
            // 모든 픽셀을 투명하게 초기화
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color.clear;
            }
            
            // 모서리 중심점들
            float topLeftX = cornerRadius;
            float topLeftY = cornerRadius;
            float topRightX = width - cornerRadius;
            float topRightY = cornerRadius;
            float bottomLeftX = cornerRadius;
            float bottomLeftY = height - cornerRadius;
            float bottomRightX = width - cornerRadius;
            float bottomRightY = height - cornerRadius;
            
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool isBorder = false;
                    float alpha = 1f;
                    
                    // 모서리 영역 처리
                    if (x < cornerRadius && y < cornerRadius)
                    {
                        // 왼쪽 위 모서리
                        float dx = x - topLeftX;
                        float dy = y - topLeftY;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        
                        if (distance > cornerRadius - borderWidth && distance <= cornerRadius)
                        {
                            isBorder = true;
                            // 부드러운 경계
                            float edgeSoftness = 1f;
                            if (distance > cornerRadius - edgeSoftness)
                            {
                                alpha = 1f - Mathf.Clamp01((distance - (cornerRadius - edgeSoftness)) / edgeSoftness);
                            }
                        }
                    }
                    else if (x >= width - cornerRadius && y < cornerRadius)
                    {
                        // 오른쪽 위 모서리
                        float dx = x - topRightX;
                        float dy = y - topRightY;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        
                        if (distance > cornerRadius - borderWidth && distance <= cornerRadius)
                        {
                            isBorder = true;
                            float edgeSoftness = 1f;
                            if (distance > cornerRadius - edgeSoftness)
                            {
                                alpha = 1f - Mathf.Clamp01((distance - (cornerRadius - edgeSoftness)) / edgeSoftness);
                            }
                        }
                    }
                    else if (x < cornerRadius && y >= height - cornerRadius)
                    {
                        // 왼쪽 아래 모서리
                        float dx = x - bottomLeftX;
                        float dy = y - bottomLeftY;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        
                        if (distance > cornerRadius - borderWidth && distance <= cornerRadius)
                        {
                            isBorder = true;
                            float edgeSoftness = 1f;
                            if (distance > cornerRadius - edgeSoftness)
                            {
                                alpha = 1f - Mathf.Clamp01((distance - (cornerRadius - edgeSoftness)) / edgeSoftness);
                            }
                        }
                    }
                    else if (x >= width - cornerRadius && y >= height - cornerRadius)
                    {
                        // 오른쪽 아래 모서리
                        float dx = x - bottomRightX;
                        float dy = y - bottomRightY;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        
                        if (distance > cornerRadius - borderWidth && distance <= cornerRadius)
                        {
                            isBorder = true;
                            float edgeSoftness = 1f;
                            if (distance > cornerRadius - edgeSoftness)
                            {
                                alpha = 1f - Mathf.Clamp01((distance - (cornerRadius - edgeSoftness)) / edgeSoftness);
                            }
                        }
                    }
                    // 직선 부분 처리
                    else if (y < borderWidth || y >= height - borderWidth || 
                             x < borderWidth || x >= width - borderWidth)
                    {
                        // 모서리 영역이 아닌 직선 부분
                        isBorder = true;
                    }
                    
                    if (isBorder)
                    {
                        Color pixelColor = borderColor;
                        pixelColor.a *= alpha;
                        pixels[y * width + x] = pixelColor;
                    }
                }
            }
            
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
        
        /// <summary>
        /// 둥근 모서리를 가진 배경 텍스처를 생성합니다.
        /// </summary>
        private Texture2D CreateRoundedBackgroundTexture(int width, int height, float cornerRadius, Color backgroundColor)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];
            
            // 모서리 중심점들
            float topLeftX = cornerRadius;
            float topLeftY = cornerRadius;
            float topRightX = width - cornerRadius;
            float topRightY = cornerRadius;
            float bottomLeftX = cornerRadius;
            float bottomLeftY = height - cornerRadius;
            float bottomRightX = width - cornerRadius;
            float bottomRightY = height - cornerRadius;
            
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float minDistance = float.MaxValue;
                    bool isInCorner = false;
                    
                    // 왼쪽 위 모서리
                    if (x < cornerRadius && y < cornerRadius)
                    {
                        float dx = x - topLeftX;
                        float dy = y - topLeftY;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        minDistance = distance;
                        isInCorner = true;
                    }
                    // 오른쪽 위 모서리
                    else if (x >= width - cornerRadius && y < cornerRadius)
                    {
                        float dx = x - topRightX;
                        float dy = y - topRightY;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        minDistance = distance;
                        isInCorner = true;
                    }
                    // 왼쪽 아래 모서리
                    else if (x < cornerRadius && y >= height - cornerRadius)
                    {
                        float dx = x - bottomLeftX;
                        float dy = y - bottomLeftY;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        minDistance = distance;
                        isInCorner = true;
                    }
                    // 오른쪽 아래 모서리
                    else if (x >= width - cornerRadius && y >= height - cornerRadius)
                    {
                        float dx = x - bottomRightX;
                        float dy = y - bottomRightY;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        minDistance = distance;
                        isInCorner = true;
                    }
                    
                    if (isInCorner)
                    {
                        // 모서리 영역: 거리에 따라 알파 조정 (부드러운 곡선)
                        if (minDistance > cornerRadius)
                        {
                            pixels[y * width + x] = Color.clear;
                        }
                        else
                        {
                            // 부드러운 경계 (안티앨리어싱)
                            float edgeSoftness = 2f;
                            float alpha = 1f;
                            if (minDistance > cornerRadius - edgeSoftness)
                            {
                                alpha = 1f - Mathf.Clamp01((minDistance - (cornerRadius - edgeSoftness)) / edgeSoftness);
                            }
                            
                            Color pixelColor = backgroundColor;
                            pixelColor.a *= alpha;
                            pixels[y * width + x] = pixelColor;
                        }
                    }
                    else
                    {
                        // 모서리가 아닌 영역: 배경색으로 채움
                        pixels[y * width + x] = backgroundColor;
                    }
                }
            }
            
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
        
        /// <summary>
        /// 단색 텍스처를 생성합니다.
        /// </summary>
        private Texture2D CreateSolidTexture(int width, int height, Color color)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
        
        /// <summary>
        /// 창 내용 그리기
        /// </summary>
        private void DrawWindow(int windowID)
        {
            try
            {
                // 창 드래그 가능하게 만들기
                GUI.DragWindow(new Rect(0, 0, WINDOW_WIDTH, 35));
                
                if (_currentItem == null)
                {
                    Close();
                    return;
                }
                
                float currentY = PADDING + 5; // 상단 여유 공간 최소화
                
                // 컴팩트한 헤더 영역 (한 줄에 모든 정보 표시)
                DrawCompactHeader(ref currentY);
                
                currentY += 8; // 간격
                
                // 스탯 버튼들 (스크롤 가능)
                float scrollAreaHeight = WINDOW_HEIGHT - currentY - 60; // 하단 버튼 공간 확보
                Rect scrollViewRect = new Rect(PADDING, currentY, WINDOW_WIDTH - PADDING * 2 - 20, scrollAreaHeight);
                Rect scrollContentRect = new Rect(0, 0, WINDOW_WIDTH - PADDING * 2 - 40, 0);
                
                _scrollPosition = GUI.BeginScrollView(scrollViewRect, _scrollPosition, scrollContentRect);
                {
                    float scrollY = 0;
                    DrawStatButtons(ref scrollY);
                    scrollContentRect.height = scrollY;
                }
                GUI.EndScrollView();
                
                currentY += scrollAreaHeight + 10;
                
                // 하단 버튼들
                DrawBottomButtons(currentY);
                
                // 호버 툴팁 그리기
                DrawTooltip();
                DrawResetButtonTooltip();
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ProficiencyStatWindow.DrawWindow 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 컴팩트한 헤더 그리기 (한 줄에 모든 정보 표시)
        /// </summary>
        private void DrawCompactHeader(ref float y)
        {
            if (_currentItem == null)
                return;
            
            var dataManager = WeaponProficiencyDataManager.Instance;
            var fullData = dataManager?.GetRuntimeProficiencyData(_currentItem);
            
            // fullData가 null이어도 기본 정보 표시
            int level = 0;
            int currentXP = 0;
            int baseStatPoints = 0;
            
            // 로켓 타입인지 확인
            bool isRocket = GunHelper.IsRocketWeapon(_currentItem);
            
            if (fullData != null)
            {
                level = WeaponProficiencySystem.GetLevelFromXP(fullData.currentXP, isRocket);
                currentXP = fullData.currentXP;
                baseStatPoints = fullData.statPoints;
            }
            
            // 헤더 배경
            float headerHeight = 55f * GetScaleFactor(); // 스탯 포인트 표시를 위해 약간 증가
            DrawRoundedBackground(PADDING, y, WINDOW_WIDTH - PADDING * 2, headerHeight, 6f, new Color(0.10f, 0.18f, 0.25f, 0.9f));
            
            float currentX = PADDING + 10f;
            
            // 제목 (왼쪽)
            GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = GetScaledFontSize(16);
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.normal.textColor = HEADER_TEXT_COLOR;
            if (_gameFont != null)
            {
                titleStyle.font = _gameFont;
            }
            
            string titleText = L.UI.ProficiencyStatWindowTitle;
            float titleHeight = titleStyle.CalcHeight(new GUIContent(titleText), 1000f);
            Vector2 titleSize = titleStyle.CalcSize(new GUIContent(titleText));
            GUI.Label(new Rect(currentX, y + 5, titleSize.x, titleHeight + 2), titleText, titleStyle);
            currentX += titleSize.x + 15f;
            
            // 아이템 이름 (최대 너비 제한)
            GUIStyle itemStyle = new GUIStyle(GUI.skin.label);
            itemStyle.fontSize = GetScaledFontSize(14);
            itemStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            itemStyle.normal.textColor = TEXT_COLOR;
            itemStyle.clipping = TextClipping.Overflow;
            if (_gameFont != null)
            {
                itemStyle.font = _gameFont;
            }
            
            string itemName = _currentItem.DisplayName ?? "Unknown";
            Vector2 itemSize = itemStyle.CalcSize(new GUIContent(itemName));
            float maxItemWidth = 150f * GetScaleFactor(); // 최대 너비 제한
            if (itemSize.x > maxItemWidth)
            {
                // 텍스트가 길면 줄임
                string truncatedName = itemName;
                while (itemStyle.CalcSize(new GUIContent(truncatedName + "...")).x > maxItemWidth && truncatedName.Length > 1)
                {
                    truncatedName = truncatedName.Substring(0, truncatedName.Length - 1);
                }
                itemName = truncatedName + "...";
                itemSize = itemStyle.CalcSize(new GUIContent(itemName));
            }
            float itemHeight = itemStyle.CalcHeight(new GUIContent(itemName), maxItemWidth);
            GUI.Label(new Rect(currentX, y + 5, Mathf.Min(itemSize.x, maxItemWidth), itemHeight + 2), itemName, itemStyle);
            currentX += Mathf.Min(itemSize.x, maxItemWidth) + 12f;
            
            // 레벨 (Lv.2 형식)
            GUIStyle levelStyle = new GUIStyle(GUI.skin.label);
            levelStyle.fontSize = GetScaledFontSize(13);
            levelStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            levelStyle.normal.textColor = new Color(0.7f, 0.9f, 1f, 1f);
            if (_gameFont != null)
            {
                levelStyle.font = _gameFont;
            }
            
            string levelText = $"Lv.{level}";
            Vector2 levelSize = levelStyle.CalcSize(new GUIContent(levelText));
            float levelHeight = levelStyle.CalcHeight(new GUIContent(levelText), levelSize.x);
            GUI.Label(new Rect(currentX, y + 5, levelSize.x, levelHeight + 2), levelText, levelStyle);
            currentX += levelSize.x + 15f;
            
            // 스탯 포인트 표시 (자유 포인트 포함) - 항상 표시
            int totalFreePoints = GetFreePointsForWeapon(_currentItem); // 목표 달성으로 얻은 총 자유 포인트
            int freePointsUsed = fullData != null ? fullData.freePointsUsed : 0; // 사용한 자유 포인트
            int availableFreePoints = Mathf.Max(0, totalFreePoints - freePointsUsed); // 실제 사용 가능한 자유 포인트
            int totalAvailablePoints = baseStatPoints + availableFreePoints; // 총 잔여 포인트
            
            GUIStyle pointStyle = new GUIStyle(GUI.skin.label);
            pointStyle.fontSize = GetScaledFontSize(13);
            pointStyle.fontStyle = FontStyle.Bold;
            pointStyle.normal.textColor = new Color(0.9f, 0.7f, 0.3f, 1f); // 금색 계열
            if (_gameFont != null)
            {
                pointStyle.font = _gameFont;
            }
            
            // 포인트 표시 형식
            // 총 잔여 포인트 = 레벨 포인트 + (총 자유 포인트 - 사용한 자유 포인트)
            // 표시 형식: "총 잔여 포인트(총 자유 포인트)" - 괄호 안은 총 자유 포인트 (변경 없음)
            // 예: 레벨 포인트 4 + (자유 포인트 20 - 사용 3) = 21(20)
            string pointText;
            
            if (totalFreePoints > 0)
            {
                // 총 자유 포인트가 있으면: "총 잔여 포인트(총 자유 포인트)" 형식
                pointText = string.Format(L.UI.PointsLabelWithFree, totalAvailablePoints, totalFreePoints);
            }
            else
            {
                // 총 자유 포인트가 없으면: "총 잔여 포인트" 형식
                pointText = string.Format(L.UI.PointsLabel, totalAvailablePoints);
            }
            
            Vector2 pointSize = pointStyle.CalcSize(new GUIContent(pointText));
            float pointHeight = pointStyle.CalcHeight(new GUIContent(pointText), pointSize.x);
            GUI.Label(new Rect(currentX, y + 5, pointSize.x, pointHeight + 2), pointText, pointStyle);
            currentX += pointSize.x + 15f;
            
            // 경험치 정보 (함축)
            int xpForNextLevel = level >= 1 ? WeaponProficiencySystem.GetXPForNextLevel(level, isRocket) : WeaponProficiencySystem.GetXPRequiredForLevel(1, isRocket);
            int currentLevelXP = level >= 1 ? WeaponProficiencySystem.GetXPRequiredForLevel(level, isRocket) : 0;
            int currentXPInLevel = Math.Max(0, currentXP - currentLevelXP);
            
            GUIStyle expStyle = new GUIStyle(GUI.skin.label);
            expStyle.fontSize = GetScaledFontSize(12);
            expStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            expStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            if (_gameFont != null)
            {
                expStyle.font = _gameFont;
            }
            
            string expText = $"EXP: {currentXPInLevel}/{xpForNextLevel}";
            Vector2 expSize = expStyle.CalcSize(new GUIContent(expText));
            float expHeight = expStyle.CalcHeight(new GUIContent(expText), expSize.x);
            GUI.Label(new Rect(currentX, y + 5, expSize.x, expHeight + 2), expText, expStyle);
            currentX += expSize.x + 15f;
            
            // 버튼을 그리기 직전에 최신 데이터 다시 가져오기 (저장 후 즉시 반영)
            var latestFullDataForButton = dataManager?.GetRuntimeProficiencyData(_currentItem);
            
            // 현재 모드 결정 (글로벌이면 글로벌 설정 사용)
            int currentMode = -1; // 기본값: 글로벌 설정
            if (latestFullDataForButton != null)
            {
                currentMode = latestFullDataForButton.autoStatAllocationMode;
            }
            
            // UI 표시용 모드 결정 (글로벌이면 글로벌 설정에 따라 표시)
            bool isManualMode;
            if (currentMode == -1)
            {
                // 글로벌 설정 사용 - 글로벌 설정에 따라 표시
                isManualMode = !ProficiencySettings.AutoStatAllocation;
            }
            else
            {
                // 개별 설정 사용
                isManualMode = (currentMode == 0);
            }
            
            // 버튼 크기 계산
            string manualText = L.UI.ManualMode;
            string autoText = L.UI.AutoMode;
            GUIStyle tempStyle = new GUIStyle(GUI.skin.button);
            tempStyle.fontSize = GetScaledFontSize(12);
            Vector2 manualSize = tempStyle.CalcSize(new GUIContent(manualText));
            Vector2 autoSize = tempStyle.CalcSize(new GUIContent(autoText));
            float buttonWidth = Mathf.Max(manualSize.x, autoSize.x) + 20f; // 두 버튼 중 더 큰 너비 사용
            float buttonHeight = Mathf.Max(manualSize.y, autoSize.y) + 8f;
            float buttonSpacing = 5f; // 버튼 간 간격
            float totalButtonsWidth = buttonWidth * 2 + buttonSpacing; // 두 버튼 + 간격
            
            // 화면 밖으로 나가지 않도록 체크
            if (currentX + totalButtonsWidth > WINDOW_WIDTH - PADDING - 10)
            {
                // 두 번째 줄로 이동
                currentX = PADDING + 10f;
                y += Mathf.Max(titleHeight, itemHeight, levelHeight, pointHeight, expHeight, buttonHeight) + 5;
            }
            
            // 수동 버튼 스타일 (활성화/비활성화 상태에 따라 다르게)
            GUIStyle manualButtonStyle = new GUIStyle(GUI.skin.button);
            manualButtonStyle.fontSize = GetScaledFontSize(12);
            manualButtonStyle.fontStyle = FontStyle.Normal;
            if (_gameFont != null)
            {
                manualButtonStyle.font = _gameFont;
            }
            
            if (isManualMode)
            {
                // 활성화된 상태 (수동 모드 선택됨)
                manualButtonStyle.normal.textColor = new Color(1f, 1f, 1f, 1f);
                manualButtonStyle.hover.textColor = new Color(1f, 1f, 1f, 1f);
                manualButtonStyle.active.textColor = new Color(0.9f, 0.9f, 0.9f, 1f);
                manualButtonStyle.normal.background = CreateSolidColorTexture(new Color(0.2f, 0.6f, 0.2f, 0.9f)); // 밝은 녹색
                manualButtonStyle.hover.background = CreateSolidColorTexture(new Color(0.25f, 0.7f, 0.25f, 1f));
                manualButtonStyle.active.background = CreateSolidColorTexture(new Color(0.15f, 0.5f, 0.15f, 0.9f));
            }
            else
            {
                // 비활성화된 상태
                manualButtonStyle.normal.textColor = new Color(0.6f, 0.6f, 0.6f, 1f);
                manualButtonStyle.hover.textColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                manualButtonStyle.active.textColor = new Color(0.5f, 0.5f, 0.5f, 1f);
                manualButtonStyle.normal.background = CreateSolidColorTexture(new Color(0.15f, 0.3f, 0.15f, 0.5f)); // 어두운 녹색
                manualButtonStyle.hover.background = CreateSolidColorTexture(new Color(0.2f, 0.4f, 0.2f, 0.6f));
                manualButtonStyle.active.background = CreateSolidColorTexture(new Color(0.1f, 0.25f, 0.1f, 0.5f));
            }
            
            // 자동 버튼 스타일 (활성화/비활성화 상태에 따라 다르게)
            GUIStyle autoButtonStyle = new GUIStyle(GUI.skin.button);
            autoButtonStyle.fontSize = GetScaledFontSize(12);
            autoButtonStyle.fontStyle = FontStyle.Normal;
            if (_gameFont != null)
            {
                autoButtonStyle.font = _gameFont;
            }
            
            if (!isManualMode)
            {
                // 활성화된 상태 (자동 모드 선택됨)
                autoButtonStyle.normal.textColor = new Color(1f, 1f, 1f, 1f);
                autoButtonStyle.hover.textColor = new Color(1f, 1f, 1f, 1f);
                autoButtonStyle.active.textColor = new Color(0.9f, 0.9f, 0.9f, 1f);
                autoButtonStyle.normal.background = CreateSolidColorTexture(new Color(0.6f, 0.5f, 0.2f, 0.9f)); // 밝은 주황색
                autoButtonStyle.hover.background = CreateSolidColorTexture(new Color(0.7f, 0.6f, 0.25f, 1f));
                autoButtonStyle.active.background = CreateSolidColorTexture(new Color(0.5f, 0.4f, 0.15f, 0.9f));
            }
            else
            {
                // 비활성화된 상태
                autoButtonStyle.normal.textColor = new Color(0.6f, 0.6f, 0.6f, 1f);
                autoButtonStyle.hover.textColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                autoButtonStyle.active.textColor = new Color(0.5f, 0.5f, 0.5f, 1f);
                autoButtonStyle.normal.background = CreateSolidColorTexture(new Color(0.3f, 0.25f, 0.1f, 0.5f)); // 어두운 주황색
                autoButtonStyle.hover.background = CreateSolidColorTexture(new Color(0.4f, 0.35f, 0.15f, 0.6f));
                autoButtonStyle.active.background = CreateSolidColorTexture(new Color(0.25f, 0.2f, 0.08f, 0.5f));
            }
            
            // 수동 버튼 그리기
            Rect manualButtonRect = new Rect(currentX, y + 5, buttonWidth, buttonHeight);
            if (GUI.Button(manualButtonRect, manualText, manualButtonStyle))
            {
                Event.current.Use();
                
                if (dataManager != null && _currentItem != null)
                {
                    var latestFullData = dataManager.GetRuntimeProficiencyData(_currentItem);
                    // 레벨 0인 총기에서도 분배 모드를 설정할 수 있도록 데이터가 없으면 생성
                    if (latestFullData == null)
                    {
                        latestFullData = new WeaponProficiencyFullData
                        {
                            itemId = _currentItem.TypeID,
                            autoStatAllocationMode = -1 // 기본값
                        };
                    }
                    
                    // 수동 모드로 설정 (0)
                    latestFullData.autoStatAllocationMode = 0;
                    dataManager.SaveRuntimeProficiencyData(_currentItem, latestFullData);
                    
                    var verifyData = dataManager.GetRuntimeProficiencyData(_currentItem);
                    int verifyMode = verifyData != null ? verifyData.autoStatAllocationMode : -1;
#if DEBUG
                    UnityEngine.Debug.Log($"[ProficiencyStatWindow] 분배 모드 변경: {_currentItem.DisplayName} -> 수동(0) (저장 후 확인={verifyMode})");
#endif
                }
            }
            
            // 자동 버튼 그리기
            Rect autoButtonRect = new Rect(currentX + buttonWidth + buttonSpacing, y + 5, buttonWidth, buttonHeight);
            if (GUI.Button(autoButtonRect, autoText, autoButtonStyle))
            {
                Event.current.Use();
                
                if (dataManager != null && _currentItem != null)
                {
                    var latestFullData = dataManager.GetRuntimeProficiencyData(_currentItem);
                    // 레벨 0인 총기에서도 분배 모드를 설정할 수 있도록 데이터가 없으면 생성
                    if (latestFullData == null)
                    {
                        latestFullData = new WeaponProficiencyFullData
                        {
                            itemId = _currentItem.TypeID,
                            autoStatAllocationMode = -1 // 기본값
                        };
                    }
                    
                    // 자동 모드로 설정 (1)
                    latestFullData.autoStatAllocationMode = 1;
                    dataManager.SaveRuntimeProficiencyData(_currentItem, latestFullData);
                    
                    var verifyData = dataManager.GetRuntimeProficiencyData(_currentItem);
                    int verifyMode = verifyData != null ? verifyData.autoStatAllocationMode : -1;
#if DEBUG
                    UnityEngine.Debug.Log($"[ProficiencyStatWindow] 분배 모드 변경: {_currentItem.DisplayName} -> 자동(1) (저장 후 확인={verifyMode})");
#endif
                }
            }
            
            // 버튼 다음 위치로 이동
            currentX += totalButtonsWidth + 10f;
            
            // 첫 번째 줄의 최대 높이 계산
            float firstLineHeight = Mathf.Max(titleHeight, itemHeight, levelHeight, pointHeight, expHeight, buttonHeight);
            
            // 두 번째 줄: 상세 정보 (작은 글씨)
            float secondLineY = y + firstLineHeight + 8;
            currentX = PADDING + 10f;
            
            GUIStyle detailStyle = new GUIStyle(GUI.skin.label);
            detailStyle.fontSize = GetScaledFontSize(11);
            detailStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            detailStyle.wordWrap = true;
            if (_gameFont != null)
            {
                detailStyle.font = _gameFont;
            }
            
            string detailText = string.Format(L.UI.TotalExp, currentXP) + " | " + 
                                string.Format(L.UI.ExpToNextLevel, xpForNextLevel - currentXPInLevel);
            float detailHeight = detailStyle.CalcHeight(new GUIContent(detailText), WINDOW_WIDTH - PADDING * 2 - 20);
            GUI.Label(new Rect(currentX, secondLineY, WINDOW_WIDTH - PADDING * 2 - 20, detailHeight + 2), detailText, detailStyle);
            
            y += headerHeight;
        }
        
        /// <summary>
        /// 스탯 포인트 가져오기 (자유 포인트 포함)
        /// </summary>
        private int GetStatPoints(WeaponProficiencyFullData? fullData)
        {
            if (fullData == null)
                return 0;
            
            int basePoints = fullData.statPoints;
            int freePoints = GetFreePointsForWeapon(_currentItem);
            return basePoints + freePoints;
        }
        
        /// <summary>
        /// 기본 스탯 포인트만 가져오기 (자유 포인트 제외)
        /// </summary>
        private int GetBaseStatPoints(WeaponProficiencyFullData? fullData)
        {
            if (fullData == null)
                return 0;
            return fullData.statPoints;
        }
        
        /// <summary>
        /// 무기별 자유 포인트 가져오기 (statBoost + otherGoals 모두 카운트)
        /// </summary>
        private int GetFreePointsForWeapon(Item? weapon)
        {
            if (weapon == null)
                return 0;
            
            try
            {
                string weaponId = weapon.TypeID.ToString();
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
                UnityEngine.Debug.LogError($"[GunMaster] GetFreePointsForWeapon 오류: {ex.Message}");
#endif
                return 0;
            }
        }
        
        /// <summary>
        /// 제목 스타일 가져오기
        /// </summary>
        private GUIStyle GetTitleStyle()
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = GetScaledFontSize(20);
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = HEADER_TEXT_COLOR;
            if (_gameFont != null)
            {
                style.font = _gameFont;
            }
            return style;
        }
        
        /// <summary>
        /// 아이템 이름 스타일 가져오기
        /// </summary>
        private GUIStyle GetItemNameStyle()
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = GetScaledFontSize(22);
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = TEXT_COLOR;
            if (_gameFont != null)
            {
                style.font = _gameFont;
            }
            return style;
        }
        
        /// <summary>
        /// 레벨 스타일 가져오기
        /// </summary>
        private GUIStyle GetLevelStyle()
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = GetScaledFontSize(18);
            style.fontStyle = FontStyle.Normal; // 볼드체 제거
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = TEXT_COLOR;
            if (_gameFont != null)
            {
                style.font = _gameFont;
            }
            return style;
        }
        
        
        /// <summary>
        /// 스탯 버튼들 그리기 (Grid 레이아웃)
        /// </summary>
        private void DrawStatButtons(ref float y)
        {
            if (_currentItem == null)
                return;
            
            // 사용 가능한 스탯 목록 가져오기
            List<int> availableStats = StatBoostSystem.GetAvailableIncreaseStats(_currentItem);
            
            if (availableStats.Count == 0)
            {
                GUIStyle noStatsStyle = new GUIStyle(GUI.skin.label);
                noStatsStyle.alignment = TextAnchor.MiddleCenter;
                noStatsStyle.normal.textColor = TEXT_COLOR;
                noStatsStyle.fontSize = GetScaledFontSize(14);
                if (_gameFont != null)
                {
                    noStatsStyle.font = _gameFont;
                }
                string noStatsText = L.UI.NoStatsAvailable;
                GUI.Label(new Rect(0, y, WINDOW_WIDTH - PADDING * 2 - 40, 30), noStatsText, noStatsStyle);
                y += 35;
                return;
            }
            
            // Grid 레이아웃 설정 (3열로 변경하여 한눈에 보기)
            const int COLUMNS = 3;
            float scale = GetScaleFactor();
            float cardWidth = (WINDOW_WIDTH - PADDING * 2 - 40 * scale - (COLUMNS - 1) * 8f * scale) / COLUMNS; // 카드 너비 (간격 스케일 적용)
            float cardHeight = 95f * scale; // 카드 높이 증가 (텍스트 잘림 방지)
            float cardSpacing = 8f * scale; // 카드 간격
            
            // 데이터 매니저 가져오기
            var dataManager = WeaponProficiencyDataManager.Instance;
            var fullData = dataManager?.GetRuntimeProficiencyData(_currentItem);
            
            // 호버 상태 초기화
            _hoveredStatHash = null;
            _isResetButtonHovered = false;
            
            // Grid로 스탯 카드 그리기
            for (int i = 0; i < availableStats.Count; i++)
            {
                int statHash = availableStats[i];
                int row = i / COLUMNS;
                int col = i % COLUMNS;
                
                float cardX = col * (cardWidth + cardSpacing);
                float cardY = y + row * (cardHeight + cardSpacing);
                
                DrawStatCard(cardX, cardY, cardWidth, cardHeight, statHash, fullData);
            }
            
            // 사용한 높이 계산
            int rows = (availableStats.Count + COLUMNS - 1) / COLUMNS; // 올림 계산
            y += rows * (cardHeight + cardSpacing) - cardSpacing; // 마지막 간격 제거
        }
        
        /// <summary>
        /// 스탯 카드 그리기 (컴팩트 버전)
        /// </summary>
        private void DrawStatCard(float x, float y, float width, float height, int statHash, WeaponProficiencyFullData? fullData)
            {
                string statName = StatLocalizationHelper.GetLocalizedStatName(statHash, _currentItem) ?? $"Stat_{statHash}";
                // 백슬래시 제거
                statName = statName.Replace("\\", "");
                
                // 현재 스탯 강화량 및 투자 정보 가져오기
                float currentBoost = 0f;
                int investmentCount = 0; // 투자 횟수
                
                if (fullData != null)
                {
                    // 투자 횟수 가져오기
                    if (fullData.investedStatPoints != null && fullData.investedStatPoints.ContainsKey(statHash))
                    {
                        investmentCount = fullData.investedStatPoints[statHash];
                    }
                    
                    // 강화량 가져오기
                    if (fullData.statBoosts != null && fullData.statBoosts.ContainsKey(statHash))
                    {
                        currentBoost = fullData.statBoosts[statHash];
                    }
                }
                
                // 다음 투자 비용 계산 (제곱 비용 스탯 고려) - fullData가 null이어도 계산 가능
                var system = WeaponProficiencySystem.Instance;
                int nextInvestmentCount = investmentCount + 1;
                int requiredPoints = system.GetInvestmentCost(nextInvestmentCount, statHash);
                
            // 카드 배경 - 개별 설정 우선, 없으면 글로벌 설정 사용 (수동 분배 모드이거나 잔여 포인트가 있으면 활성화)
            int baseStatPoints = fullData != null ? fullData.statPoints : 0;
            int freePoints = GetFreePointsForWeapon(_currentItem);
            int totalAvailablePoints = baseStatPoints + freePoints; // 실제 사용 가능한 총 포인트
            
            // 개별 설정 확인
            bool autoStatAllocation = ProficiencySettings.AutoStatAllocation;
            if (fullData != null)
            {
                // autoStatAllocationMode: -1 = 글로벌 설정 사용, 0 = 수동 분배, 1 = 자동 분배
                if (fullData.autoStatAllocationMode != -1)
                {
                    autoStatAllocation = (fullData.autoStatAllocationMode == 1);
                }
            }
            bool isEnabled = !autoStatAllocation || totalAvailablePoints > 0;
            Rect cardRect = new Rect(x, y, width, height);
            bool isHovering = cardRect.Contains(Event.current.mousePosition);
            
            // 호버 상태 저장
            if (isHovering)
            {
                _hoveredStatHash = statHash;
                _tooltipPosition = new Vector2(Event.current.mousePosition.x + 10, Event.current.mousePosition.y + 10);
            }
            
            Color cardColor = isEnabled 
                ? (isHovering ? new Color(0.12f, 0.20f, 0.28f, 0.95f) : new Color(0.10f, 0.18f, 0.25f, 0.9f))
                : BUTTON_DISABLED_COLOR;
            
            DrawRoundedBackground(cardRect.x, cardRect.y, cardRect.width, cardRect.height, 6f, cardColor);
            
            // 카드 내부 패딩
            float padding = 6f;
            float currentY = y + padding;
            
            // 스탯 이름 (한 줄, 작은 글씨, 잘림 방지)
            GUIStyle nameStyle = new GUIStyle(GUI.skin.label);
            nameStyle.fontSize = GetScaledFontSize(11);
            nameStyle.fontStyle = FontStyle.Bold;
            nameStyle.normal.textColor = isEnabled ? TEXT_COLOR : new Color(0.6f, 0.6f, 0.6f, 1f);
            nameStyle.wordWrap = true; // wordWrap 활성화
            nameStyle.clipping = TextClipping.Overflow;
            if (_gameFont != null)
            {
                nameStyle.font = _gameFont;
            }
            
            // 이름이 길면 자동 줄바꿈되도록 높이 계산
            float nameAreaWidth = width - padding * 2 - 18; // 아이콘 공간 확보
            float nameHeight = nameStyle.CalcHeight(new GUIContent(statName), nameAreaWidth);
            nameHeight = Mathf.Min(nameHeight, 28f); // 최대 2줄 정도로 제한 (약간 줄임)
            
            GUI.Label(new Rect(x + padding, currentY, nameAreaWidth, nameHeight), statName, nameStyle);
            
            // 정보 아이콘 (이름 옆에 배치)
            Rect infoIconRect = new Rect(x + width - padding - 16, currentY, 14, 14);
            bool isInfoHovering = infoIconRect.Contains(Event.current.mousePosition);
            
            GUIStyle iconStyle = new GUIStyle(GUI.skin.label);
            iconStyle.fontSize = GetScaledFontSize(12);
            iconStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            iconStyle.normal.textColor = isInfoHovering ? new Color(0.7f, 0.9f, 1f, 1f) : new Color(0.6f, 0.6f, 0.6f, 0.8f);
            if (_gameFont != null)
            {
                iconStyle.font = _gameFont;
            }
            
            GUI.Label(infoIconRect, "?", iconStyle);
            
            if (isInfoHovering)
            {
                _hoveredStatHash = statHash;
                _tooltipPosition = new Vector2(infoIconRect.x + infoIconRect.width, infoIconRect.y);
            }
            
            currentY += Mathf.Max(nameHeight, 18f); // 최소 높이 보장
            
            // 강화 수치 (함축)
            GUIStyle boostStyle = new GUIStyle(GUI.skin.label);
            boostStyle.fontSize = GetScaledFontSize(11);
            boostStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            boostStyle.normal.textColor = currentBoost > 0 ? new Color(0.3f, 0.8f, 0.3f, 1f) : new Color(0.7f, 0.7f, 0.7f, 1f);
            if (_gameFont != null)
            {
                boostStyle.font = _gameFont;
            }
            
            // 절대값 스탯인지 확인 (FixedIncrementStats, IntegerStats)
            bool isFixedIncrementStat = StatBoostSystem.FixedIncrementStats.Contains(statHash);
            bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
            bool isAbsoluteValueStat = isFixedIncrementStat || isIntegerStat;
            
            string boostText;
            if (isAbsoluteValueStat)
            {
                // 절대값 스탯: % 표기 없이 표시
                if (isIntegerStat)
                {
                    boostText = currentBoost > 0 ? $"+{(int)currentBoost}" : "+0";
                }
                else
                {
                    // 고정 증가량 스탯 (이동속도, 조준 이동 배율 등)
                    boostText = currentBoost > 0 ? $"+{currentBoost:F3}" : "+0.000";
                }
            }
            else
            {
                // 일반 스탯: % 표기 포함
                boostText = currentBoost > 0 ? $"+{currentBoost:F1}%" : "+0%";
            }
            
            float boostHeight = boostStyle.CalcHeight(new GUIContent(boostText), width - padding * 2);
            GUI.Label(new Rect(x + padding, currentY, width - padding * 2, boostHeight + 2), boostText, boostStyle);
            currentY += boostHeight + 3f;
            
            // 투자 횟수와 다음 투자 비용 (한 줄에)
            GUIStyle infoStyle = new GUIStyle(GUI.skin.label);
            infoStyle.fontSize = GetScaledFontSize(10);
            infoStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            infoStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            if (_gameFont != null)
            {
                infoStyle.font = _gameFont;
            }
            
            string infoText = string.Format(L.UI.StatCardUpgradeCount, investmentCount) + 
                             " | " + 
                             string.Format(L.UI.StatCardRequiredPoints, requiredPoints);
            float infoHeight = infoStyle.CalcHeight(new GUIContent(infoText), width - padding * 2);
            GUI.Label(new Rect(x + padding, currentY, width - padding * 2, infoHeight + 2), infoText, infoStyle);
            currentY += infoHeight + 3f;
            
            // 올리기 버튼 (작게)
            float buttonHeight = 20f * GetScaleFactor();
            float buttonY = y + height - buttonHeight - padding;
            Rect buttonRect = new Rect(x + padding, buttonY, width - padding * 2, buttonHeight);
            
            // 포인트 부족 여부 확인 (자유 포인트 포함한 총 포인트로 체크)
            // 버튼 활성화 조건: 포인트가 충분해야 함 (카드 활성화 여부와 무관하게 포인트만 체크)
            // DrawStatCard 호출 시마다 최신 데이터를 다시 가져와서 확인
            var dataManager = WeaponProficiencyDataManager.Instance;
            var latestFullData = dataManager?.GetRuntimeProficiencyData(_currentItem);
            int latestBaseStatPoints = latestFullData != null ? latestFullData.statPoints : 0;
            int latestTotalFreePoints = GetFreePointsForWeapon(_currentItem); // 목표 달성으로 얻은 총 자유 포인트
            int latestFreePointsUsed = latestFullData != null ? latestFullData.freePointsUsed : 0; // 사용한 자유 포인트
            int latestAvailableFreePoints = Mathf.Max(0, latestTotalFreePoints - latestFreePointsUsed); // 실제 사용 가능한 자유 포인트
            int latestTotalAvailablePoints = latestBaseStatPoints + latestAvailableFreePoints;
            bool canAfford = latestTotalAvailablePoints >= requiredPoints;
            
            bool isButtonHovering = buttonRect.Contains(Event.current.mousePosition);
            Color buttonColor = canAfford
                ? (isButtonHovering ? new Color(0.2f, 0.5f, 0.3f, 0.95f) : new Color(0.15f, 0.4f, 0.25f, 0.95f))
                : BUTTON_DISABLED_COLOR;
            
            DrawRoundedBackground(buttonRect.x, buttonRect.y, buttonRect.width, buttonRect.height, 4f, buttonColor);
            
            GUIStyle buttonTextStyle = new GUIStyle(GUI.skin.label);
            buttonTextStyle.fontSize = GetScaledFontSize(10);
            buttonTextStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            buttonTextStyle.alignment = TextAnchor.MiddleCenter;
            buttonTextStyle.normal.textColor = canAfford ? TEXT_COLOR : new Color(0.6f, 0.6f, 0.6f, 1f);
            if (_gameFont != null)
            {
                buttonTextStyle.font = _gameFont;
            }
            
                bool wasEnabled = GUI.enabled;
            GUI.enabled = canAfford;
            
            if (GUI.Button(buttonRect, "", GUIStyle.none))
            {
#if DEBUG
                UnityEngine.Debug.Log($"[ProficiencyStatWindow] 버튼 클릭 - statHash={statHash}, statName={statName}, canAfford={canAfford}, requiredPoints={requiredPoints}, totalAvailable={latestTotalAvailablePoints}");
#endif
                if (canAfford)
                {
                    OnStatUpgradeClick(statHash, requiredPoints);
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[ProficiencyStatWindow] 버튼 클릭 거부 - 포인트 부족: 필요={requiredPoints}, 보유={latestTotalAvailablePoints}");
#endif
                }
            }
            
            GUI.Label(buttonRect, "↑", buttonTextStyle);
            GUI.enabled = wasEnabled;
        }
        
        /// <summary>
        /// 툴팁 그리기
        /// </summary>
        private void DrawTooltip()
        {
            if (_hoveredStatHash == null || _currentItem == null)
                return;
            
            var dataManager = WeaponProficiencyDataManager.Instance;
            var fullData = dataManager?.GetRuntimeProficiencyData(_currentItem);
            if (fullData == null)
                return;
            
            int statHash = _hoveredStatHash.Value;
            string statName = StatLocalizationHelper.GetLocalizedStatName(statHash, _currentItem) ?? $"Stat_{statHash}";
            // 백슬래시 제거
            statName = statName.Replace("\\", "");
            
            float currentBoost = 0f;
            int investmentCount = 0; // 투자 횟수
            int requiredPoints = 1; // 다음 투자 비용
            
            // 투자 횟수 가져오기
            if (fullData.investedStatPoints != null && fullData.investedStatPoints.ContainsKey(statHash))
            {
                investmentCount = fullData.investedStatPoints[statHash];
            }
            
            // 다음 투자 비용 계산 (제곱 비용 스탯 고려)
            var system = WeaponProficiencySystem.Instance;
            int nextInvestmentCount = investmentCount + 1;
            requiredPoints = system.GetInvestmentCost(nextInvestmentCount, statHash);
            
            // 강화량 가져오기
            if (fullData.statBoosts != null && fullData.statBoosts.ContainsKey(statHash))
            {
                currentBoost = fullData.statBoosts[statHash];
            }
            
            // 절대값 스탯인지 확인 (FixedIncrementStats, IntegerStats)
            bool isFixedIncrementStat = StatBoostSystem.FixedIncrementStats.Contains(statHash);
            bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
            bool isAbsoluteValueStat = isFixedIncrementStat || isIntegerStat;
            
            // 강화량 표시 텍스트 생성
            string boostDisplayText;
            if (isAbsoluteValueStat)
            {
                if (isIntegerStat)
                {
                    boostDisplayText = $"+{(int)currentBoost}";
                }
                else
                {
                    // 고정 증가량 스탯 (이동속도, 조준 이동 배율 등)
                    boostDisplayText = $"+{currentBoost:F3}";
                }
            }
            else
            {
                boostDisplayText = $"+{currentBoost:F1}%";
            }
            
            // 툴팁 내용
            string boostTooltipText;
            if (isAbsoluteValueStat)
            {
                // 정수 스탯 또는 고정 증가량 스탯: % 없이 표시
                // 로컬라이제이션 문자열에서 %를 제거하여 사용
                string baseText = L.UI.StatCardTooltipBoost;
                // "{0:F1}%" 형식을 "{0}"로 변경
                baseText = baseText.Replace("{0:F1}%", "{0}").Replace("{0}%", "{0}");
                boostTooltipText = string.Format(baseText, boostDisplayText);
            }
            else
            {
                // 일반 스탯: % 포함하여 표시
                boostTooltipText = string.Format(L.UI.StatCardTooltipBoost, boostDisplayText);
            }
            
            string tooltipText = $"{statName}\n" +
                                boostTooltipText + "\n" +
                                string.Format(L.UI.StatCardTooltipUpgradeCount, investmentCount) + "\n" +
                                string.Format(L.UI.StatCardTooltipNextCost, requiredPoints);
            
            GUIStyle tooltipStyle = new GUIStyle(GUI.skin.label);
            tooltipStyle.fontSize = GetScaledFontSize(12);
            tooltipStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            tooltipStyle.normal.textColor = TEXT_COLOR;
            tooltipStyle.wordWrap = true;
            tooltipStyle.padding = new RectOffset(8, 8, 6, 6);
            if (_gameFont != null)
            {
                tooltipStyle.font = _gameFont;
            }
            
            Vector2 tooltipSize = tooltipStyle.CalcSize(new GUIContent(tooltipText));
            tooltipSize.x += 16;
            tooltipSize.y += 12;
            
            // 화면 밖으로 나가지 않도록 조정
            float tooltipX = _tooltipPosition.x;
            float tooltipY = _tooltipPosition.y;
            
            if (tooltipX + tooltipSize.x > Screen.width)
            {
                tooltipX = Screen.width - tooltipSize.x - 10;
            }
            if (tooltipY + tooltipSize.y > Screen.height)
            {
                tooltipY = Screen.height - tooltipSize.y - 10;
            }
            
            // 툴팁 배경
            DrawRoundedBackground(tooltipX, tooltipY, tooltipSize.x, tooltipSize.y, 6f, new Color(0.05f, 0.1f, 0.15f, 0.98f));
            DrawRoundedBorder(tooltipX, tooltipY, tooltipSize.x, tooltipSize.y, 6f, BORDER_COLOR, 1.5f);
            
            // 툴팁 텍스트
            GUI.Label(new Rect(tooltipX + 8, tooltipY + 6, tooltipSize.x - 16, tooltipSize.y - 12), tooltipText, tooltipStyle);
        }
        
        /// <summary>
        /// 초기화 버튼 툴팁 표시
        /// </summary>
        private void DrawResetButtonTooltip()
        {
            if (!_isResetButtonHovered)
                return;
            
            // 레벨 및 비용 정보 가져오기
            int level = 1;
            int costPerPoint = 100;
            int totalCost = 0;
            int totalInvestedPoints = 0;
            
            if (_currentItem != null)
            {
                var dataManager = WeaponProficiencyDataManager.Instance;
                var fullData = dataManager?.GetRuntimeProficiencyData(_currentItem);
                if (fullData != null)
                {
                    // 로켓 타입인지 확인
                    bool isRocket = GunHelper.IsRocketWeapon(_currentItem);
                    level = WeaponProficiencySystem.GetLevelFromXP(fullData.currentXP, isRocket);
                    var system = WeaponProficiencySystem.Instance;
                    costPerPoint = system.CalculateResetCostPerPoint(level);
                    totalCost = system.CalculateResetCost(_currentItem);
                    
                    // 투자한 총 포인트 계산
                    if (fullData.investedStatPoints != null)
                    {
                        foreach (var kvp in fullData.investedStatPoints)
                        {
                            int investmentCount = kvp.Value;
                            for (int i = 1; i <= investmentCount; i++)
                            {
                                totalInvestedPoints += i;
                            }
                        }
                    }
                }
            }
            
            // 툴팁 내용
            string tooltipText = L.UI.ResetTooltipTitle + "\n" +
                                L.UI.ResetTooltipDescription + "\n" +
                                string.Format(L.UI.ResetTooltipLevel, level) + "\n" +
                                string.Format(L.UI.ResetTooltipCostPerPoint, costPerPoint);
            
            if (totalInvestedPoints > 0)
            {
                tooltipText += "\n" + string.Format(L.UI.ResetTooltipInvestedPoints, totalInvestedPoints) + "\n" +
                              string.Format(L.UI.ResetTooltipTotalCost, totalCost.ToString("N0"));
            }
            else
            {
                tooltipText += "\n" + L.UI.ResetTooltipNoPoints;
            }
            
            GUIStyle tooltipStyle = new GUIStyle(GUI.skin.label);
            tooltipStyle.fontSize = GetScaledFontSize(12);
            tooltipStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            tooltipStyle.normal.textColor = TEXT_COLOR;
            tooltipStyle.wordWrap = true;
            tooltipStyle.padding = new RectOffset(8, 8, 6, 6);
            if (_gameFont != null)
            {
                tooltipStyle.font = _gameFont;
            }
            
            Vector2 tooltipSize = tooltipStyle.CalcSize(new GUIContent(tooltipText));
            tooltipSize.x += 16;
            tooltipSize.y += 12;
            
            // 화면 밖으로 나가지 않도록 조정
            float tooltipX = _tooltipPosition.x;
            float tooltipY = _tooltipPosition.y;
            
            if (tooltipX + tooltipSize.x > Screen.width)
            {
                tooltipX = Screen.width - tooltipSize.x - 10;
            }
            if (tooltipY + tooltipSize.y > Screen.height)
            {
                tooltipY = Screen.height - tooltipSize.y - 10;
            }
            
            // 툴팁 배경
            DrawRoundedBackground(tooltipX, tooltipY, tooltipSize.x, tooltipSize.y, 6f, new Color(0.05f, 0.1f, 0.15f, 0.98f));
            DrawRoundedBorder(tooltipX, tooltipY, tooltipSize.x, tooltipSize.y, 6f, BORDER_COLOR, 1.5f);
            
            // 툴팁 텍스트
            GUI.Label(new Rect(tooltipX + 8, tooltipY + 6, tooltipSize.x - 16, tooltipSize.y - 12), tooltipText, tooltipStyle);
        }
        
        /// <summary>
        /// 스탯 업그레이드 버튼 클릭 핸들러
        /// </summary>
        private void OnStatUpgradeClick(int statHash, int requiredPoints)
        {
#if DEBUG
            UnityEngine.Debug.Log($"[ProficiencyStatWindow] OnStatUpgradeClick 시작 - statHash={statHash}, requiredPoints={requiredPoints}");
#endif
            
            if (_currentItem == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[ProficiencyStatWindow] OnStatUpgradeClick: _currentItem이 null입니다.");
#endif
                Duckov.UI.NotificationText.Push(L.UI.NotificationItemNotFound);
                return;
            }

            // 수동 분배 모드가 활성화되어 있지 않고 잔여 포인트가 없으면 투자 불가
            var dataManager = WeaponProficiencyDataManager.Instance;
            var fullData = dataManager.GetRuntimeProficiencyData(_currentItem);
            int baseStatPoints = fullData != null ? fullData.statPoints : 0;
            int totalFreePoints = GetFreePointsForWeapon(_currentItem); // 목표 달성으로 얻은 총 자유 포인트
            int freePointsUsed = fullData != null ? fullData.freePointsUsed : 0; // 사용한 자유 포인트
            int availableFreePoints = Mathf.Max(0, totalFreePoints - freePointsUsed); // 실제 사용 가능한 자유 포인트
            int totalAvailablePoints = baseStatPoints + availableFreePoints; // 자유 포인트 포함한 총 포인트
            
            // 개별 설정 확인
            bool autoStatAllocation = ProficiencySettings.AutoStatAllocation;
            if (fullData != null)
            {
                // autoStatAllocationMode: -1 = 글로벌 설정 사용, 0 = 수동 분배, 1 = 자동 분배
                if (fullData.autoStatAllocationMode != -1)
                {
                    autoStatAllocation = (fullData.autoStatAllocationMode == 1);
                }
            }
            
#if DEBUG
            UnityEngine.Debug.Log($"[ProficiencyStatWindow] OnStatUpgradeClick 포인트 확인 - baseStatPoints={baseStatPoints}, totalFreePoints={totalFreePoints}, freePointsUsed={freePointsUsed}, availableFreePoints={availableFreePoints}, totalAvailable={totalAvailablePoints}, requiredPoints={requiredPoints}, AutoStatAllocation={autoStatAllocation} (개별모드={fullData?.autoStatAllocationMode ?? -1})");
#endif
            
            // 자동 분배 모드일 때: 레벨 포인트와 사용 가능한 자유 포인트가 모두 없으면 투자 불가
            // 단, 사용 가능한 자유 포인트만 있어도 투자 가능 (레벨 0일 때도 마일스톤 포인트만으로 투자 가능)
            // 예: 레벨 0, 자유 포인트 20, 사용한 자유 포인트 0 → totalAvailablePoints = 0 + 20 = 20 → 투자 가능
            if (autoStatAllocation && baseStatPoints <= 0 && availableFreePoints <= 0)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[ProficiencyStatWindow] OnStatUpgradeClick: 자동 분배 모드이고 포인트가 없어 투자 불가");
#endif
                Duckov.UI.NotificationText.Push(L.UI.NotificationAutoModeCannotInvest);
                return;
            }
            
            // 투자 가능 여부 재확인 (자유 포인트 포함) - 레벨 포인트가 0이어도 자유 포인트만으로 투자 가능
            if (totalAvailablePoints < requiredPoints)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[ProficiencyStatWindow] OnStatUpgradeClick: 포인트 부족 - 필요={requiredPoints}, 보유={totalAvailablePoints}");
#endif
                Duckov.UI.NotificationText.Push(L.UI.NotificationStatUpgradeFailed);
                return;
            }

            var system = WeaponProficiencySystem.Instance;
#if DEBUG
            UnityEngine.Debug.Log($"[ProficiencyStatWindow] OnStatUpgradeClick: InvestStatPoint 호출 전 - statHash={statHash}, requiredPoints={requiredPoints}");
#endif
            // 표시·가능 여부에 쓴 필요 포인트를 그대로 전달하여 실제 차감도 동일하게 적용
            bool success = system.InvestStatPoint(_currentItem, statHash, requiredPoints);
            
#if DEBUG
            UnityEngine.Debug.Log($"[ProficiencyStatWindow] OnStatUpgradeClick: InvestStatPoint 결과 - success={success}, statHash={statHash}");
#endif
            
            if (success)
            {
                Duckov.UI.NotificationText.Push(string.Format(L.UI.NotificationStatUpgradeSuccess, requiredPoints));
            }
            else
            {
                Duckov.UI.NotificationText.Push(L.UI.NotificationStatUpgradeFailed);
            }
        }
        
        
        /// <summary>
        /// 하단 버튼들 그리기
        /// </summary>
        private void DrawBottomButtons(float y)
        {
            float buttonWidth = (WINDOW_WIDTH - PADDING * 3) / 2f;
            float buttonHeight = 38f * GetScaleFactor();
            float buttonY = WINDOW_HEIGHT - buttonHeight - 15;
            float buttonSpacing = 10f;
            
            bool wasEnabled = GUI.enabled;
            
            // 초기화 버튼 (자동 분배가 활성화되어 있으면 비활성화) - 개별 설정 우선
            bool autoStatAllocation = ProficiencySettings.AutoStatAllocation;
            if (_currentItem != null)
            {
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager != null)
                {
                    var fullData = dataManager.GetRuntimeProficiencyData(_currentItem);
                    if (fullData != null)
                    {
                        // autoStatAllocationMode: -1 = 글로벌 설정 사용, 0 = 수동 분배, 1 = 자동 분배
                        if (fullData.autoStatAllocationMode != -1)
                        {
                            autoStatAllocation = (fullData.autoStatAllocationMode == 1);
                        }
                    }
                }
            }
            bool resetEnabled = !autoStatAllocation;
            
            // 초기화 비용 확인
            int resetCost = 0;
            bool canAfford = true;
            if (resetEnabled && _currentItem != null)
            {
                var system = WeaponProficiencySystem.Instance;
                resetCost = system.CalculateResetCost(_currentItem);
                if (resetCost > 0)
                {
#if !DEBUG
                    float playerMoney = GetPlayerMoney();
                    canAfford = playerMoney >= resetCost;
                    resetEnabled = resetEnabled && canAfford;
#endif
                }
            }
            
            GUI.enabled = resetEnabled;
            
            Rect resetButtonRect = new Rect(PADDING, buttonY, buttonWidth, buttonHeight);
            bool isResetHovering = resetButtonRect.Contains(Event.current.mousePosition);
            _isResetButtonHovered = isResetHovering && resetEnabled;
            
            // 초기화 버튼 호버 시 툴팁 위치 설정 (마우스 위쪽에 표시)
            if (_isResetButtonHovered)
            {
                // 툴팁 크기를 먼저 계산하여 위치 결정 (실제 툴팁 텍스트와 동일하게 계산)
                int level = 1;
                int costPerPoint = 100;
                int totalCost = 0;
                int totalInvestedPoints = 0;
                
                if (_currentItem != null)
                {
                    var dataManager = WeaponProficiencyDataManager.Instance;
                    var fullData = dataManager?.GetRuntimeProficiencyData(_currentItem);
                    if (fullData != null)
                    {
                        // 로켓 타입인지 확인
                        bool isRocket = GunHelper.IsRocketWeapon(_currentItem);
                        level = WeaponProficiencySystem.GetLevelFromXP(fullData.currentXP, isRocket);
                        var system = WeaponProficiencySystem.Instance;
                        costPerPoint = system.CalculateResetCostPerPoint(level);
                        totalCost = system.CalculateResetCost(_currentItem);
                        
                        if (fullData.investedStatPoints != null)
                        {
                            foreach (var kvp in fullData.investedStatPoints)
                            {
                                int investmentCount = kvp.Value;
                                for (int i = 1; i <= investmentCount; i++)
                                {
                                    totalInvestedPoints += i;
                                }
                            }
                        }
                    }
                }
                
                string tooltipText = L.UI.ResetTooltipTitle + "\n" +
                                    L.UI.ResetTooltipDescription + "\n" +
                                    string.Format(L.UI.ResetTooltipLevel, level) + "\n" +
                                    string.Format(L.UI.ResetTooltipCostPerPoint, costPerPoint);
                
                if (totalInvestedPoints > 0)
                {
                    tooltipText += "\n" + string.Format(L.UI.ResetTooltipInvestedPoints, totalInvestedPoints) + "\n" +
                                  string.Format(L.UI.ResetTooltipTotalCost, totalCost.ToString("N0"));
                }
                else
                {
                    tooltipText += "\n" + L.UI.ResetTooltipNoPoints;
                }
                
                GUIStyle tempStyle = new GUIStyle(GUI.skin.label);
                tempStyle.fontSize = GetScaledFontSize(12);
                tempStyle.wordWrap = true;
                tempStyle.padding = new RectOffset(8, 8, 6, 6);
                Vector2 tooltipSize = tempStyle.CalcSize(new GUIContent(tooltipText));
                tooltipSize.x += 16;
                tooltipSize.y += 12;
                
                // 마우스 위쪽에 표시 (마우스 Y 위치에서 툴팁 높이만큼 빼기)
                float tooltipX = Event.current.mousePosition.x - tooltipSize.x / 2;
                float tooltipY = Event.current.mousePosition.y - tooltipSize.y - 10;
                
                // 화면 밖으로 나가지 않도록 조정
                if (tooltipX < 10)
                    tooltipX = 10;
                if (tooltipX + tooltipSize.x > Screen.width - 10)
                    tooltipX = Screen.width - tooltipSize.x - 10;
                if (tooltipY < 10)
                    tooltipY = Event.current.mousePosition.y + 30; // 위쪽 공간이 부족하면 아래쪽에 표시
                
                _tooltipPosition = new Vector2(tooltipX, tooltipY);
            }
            
            Color resetButtonColor = resetEnabled 
                ? (isResetHovering ? new Color(0.7f, 0.4f, 0.2f, 0.95f) : new Color(0.6f, 0.35f, 0.15f, 0.95f))
                : BUTTON_DISABLED_COLOR;
            
            DrawRoundedBackground(resetButtonRect.x, resetButtonRect.y, resetButtonRect.width, resetButtonRect.height, BUTTON_BORDER_RADIUS, resetButtonColor);
            
            GUIStyle resetButtonStyle = new GUIStyle(GUI.skin.label);
            resetButtonStyle.fontSize = GetScaledFontSize(15);
            resetButtonStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            resetButtonStyle.alignment = TextAnchor.MiddleCenter;
            resetButtonStyle.normal.textColor = resetEnabled ? TEXT_COLOR : new Color(0.6f, 0.6f, 0.6f, 1f);
            if (_gameFont != null)
            {
                resetButtonStyle.font = _gameFont;
            }
            
            if (GUI.Button(resetButtonRect, "", GUIStyle.none))
            {
                if (resetEnabled)
                {
                    OnResetButtonClick();
                }
            }
            
            // 버튼 텍스트 (비용 표시)
            string resetButtonText = L.UI.ResetButton;
            if (resetCost > 0)
            {
                resetButtonText += string.Format(L.UI.ResetButtonCost, resetCost);
            }
            if (!canAfford && resetCost > 0)
            {
                resetButtonText += L.UI.ResetButtonNotEnoughMoney;
            }
            
            GUI.Label(resetButtonRect, resetButtonText, resetButtonStyle);
            
            GUI.enabled = wasEnabled; // 원래 상태로 복원
            
            // 닫기 버튼 (항상 활성화)
            Rect closeButtonRect = new Rect(PADDING * 2 + buttonWidth + buttonSpacing, buttonY, buttonWidth, buttonHeight);
            bool isCloseHovering = closeButtonRect.Contains(Event.current.mousePosition);
            
            Color closeButtonColor = isCloseHovering 
                ? new Color(0.4f, 0.2f, 0.2f, 0.95f) 
                : new Color(0.35f, 0.15f, 0.15f, 0.95f);
            
            DrawRoundedBackground(closeButtonRect.x, closeButtonRect.y, closeButtonRect.width, closeButtonRect.height, BUTTON_BORDER_RADIUS, closeButtonColor);
            
            GUIStyle closeButtonStyle = new GUIStyle(GUI.skin.label);
            closeButtonStyle.fontSize = GetScaledFontSize(15);
            closeButtonStyle.fontStyle = FontStyle.Normal; // 볼드체 제거
            closeButtonStyle.alignment = TextAnchor.MiddleCenter;
            closeButtonStyle.normal.textColor = TEXT_COLOR;
            if (_gameFont != null)
            {
                closeButtonStyle.font = _gameFont;
            }
            
            if (GUI.Button(closeButtonRect, "", GUIStyle.none))
            {
                Close();
            }
            GUI.Label(closeButtonRect, L.UI.CloseButton1, closeButtonStyle);
        }
        
        /// <summary>
        /// 초기화 버튼 클릭 핸들러
        /// </summary>
        private void OnResetButtonClick()
        {
            if (_currentItem == null)
            {
                Duckov.UI.NotificationText.Push(L.UI.NotificationItemNotFound);
                return;
            }

            var system = WeaponProficiencySystem.Instance;
            
            // 초기화 비용 확인
            int resetCost = system.CalculateResetCost(_currentItem);
            if (resetCost > 0)
            {
                // 돈 체크 (디버그 모드에서도 실제로 체크)
                float playerMoney = GetPlayerMoney();
                if (playerMoney < resetCost)
                {
                    Duckov.UI.NotificationText.Push(string.Format(L.UI.NotificationNotEnoughMoney, resetCost, playerMoney.ToString("F0")));
                    return;
                }
            }
            
            int refundedPoints = system.ResetStatPoints(_currentItem);
            
            if (refundedPoints > 0)
            {
                if (resetCost > 0)
                {
                    Duckov.UI.NotificationText.Push(string.Format(L.UI.NotificationResetSuccessWithCost, refundedPoints, resetCost));
                }
                else
                {
                    Duckov.UI.NotificationText.Push(string.Format(L.UI.NotificationResetSuccess, refundedPoints));
                }
            }
            else if (refundedPoints == -1)
            {
                Duckov.UI.NotificationText.Push(L.UI.NotificationResetFailed);
            }
            else
            {
                Duckov.UI.NotificationText.Push(L.UI.NotificationResetNoPoints);
            }
        }
        
        /// <summary>
        /// 플레이어 돈 가져오기 (UI용)
        /// </summary>
        private float GetPlayerMoney()
        {
            try
            {
                // EconomyManager 사용 (정적 속성 Money 사용)
                if (EconomyManager.Instance != null)
                {
                    long money = EconomyManager.Money;
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] GetPlayerMoney (UI): EconomyManager.Money = {money}원");
#endif
                    return (float)money;
                }
                
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] GetPlayerMoney (UI): EconomyManager.Instance가 null입니다.");
#endif
                
                return 0f;
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] GetPlayerMoney (UI) 오류: {ex.Message}\n{ex.StackTrace}");
#endif
                return 0f;
            }
        }
    }
}

