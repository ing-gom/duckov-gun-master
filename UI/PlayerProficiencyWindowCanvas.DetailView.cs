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
    /// 무기 세부 정보 뷰 (헤더/스탯/목표 그리드/목표 카드/아이콘)
    /// (PlayerProficiencyWindowCanvas 의 partial 분할 파일 - 동작 변경 없음)
    /// </summary>
    public partial class PlayerProficiencyWindowCanvas
    {
        /// <summary>
        /// 세부 정보 뷰 표시
        /// </summary>
        private void ShowDetailView()
        {
            if (_mainPanel == null)
                return;
            
            // weapon이 null이어도 TypeID와 ItemMilestoneStats가 있으면 표시 가능
            if (_selectedWeaponForDetail == null && (_selectedWeaponTypeId == null || _selectedItemStats == null))
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] ShowDetailView: weapon이 null이고 TypeID 또는 ItemStats도 없습니다.");
#endif
                return;
            }
            
            // 세부 정보 뷰를 처음 열 때만 페이지 초기화
            if (!_isDetailViewOpen)
            {
                _currentGoalPage = 0;
            }
            
            // 기존 세부 정보 패널 제거
            if (_detailViewPanel != null)
            {
                Destroy(_detailViewPanel);
            }
            
            // 세부 정보 패널 생성
            CreateDetailViewPanel();
            
            // 세부 정보 패널의 모든 TextMeshProUGUI에 폰트 적용
            if (_detailViewPanel != null)
            {
                TextMeshProUGUI[] detailTexts = _detailViewPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var text in detailTexts)
                {
                    if (text != null)
                    {
                        ApplyFontToText(text);
                    }
                }
            }
            
            // 그리드 영역 숨기기
            if (_weaponScrollRect != null && _weaponScrollRect.gameObject != null)
            {
                _weaponScrollRect.gameObject.SetActive(false);
            }
        }
        
        /// <summary>
        /// 세부 정보 뷰 닫기
        /// </summary>
        private void CloseDetailView()
        {
            _isDetailViewOpen = false;
            _selectedWeaponForDetail = null;
            _selectedWeaponTypeId = null;
            _selectedItemStats = null;
            
            if (_detailViewPanel != null)
            {
                Destroy(_detailViewPanel);
                _detailViewPanel = null;
            }
            
            // 그리드 영역 다시 표시
            if (_weaponScrollRect != null && _weaponScrollRect.gameObject != null)
            {
                _weaponScrollRect.gameObject.SetActive(true);
            }
        }
        
        /// <summary>
        /// 세부 정보 패널 생성
        /// </summary>
        private void CreateDetailViewPanel()
        {
            if (_mainPanel == null)
                return;
            
            // weapon이 null이어도 TypeID와 ItemMilestoneStats가 있으면 표시 가능
            if (_selectedWeaponForDetail == null && (_selectedWeaponTypeId == null || _selectedItemStats == null))
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] CreateDetailViewPanel: weapon이 null이고 TypeID 또는 ItemStats도 없습니다.");
#endif
                return;
            }
            
            _detailViewPanel = new GameObject("DetailViewPanel");
            _detailViewPanel.transform.SetParent(_mainPanel.transform, false);
            
            RectTransform detailRect = _detailViewPanel.AddComponent<RectTransform>();
            detailRect.anchorMin = new Vector2(0.5f, 0.5f);
            detailRect.anchorMax = new Vector2(0.5f, 0.5f);
            detailRect.pivot = new Vector2(0.5f, 0.5f);
            // CanvasScaler 기준 해상도(1920x1080) 단위로 크기 설정. Screen/GetScaleFactor 사용 시
            // 4K에서 패널이 기준 좌표계를 넘어서 목록/그리드가 영역 밖으로 넘침.
            float targetWidth = REFERENCE_WIDTH * 0.85f;
            float targetHeight = REFERENCE_HEIGHT * 0.85f;
            float maxWidth = 1200f;
            float maxHeight = 800f;
            float finalWidth = Mathf.Min(targetWidth, maxWidth);
            float finalHeight = Mathf.Min(targetHeight, maxHeight);
            detailRect.sizeDelta = new Vector2(finalWidth, finalHeight);
            detailRect.anchoredPosition = Vector2.zero;
            
            Image detailImage = _detailViewPanel.AddComponent<Image>();
            // 상세 뷰 패널 배경 - 불투명하게
            detailImage.color = new Color(0.12f, 0.22f, 0.32f, 1f); // 완전 불투명
            
            // 내용 생성
            CreateDetailViewContent();
        }
        
        /// <summary>
        /// 세부 정보 뷰 내용 생성
        /// </summary>
        private void CreateDetailViewContent()
        {
            if (_detailViewPanel == null)
                return;
            
            // weapon이 null이어도 TypeID와 ItemMilestoneStats가 있으면 표시 가능
            if (_selectedWeaponForDetail == null && (_selectedWeaponTypeId == null || _selectedItemStats == null))
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] CreateDetailViewContent: weapon이 null이고 TypeID 또는 ItemStats도 없습니다.");
#endif
                return;
            }
            
            float padding = 20f;
            float currentY = -padding;
            
            // 헤더 (뒤로가기 버튼 + 무기 이름 + 최대 레벨)
            CreateDetailViewHeader(ref currentY);
            currentY -= 50f;
            
            // 목표 그리드 (통계 섹션 제거, 목표 목록에 포함되어 있음)
            CreateDetailViewGoalGrid(ref currentY);
            
            // 세부 정보 패널의 모든 TextMeshProUGUI에 폰트 적용
            if (_detailViewPanel != null)
            {
                TextMeshProUGUI[] detailTexts = _detailViewPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var text in detailTexts)
                {
                    if (text != null)
                    {
                        ApplyFontToText(text);
                    }
                }
            }
        }
        
        /// <summary>
        /// 세부 정보 뷰 헤더 생성
        /// </summary>
        private void CreateDetailViewHeader(ref float y)
        {
            if (_detailViewPanel == null)
                return;
            
            // weapon이 null이어도 TypeID와 ItemMilestoneStats가 있으면 표시 가능
            if (_selectedWeaponForDetail == null && (_selectedWeaponTypeId == null || _selectedItemStats == null))
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] CreateDetailViewHeader: weapon이 null이고 TypeID 또는 ItemStats도 없습니다.");
#endif
                return;
            }
            
            // 뒤로가기 버튼
            GameObject backButtonObj = new GameObject("BackButton");
            backButtonObj.transform.SetParent(_detailViewPanel.transform, false);
            
            RectTransform backButtonRect = backButtonObj.AddComponent<RectTransform>();
            // 패널의 왼쪽 상단에 위치하도록 설정
            // 패널의 anchor가 (0.5, 0.5)이고 pivot이 (0.5, 0.5)이므로, 패널 내부 좌표계는 중심이 (0, 0)
            // 패널 크기 1400x900, pivot (0.5, 0.5) 기준으로 왼쪽 상단은 (-700, 450)
            backButtonRect.anchorMin = new Vector2(0f, 1f);
            backButtonRect.anchorMax = new Vector2(0f, 1f);
            backButtonRect.pivot = new Vector2(0f, 1f); // 왼쪽 상단 pivot
            backButtonRect.sizeDelta = new Vector2(120f, 40f);
            // 패널의 왼쪽 상단 기준으로 패딩 20을 고려하여 위치 설정
            // 패널 크기 1400x900, pivot (0.5, 0.5) 기준으로 왼쪽 상단은 (-700, 450)
            // 패딩 20을 고려하면 (-700 + 20, 450 - 20) = (-680, 430)
            backButtonRect.anchoredPosition = new Vector2(-680f, 430f);
            
            // 버튼이 활성화되어 있는지 확인
            backButtonObj.SetActive(true);
            
            // 버튼을 가장 위에 표시되도록 설정 (다른 요소들 위에 렌더링)
            backButtonObj.transform.SetAsLastSibling();
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateDetailViewHeader: 뒤로 버튼 생성 - anchoredPosition: {backButtonRect.anchoredPosition}, sizeDelta: {backButtonRect.sizeDelta}, active: {backButtonObj.activeSelf}");
#endif
            Image backButtonImage = backButtonObj.AddComponent<Image>();
            backButtonImage.color = TAB_ACTIVE_COLOR; // 더 명확하게 보이도록 활성 색상 사용
            backButtonImage.raycastTarget = true; // 클릭 가능하도록
            
            Button backButton = backButtonObj.AddComponent<Button>();
            backButton.onClick.AddListener(() => 
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] 뒤로 버튼 클릭됨");
#endif
                CloseDetailView();
            });
            
            // 버튼 텍스트는 별도 자식에 추가 (GameObject에 Graphic은 하나만 허용)
            GameObject backButtonLabelObj = new GameObject("Text");
            backButtonLabelObj.transform.SetParent(backButtonObj.transform, false);
            
            RectTransform backButtonLabelRect = backButtonLabelObj.AddComponent<RectTransform>();
            backButtonLabelRect.anchorMin = Vector2.zero;
            backButtonLabelRect.anchorMax = Vector2.one;
            backButtonLabelRect.sizeDelta = Vector2.zero;
            backButtonLabelRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI backButtonText = backButtonLabelObj.AddComponent<TextMeshProUGUI>();
            backButtonText.text = L.UI.DetailBack;
            backButtonText.fontSize = GetScaledFontSize(16);
            backButtonText.color = Color.white; // 명확하게 보이도록 흰색
            backButtonText.alignment = TextAlignmentOptions.Center;
            backButtonText.raycastTarget = false;
            ApplyFontToText(backButtonText);
            
            // 무기 이름
            GameObject weaponNameObj = new GameObject("WeaponName");
            weaponNameObj.transform.SetParent(_detailViewPanel.transform, false);
            
            RectTransform weaponNameRect = weaponNameObj.AddComponent<RectTransform>();
            weaponNameRect.anchorMin = new Vector2(0.5f, 1f);
            weaponNameRect.anchorMax = new Vector2(0.5f, 1f);
            weaponNameRect.sizeDelta = new Vector2(400f, 35f);
            weaponNameRect.anchoredPosition = new Vector2(0f, y);
            
            TextMeshProUGUI weaponNameText = weaponNameObj.AddComponent<TextMeshProUGUI>();
            // weapon이 null이면 TypeID로 이름 가져오기
            if (_selectedWeaponForDetail != null)
            {
                weaponNameText.text = GetWeaponName(_selectedWeaponForDetail);
            }
            else if (_selectedWeaponTypeId.HasValue)
            {
                weaponNameText.text = GetWeaponNameForTypeId(_selectedWeaponTypeId.Value);
            }
            else
            {
                weaponNameText.text = "Unknown";
            }
            weaponNameText.fontSize = GetScaledFontSize(18);
            weaponNameText.color = TEXT_COLOR;
            weaponNameText.fontStyle = FontStyles.Bold;
            weaponNameText.alignment = TextAlignmentOptions.Center;
            
            // 최대 레벨 표시 (무기 이름 옆)
            int maxLevel = 0;
            
            // TypeID를 사용하여 ItemMilestoneStats에서 직접 maxLevel 가져오기
            string weaponId = "";
            if (_selectedWeaponForDetail != null)
            {
                weaponId = _selectedWeaponForDetail.TypeID.ToString();
            }
            else if (_selectedWeaponTypeId.HasValue)
            {
                weaponId = _selectedWeaponTypeId.Value.ToString();
            }
            
            // ItemMilestoneStats에서 maxLevel 가져오기 (TypeID를 키로 사용)
            var data = PlayerProficiencyDataManager.Instance.GetData();
            if (data.milestoneStats?.itemStats != null && !string.IsNullOrEmpty(weaponId))
            {
                if (data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    var levelItemStats = data.milestoneStats.itemStats[weaponId];
                    maxLevel = levelItemStats.maxLevel;
                }
            }
            
            GameObject maxLevelObj = new GameObject("MaxLevel");
            maxLevelObj.transform.SetParent(_detailViewPanel.transform, false);
            
            RectTransform maxLevelRect = maxLevelObj.AddComponent<RectTransform>();
            maxLevelRect.anchorMin = new Vector2(0.5f, 1f);
            maxLevelRect.anchorMax = new Vector2(0.5f, 1f);
            maxLevelRect.sizeDelta = new Vector2(200f, 25f);
            // 무기 이름 오른쪽에 배치
            maxLevelRect.anchoredPosition = new Vector2(220f, y - 5f);
            
            // 호버 이벤트를 받기 위한 투명 이미지 추가
            Image hoverImage = maxLevelObj.AddComponent<Image>();
            hoverImage.color = new Color(0f, 0f, 0f, 0f); // 투명
            hoverImage.raycastTarget = true;
            
            // 텍스트는 별도 자식 GameObject에 추가
            GameObject maxLevelTextObj = new GameObject("Text");
            maxLevelTextObj.transform.SetParent(maxLevelObj.transform, false);
            
            RectTransform maxLevelTextRect = maxLevelTextObj.AddComponent<RectTransform>();
            maxLevelTextRect.anchorMin = Vector2.zero;
            maxLevelTextRect.anchorMax = Vector2.one;
            maxLevelTextRect.sizeDelta = Vector2.zero;
            maxLevelTextRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI maxLevelText = maxLevelTextObj.AddComponent<TextMeshProUGUI>();
            maxLevelText.text = string.Format(L.UI.DetailMaxLevel, maxLevel);
            maxLevelText.fontSize = GetScaledFontSize(14);
            maxLevelText.color = new Color(0.8f, 0.9f, 1f, 1f);
            maxLevelText.alignment = TextAlignmentOptions.Left;
            maxLevelText.raycastTarget = false; // 텍스트는 레이캐스트 비활성화 (이미지가 받음)
            
            // 호버 이벤트 추가 (경험치 보너스 툴팁 표시)
            GoalLevelTooltipHandler tooltipHandler = maxLevelObj.AddComponent<GoalLevelTooltipHandler>();
            tooltipHandler.Initialize(maxLevel, _detailViewPanel, this);
            
            // 닫기 버튼 추가 (우측 상단)
            GameObject closeButtonObj = new GameObject("CloseButton");
            closeButtonObj.transform.SetParent(_detailViewPanel.transform, false);
            
            RectTransform closeButtonRect = closeButtonObj.AddComponent<RectTransform>();
            closeButtonRect.anchorMin = new Vector2(1f, 1f);
            closeButtonRect.anchorMax = new Vector2(1f, 1f);
            closeButtonRect.pivot = new Vector2(1f, 1f); // 우측 상단 pivot
            closeButtonRect.sizeDelta = new Vector2(80f, 40f);
            closeButtonRect.anchoredPosition = new Vector2(-20f, -20f);
            
            // 버튼이 활성화되어 있는지 확인
            closeButtonObj.SetActive(true);
            
            // 버튼을 가장 위에 표시되도록 설정
            closeButtonObj.transform.SetAsLastSibling();
            
            Image closeButtonImage = closeButtonObj.AddComponent<Image>();
            closeButtonImage.color = new Color(0.3f, 0.3f, 0.3f, 0.9f);
            closeButtonImage.raycastTarget = true;
            
            Button closeButton = closeButtonObj.AddComponent<Button>();
            closeButton.onClick.AddListener(() => 
            {
                CloseDetailView();
            });
            
            // 버튼 텍스트
            GameObject closeButtonLabelObj = new GameObject("Text");
            closeButtonLabelObj.transform.SetParent(closeButtonObj.transform, false);
            
            RectTransform closeButtonLabelRect = closeButtonLabelObj.AddComponent<RectTransform>();
            closeButtonLabelRect.anchorMin = Vector2.zero;
            closeButtonLabelRect.anchorMax = Vector2.one;
            closeButtonLabelRect.sizeDelta = Vector2.zero;
            closeButtonLabelRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI closeButtonText = closeButtonLabelObj.AddComponent<TextMeshProUGUI>();
            closeButtonText.text = L.UI.CloseWindow;
            closeButtonText.fontSize = GetScaledFontSize(14);
            closeButtonText.color = Color.white;
            closeButtonText.alignment = TextAlignmentOptions.Center;
            closeButtonText.raycastTarget = false;
            ApplyFontToText(closeButtonText);
        }
        
        /// <summary>
        /// 세부 정보 뷰 통계 정보 섹션 생성
        /// </summary>
        private void CreateDetailViewStatsSection(ref float y)
        {
            if (_detailViewPanel == null)
                return;
            
            // weapon이 null이어도 TypeID와 ItemMilestoneStats가 있으면 표시 가능
            if (_selectedWeaponForDetail == null && (_selectedWeaponTypeId == null || _selectedItemStats == null))
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] CreateDetailViewStatsSection: weapon이 null이고 TypeID 또는 ItemStats도 없습니다.");
#endif
                return;
            }
            
            float padding = 20f;
            float sectionHeight = 100f;
            
            // 통계 섹션 배경 패널
            GameObject statsPanel = new GameObject("StatsPanel");
            statsPanel.transform.SetParent(_detailViewPanel.transform, false);
            
            RectTransform statsPanelRect = statsPanel.AddComponent<RectTransform>();
            statsPanelRect.anchorMin = new Vector2(0f, 1f);
            statsPanelRect.anchorMax = new Vector2(1f, 1f);
            statsPanelRect.pivot = new Vector2(0.5f, 1f);
            statsPanelRect.sizeDelta = new Vector2(-padding * 2, sectionHeight);
            statsPanelRect.anchoredPosition = new Vector2(0f, y);
            
            Image statsPanelImage = statsPanel.AddComponent<Image>();
            // 상세 정보창과 동일한 배경색 사용
            statsPanelImage.color = new Color(0.12f, 0.22f, 0.32f, 1f);
            
            // Border 추가 (4개의 라인으로 구현)
            Color borderColor = new Color(0.3f, 0.4f, 0.5f, 1f);
            float borderThickness = 2f;
            // 상단 라인
            CreateBorderLine(statsPanel, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), borderThickness, borderColor);
            // 하단 라인
            CreateBorderLine(statsPanel, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), borderThickness, borderColor);
            // 왼쪽 라인
            CreateBorderLine(statsPanel, "LeftBorder", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), borderThickness, borderColor);
            // 오른쪽 라인
            CreateBorderLine(statsPanel, "RightBorder", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), borderThickness, borderColor);
            
            float currentY = -padding;
            
            // 섹션 제목
            GameObject titleObj = new GameObject("Title");
            titleObj.transform.SetParent(statsPanel.transform, false);
            
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.sizeDelta = new Vector2(-padding * 2, 25f);
            titleRect.anchoredPosition = new Vector2(0f, currentY);
            
            TextMeshProUGUI titleText = titleObj.AddComponent<TextMeshProUGUI>();
            titleText.text = L.UI.WeaponStatsTitle;
            titleText.fontSize = GetScaledFontSize(16);
            titleText.color = TEXT_COLOR;
            titleText.fontStyle = FontStyles.Bold;
            titleText.alignment = TextAlignmentOptions.Left;
            
            currentY -= 30f;
            
            // 최대 레벨 정보 (ItemMilestoneStats에서 가져오기)
            int maxLevel = 0;
            
            // TypeID를 사용하여 ItemMilestoneStats에서 직접 maxLevel 가져오기
            string weaponId = "";
            if (_selectedWeaponForDetail != null)
            {
                weaponId = _selectedWeaponForDetail.TypeID.ToString();
            }
            else if (_selectedWeaponTypeId.HasValue)
            {
                weaponId = _selectedWeaponTypeId.Value.ToString();
            }
            
            // ItemMilestoneStats에서 maxLevel 가져오기 (TypeID를 키로 사용)
            var data = PlayerProficiencyDataManager.Instance.GetData();
            if (data.milestoneStats?.itemStats != null && !string.IsNullOrEmpty(weaponId))
            {
                if (data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    var levelItemStats = data.milestoneStats.itemStats[weaponId];
                    maxLevel = levelItemStats.maxLevel;
                }
            }
            
            GameObject levelObj = new GameObject("Level");
            levelObj.transform.SetParent(statsPanel.transform, false);
            
            RectTransform levelRect = levelObj.AddComponent<RectTransform>();
            levelRect.anchorMin = new Vector2(0f, 1f);
            levelRect.anchorMax = new Vector2(0.5f, 1f);
            levelRect.sizeDelta = new Vector2(-padding, 20f);
            levelRect.anchoredPosition = new Vector2(padding, currentY);
            
            // 호버 이벤트를 받기 위한 투명 이미지 추가
            Image levelHoverImage = levelObj.AddComponent<Image>();
            levelHoverImage.color = new Color(0f, 0f, 0f, 0f); // 투명
            levelHoverImage.raycastTarget = true;
            
            TextMeshProUGUI levelText = levelObj.AddComponent<TextMeshProUGUI>();
            levelText.text = string.Format(L.UI.DetailMaxLevelAlt, maxLevel);
            levelText.fontSize = GetScaledFontSize(12);
            levelText.color = new Color(0.9f, 0.9f, 1f, 1f);
            levelText.alignment = TextAlignmentOptions.Left;
            levelText.raycastTarget = false; // 텍스트는 레이캐스트 비활성화 (이미지가 받음)
            
            // 호버 이벤트 추가 (경험치 보너스 툴팁 표시)
            GoalLevelTooltipHandler levelTooltipHandler = levelObj.AddComponent<GoalLevelTooltipHandler>();
            levelTooltipHandler.Initialize(maxLevel, _detailViewPanel, this);
            
            // 통계 정보 가져오기 (마일스톤 통계는 TypeID만 사용)
            // ItemMilestoneStats 가져오기 (weapon이 null이면 _selectedItemStats 사용)
            GunMaster.Systems.PlayerProficiency.ItemMilestoneStats? currentItemStats = null;
            if (_selectedWeaponForDetail != null)
            {
                if (data.milestoneStats?.itemStats != null && data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    currentItemStats = data.milestoneStats.itemStats[weaponId];
                }
            }
            else if (_selectedItemStats != null)
            {
                currentItemStats = _selectedItemStats;
            }
            
            // 오른쪽 열 (통계 정보)
            float rightX = padding;
            float rightWidth = statsPanelRect.sizeDelta.x / 2 - padding;
            
            if (currentItemStats != null)
            {
                float statY = currentY;
                
                // 킬 수
                GameObject killObj = new GameObject("Kills");
                killObj.transform.SetParent(statsPanel.transform, false);
                
                RectTransform killRect = killObj.AddComponent<RectTransform>();
                killRect.anchorMin = new Vector2(0.5f, 1f);
                killRect.anchorMax = new Vector2(1f, 1f);
                killRect.sizeDelta = new Vector2(-padding, 18f);
                killRect.anchoredPosition = new Vector2(0f, statY);
                
                TextMeshProUGUI killText = killObj.AddComponent<TextMeshProUGUI>();
                killText.text = $"킬: {currentItemStats.kills:N0}";
                killText.fontSize = GetScaledFontSize(11);
                killText.color = new Color(0.8f, 0.8f, 0.8f, 1f);
                killText.alignment = TextAlignmentOptions.Left;
                
                statY -= 20f;
                
                // 데미지
                GameObject damageObj = new GameObject("Damage");
                damageObj.transform.SetParent(statsPanel.transform, false);
                
                RectTransform damageRect = damageObj.AddComponent<RectTransform>();
                damageRect.anchorMin = new Vector2(0.5f, 1f);
                damageRect.anchorMax = new Vector2(1f, 1f);
                damageRect.sizeDelta = new Vector2(-padding, 18f);
                damageRect.anchoredPosition = new Vector2(0f, statY);
                
                TextMeshProUGUI damageText = damageObj.AddComponent<TextMeshProUGUI>();
                damageText.text = string.Format(L.UI.DetailDamage, currentItemStats.damage.ToString("N0"));
                damageText.fontSize = GetScaledFontSize(11);
                damageText.color = new Color(0.8f, 0.8f, 0.8f, 1f);
                damageText.alignment = TextAlignmentOptions.Left;
                
                statY -= 20f;
                
                // 헤드샷 또는 근접 공격
                bool isMelee = false;
                if (_selectedWeaponForDetail != null)
                {
                    isMelee = GunHelper.IsMeleeWeapon(_selectedWeaponForDetail);
                }
                else if (_selectedItemStats != null)
                {
                    isMelee = _selectedItemStats.weaponType == "Melee";
                }
                
                if (isMelee)
                {
                    GameObject meleeObj = new GameObject("MeleeAttacks");
                    meleeObj.transform.SetParent(statsPanel.transform, false);
                    
                    RectTransform meleeRect = meleeObj.AddComponent<RectTransform>();
                    meleeRect.anchorMin = new Vector2(0.5f, 1f);
                    meleeRect.anchorMax = new Vector2(1f, 1f);
                    meleeRect.sizeDelta = new Vector2(-padding, 18f);
                    meleeRect.anchoredPosition = new Vector2(0f, statY);
                    
                    TextMeshProUGUI meleeText = meleeObj.AddComponent<TextMeshProUGUI>();
                    meleeText.text = $"공격: {currentItemStats.meleeAttacks:N0}";
                    meleeText.fontSize = GetScaledFontSize(11);
                    meleeText.color = new Color(0.8f, 0.8f, 0.8f, 1f);
                    meleeText.alignment = TextAlignmentOptions.Left;
                }
                else
                {
                    GameObject headshotObj = new GameObject("Headshots");
                    headshotObj.transform.SetParent(statsPanel.transform, false);
                    
                    RectTransform headshotRect = headshotObj.AddComponent<RectTransform>();
                    headshotRect.anchorMin = new Vector2(0.5f, 1f);
                    headshotRect.anchorMax = new Vector2(1f, 1f);
                    headshotRect.sizeDelta = new Vector2(-padding, 18f);
                    headshotRect.anchoredPosition = new Vector2(0f, statY);
                    
                    TextMeshProUGUI headshotText = headshotObj.AddComponent<TextMeshProUGUI>();
                    headshotText.text = string.Format(L.UI.DetailHeadshots, currentItemStats.headshots.ToString("N0"));
                    headshotText.fontSize = GetScaledFontSize(11);
                    headshotText.color = new Color(0.8f, 0.8f, 0.8f, 1f);
                    headshotText.alignment = TextAlignmentOptions.Left;
                }
            }
            else
            {
                // 통계 데이터가 없는 경우
                GameObject noStatsObj = new GameObject("NoStats");
                noStatsObj.transform.SetParent(statsPanel.transform, false);
                
                RectTransform noStatsRect = noStatsObj.AddComponent<RectTransform>();
                noStatsRect.anchorMin = new Vector2(0.5f, 1f);
                noStatsRect.anchorMax = new Vector2(1f, 1f);
                noStatsRect.sizeDelta = new Vector2(-padding, 20f);
                noStatsRect.anchoredPosition = new Vector2(0f, currentY);
                
                TextMeshProUGUI noStatsText = noStatsObj.AddComponent<TextMeshProUGUI>();
                noStatsText.text = L.UI.NoStatsData;
                noStatsText.fontSize = GetScaledFontSize(11);
                noStatsText.color = new Color(0.5f, 0.5f, 0.5f, 1f);
                noStatsText.alignment = TextAlignmentOptions.Left;
            }
        }
        
        /// <summary>
        /// 통합 목표 정보 구조
        /// </summary>
        private class UnifiedGoalInfo
        {
            public string goalName;
            public GoalType goalType;
            public bool isAchieved;
            public string displayValue; // 표시할 값 (예: "100 / 100", "50% / 50%")
            public int? targetValue; // 목표 값 (정수)
            public float? targetPercent; // 목표 값 (퍼센트)
            public int? currentValue; // 현재 값 (정수)
            public float? currentPercent; // 현재 값 (퍼센트)
            public Sprite? icon;
        }
        
        /// <summary>
        /// 세부 정보 뷰 목표 그리드 생성 (페이지네이션 포함)
        /// </summary>
        private void CreateDetailViewGoalGrid(ref float y)
        {
            if (_detailViewPanel == null)
                return;
            
            // weapon이 null이어도 TypeID와 ItemMilestoneStats가 있으면 표시 가능
            if (_selectedWeaponForDetail == null && (_selectedWeaponTypeId == null || _selectedItemStats == null))
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] CreateDetailViewGoalGrid: weapon이 null이고 TypeID 또는 ItemStats도 없습니다.");
#endif
                return;
            }
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return;
            
            var goalSystem = system.GetGoalSystem();
            
            // weaponType 가져오기
            string weaponType = "";
            if (_selectedWeaponForDetail != null)
            {
                weaponType = GunHelper.GetWeaponType(_selectedWeaponForDetail) ?? "";
            }
            else if (_selectedItemStats != null)
            {
                weaponType = _selectedItemStats.weaponType;
            }
            
            // weaponId 가져오기
            string weaponId = "";
            if (_selectedWeaponForDetail != null)
            {
                weaponId = _selectedWeaponForDetail.TypeID.ToString();
            }
            else if (_selectedWeaponTypeId.HasValue)
            {
                weaponId = _selectedWeaponTypeId.Value.ToString();
            }
            
            var data = PlayerProficiencyDataManager.Instance.GetData();
            
            // 스크롤 영역 생성 (통계 섹션 아래에 위치)
            GameObject scrollArea = new GameObject("GoalScrollArea");
            scrollArea.transform.SetParent(_detailViewPanel.transform, false);
            
            RectTransform scrollAreaRect = scrollArea.AddComponent<RectTransform>();
            // 스크롤 영역을 패널의 하단부터 y 위치까지 설정
            // 패널의 실제 크기를 가져오기
            RectTransform detailRect = _detailViewPanel.GetComponent<RectTransform>();
            float panelHeight = detailRect != null ? detailRect.rect.height : 900f;
            float panelTopY = panelHeight / 2f; // 패널 상단 Y (450)
            float panelBottomY = -panelHeight / 2f; // 패널 하단 Y (-450)
            
            // y는 패널 상단(panelTopY) 기준 음수 값 (헤더 아래 위치)
            // 스크롤 영역은 헤더 바로 아래부터 시작
            // 높이를 두 배로 늘림
            float scrollTopY = y; // 헤더의 하단 위치 (패널 상단 기준)
            // 하단은 패널 하단에서 20f 위
            float scrollBottomY = panelBottomY + 20f;
            // 높이 계산 (y는 음수이므로, scrollTopY - scrollBottomY가 높이)
            // 높이를 두 배로 늘림
            float baseScrollHeight = scrollTopY - scrollBottomY;
            float scrollHeight = baseScrollHeight * 2f;
            
            // anchor를 (0, 1) ~ (1, 1)로 설정하여 상단에 고정
            scrollAreaRect.anchorMin = new Vector2(0f, 1f);
            scrollAreaRect.anchorMax = new Vector2(1f, 1f);
            scrollAreaRect.pivot = new Vector2(0.5f, 1f); // 상단 pivot
            scrollAreaRect.sizeDelta = new Vector2(-40f, scrollHeight); // 높이 직접 지정
            // anchoredPosition.y는 상단 기준이므로, 상단을 scrollTopY에 위치
            scrollAreaRect.anchoredPosition = new Vector2(0f, scrollTopY);
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateDetailViewGoalGrid: 스크롤 영역 설정 - y={y}, scrollTopY={scrollTopY}, scrollBottomY={scrollBottomY}, scrollHeight={scrollHeight}, panelHeight={panelHeight}, scrollAreaRect.sizeDelta={scrollAreaRect.sizeDelta}, scrollAreaRect.anchoredPosition={scrollAreaRect.anchoredPosition}");
#endif
            
            // 스크롤 영역 배경 추가 (색상 통일을 위해 제거하거나 투명하게)
            Image scrollAreaImage = scrollArea.AddComponent<Image>();
            scrollAreaImage.color = new Color(0.15f, 0.15f, 0.2f, 0.8f); // 카드와 동일한 색상으로 통일
            scrollAreaImage.raycastTarget = false;
            
            ScrollRect scrollRect = scrollArea.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            
            // Viewport
            GameObject viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollArea.transform, false);
            
            RectTransform viewportRect = viewport.AddComponent<RectTransform>();
            // Viewport는 ScrollArea의 전체 영역을 차지하도록 설정
            // anchor를 (0, 0) ~ (1, 1)로 설정하여 ScrollArea 전체를 차지
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.pivot = new Vector2(0.5f, 0.5f);
            viewportRect.sizeDelta = Vector2.zero;
            viewportRect.anchoredPosition = Vector2.zero;
            
            Image viewportImage = viewport.AddComponent<Image>();
            // Mask가 제대로 작동하도록 배경색 설정 (투명하지만 존재해야 함)
            viewportImage.color = new Color(0f, 0f, 0f, 0.01f); // 거의 투명하지만 0이 아님
            viewportImage.raycastTarget = false;
            
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            
            scrollRect.viewport = viewportRect;
            
            // Content (그리드)
            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            
            RectTransform contentRect = content.AddComponent<RectTransform>();
            // Content는 Viewport의 전체 너비를 사용하도록 설정
            // VerticalLayoutGroup은 위에서 아래로 배치하므로 anchor를 왼쪽 위로 설정
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f); // 상단 중앙 pivot
            contentRect.sizeDelta = new Vector2(0f, 0f); // 너비는 Viewport에 맞추고, 높이는 자동으로 조정
            contentRect.anchoredPosition = Vector2.zero;
            
            // Content 배경 제거 (카드 배경과 통일하기 위해)
            // Image contentBg = content.AddComponent<Image>();
            // contentBg.color = new Color(0.15f, 0.2f, 0.25f, 0.6f);
            // contentBg.raycastTarget = false;
            
            // 목록형 레이아웃 (VerticalLayoutGroup 사용)
            VerticalLayoutGroup layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(20, 20, 20, 20);
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            
            ContentSizeFitter contentFitter = content.AddComponent<ContentSizeFitter>();
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            
            scrollRect.content = contentRect;
            
            // 모든 목표 수집 (weaponType 목표, 레벨 목표, 스탯 강화 목표)
            var allGoals = CollectAllGoals(weaponType, weaponId, data, goalSystem);
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateDetailViewGoalGrid: weaponType={weaponType}, weaponId={weaponId}, allGoals.Count={allGoals.Count}, scrollHeight={scrollHeight}, scrollTopY={scrollTopY}, scrollBottomY={scrollBottomY}");
#endif
            
            // 페이지네이션 적용
            int totalPages = Mathf.CeilToInt((float)allGoals.Count / GOALS_PER_PAGE);
            if (totalPages == 0) totalPages = 1;
            
            // 페이지 범위 확인 및 조정 (초기화하지 않고 유지)
            if (_currentGoalPage >= totalPages) _currentGoalPage = totalPages - 1;
            if (_currentGoalPage < 0) _currentGoalPage = 0;
            
            int startIndex = _currentGoalPage * GOALS_PER_PAGE;
            int endIndex = Mathf.Min(startIndex + GOALS_PER_PAGE, allGoals.Count);
            
            // 현재 페이지의 목표만 표시
            for (int i = startIndex; i < endIndex; i++)
            {
                var goalInfo = allGoals[i];
                CreateUnifiedGoalCard(content, goalInfo);
            }
            
            // 페이지 버튼 UI 추가 (좌측 상단)
            // totalPages를 전달하여 버튼 생성
            CreateGoalPageButtons(_detailViewPanel, totalPages, 0f);
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateDetailViewGoalGrid: 페이지네이션 완료 - 현재 페이지={_currentGoalPage + 1}/{totalPages}, 표시된 목표={endIndex - startIndex}개 (인덱스 {startIndex}~{endIndex - 1})");
#endif
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateDetailViewGoalGrid: 모든 목표 카드 생성 완료. content.childCount={content.transform.childCount}");
#endif
            
            // 레이아웃 업데이트 (페이지네이션 사용 시 스크롤 불필요)
            scrollRect.vertical = false; // 페이지네이션 사용 시 스크롤 비활성화
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateDetailViewGoalGrid: 페이지네이션 적용 완료. 현재 페이지={_currentGoalPage + 1}/{totalPages}, 표시된 목표={endIndex - startIndex}개");
#endif
        }
        
        /// <summary>
        /// 모든 목표 수집 (weaponType 목표, 레벨 목표, 스탯 강화 목표)
        /// </summary>
        private List<UnifiedGoalInfo> CollectAllGoals(string weaponType, string weaponId, PlayerProficiencyData data, PlayerProficiencyGoalSystem goalSystem)
        {
            var allGoals = new List<UnifiedGoalInfo>();
            
            // 1. weaponType별 목표 (마일스톤 목표)
            var goals = goalSystem.GetGoalsForWeaponType(weaponType);
            foreach (var goal in goals)
            {
                bool isAchieved = false;
                string targetWeaponId = weaponId;
                string targetGoalType = goal.goalId;
                
                // goalId 파싱
                if (goal.goalId.StartsWith("weapon_") && goal.goalId.Contains("_level_"))
                {
                    string[] parts = goal.goalId.Split('_');
                    if (parts.Length >= 4)
                    {
                        targetWeaponId = parts[3];
                        targetGoalType = $"{parts[0]}_{parts[1]}_{parts[2]}";
                    }
                }
                else if (goal.goalId.StartsWith("total_"))
                {
                    string[] parts = goal.goalId.Split('_');
                    if (parts.Length >= 3)
                    {
                        // 마일스톤 목표는 weaponType별로 저장되므로, weaponType에 해당하는 weaponId를 찾아야 함
                        // goalId 형식: "total_kills_pst" -> goalType: "total_kills", weaponType: "pst"
                        targetGoalType = $"{parts[0]}_{parts[1]}"; // "total_kills"
                        string goalWeaponType = parts[2]; // "pst"
                        
                        // 마일스톤 목표는 weaponType에 해당하는 모든 weaponId에 저장되므로,
                        // 현재 weaponId로 먼저 확인하고, 없으면 weaponType에 해당하는 다른 weaponId 확인
                        isAchieved = PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, targetGoalType);
                        
                        // 현재 weaponId로 확인 실패 시, weaponType에 해당하는 다른 weaponId 확인
                        if (!isAchieved && data?.milestoneStats?.itemStats != null)
                        {
                            foreach (var itemStats in data.milestoneStats.itemStats.Values)
                            {
                                if (itemStats.weaponType == goalWeaponType && !string.IsNullOrEmpty(itemStats.uniqueId))
                                {
                                    if (PlayerProficiencyDataManager.IsOtherGoalAchieved(data, itemStats.uniqueId, targetGoalType))
                                    {
                                        isAchieved = true;
                                        break;
                                    }
                                }
                            }
                        }
                        
                        // weaponId를 찾지 못한 경우 weaponType으로 확인 (마이그레이션 호환성)
                        if (!isAchieved)
                        {
                            isAchieved = PlayerProficiencyDataManager.IsOtherGoalAchieved(data, goalWeaponType, targetGoalType);
                        }
                        
                        // targetWeaponId는 표시용으로 현재 weaponId 사용
                        targetWeaponId = weaponId;
                    }
                }
                else
                {
                    // 마일스톤 목표가 아닌 경우 기존 로직 사용
                    isAchieved = PlayerProficiencyDataManager.IsOtherGoalAchieved(data, targetWeaponId, targetGoalType);
                }
                
                // weaponType별 목표는 weaponType별 집계 값을 사용
                int currentValue = 0;
                switch (goal.goalType)
                {
                    case GoalType.TotalKills:
                        currentValue = goalSystem.GetTotalKillsForType(weaponType);
                        break;
                    case GoalType.TotalHeadshots:
                        currentValue = goalSystem.GetTotalHeadshotsForType(weaponType);
                        break;
                    case GoalType.TotalMeleeAttacks:
                        currentValue = goalSystem.GetTotalMeleeAttacksForType(weaponType);
                        break;
                    case GoalType.TotalRocketAttacks:
                        currentValue = goalSystem.GetTotalRocketAttacksForType(weaponType);
                        break;
                    case GoalType.TotalDamage:
                        currentValue = goalSystem.GetTotalDamageForType(weaponType);
                        break;
                    default:
                        currentValue = GetGoalCurrentValueForWeaponId(goal, weaponId, data);
                        break;
                }
                
                allGoals.Add(new UnifiedGoalInfo
                {
                    goalName = GetGoalName(goal),
                    goalType = goal.goalType,
                    isAchieved = isAchieved,
                    displayValue = isAchieved 
                        ? $"{L.UI.GoalAchieved} | {currentValue:N0} / {goal.targetValue:N0}" 
                        : $"{currentValue:N0} / {goal.targetValue:N0}",
                    targetValue = goal.targetValue,
                    currentValue = currentValue,
                    icon = LoadGoalIcon(goal.goalType)
                });
            }
            
            // 2. 레벨 목표 (100, 101)
            int maxLevel = 0;
            if (data.milestoneStats?.itemStats != null && !string.IsNullOrEmpty(weaponId))
            {
                if (data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    var itemStats = data.milestoneStats.itemStats[weaponId];
                    maxLevel = itemStats.maxLevel;
                }
            }
            
            bool level100Achieved = PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_100_level");
            allGoals.Add(new UnifiedGoalInfo
            {
                goalName = L.UI.GoalLevel100,
                goalType = GoalType.WeaponLevel100,
                isAchieved = level100Achieved,
                displayValue = level100Achieved 
                    ? $"{L.UI.GoalAchieved} | {maxLevel} / 100" 
                    : $"{L.UI.GoalNotAchieved} | {maxLevel} / 100",
                targetValue = 100,
                currentValue = maxLevel,
                icon = LoadGoalIcon(GoalType.WeaponLevel100)
            });
            
            bool level101Achieved = PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_101_level");
            allGoals.Add(new UnifiedGoalInfo
            {
                goalName = L.UI.GoalLevel101,
                goalType = GoalType.WeaponLevel101,
                isAchieved = level101Achieved,
                displayValue = level101Achieved 
                    ? $"{L.UI.GoalAchieved} | {maxLevel} / 101" 
                    : $"{L.UI.GoalNotAchieved} | {maxLevel} / 101",
                targetValue = 101,
                currentValue = maxLevel,
                icon = LoadGoalIcon(GoalType.WeaponLevel101)
            });
            
            // 3. 스탯 강화 목표
            bool isMelee = false;
            if (_selectedWeaponForDetail != null)
            {
                isMelee = GunHelper.IsMeleeWeapon(_selectedWeaponForDetail);
            }
            else if (_selectedItemStats != null)
            {
                isMelee = _selectedItemStats.weaponType == "Melee";
            }
            
            List<int>? availableStats = null;
            if (_selectedWeaponForDetail != null)
            {
                availableStats = StatBoostSystem.GetAvailableIncreaseStats(_selectedWeaponForDetail);
            }
            else if (_selectedItemStats != null)
            {
                if (_selectedItemStats.weaponType == "Melee")
                {
                    availableStats = StatBoostSystem.GetMeleeWeaponStats().ToList();
                }
                else
                {
                    availableStats = new List<int>
                    {
                        "Damage".GetHashCode(),
                        "CritDamageFactor".GetHashCode(),
                        "BulletSpeed".GetHashCode(),
                        "BulletDistance".GetHashCode(),
                        "MoveSpeedMultiplier".GetHashCode(),
                        "AdsWalkSpeedMultiplier".GetHashCode(),
                        "SoundRange".GetHashCode(),
                        "ShootSpeed".GetHashCode(),
                        "Capacity".GetHashCode(),
                        "ReloadTime".GetHashCode(),
                        "ADSTime".GetHashCode(),
                        "ScatterFactor".GetHashCode(),
                        "ScatterFactorADS".GetHashCode(),
                        "RecoilScaleV".GetHashCode(),
                        "RecoilScaleH".GetHashCode()
                    };
                }
            }
            
            if (availableStats != null && availableStats.Count > 0)
            {
                Dictionary<int, float> currentBoosts = new Dictionary<int, float>();
                if (data?.milestoneStats?.itemStats != null && !string.IsNullOrEmpty(weaponId))
                {
                    if (data.milestoneStats.itemStats.ContainsKey(weaponId))
                    {
                        var itemStats = data.milestoneStats.itemStats[weaponId];
                        if (itemStats.maxStatBoosts != null)
                        {
                            currentBoosts = itemStats.maxStatBoosts;
                        }
                    }
                }
                
                foreach (var statHash in availableStats)
                {
                    // 스탯 이름 가져오기 (공통 메서드 사용)
                    string statName = GetStatNameForHash(statHash);
                    
                    float currentBoost = currentBoosts.ContainsKey(statHash) ? currentBoosts[statHash] : 0f;
                    
                    if (isMelee)
                    {
                        // 근접무기: 40%, 50%
                        bool has40 = PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "40");
                        bool has50 = PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
                        
                        allGoals.Add(new UnifiedGoalInfo
                        {
                            goalName = string.Format(L.UI.StatBoost40, statName),
                            goalType = GoalType.StatBoost40,
                            isAchieved = has40,
                            displayValue = has40 
                                ? $"{L.UI.GoalAchieved} | {currentBoost:F1}% / 40%" 
                                : $"{currentBoost:F1}% / 40%",
                            targetPercent = 40f,
                            currentPercent = currentBoost,
                            icon = LoadGoalIcon(GoalType.StatBoost40)
                        });
                        
                        allGoals.Add(new UnifiedGoalInfo
                        {
                            goalName = string.Format(L.UI.StatBoost50, statName),
                            goalType = GoalType.StatBoost50,
                            isAchieved = has50,
                            displayValue = has50 
                                ? $"{L.UI.GoalAchieved} | {currentBoost:F1}% / 50%" 
                                : $"{currentBoost:F1}% / 50%",
                            targetPercent = 50f,
                            currentPercent = currentBoost,
                            icon = LoadGoalIcon(GoalType.StatBoost50)
                        });
                    }
                    else
                    {
                        // 총기: 50%
                        bool has50 = PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
                        
                        allGoals.Add(new UnifiedGoalInfo
                        {
                            goalName = string.Format(L.UI.StatBoost50, statName),
                            goalType = GoalType.StatBoost50,
                            isAchieved = has50,
                            displayValue = has50 ? $"{L.UI.GoalAchieved} | {currentBoost:F1}% / 50%" : $"{currentBoost:F1}% / 50%",
                            targetPercent = 50f,
                            currentPercent = currentBoost,
                            icon = LoadGoalIcon(GoalType.StatBoost50)
                        });
                    }
                }
            }
            
            return allGoals;
        }
        
        /// <summary>
        /// 스탯 해시로부터 스탯 이름 가져오기 (공통 메서드)
        /// </summary>
        private string GetStatNameForHash(int statHash)
        {
            string statName = "";
            
            // 1. 먼저 선택된 무기로 시도
            Item? weaponForStatName = _selectedWeaponForDetail;
            if (weaponForStatName == null && _selectedWeaponTypeId.HasValue)
            {
                weaponForStatName = FindItemByTypeId(_selectedWeaponTypeId.Value);
            }
            
            // 2. StatLocalizationHelper로 로컬라이즈된 이름 가져오기
            statName = StatLocalizationHelper.GetLocalizedStatName(statHash, weaponForStatName);
            
            // 3. 실패하면 Stat_* 키로 시도
            if (string.IsNullOrEmpty(statName))
            {
                string? statKey = StatLocalizationHelper.GetStatKeyFromHash(statHash);
                if (!string.IsNullOrEmpty(statKey))
                {
                    statName = StatLocalizationHelper.GetGameLocalizedText(statKey);
                }
            }
            
            // 4. 여전히 실패하면 기본값 사용 (해시코드 대신 더 나은 표시)
            if (string.IsNullOrEmpty(statName) || (statName.StartsWith("Stat_") && statName.Length > 10))
            {
                // 해시코드처럼 보이는 경우, Stat_* 키를 사용
                string? statKey = StatLocalizationHelper.GetStatKeyFromHash(statHash);
                if (!string.IsNullOrEmpty(statKey))
                {
                    statName = statKey.Replace("Stat_", ""); // "Stat_Damage" -> "Damage"
                }
                else
                {
                    statName = $"스탯_{statHash}"; // 최후의 수단
                }
            }
            
            return statName;
        }
        
        /// <summary>
        /// 통합 목표 카드 생성
        /// </summary>
        private void CreateUnifiedGoalCard(GameObject parent, UnifiedGoalInfo goalInfo)
        {
            GameObject cardObj = new GameObject($"GoalCard_{goalInfo.goalName}");
            cardObj.transform.SetParent(parent.transform, false);
            
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0f, 1f);
            cardRect.anchorMax = new Vector2(1f, 1f);
            cardRect.pivot = new Vector2(0f, 1f);
            cardRect.sizeDelta = new Vector2(0f, 50f);
            
            LayoutElement layoutElement = cardObj.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 50f;
            layoutElement.flexibleWidth = 1f;
            layoutElement.minWidth = 0f;
            
            Image cardImage = cardObj.AddComponent<Image>();
            cardImage.color = new Color(0.15f, 0.15f, 0.2f, 0.8f);
            cardImage.raycastTarget = false;
            
            float padding = 10f;
            
            // 아이콘
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(32f, 32f);
            iconRect.anchoredPosition = new Vector2(padding + 16f, 0f);
            
            if (goalInfo.icon != null)
            {
                Image iconImage = iconObj.AddComponent<Image>();
                iconImage.sprite = goalInfo.icon;
                iconImage.preserveAspect = true;
                iconImage.color = goalInfo.isAchieved ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f);
                iconImage.raycastTarget = false;
            }
            else
            {
                Image iconBgImage = iconObj.AddComponent<Image>();
                iconBgImage.color = goalInfo.isAchieved ? new Color(0.3f, 0.6f, 0.3f, 0.5f) : new Color(0.3f, 0.3f, 0.3f, 0.5f);
                iconBgImage.raycastTarget = false;
            }
            
            // 목표 이름
            GameObject nameObj = new GameObject("Name");
            nameObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 0.5f);
            nameRect.sizeDelta = new Vector2(-padding * 2 - 200f, 0f);
            nameRect.anchoredPosition = new Vector2(padding + 40f, 0f);
            
            TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
            nameText.text = goalInfo.goalName;
            nameText.fontSize = 14;
            nameText.color = goalInfo.isAchieved ? new Color(0.95f, 1f, 0.95f, 1f) : TEXT_COLOR;
            nameText.alignment = TextAlignmentOptions.Left;
            nameText.fontStyle = FontStyles.Bold;
            nameText.enableWordWrapping = false;
            nameText.raycastTarget = false;
            
            // 수치값
            GameObject valueObj = new GameObject("Value");
            valueObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform valueRect = valueObj.AddComponent<RectTransform>();
            valueRect.anchorMin = new Vector2(1f, 0.5f);
            valueRect.anchorMax = new Vector2(1f, 0.5f);
            valueRect.pivot = new Vector2(1f, 0.5f);
            valueRect.sizeDelta = new Vector2(180f, 20f);
            valueRect.anchoredPosition = new Vector2(-padding, 0f);
            
            TextMeshProUGUI valueText = valueObj.AddComponent<TextMeshProUGUI>();
            valueText.text = goalInfo.displayValue;
            valueText.fontSize = 14;
            valueText.color = goalInfo.isAchieved ? new Color(0.3f, 1f, 0.3f, 1f) : TEXT_COLOR;
            valueText.alignment = TextAlignmentOptions.Right;
            valueText.fontStyle = FontStyles.Bold;
            valueText.raycastTarget = false;
        }
        
        /// <summary>
        /// 목표 페이지 버튼 생성
        /// </summary>
        private void CreateGoalPageButtons(GameObject parent, int totalPages, float y)
        {
            // 페이지가 1개 이하면 버튼 표시 안 함 (2페이지 이상일 때만 표시)
            if (totalPages <= 1)
                return;
            
            // 기존 페이지 버튼 패널 제거
            if (_goalPageButtonPanel != null)
            {
                UnityEngine.Object.Destroy(_goalPageButtonPanel);
                _goalPageButtonPanel = null;
            }
            
            // 페이지 버튼 패널 생성 (좌측 상단)
            _goalPageButtonPanel = new GameObject("GoalPageButtonPanel");
            _goalPageButtonPanel.transform.SetParent(parent.transform, false);
            
            RectTransform panelRect = _goalPageButtonPanel.AddComponent<RectTransform>();
            // 좌측 상단에 배치
            RectTransform detailRect = parent.GetComponent<RectTransform>();
            if (detailRect == null)
                return;
            
            // 좌측 상단 위치 계산
            // anchor가 (0, 1)이므로 좌측 상단 기준
            // 좌측에서 20f, 상단에서 20f 아래
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.sizeDelta = new Vector2(400f, 40f);
            panelRect.anchoredPosition = new Vector2(20f, -20f); // 좌측에서 20f, 상단에서 20f 아래
            
            HorizontalLayoutGroup layout = _goalPageButtonPanel.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            
            // 이전 버튼
            GameObject prevButtonObj = new GameObject("PrevButton");
            prevButtonObj.transform.SetParent(_goalPageButtonPanel.transform, false);
            
            Button prevButton = prevButtonObj.AddComponent<Button>();
            Image prevButtonImage = prevButtonObj.AddComponent<Image>();
            prevButtonImage.color = _currentGoalPage > 0 ? TAB_NORMAL_COLOR : new Color(0.1f, 0.1f, 0.1f, 0.5f);
            prevButtonImage.raycastTarget = true;
            
            RectTransform prevButtonRect = prevButtonObj.GetComponent<RectTransform>();
            prevButtonRect.sizeDelta = new Vector2(80f, 30f);
            
            // LayoutElement 추가하여 레이아웃 그룹에서 제대로 배치되도록
            LayoutElement prevLayoutElement = prevButtonObj.AddComponent<LayoutElement>();
            prevLayoutElement.preferredWidth = 80f;
            prevLayoutElement.preferredHeight = 30f;
            prevLayoutElement.flexibleWidth = 0f;
            prevLayoutElement.flexibleHeight = 0f;
            
            // 버튼 텍스트는 별도 자식에 추가
            GameObject prevButtonTextObj = new GameObject("Text");
            prevButtonTextObj.transform.SetParent(prevButtonObj.transform, false);
            
            RectTransform prevButtonTextRect = prevButtonTextObj.AddComponent<RectTransform>();
            prevButtonTextRect.anchorMin = Vector2.zero;
            prevButtonTextRect.anchorMax = Vector2.one;
            prevButtonTextRect.sizeDelta = Vector2.zero;
            prevButtonTextRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI prevButtonText = prevButtonTextObj.AddComponent<TextMeshProUGUI>();
            prevButtonText.text = L.UI.PagePrev;
            prevButtonText.fontSize = 14;
            prevButtonText.color = Color.white; // 명확하게 보이도록 흰색
            prevButtonText.alignment = TextAlignmentOptions.Center;
            prevButtonText.raycastTarget = false;
            
            prevButton.interactable = _currentGoalPage > 0;
            prevButton.onClick.AddListener(() =>
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] 이전 버튼 클릭: 현재 페이지={_currentGoalPage}, 총 페이지={totalPages}");
#endif
                if (_currentGoalPage > 0)
                {
                    _currentGoalPage--;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] 페이지 변경: {_currentGoalPage + 1} -> {_currentGoalPage}");
#endif
                    RefreshDetailView();
                }
            });
            
            // 페이지 번호 표시
            GameObject pageTextObj = new GameObject("PageText");
            pageTextObj.transform.SetParent(_goalPageButtonPanel.transform, false);
            
            RectTransform pageTextRect = pageTextObj.AddComponent<RectTransform>();
            pageTextRect.sizeDelta = new Vector2(120f, 30f);
            
            // LayoutElement 추가
            LayoutElement pageLayoutElement = pageTextObj.AddComponent<LayoutElement>();
            pageLayoutElement.preferredWidth = 120f;
            pageLayoutElement.preferredHeight = 30f;
            pageLayoutElement.flexibleWidth = 0f;
            pageLayoutElement.flexibleHeight = 0f;
            
            TextMeshProUGUI pageText = pageTextObj.AddComponent<TextMeshProUGUI>();
            pageText.text = $"{_currentGoalPage + 1} / {totalPages}";
            pageText.fontSize = 14;
            pageText.color = Color.white; // 명확하게 보이도록 흰색
            pageText.alignment = TextAlignmentOptions.Center;
            pageText.raycastTarget = false;
            
            // 다음 버튼
            GameObject nextButtonObj = new GameObject("NextButton");
            nextButtonObj.transform.SetParent(_goalPageButtonPanel.transform, false);
            
            Button nextButton = nextButtonObj.AddComponent<Button>();
            Image nextButtonImage = nextButtonObj.AddComponent<Image>();
            nextButtonImage.color = _currentGoalPage < totalPages - 1 ? TAB_NORMAL_COLOR : new Color(0.1f, 0.1f, 0.1f, 0.5f);
            nextButtonImage.raycastTarget = true;
            
            RectTransform nextButtonRect = nextButtonObj.GetComponent<RectTransform>();
            nextButtonRect.sizeDelta = new Vector2(80f, 30f);
            
            // LayoutElement 추가하여 레이아웃 그룹에서 제대로 배치되도록
            LayoutElement nextLayoutElement = nextButtonObj.AddComponent<LayoutElement>();
            nextLayoutElement.preferredWidth = 80f;
            nextLayoutElement.preferredHeight = 30f;
            nextLayoutElement.flexibleWidth = 0f;
            nextLayoutElement.flexibleHeight = 0f;
            
            // 버튼 텍스트는 별도 자식에 추가
            GameObject nextButtonTextObj = new GameObject("Text");
            nextButtonTextObj.transform.SetParent(nextButtonObj.transform, false);
            
            RectTransform nextButtonTextRect = nextButtonTextObj.AddComponent<RectTransform>();
            nextButtonTextRect.anchorMin = Vector2.zero;
            nextButtonTextRect.anchorMax = Vector2.one;
            nextButtonTextRect.sizeDelta = Vector2.zero;
            nextButtonTextRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI nextButtonText = nextButtonTextObj.AddComponent<TextMeshProUGUI>();
            nextButtonText.text = L.UI.PageNext;
            nextButtonText.fontSize = 14;
            nextButtonText.color = Color.white; // 명확하게 보이도록 흰색
            nextButtonText.alignment = TextAlignmentOptions.Center;
            nextButtonText.raycastTarget = false;
            
            nextButton.interactable = _currentGoalPage < totalPages - 1;
            nextButton.onClick.AddListener(() =>
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] 다음 버튼 클릭: 현재 페이지={_currentGoalPage}, 총 페이지={totalPages}");
#endif
                if (_currentGoalPage < totalPages - 1)
                {
                    _currentGoalPage++;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] 페이지 변경: {_currentGoalPage - 1} -> {_currentGoalPage}");
#endif
                    RefreshDetailView();
                }
            });
        }
        
        /// <summary>
        /// 목표 카드 생성 (목록형)
        /// </summary>
        private void CreateGoalCard(GameObject parent, GoalDefinition goal, bool isAchieved, PlayerProficiencyGoalSystem goalSystem)
        {
            // weaponId 가져오기
            string weaponId = "";
            if (_selectedWeaponForDetail != null)
            {
                weaponId = _selectedWeaponForDetail.TypeID.ToString();
            }
            else if (_selectedWeaponTypeId.HasValue)
            {
                weaponId = _selectedWeaponTypeId.Value.ToString();
            }
            
            var data = PlayerProficiencyDataManager.Instance.GetData();
            
            GameObject cardObj = new GameObject($"GoalCard_{goal.goalId}");
            cardObj.transform.SetParent(parent.transform, false);
            
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            // VerticalLayoutGroup이 자동으로 배치하므로 anchor와 pivot 설정
            cardRect.anchorMin = new Vector2(0f, 1f);
            cardRect.anchorMax = new Vector2(1f, 1f);
            cardRect.pivot = new Vector2(0f, 1f); // 왼쪽 상단 pivot
            cardRect.sizeDelta = new Vector2(0f, 50f); // 높이 고정
            cardRect.anchoredPosition = Vector2.zero;
            
            // VerticalLayoutGroup이 자동으로 배치하므로 명시적으로 크기 설정
            LayoutElement layoutElement = cardObj.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 50f;
            layoutElement.flexibleWidth = 1f;
            layoutElement.minWidth = 0f;
            
            // 배경 (목록형에서 구분을 위해 배경색 설정)
            Image cardImage = cardObj.AddComponent<Image>();
            cardImage.color = new Color(0.15f, 0.15f, 0.2f, 0.8f); // 더 진한 배경색으로 변경
            cardImage.raycastTarget = false; // 클릭 이벤트는 필요 없음
            
            float padding = 10f;
            
            // 목록형 레이아웃: 목표명 | 아이콘 | 수치값 (가로 배치)
            // 아이콘 (왼쪽)
            Sprite? goalIcon = LoadGoalIcon(goal.goalType);
            
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(32f, 32f);
            iconRect.anchoredPosition = new Vector2(padding + 16f, 0f);
            
            if (goalIcon != null)
            {
                Image iconImage = iconObj.AddComponent<Image>();
                iconImage.sprite = goalIcon;
                iconImage.preserveAspect = true;
                iconImage.color = isAchieved ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f);
                iconImage.raycastTarget = false;
            }
            else
            {
                Image iconBgImage = iconObj.AddComponent<Image>();
                iconBgImage.color = isAchieved ? new Color(0.3f, 0.6f, 0.3f, 0.5f) : new Color(0.3f, 0.3f, 0.3f, 0.5f);
                iconBgImage.raycastTarget = false;
            }
            
            // 목표 이름 (중앙)
            GameObject nameObj = new GameObject("Name");
            nameObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 0.5f);
            nameRect.sizeDelta = new Vector2(-padding * 2 - 200f, 0f); // 오른쪽에 수치값 공간 확보
            nameRect.anchoredPosition = new Vector2(padding + 40f, 0f);
            
            TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
            nameText.text = GetGoalName(goal);
            nameText.fontSize = 14;
            // 더 밝은 색상으로 변경하여 가시성 향상
            nameText.color = isAchieved ? new Color(0.95f, 1f, 0.95f, 1f) : TEXT_COLOR;
            nameText.alignment = TextAlignmentOptions.Left;
            nameText.fontStyle = FontStyles.Bold;
            nameText.enableWordWrapping = false;
            nameText.raycastTarget = false;
            
            // 수치값 (오른쪽)
            GameObject valueObj = new GameObject("Value");
            valueObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform valueRect = valueObj.AddComponent<RectTransform>();
            valueRect.anchorMin = new Vector2(1f, 0.5f);
            valueRect.anchorMax = new Vector2(1f, 0.5f);
            valueRect.pivot = new Vector2(1f, 0.5f);
            valueRect.sizeDelta = new Vector2(180f, 20f);
            valueRect.anchoredPosition = new Vector2(-padding, 0f);
            
            TextMeshProUGUI valueText = valueObj.AddComponent<TextMeshProUGUI>();
            // weaponId별 현재 수치 가져오기
            int currentValue = GetGoalCurrentValueForWeaponId(goal, weaponId, data);
            // 달성 시: "달성 | 최대도달수치 / 목표수치", 미달성 시: "현재수치 / 목표수치"
            if (isAchieved)
            {
                valueText.text = $"{L.UI.GoalAchieved} | {currentValue:N0} / {goal.targetValue:N0}";
            }
            else
            {
                valueText.text = $"{currentValue:N0} / {goal.targetValue:N0}";
            }
            valueText.fontSize = 14;
            // 달성 시 초록색, 미달성 시 기본 색상
            valueText.color = isAchieved ? new Color(0.3f, 1f, 0.3f, 1f) : TEXT_COLOR;
            valueText.alignment = TextAlignmentOptions.Right;
            valueText.fontStyle = FontStyles.Bold;
            valueText.raycastTarget = false;
        }
        
        /// <summary>
        /// 보더 라인 생성
        /// </summary>
        private void CreateBorderLine(GameObject parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, float thickness, Color color)
        {
            GameObject lineObj = new GameObject(name);
            lineObj.transform.SetParent(parent.transform, false);
            
            RectTransform lineRect = lineObj.AddComponent<RectTransform>();
            lineRect.anchorMin = anchorMin;
            lineRect.anchorMax = anchorMax;
            lineRect.pivot = pivot;
            
            // 라인 두께 설정
            if (Mathf.Approximately(anchorMin.x, anchorMax.x)) // 세로 라인 (왼쪽/오른쪽)
            {
                lineRect.sizeDelta = new Vector2(thickness, 0f);
                lineRect.anchoredPosition = Vector2.zero;
            }
            else // 가로 라인 (상단/하단)
            {
                lineRect.sizeDelta = new Vector2(0f, thickness);
                lineRect.anchoredPosition = Vector2.zero;
            }
            
            Image lineImage = lineObj.AddComponent<Image>();
            lineImage.color = color;
            lineImage.raycastTarget = false;
        }
        
        /// <summary>
        /// 목표 카드 호버 진입 이벤트
        /// </summary>
        private void OnGoalCardHoverEnter(GameObject cardObj, Image cardImage, Color originalBorderColor, bool isAchieved)
        {
            // 카드 색상 밝게
            Color originalColor = cardImage.color;
            Color hoverColor = new Color(
                Mathf.Min(originalColor.r + 0.1f, 1f),
                Mathf.Min(originalColor.g + 0.1f, 1f),
                Mathf.Min(originalColor.b + 0.1f, 1f),
                originalColor.a
            );
            cardImage.color = hoverColor;
            
            // 보더 색상 밝게
            Color hoverBorderColor = new Color(
                Mathf.Min(originalBorderColor.r + 0.2f, 1f),
                Mathf.Min(originalBorderColor.g + 0.2f, 1f),
                Mathf.Min(originalBorderColor.b + 0.2f, 1f),
                originalBorderColor.a
            );
            
            // 보더 라인들 업데이트
            foreach (Transform child in cardObj.transform)
            {
                if (child.name.Contains("Border"))
                {
                    Image lineImage = child.GetComponent<Image>();
                    if (lineImage != null)
                    {
                        lineImage.color = hoverBorderColor;
                    }
                }
            }
        }
        
        /// <summary>
        /// 목표 카드 호버 종료 이벤트
        /// </summary>
        private void OnGoalCardHoverExit(GameObject cardObj, Image cardImage, Color originalBorderColor, bool isAchieved)
        {
            // 원래 색상으로 복원
            cardImage.color = isAchieved 
                ? new Color(0.2f, 0.6f, 0.3f, 0.9f)  // 녹색 (달성)
                : new Color(0.3f, 0.3f, 0.3f, 0.9f); // 회색 (미달성)
            
            // 보더 라인들 원래 색상으로 복원
            foreach (Transform child in cardObj.transform)
            {
                if (child.name.Contains("Border"))
                {
                    Image lineImage = child.GetComponent<Image>();
                    if (lineImage != null)
                    {
                        lineImage.color = originalBorderColor;
                    }
                }
            }
        }
        
        /// <summary>
        /// 무기 카드 호버 진입 이벤트
        /// </summary>
        private void OnWeaponCardHoverEnter(GameObject cardObj, Image cardImage, Color originalBorderColor)
        {
            // 카드 색상 밝게
            Color originalColor = cardImage.color;
            Color hoverColor = new Color(
                Mathf.Min(originalColor.r + 0.1f, 1f),
                Mathf.Min(originalColor.g + 0.1f, 1f),
                Mathf.Min(originalColor.b + 0.1f, 1f),
                originalColor.a
            );
            cardImage.color = hoverColor;
            
            // 보더 색상 밝게
            Color hoverBorderColor = new Color(
                Mathf.Min(originalBorderColor.r + 0.2f, 1f),
                Mathf.Min(originalBorderColor.g + 0.2f, 1f),
                Mathf.Min(originalBorderColor.b + 0.2f, 1f),
                originalBorderColor.a
            );
            
            // 보더 라인들 업데이트
            foreach (Transform child in cardObj.transform)
            {
                if (child.name.Contains("Border"))
                {
                    Image lineImage = child.GetComponent<Image>();
                    if (lineImage != null)
                    {
                        lineImage.color = hoverBorderColor;
                    }
                }
            }
        }
        
        /// <summary>
        /// 무기 카드 호버 종료 이벤트
        /// </summary>
        private void OnWeaponCardHoverExit(GameObject cardObj, Image cardImage, Color originalBorderColor)
        {
            // 원래 색상으로 복원
            cardImage.color = new Color(0.15f, 0.25f, 0.35f, 0.95f);
            
            // 보더 라인들 원래 색상으로 복원
            foreach (Transform child in cardObj.transform)
            {
                if (child.name.Contains("Border"))
                {
                    Image lineImage = child.GetComponent<Image>();
                    if (lineImage != null)
                    {
                        lineImage.color = originalBorderColor;
                    }
                }
            }
        }
        
        /// <summary>
        /// 목표 타입별 아이콘 로드
        /// </summary>
        private Sprite? LoadGoalIcon(GoalType goalType)
        {
            // 캐시 확인
            if (_goalIconCache.ContainsKey(goalType))
            {
                return _goalIconCache[goalType];
            }
            
            // 아이콘 파일명 매핑
            string iconFileName = goalType switch
            {
                GoalType.WeaponLevel100 => "goal_level100.png",
                GoalType.WeaponLevel101 => "goal_level101.png",
                // GoalType.WeaponLevel120은 아이콘 없이 텍스트만 표시
                GoalType.StatBoost50 => "goal_statboost50.png",
                GoalType.StatBoost40 => "goal_statboost40.png",
                GoalType.TotalKills => "goal_kills.png",
                GoalType.TotalHeadshots => "goal_headshots.png",
                GoalType.TotalMeleeAttacks => "goal_melee.png",
                GoalType.TotalRocketAttacks => "goal_melee.png", // 로켓 공격 아이콘 (근접 공격 아이콘 재사용)
                GoalType.TotalDamage => "goal_damage.png",
                GoalType.PerfectKillCount => "goal_perfectkill.png",
                GoalType.WeaponTypeMastery => "goal_mastery.png",
                _ => null
            };
            
            if (string.IsNullOrEmpty(iconFileName))
            {
                _goalIconCache[goalType] = null;
                return null;
            }
            
            // 모드 경로 찾기
            string modPath = GetModPath();
            if (string.IsNullOrEmpty(modPath))
            {
                Debug.LogWarning("[PlayerProficiency] 모드 경로를 찾을 수 없어 아이콘을 로드할 수 없습니다. (GetModPath 반환 null, 위 GetModPath 로그에서 시도한 경로 확인)");
                _goalIconCache[goalType] = null;
                return null;
            }
#if DEBUG
            Debug.Log($"[PlayerProficiency] LoadGoalIcon: 사용 중인 모드 경로 = {modPath}, 아이콘파일 = {iconFileName}");
#endif

            // 아이콘 파일 경로
            string iconPath = Path.Combine(modPath, "assets", "icon", iconFileName);
            
            // 파일이 없으면 null 반환
            if (!File.Exists(iconPath))
            {
                // 대안 경로 시도: release 폴더의 icon 경로
                string altIconPath = Path.Combine(modPath, "icon", iconFileName);
                if (File.Exists(altIconPath))
                {
                    iconPath = altIconPath;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] 대안 경로에서 아이콘 발견: {iconPath}");
#endif
                }
                else
                {
                    Debug.LogWarning($"[PlayerProficiency] 아이콘 파일을 찾을 수 없습니다: {iconPath} (대안: {altIconPath})");
                    _goalIconCache[goalType] = null;
                    return null;
                }
            }
            else
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] 아이콘 파일 발견: {iconPath}");
#endif
            }
            
            // PNG 파일을 Sprite로 로드
            try
            {
                byte[] fileData = File.ReadAllBytes(iconPath);
                Texture2D texture = new Texture2D(2, 2);
                if (texture.LoadImage(fileData))
                {
                    Sprite sprite = Sprite.Create(
                        texture,
                        new Rect(0, 0, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f),
                        100f
                    );
                    _goalIconCache[goalType] = sprite;
                    return sprite;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 아이콘 로드 오류: {ex.Message}");
            }
            
            _goalIconCache[goalType] = null;
            return null;
        }
        
        /// <summary>
        /// 모드 경로 찾기.
        /// 우선순위: 1) ModInfo(로더 제공) 2) Assembly(Workshop/개발) 3) Application.dataPath/CurrentDirectory 대안.
        /// </summary>
        private string GetModPath()
        {
            try
            {
#if DEBUG
                Debug.Log("[PlayerProficiency] GetModPath: 탐색 시작");
#endif

                // 1) 로더/게임이 제공하는 ModInfo 경로 (Steam Workshop·수동 설치 시 실제 모드 폴더)
                string modRoot = ProficiencySettings.GetModRootPath();
                if (!string.IsNullOrEmpty(modRoot))
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] GetModPath: ModRootPath 사용 = {modRoot}");
#endif
                    return modRoot;
                }
#if DEBUG
                Debug.Log("[PlayerProficiency] GetModPath: ProficiencySettings.GetModRootPath() 비어있음");
#endif

                // 2) 어셈블리 위치에서 추론 (DLL이 로드된 폴더)
                string assemblyPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
#if DEBUG
                Debug.Log($"[PlayerProficiency] GetModPath: Assembly.Location = {assemblyPath ?? "(null)"}");
#endif
                if (!string.IsNullOrEmpty(assemblyPath))
                {
                    string dirPath = File.Exists(assemblyPath) ? Path.GetDirectoryName(assemblyPath) : assemblyPath;
                    if (string.IsNullOrEmpty(dirPath)) dirPath = assemblyPath;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] GetModPath: Assembly 디렉터리 = {dirPath}");
#endif
                    string pathLower = assemblyPath.Replace('/', Path.DirectorySeparatorChar).ToLowerInvariant();
                    // Steam Workshop: .../workshop/content/3167020/워크샵ID/ 형태 → DLL 부모가 모드 루트
                    if (pathLower.Contains("workshop") && pathLower.Contains("content") && !string.IsNullOrEmpty(dirPath) && Directory.Exists(dirPath))
                    {
#if DEBUG
                        Debug.Log($"[PlayerProficiency] GetModPath: Workshop 경로 사용 = {dirPath}");
#endif
                        return dirPath;
                    }
                    DirectoryInfo dir = new DirectoryInfo(dirPath);
                    while (dir != null && dir.Name != "GunMaster")
                        dir = dir.Parent;
                    if (dir != null && dir.Exists)
                    {
#if DEBUG
                        Debug.Log($"[PlayerProficiency] GetModPath: GunMaster 부모 폴더 사용 = {dir.FullName}");
#endif
                        return dir.FullName;
                    }
                }

                // 3) 대안: 게임 데이터 경로(Duckov_Data) 및 현재 디렉터리
                string dataPath = Application.dataPath;
                string currentDir = Directory.GetCurrentDirectory();
#if DEBUG
                Debug.Log($"[PlayerProficiency] GetModPath: Application.dataPath = {dataPath}, CurrentDirectory = {currentDir}");
#endif
                string[] possiblePaths = {
                    Path.Combine(dataPath, "Mods", "GunMaster"),
                    Path.Combine(currentDir, "Mods", "GunMaster"),
                    Path.Combine(currentDir, "GunMaster"),
                    currentDir
                };
                for (int i = 0; i < possiblePaths.Length; i++)
                {
                    string p = possiblePaths[i];
                    bool dirOk = Directory.Exists(p);
                    string assetsIcon = Path.Combine(p, "assets", "icon");
                    string rootIcon = Path.Combine(p, "icon");
                    bool hasAssets = Directory.Exists(assetsIcon);
                    bool hasRoot = Directory.Exists(rootIcon);
#if DEBUG
                    Debug.Log($"[PlayerProficiency] GetModPath: possiblePaths[{i}] = {p}, 디렉터리존재={dirOk}, assets/icon={hasAssets}, icon={hasRoot}");
#endif
                    if (dirOk && (hasAssets || hasRoot))
                    {
#if DEBUG
                        Debug.Log($"[PlayerProficiency] GetModPath: 대안 경로 사용 = {p}");
#endif
                        return p;
                    }
                }

                Debug.LogWarning("[PlayerProficiency] GetModPath: 모든 경로 탐색 실패, 반환 null");
                return null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] GetModPath 오류: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }
        
        /// <summary>
        /// 레벨 목표 카드 생성
        /// </summary>
        private void CreateLevelGoalCards(GameObject parent, string weaponType, string weaponId, PlayerProficiencyData data, PlayerProficiencyGoalSystem goalSystem)
        {
            // 최대 도달 레벨 가져오기
            int maxLevel = 0;
            if (data.milestoneStats?.itemStats != null && !string.IsNullOrEmpty(weaponId))
            {
                if (data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    var itemStats = data.milestoneStats.itemStats[weaponId];
                    maxLevel = itemStats.maxLevel;
                }
            }
            
            // 100레벨 목표
            bool level100Achieved = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_100_level");
            CreateLevelGoalCard(parent, "100레벨 달성", level100Achieved, maxLevel, 100);
            
            // 101레벨 달성 (100레벨과 동일하게 최초 1회만 적용)
            bool level101Achieved = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_101_level");
            CreateLevelGoalCard(parent, "101레벨 달성", level101Achieved, maxLevel, 101);
        }
        
        /// <summary>
        /// 레벨 목표 카드 생성 (목록형)
        /// </summary>
        private void CreateLevelGoalCard(GameObject parent, string goalName, bool isAchieved, int maxLevel, int targetLevel)
        {
            GameObject cardObj = new GameObject($"LevelGoalCard_{goalName}");
            cardObj.transform.SetParent(parent.transform, false);
            
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0f, 1f);
            cardRect.anchorMax = new Vector2(1f, 1f);
            cardRect.pivot = new Vector2(0f, 1f);
            cardRect.sizeDelta = new Vector2(0f, 50f);
            
            // VerticalLayoutGroup이 자동으로 배치하므로 명시적으로 크기 설정
            LayoutElement layoutElement = cardObj.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 50f;
            layoutElement.flexibleWidth = 1f;
            
            Image cardImage = cardObj.AddComponent<Image>();
            cardImage.color = new Color(0.15f, 0.15f, 0.2f, 0.8f); // 더 진한 배경색으로 변경
            cardImage.raycastTarget = false;
            
            float padding = 10f;
            
            // 레벨 목표 아이콘 (100레벨 또는 101레벨)
            GoalType levelGoalType = goalName.Contains("100") ? GoalType.WeaponLevel100 : GoalType.WeaponLevel101;
            Sprite? levelIcon = LoadGoalIcon(levelGoalType);
            
            // 아이콘 (왼쪽)
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(32f, 32f);
            iconRect.anchoredPosition = new Vector2(padding + 16f, 0f);
            
            if (levelIcon != null)
            {
                Image iconImage = iconObj.AddComponent<Image>();
                iconImage.sprite = levelIcon;
                iconImage.preserveAspect = true;
                iconImage.color = isAchieved ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f);
                iconImage.raycastTarget = false;
            }
            else
            {
                Image iconBgImage = iconObj.AddComponent<Image>();
                iconBgImage.color = isAchieved ? new Color(0.3f, 0.6f, 0.3f, 0.5f) : new Color(0.3f, 0.3f, 0.3f, 0.5f);
                iconBgImage.raycastTarget = false;
            }
            
            // 목표 이름 (중앙)
            GameObject nameObj = new GameObject("Name");
            nameObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 0.5f);
            nameRect.sizeDelta = new Vector2(-padding * 2 - 200f, 0f); // 오른쪽에 수치값 공간 확보
            nameRect.anchoredPosition = new Vector2(padding + 40f, 0f);
            
            TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
            nameText.text = goalName;
            nameText.fontSize = 14;
            // 더 밝은 색상으로 변경하여 가시성 향상
            nameText.color = isAchieved ? new Color(0.95f, 1f, 0.95f, 1f) : TEXT_COLOR;
            nameText.alignment = TextAlignmentOptions.Left;
            nameText.fontStyle = FontStyles.Bold;
            nameText.enableWordWrapping = false;
            nameText.raycastTarget = false;
            
            // 달성 상태 및 수치값 (오른쪽)
            GameObject statusObj = new GameObject("Status");
            statusObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform statusRect = statusObj.AddComponent<RectTransform>();
            statusRect.anchorMin = new Vector2(1f, 0.5f);
            statusRect.anchorMax = new Vector2(1f, 0.5f);
            statusRect.pivot = new Vector2(1f, 0.5f);
            statusRect.sizeDelta = new Vector2(180f, 20f);
            statusRect.anchoredPosition = new Vector2(-padding, 0f);
            
            TextMeshProUGUI statusText = statusObj.AddComponent<TextMeshProUGUI>();
            // 달성 시: "달성 | 최대도달수치 / 목표수치", 미달성 시: "미달성 | 현재수치 / 목표수치"
            if (isAchieved)
            {
                statusText.text = $"{L.UI.GoalAchieved} | {maxLevel} / {targetLevel}";
            }
            else
            {
                statusText.text = $"{L.UI.GoalNotAchieved} | {maxLevel} / {targetLevel}";
            }
            statusText.fontSize = 12;
            // 달성 시 초록색, 미달성 시 기본 색상
            statusText.color = isAchieved ? new Color(0.3f, 1f, 0.3f, 1f) : TEXT_COLOR;
            statusText.alignment = TextAlignmentOptions.Right;
            statusText.fontStyle = FontStyles.Bold;
            statusText.raycastTarget = false;
        }
        
        /// <summary>
        /// 스탯 강화 목표 카드 생성
        /// </summary>
        private void CreateStatBoostGoalCards(GameObject parent, string weaponType, string weaponId, PlayerProficiencyData data, PlayerProficiencyGoalSystem goalSystem)
        {
            bool isMelee = false;
            if (_selectedWeaponForDetail != null)
            {
                isMelee = GunHelper.IsMeleeWeapon(_selectedWeaponForDetail);
            }
            else if (_selectedItemStats != null)
            {
                isMelee = _selectedItemStats.weaponType == "Melee";
            }
            
            // 스탯 강화 목표 목록 생성 (statHash, name, achieved, goalType, currentBoost, targetPercent)
            var statGoals = new List<(int statHash, string name, bool achieved, GoalType goalType, float currentBoost, float targetPercent)>();
            
            // 해당 무기의 실제 스탯 목록 가져오기
            List<int>? availableStats = null;
            if (_selectedWeaponForDetail != null)
            {
                availableStats = StatBoostSystem.GetAvailableIncreaseStats(_selectedWeaponForDetail);
            }
            else if (_selectedItemStats != null)
            {
                // weapon이 null이면 weaponType 기반으로 일반적인 스탯 목록 사용
                if (_selectedItemStats.weaponType == "Melee")
                {
                    availableStats = StatBoostSystem.GetMeleeWeaponStats().ToList();
                }
                else
                {
                    // 총기: 일반적인 스탯 목록 사용 (GetDefaultGunStats와 동일한 로직)
                    availableStats = new List<int>
                    {
                        "Damage".GetHashCode(),
                        "CritDamageFactor".GetHashCode(),
                        "BulletSpeed".GetHashCode(),
                        "BulletDistance".GetHashCode(),
                        "MoveSpeedMultiplier".GetHashCode(),
                        "AdsWalkSpeedMultiplier".GetHashCode(),
                        "SoundRange".GetHashCode(),
                        "ShootSpeed".GetHashCode(),
                        "Capacity".GetHashCode(),
                        "ReloadTime".GetHashCode(),
                        "ADSTime".GetHashCode(),
                        "ScatterFactor".GetHashCode(),
                        "ScatterFactorADS".GetHashCode(),
                        "RecoilScaleV".GetHashCode(),
                        "RecoilScaleH".GetHashCode()
                    };
                }
            }
            
            if (availableStats == null || availableStats.Count == 0)
                return;
            
            // 현재 강화 수치 가져오기
            Dictionary<int, float> currentBoosts = new Dictionary<int, float>();
            if (data?.milestoneStats?.itemStats != null && !string.IsNullOrEmpty(weaponId))
            {
                if (data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    var itemStats = data.milestoneStats.itemStats[weaponId];
                    if (itemStats.maxStatBoosts != null)
                    {
                        currentBoosts = itemStats.maxStatBoosts;
                    }
                }
            }
            
            if (isMelee)
            {
                // 근접무기: 각 스탯별 40%, 50% 목표 (모든 스탯 표시)
                foreach (var statHash in availableStats)
                {
                    // 40% 목표 확인
                    bool has40Percent = PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "40");
                    
                    // 50% 목표 확인
                    bool has50Percent = PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
                    
                    // 스탯 이름 가져오기
                    string statName = GetStatNameForHash(statHash);
                    
                    // 현재 강화 수치 가져오기
                    float currentBoost = currentBoosts.ContainsKey(statHash) ? currentBoosts[statHash] : 0f;
                    
                    // 40% 목표 추가 (항상 표시)
                    statGoals.Add((statHash, string.Format(L.UI.StatBoost40, statName), has40Percent, GoalType.StatBoost40, currentBoost, 40f));
                    
                    // 50% 목표 추가 (항상 표시)
                    statGoals.Add((statHash, string.Format(L.UI.StatBoost50, statName), has50Percent, GoalType.StatBoost50, currentBoost, 50f));
                }
            }
            else
            {
                // 총기: 각 스탯별 50% 목표 (모든 스탯 표시)
                foreach (var statHash in availableStats)
                {
                    // 50% 목표 확인
                    bool has50Percent = PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
                    
                    // 스탯 이름 가져오기
                    string statName = GetStatNameForHash(statHash);
                    
                    // 현재 강화 수치 가져오기
                    float currentBoost = currentBoosts.ContainsKey(statHash) ? currentBoosts[statHash] : 0f;
                    
                    // 50% 목표 추가 (항상 표시)
                    statGoals.Add((statHash, string.Format(L.UI.StatBoost50, statName), has50Percent, GoalType.StatBoost50, currentBoost, 50f));
                }
            }
            
            // 각 스탯 목표 카드 생성
            foreach (var (statHash, name, achieved, goalType, currentBoost, targetPercent) in statGoals)
            {
                CreateStatBoostGoalCard(parent, statHash, name, achieved, goalType, currentBoost, targetPercent);
            }
        }
        
        /// <summary>
        /// 스탯 강화 목표 카드 생성 (목록형)
        /// </summary>
        private void CreateStatBoostGoalCard(GameObject parent, int statHash, string goalName, bool isAchieved, GoalType goalType, float currentBoost, float targetPercent)
        {
            // weaponId 가져오기
            string weaponId = "";
            if (_selectedWeaponForDetail != null)
            {
                weaponId = _selectedWeaponForDetail.TypeID.ToString();
            }
            else if (_selectedWeaponTypeId.HasValue)
            {
                weaponId = _selectedWeaponTypeId.Value.ToString();
            }
            
            var data = PlayerProficiencyDataManager.Instance.GetData();
            
            // statHash별 정확한 현재 강화 수치 가져오기 (기록된 최대 강화 수치 사용)
            // currentBoost는 이미 maxStatBoosts에서 가져온 값이지만, 다시 한 번 확인하여 확실히 기록된 최대값 사용
            float actualCurrentBoost = 0f;
            if (data?.milestoneStats?.itemStats != null && !string.IsNullOrEmpty(weaponId))
            {
                if (data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    var itemStats = data.milestoneStats.itemStats[weaponId];
                    if (itemStats.maxStatBoosts != null && itemStats.maxStatBoosts.ContainsKey(statHash))
                    {
                        // 기록된 최대 강화 수치 사용
                        actualCurrentBoost = itemStats.maxStatBoosts[statHash];
                    }
                    else
                    {
                        // maxStatBoosts에 없으면 0으로 설정 (현재 아이템의 강화 수치가 아닌 기록된 최대값만 사용)
                        actualCurrentBoost = 0f;
                    }
                }
            }
            else
            {
                // 데이터가 없으면 0으로 설정
                actualCurrentBoost = 0f;
            }
            
            GameObject cardObj = new GameObject($"StatBoostGoalCard_{goalName}");
            cardObj.transform.SetParent(parent.transform, false);
            
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            // VerticalLayoutGroup이 자동으로 배치하므로 anchor와 pivot 설정
            cardRect.anchorMin = new Vector2(0f, 1f);
            cardRect.anchorMax = new Vector2(1f, 1f);
            cardRect.pivot = new Vector2(0f, 1f); // 왼쪽 상단 pivot
            cardRect.sizeDelta = new Vector2(0f, 50f);
            cardRect.anchoredPosition = Vector2.zero;
            
            // VerticalLayoutGroup이 자동으로 배치하므로 명시적으로 크기 설정
            LayoutElement layoutElement = cardObj.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 50f;
            layoutElement.flexibleWidth = 1f;
            layoutElement.minWidth = 0f;
            
            Image cardImage = cardObj.AddComponent<Image>();
            cardImage.color = new Color(0.15f, 0.15f, 0.2f, 0.8f); // 더 진한 배경색으로 변경
            cardImage.raycastTarget = false;
            
            float padding = 10f;
            
            // 스탯 강화 아이콘
            Sprite? statIcon = LoadGoalIcon(goalType);
            
            // 아이콘 (왼쪽)
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(32f, 32f);
            iconRect.anchoredPosition = new Vector2(padding + 16f, 0f);
            
            if (statIcon != null)
            {
                Image iconImage = iconObj.AddComponent<Image>();
                iconImage.sprite = statIcon;
                iconImage.preserveAspect = true;
                iconImage.color = isAchieved ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f);
                iconImage.raycastTarget = false;
            }
            else
            {
                Image iconBgImage = iconObj.AddComponent<Image>();
                iconBgImage.color = isAchieved ? new Color(0.3f, 0.6f, 0.3f, 0.5f) : new Color(0.3f, 0.3f, 0.3f, 0.5f);
                iconBgImage.raycastTarget = false;
            }
            
            // 목표 이름 (중앙)
            GameObject nameObj = new GameObject("Name");
            nameObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 0.5f);
            nameRect.sizeDelta = new Vector2(-padding * 2 - 200f, 0f);
            nameRect.anchoredPosition = new Vector2(padding + 40f, 0f);
            
            TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
            nameText.text = goalName;
            nameText.fontSize = 14;
            // 더 밝은 색상으로 변경하여 가시성 향상
            nameText.color = isAchieved ? new Color(0.95f, 1f, 0.95f, 1f) : TEXT_COLOR;
            nameText.alignment = TextAlignmentOptions.Left;
            nameText.fontStyle = FontStyles.Bold;
            nameText.enableWordWrapping = false;
            nameText.raycastTarget = false;
            
            // 수치값 (오른쪽) - 현재 강화 수치 / 목표 강화 수치
            GameObject valueObj = new GameObject("Value");
            valueObj.transform.SetParent(cardObj.transform, false);
            
            RectTransform valueRect = valueObj.AddComponent<RectTransform>();
            valueRect.anchorMin = new Vector2(1f, 0.5f);
            valueRect.anchorMax = new Vector2(1f, 0.5f);
            valueRect.pivot = new Vector2(1f, 0.5f);
            valueRect.sizeDelta = new Vector2(180f, 20f);
            valueRect.anchoredPosition = new Vector2(-padding, 0f);
            
            TextMeshProUGUI valueText = valueObj.AddComponent<TextMeshProUGUI>();
            int currentValue = Mathf.RoundToInt(actualCurrentBoost); // 소수점 제거
            int targetValue = Mathf.RoundToInt(targetPercent);
            // 달성 시: "달성 | 최대도달수치 / 목표수치", 미달성 시: "현재수치 / 목표수치"
            if (isAchieved)
            {
                valueText.text = $"{L.UI.GoalAchieved} | {currentValue}% / {targetValue}%";
            }
            else
            {
                valueText.text = $"{currentValue}% / {targetValue}%";
            }
            valueText.fontSize = 14;
            // 달성 시 초록색, 미달성 시 기본 색상
            valueText.color = isAchieved ? new Color(0.3f, 1f, 0.3f, 1f) : TEXT_COLOR;
            valueText.alignment = TextAlignmentOptions.Right;
            valueText.fontStyle = FontStyles.Bold;
            valueText.raycastTarget = false;
        }
        
        /// <summary>
        /// 세부 정보 뷰 새로고침
        /// </summary>
        private void RefreshDetailView()
        {
            if (_detailViewPanel != null)
            {
                Destroy(_detailViewPanel);
                _detailViewPanel = null;
            }
            
            // weapon이 null이어도 TypeID와 ItemMilestoneStats가 있으면 표시 가능
            if (_isDetailViewOpen && (_selectedWeaponForDetail != null || (_selectedWeaponTypeId != null && _selectedItemStats != null)))
            {
                CreateDetailViewPanel();
            }
        }
        
    }
}
