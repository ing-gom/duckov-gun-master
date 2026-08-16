using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;
using GunMaster.Systems.PlayerProficiency;

namespace GunMaster.UI
{
    /// <summary>
    /// 플레이어 귀속 숙련도 UI 창
    /// 탭 기반 UI로 총기별 숙련도 정보를 표시합니다.
    /// </summary>
    public class PlayerProficiencyWindow
    {
        private bool _isOpen = false;
        private Vector2 _windowPosition;
        private Vector2 _scrollPosition;
        private string _selectedTab = "All";
        private string _searchText = "";
        
        // 창 크기 및 위치
        private const float WINDOW_WIDTH = 1000f;
        private const float WINDOW_HEIGHT = 700f;
        private const float PADDING = 15f;
        private const float BORDER_RADIUS = 12f;
        
        // 색상 정의
        private static readonly Color BACKGROUND_COLOR = new Color(0.082f, 0.173f, 0.251f, 0.98f);
        private static readonly Color TAB_NORMAL_COLOR = new Color(0.15f, 0.25f, 0.35f, 0.95f);
        private static readonly Color TAB_ACTIVE_COLOR = new Color(0.25f, 0.40f, 0.55f, 0.95f);
        private static readonly Color TEXT_COLOR = new Color(0.95f, 0.95f, 0.95f, 1f);
        private static readonly Color BORDER_COLOR = new Color(0.2f, 0.3f, 0.4f, 0.9f);
        
        // 총기 타입 목록
        private static readonly string[] WEAPON_TYPES = new[]
        {
            "All", "PST", "SMG", "AR", "BR", "SNP", "SHT", "MAG", "PWS", "ARR", "Rocket", "Melee", "ETC"
        };
        
        private static PlayerProficiencyWindow? _instance;
        public static PlayerProficiencyWindow Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new PlayerProficiencyWindow();
                }
                return _instance;
            }
        }
        
        public bool IsOpen => _isOpen;
        
        /// <summary>
        /// 창 열기
        /// </summary>
        public void Open()
        {
            _isOpen = true;
            _windowPosition = new Vector2(
                (Screen.width - WINDOW_WIDTH) / 2f,
                (Screen.height - WINDOW_HEIGHT) / 2f
            );
            _searchText = "";
        }
        
        /// <summary>
        /// 창 닫기
        /// </summary>
        public void Close()
        {
            _isOpen = false;
        }
        
        /// <summary>
        /// OnGUI에서 호출하여 UI 렌더링
        /// </summary>
        public void OnGUI()
        {
            if (!_isOpen)
                return;
            
            try
            {
                // ESC 키 확인
                if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
                {
                    Close();
                    Event.current.Use();
                    return;
                }
                
                // 창 배경 그리기
                Rect windowRect = new Rect(_windowPosition.x, _windowPosition.y, WINDOW_WIDTH, WINDOW_HEIGHT);
                DrawRoundedBackground(windowRect.x, windowRect.y, WINDOW_WIDTH, WINDOW_HEIGHT, BORDER_RADIUS, BACKGROUND_COLOR);
                DrawRoundedBorder(windowRect.x, windowRect.y, WINDOW_WIDTH, WINDOW_HEIGHT, BORDER_RADIUS, BORDER_COLOR, 2f);
                
                // 창 스타일 설정
                GUIStyle windowStyle = new GUIStyle(GUI.skin.window);
                windowStyle.normal.background = CreateSolidColorTexture(new Color(0f, 0f, 0f, 0f));
                windowStyle.border = new RectOffset(0, 0, 0, 0);
                
                // 창 그리기
                windowRect = GUI.Window(0, windowRect, DrawWindow, "플레이어 귀속 숙련도", windowStyle);
                _windowPosition = new Vector2(windowRect.x, windowRect.y);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] UI 렌더링 오류: {ex}");
            }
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
                
                float currentY = PADDING + 35;
                
                // 자유 포인트 표시
                DrawFreePointsInfo(ref currentY);
                currentY += 10;
                
                // 탭 영역
                DrawTabs(ref currentY);
                currentY += 10;
                
                // 검색 영역
                DrawSearchArea(ref currentY);
                currentY += 10;
                
                // 그리드 영역 (스크롤 가능)
                float gridAreaHeight = WINDOW_HEIGHT - currentY - 100; // 하단 공간 확보
                Rect scrollViewRect = new Rect(PADDING, currentY, WINDOW_WIDTH - PADDING * 2 - 20, gridAreaHeight);
                Rect scrollContentRect = new Rect(0, 0, WINDOW_WIDTH - PADDING * 2 - 40, 0);
                
                _scrollPosition = GUI.BeginScrollView(scrollViewRect, _scrollPosition, scrollContentRect);
                {
                    float scrollY = 0;
                    DrawWeaponGrid(ref scrollY);
                    scrollContentRect.height = scrollY;
                }
                GUI.EndScrollView();
                
                currentY += gridAreaHeight + 10;
                
                // 목표 진행도 패널 (왼쪽)
                DrawGoalProgressPanel(PADDING, currentY);
                
                // 최고 데미지 기록 패널 (오른쪽)
                DrawMaxDamagePanel(currentY);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] DrawWindow 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 자유 포인트 정보 표시
        /// </summary>
        private void DrawFreePointsInfo(ref float y)
        {
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return;
            
            var freePointSystem = system.GetFreePointSystem();
            int freePoints = freePointSystem.GetFreePoints();
            int maxFreePoints = freePointSystem.GetMaxFreePoints();
            
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 16;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = TEXT_COLOR;
            
            GUI.Label(new Rect(PADDING, y, WINDOW_WIDTH - PADDING * 2, 25), 
                $"자유 포인트: {freePoints} / {maxFreePoints}", style);
            
            y += 25;
        }
        
        /// <summary>
        /// 탭 영역 그리기
        /// </summary>
        private void DrawTabs(ref float y)
        {
            float tabWidth = (WINDOW_WIDTH - PADDING * 2) / WEAPON_TYPES.Length;
            float tabHeight = 30f;
            
            for (int i = 0; i < WEAPON_TYPES.Length; i++)
            {
                string tabName = WEAPON_TYPES[i];
                bool isActive = _selectedTab == tabName;
                
                Color tabColor = isActive ? TAB_ACTIVE_COLOR : TAB_NORMAL_COLOR;
                Rect tabRect = new Rect(PADDING + i * tabWidth, y, tabWidth, tabHeight);
                
                DrawRoundedBackground(tabRect.x, tabRect.y, tabRect.width, tabRect.height, 4f, tabColor);
                
                GUIStyle tabStyle = new GUIStyle(GUI.skin.button);
                tabStyle.normal.textColor = TEXT_COLOR;
                tabStyle.fontSize = 12;
                
                if (GUI.Button(tabRect, tabName, tabStyle))
                {
                    _selectedTab = tabName;
                }
            }
            
            y += tabHeight;
        }
        
        /// <summary>
        /// 검색 영역 그리기
        /// </summary>
        private void DrawSearchArea(ref float y)
        {
            GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.normal.textColor = TEXT_COLOR;
            labelStyle.fontSize = 12;
            
            GUI.Label(new Rect(PADDING, y, 60, 20), "검색:", labelStyle);
            
            _searchText = GUI.TextField(new Rect(PADDING + 65, y, 200, 20), _searchText);
            
            y += 25;
        }
        
        /// <summary>
        /// 무기 그리드 그리기
        /// </summary>
        private void DrawWeaponGrid(ref float y)
        {
            try
            {
                // 플레이어의 모든 무기 가져오기
                var weapons = GetAllPlayerWeapons();
                
                // 필터링 (타입, 검색어)
                var filteredWeapons = PlayerProficiencyUIHelper.FilterWeaponsByType(weapons, _selectedTab);
                filteredWeapons = PlayerProficiencyUIHelper.FilterWeaponsBySearch(filteredWeapons, _searchText);
                
                if (filteredWeapons.Count == 0)
                {
                    GUIStyle style = new GUIStyle(GUI.skin.label);
                    style.normal.textColor = TEXT_COLOR;
                    style.fontSize = 14;
                    style.alignment = TextAnchor.MiddleCenter;
                    
                    GUI.Label(new Rect(PADDING, y, WINDOW_WIDTH - PADDING * 2, 30), 
                        "표시할 무기가 없습니다.", style);
                    y += 40;
                    return;
                }
                
                // 그리드 레이아웃 설정
                float cardWidth = 150f;
                float cardHeight = 140f; // 아이콘 추가로 높이 증가
                int cardsPerRow = Mathf.FloorToInt((WINDOW_WIDTH - PADDING * 2 - 20) / (cardWidth + 10));
                if (cardsPerRow < 1) cardsPerRow = 1;
                
                float startX = PADDING;
                float currentX = startX;
                int currentRow = 0;
                
                foreach (var weapon in filteredWeapons)
                {
                    if (weapon == null)
                        continue;
                    
                    // 행 변경
                    if (currentRow > 0 && currentRow % cardsPerRow == 0)
                    {
                        currentX = startX;
                        y += cardHeight + 10;
                    }
                    
                    // 무기 카드 그리기
                    DrawWeaponCard(currentX, y, cardWidth, cardHeight, weapon);
                    
                    currentX += cardWidth + 10;
                    currentRow++;
                }
                
                // 마지막 행 높이 추가
                if (filteredWeapons.Count > 0)
                {
                    y += cardHeight + 10;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] DrawWeaponGrid 오류: {ex}");
                y += 30;
            }
        }
        
        /// <summary>
        /// 무기 카드 그리기
        /// </summary>
        private void DrawWeaponCard(float x, float y, float width, float height, Item weapon)
        {
            try
            {
                // 카드 배경
                DrawRoundedBackground(x, y, width, height, 6f, TAB_NORMAL_COLOR);
                
                float padding = 8f;
                float currentY = y + padding;
                
                // 무기 아이콘 영역
                float iconSize = 40f;
                float iconX = x + (width - iconSize) / 2f;
                float iconY = currentY;
                
                Sprite? weaponIcon = GetWeaponIcon(weapon);
                if (weaponIcon != null)
                {
                    // 아이콘 배경 (약간 어두운 배경)
                    DrawRoundedBackground(iconX - 2, iconY - 2, iconSize + 4, iconSize + 4, 4f, new Color(0.1f, 0.1f, 0.1f, 0.8f));
                    
                    // 아이콘 그리기
                    Texture2D iconTexture = weaponIcon.texture;
                    Rect iconRect = weaponIcon.textureRect;
                    Rect sourceRect = new Rect(
                        iconRect.x / iconTexture.width,
                        iconRect.y / iconTexture.height,
                        iconRect.width / iconTexture.width,
                        iconRect.height / iconTexture.height
                    );
                    
                    GUI.DrawTextureWithTexCoords(
                        new Rect(iconX, iconY, iconSize, iconSize),
                        iconTexture,
                        sourceRect
                    );
                }
                else
                {
                    // 아이콘이 없을 때 기본 아이콘 영역 표시
                    DrawRoundedBackground(iconX, iconY, iconSize, iconSize, 4f, new Color(0.2f, 0.2f, 0.2f, 0.5f));
                    
                    GUIStyle iconPlaceholderStyle = new GUIStyle(GUI.skin.label);
                    iconPlaceholderStyle.fontSize = 20;
                    iconPlaceholderStyle.normal.textColor = new Color(0.5f, 0.5f, 0.5f, 1f);
                    iconPlaceholderStyle.alignment = TextAnchor.MiddleCenter;
                    GUI.Label(new Rect(iconX, iconY, iconSize, iconSize), "?", iconPlaceholderStyle);
                }
                
                currentY += iconSize + 5;
                
                // 무기 이름
                string weaponName = GetWeaponName(weapon);
                GUIStyle nameStyle = new GUIStyle(GUI.skin.label);
                nameStyle.fontSize = 10;
                nameStyle.fontStyle = FontStyle.Bold;
                nameStyle.normal.textColor = TEXT_COLOR;
                nameStyle.alignment = TextAnchor.MiddleCenter;
                nameStyle.wordWrap = true;
                nameStyle.clipping = TextClipping.Overflow;
                
                float nameHeight = nameStyle.CalcHeight(new GUIContent(weaponName), width - padding * 2);
                nameHeight = Mathf.Min(nameHeight, 20f);
                
                GUI.Label(new Rect(x + padding, currentY, width - padding * 2, nameHeight), weaponName, nameStyle);
                currentY += nameHeight + 2;
                
                // 무기 타입
                string weaponType = GunHelper.GetWeaponType(weapon) ?? "Unknown";
                GUIStyle typeStyle = new GUIStyle(GUI.skin.label);
                typeStyle.fontSize = 8;
                typeStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f, 1f);
                typeStyle.alignment = TextAnchor.MiddleCenter;
                
                GUI.Label(new Rect(x + padding, currentY, width - padding * 2, 10), weaponType, typeStyle);
                currentY += 11;
                
                // 현재 레벨
                int currentLevel = PlayerProficiencyUIHelper.GetWeaponLevel(weapon);
                int maxLevel = PlayerProficiencyUIHelper.GetWeaponMaxLevel(weapon);
                
                GUIStyle levelStyle = new GUIStyle(GUI.skin.label);
                levelStyle.fontSize = 9;
                levelStyle.normal.textColor = TEXT_COLOR;
                levelStyle.alignment = TextAnchor.MiddleCenter;
                
                string levelText = $"Lv.{currentLevel}";
                if (maxLevel > currentLevel)
                {
                    levelText += $" (최고: {maxLevel})";
                }
                
                GUI.Label(new Rect(x + padding, currentY, width - padding * 2, 10), levelText, levelStyle);
                currentY += 11;
                
                // 통계 정보 (간단히)
                DrawWeaponStats(x + padding, currentY, width - padding * 2, weapon, weaponType);
                currentY += 20;
                
                // 100레벨 달성 표시
                if (PlayerProficiencyUIHelper.HasReachedLevel100(weapon))
                {
                    GUIStyle badgeStyle = new GUIStyle(GUI.skin.label);
                    badgeStyle.fontSize = 7;
                    badgeStyle.normal.textColor = new Color(1f, 0.8f, 0f, 1f); // 금색
                    badgeStyle.alignment = TextAnchor.MiddleCenter;
                    badgeStyle.fontStyle = FontStyle.Bold;
                    
                    GUI.Label(new Rect(x + padding, currentY, width - padding * 2, 8), "★ 100레벨", badgeStyle);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] DrawWeaponCard 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 무기 아이콘 가져오기
        /// </summary>
        private Sprite? GetWeaponIcon(Item weapon)
        {
            if (weapon == null)
                return null;
            
            try
            {
                // 방법 1: Item 클래스에서 직접 Icon 속성 가져오기
                try
                {
                    var itemIconProperty = weapon.GetType().GetProperty("Icon");
                    if (itemIconProperty != null)
                    {
                        var iconSprite = itemIconProperty.GetValue(weapon) as Sprite;
                        if (iconSprite != null)
                        {
                            return iconSprite;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[PlayerProficiency] Item.Icon 접근 오류: {ex.Message}");
                }
                
                // 방법 2: ItemMetaData.icon 필드에서 직접 가져오기
                var metaData = ItemAssetsCollection.GetMetaData(weapon.TypeID);
                if (metaData.id > 0 && metaData.icon != null)
                {
                    return metaData.icon;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] GetWeaponIcon 오류: {ex.Message}");
            }
            
            return null;
        }
        
        /// <summary>
        /// 무기 통계 정보 그리기
        /// </summary>
        private void DrawWeaponStats(float x, float y, float width, Item weapon, string weaponType)
        {
            try
            {
                var system = PlayerProficiencySystem.Instance;
                if (system == null)
                    return;
                
                var tracker = system.GetMilestoneTracker();
                // 마일스톤 통계는 TypeID만 사용
                string weaponId = weapon != null ? weapon.TypeID.ToString() : "";
                
                var data = PlayerProficiencyDataManager.Instance.GetData();
                if (data.milestoneStats.itemStats == null || !data.milestoneStats.itemStats.ContainsKey(weaponId))
                    return;
                
                var itemStats = data.milestoneStats.itemStats[weaponId];
                
                GUIStyle statStyle = new GUIStyle(GUI.skin.label);
                statStyle.fontSize = 8;
                statStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                statStyle.alignment = TextAnchor.MiddleLeft;
                
                // 킬 수
                string killText = $"킬: {itemStats.kills:N0}";
                GUI.Label(new Rect(x, y, width / 2 - 2, 10), killText, statStyle);
                
                // 헤드샷 또는 근접 공격
                if (GunHelper.IsMeleeWeapon(weapon))
                {
                    string attackText = $"공격: {itemStats.meleeAttacks:N0}";
                    GUI.Label(new Rect(x + width / 2 + 2, y, width / 2 - 2, 10), attackText, statStyle);
                }
                else
                {
                    string headshotText = $"헤드샷: {itemStats.headshots:N0}";
                    GUI.Label(new Rect(x + width / 2 + 2, y, width / 2 - 2, 10), headshotText, statStyle);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] DrawWeaponStats 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 무기 고유 ID 가져오기
        /// </summary>
        private string GetWeaponUniqueId(Item weapon)
        {
            if (weapon == null)
                return "";
            
            // ItemVariablesHelper를 사용하여 UniqueId 가져오기
            string? uniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(weapon);
            if (!string.IsNullOrEmpty(uniqueId))
            {
                return uniqueId;
            }
            
            return weapon.TypeID.ToString();
        }
        
        /// <summary>
        /// 플레이어의 모든 무기 가져오기
        /// </summary>
        private List<Item> GetAllPlayerWeapons()
        {
            var weapons = new List<Item>();
            
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return weapons;
                
                var processedItems = new HashSet<Item>();
                
                // 인벤토리의 모든 아이템 확인
                if (player.CharacterItem.Inventory != null)
                {
                    var inventoryContent = player.CharacterItem.Inventory.Content;
                    if (inventoryContent != null)
                    {
                        foreach (var item in inventoryContent)
                        {
                            if (item != null && GunHelper.IsWeapon(item) && !processedItems.Contains(item))
                            {
                                weapons.Add(item);
                                processedItems.Add(item);
                            }
                        }
                    }
                }
                
                // 슬롯의 아이템 확인
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && GunHelper.IsWeapon(slot.Content) && !processedItems.Contains(slot.Content))
                        {
                            weapons.Add(slot.Content);
                            processedItems.Add(slot.Content);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] GetAllPlayerWeapons 오류: {ex}");
            }
            
            return weapons;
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
                var metaData = ItemAssetsCollection.GetMetaData(weapon.TypeID);
                // ItemMetaData는 struct이므로 null 체크 대신 id > 0으로 확인
                if (metaData.id > 0)
                {
                    return metaData.DisplayName ?? $"Item_{weapon.TypeID}";
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] GetWeaponName 오류: {ex.Message}");
            }
            
            return $"Item_{weapon.TypeID}";
        }
        
        /// <summary>
        /// 목표 진행도 패널 그리기
        /// </summary>
        private void DrawGoalProgressPanel(float x, float y)
        {
            try
            {
                var system = PlayerProficiencySystem.Instance;
                if (system == null)
                    return;
                
                var goalSystem = system.GetGoalSystem();
                if (_selectedTab == "All" || string.IsNullOrEmpty(_selectedTab))
                    return;
                
                var goals = goalSystem.GetGoalsForWeaponType(_selectedTab);
                if (goals.Count == 0)
                    return;
                
                float panelWidth = 400f;
                float panelHeight = Mathf.Min(200f, goals.Count * 25f + 30f);
                float panelY = y;
                
                // 패널 배경
                DrawRoundedBackground(x, panelY, panelWidth, panelHeight, 8f, TAB_NORMAL_COLOR);
                
                // 헤더
                GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
                headerStyle.fontSize = 14;
                headerStyle.fontStyle = FontStyle.Bold;
                headerStyle.normal.textColor = TEXT_COLOR;
                
                GUI.Label(new Rect(x + 10, panelY + 10, panelWidth - 20, 20), $"{_selectedTab} 목표 진행도", headerStyle);
                
                // 목표 목록
                float goalY = panelY + 35;
                GUIStyle goalStyle = new GUIStyle(GUI.skin.label);
                goalStyle.fontSize = 10;
                goalStyle.normal.textColor = TEXT_COLOR;
                
                int count = 0;
                foreach (var goal in goals.Take(6)) // 최대 6개만 표시
                {
                    if (count >= 6)
                        break;
                    
                    float progress = goalSystem.GetGoalProgress(goal);
                    int currentValue = GetGoalCurrentValue(goal);
                    
                    // 목표 이름
                    string goalName = GetGoalName(goal);
                    GUI.Label(new Rect(x + 10, goalY, panelWidth - 20, 12), goalName, goalStyle);
                    
                    // 진행도 바
                    float barWidth = panelWidth - 20;
                    float barHeight = 8f;
                    float barX = x + 10;
                    float barY = goalY + 14;
                    
                    // 배경 바
                    DrawRoundedBackground(barX, barY, barWidth, barHeight, 2f, new Color(0.1f, 0.1f, 0.1f, 1f));
                    
                    // 진행도 바
                    if (progress > 0f)
                    {
                        float progressWidth = barWidth * progress;
                        Color progressColor = progress >= 1f ? new Color(0f, 1f, 0f, 1f) : new Color(0.2f, 0.6f, 1f, 1f);
                        DrawRoundedBackground(barX, barY, progressWidth, barHeight, 2f, progressColor);
                    }
                    
                    // 진행도 텍스트
                    string progressText = $"{currentValue:N0} / {goal.targetValue:N0} ({progress * 100f:F1}%)";
                    GUIStyle progressStyle = new GUIStyle(GUI.skin.label);
                    progressStyle.fontSize = 9;
                    progressStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                    progressStyle.alignment = TextAnchor.MiddleRight;
                    
                    GUI.Label(new Rect(barX, barY + barHeight + 2, barWidth, 10), progressText, progressStyle);
                    
                    goalY += 35;
                    count++;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] DrawGoalProgressPanel 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 목표 현재 값 가져오기
        /// </summary>
        private int GetGoalCurrentValue(GoalDefinition goal)
        {
            if (goal == null)
                return 0;
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return 0;
            
            var goalSystem = system.GetGoalSystem();
            
            switch (goal.goalType)
            {
                case GoalType.TotalKills:
                    return goalSystem.GetTotalKillsForType(goal.targetGunType);
                case GoalType.TotalHeadshots:
                    return goalSystem.GetTotalHeadshotsForType(goal.targetGunType);
                case GoalType.TotalMeleeAttacks:
                    return goalSystem.GetTotalMeleeAttacksForType(goal.targetGunType);
                case GoalType.TotalRocketAttacks:
                    return goalSystem.GetTotalRocketAttacksForType(goal.targetGunType);
                case GoalType.TotalDamage:
                    return goalSystem.GetTotalDamageForType(goal.targetGunType);
                default:
                    return 0;
            }
        }
        
        /// <summary>
        /// 목표 이름 가져오기
        /// </summary>
        private string GetGoalName(GoalDefinition goal)
        {
            if (goal == null)
                return "Unknown";
            
            if (!string.IsNullOrEmpty(goal.name))
                return goal.name;
            
            // 목표 타입에 따라 기본 이름 생성
            switch (goal.goalType)
            {
                case GoalType.TotalKills:
                    return "킬 수";
                case GoalType.TotalHeadshots:
                    return "헤드샷 수";
                case GoalType.TotalMeleeAttacks:
                    return "근접 공격";
                case GoalType.TotalRocketAttacks:
                    return "로켓 공격";
                case GoalType.TotalDamage:
                    return "총 데미지";
                default:
                    return "목표";
            }
        }
        
        /// <summary>
        /// 최고 데미지 기록 패널 그리기
        /// </summary>
        private void DrawMaxDamagePanel(float y)
        {
            try
            {
                var system = PlayerProficiencySystem.Instance;
                if (system == null)
                    return;
                
                var maxDamageTracker = system.GetMaxDamageTracker();
                var records = maxDamageTracker.GetAllMaxDamageRecords();
                
                if (records.Count == 0)
                    return;
                
                float panelWidth = 300f;
                float panelHeight = 150f;
                float panelX = WINDOW_WIDTH - PADDING - panelWidth;
                float panelY = y;
                
                // 패널 배경
                DrawRoundedBackground(panelX, panelY, panelWidth, panelHeight, 8f, TAB_NORMAL_COLOR);
                
                // 헤더
                GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
                headerStyle.fontSize = 14;
                headerStyle.fontStyle = FontStyle.Bold;
                headerStyle.normal.textColor = TEXT_COLOR;
                
                GUI.Label(new Rect(panelX + 10, panelY + 10, panelWidth - 20, 20), "최고 데미지 기록", headerStyle);
                
                // 기록 목록
                float recordY = panelY + 35;
                GUIStyle recordStyle = new GUIStyle(GUI.skin.label);
                recordStyle.fontSize = 10;
                recordStyle.normal.textColor = TEXT_COLOR;
                
                int count = 0;
                foreach (var record in records.Values.Take(5)) // 최대 5개만 표시
                {
                    if (count >= 5)
                        break;
                    
                    string recordText = $"{record.weaponType}: {record.maxDamage:F1}";
                    if (!string.IsNullOrEmpty(record.weaponName))
                    {
                        recordText += $" ({record.weaponName})";
                    }
                    
                    GUI.Label(new Rect(panelX + 10, recordY, panelWidth - 20, 15), recordText, recordStyle);
                    recordY += 18;
                    count++;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] DrawMaxDamagePanel 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 둥근 배경 그리기
        /// </summary>
        private void DrawRoundedBackground(float x, float y, float width, float height, float radius, Color color)
        {
            // 간단한 구현: 사각형 배경
            Texture2D texture = CreateSolidColorTexture(color);
            GUI.DrawTexture(new Rect(x, y, width, height), texture);
        }
        
        /// <summary>
        /// 둥근 테두리 그리기
        /// </summary>
        private void DrawRoundedBorder(float x, float y, float width, float height, float radius, Color color, float thickness)
        {
            // 간단한 구현: 사각형 테두리
            Texture2D texture = CreateSolidColorTexture(color);
            // 상단
            GUI.DrawTexture(new Rect(x, y, width, thickness), texture);
            // 하단
            GUI.DrawTexture(new Rect(x, y + height - thickness, width, thickness), texture);
            // 좌측
            GUI.DrawTexture(new Rect(x, y, thickness, height), texture);
            // 우측
            GUI.DrawTexture(new Rect(x + width - thickness, y, thickness, height), texture);
        }
        
        /// <summary>
        /// 단색 텍스처 생성
        /// </summary>
        private Texture2D CreateSolidColorTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
