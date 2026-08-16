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
    /// 창 기본 레이아웃 생성 (패널/헤더/게이지/탭/검색/그리드/사이드바)
    /// (PlayerProficiencyWindowCanvas 의 partial 분할 파일 - 동작 변경 없음)
    /// </summary>
    public partial class PlayerProficiencyWindowCanvas
    {
        /// <summary>
        /// 전체 화면 배경 패널 생성
        /// </summary>
        private void CreateBackgroundPanel()
        {
            _backgroundPanel = new GameObject("BackgroundPanel");
            MoveToUIRoot(_backgroundPanel);
            _backgroundPanel.transform.SetParent(_canvas.transform, false);
            
            RectTransform bgRect = _backgroundPanel.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            bgRect.anchoredPosition = Vector2.zero;
            
            Image bgImage = _backgroundPanel.AddComponent<Image>();
            bgImage.color = new Color(0f, 0f, 0f, 0.8f); // 반투명 검은색 배경 (더 어둡게)
            bgImage.raycastTarget = true; // 레이캐스트 활성화
            
            // 배경 클릭 시 닫기
            Button bgButton = _backgroundPanel.AddComponent<Button>();
            bgButton.onClick.AddListener(() => Close());
            bgButton.transition = Selectable.Transition.None; // 전환 효과 없음
            
            // ESC 키로 닫기
            _backgroundPanel.AddComponent<PlayerProficiencyWindowInputHandler>();
        }
        
        /// <summary>
        /// 메인 패널 생성 (전체 화면)
        /// </summary>
        private void CreateMainPanel()
        {
            _mainPanel = new GameObject("MainPanel");
            MoveToUIRoot(_mainPanel);
            _mainPanel.transform.SetParent(_canvas.transform, false);
            
            RectTransform mainRect = _mainPanel.AddComponent<RectTransform>();
            // 전체 화면을 차지하도록 설정
            mainRect.anchorMin = Vector2.zero;
            mainRect.anchorMax = Vector2.one;
            mainRect.sizeDelta = Vector2.zero;
            mainRect.anchoredPosition = Vector2.zero;
            
            Image mainImage = _mainPanel.AddComponent<Image>();
            mainImage.color = BACKGROUND_COLOR;
            mainImage.raycastTarget = true; // 레이캐스트 활성화 (UI 요소가 마우스 입력을 받을 수 있도록)
        }
        
        /// <summary>
        /// 컨텐츠 컨테이너 생성 (사이드바와 메인 컨텐츠를 담는 컨테이너)
        /// </summary>
        private void CreateContentContainer()
        {
            if (_mainPanel == null)
                return;
            
            _contentContainer = new GameObject("ContentContainer");
            _contentContainer.transform.SetParent(_mainPanel.transform, false);
            
            RectTransform containerRect = _contentContainer.AddComponent<RectTransform>();
            containerRect.anchorMin = new Vector2(0f, 0f);
            containerRect.anchorMax = new Vector2(1f, 1f);
            containerRect.sizeDelta = Vector2.zero;
            containerRect.anchoredPosition = Vector2.zero;
            
            // HorizontalLayoutGroup으로 사이드바와 메인 컨텐츠를 나란히 배치
            HorizontalLayoutGroup layout = _contentContainer.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 0f;
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
        }
        
        /// <summary>
        /// 메인 컨텐츠 영역 생성 (헤더 + 그리드)
        /// </summary>
        private void CreateMainContentArea()
        {
            if (_contentContainer == null)
                return;
            
            _mainContentArea = new GameObject("MainContentArea");
            _mainContentArea.transform.SetParent(_contentContainer.transform, false);
            
            RectTransform contentRect = _mainContentArea.AddComponent<RectTransform>();
            // HorizontalLayoutGroup이 자동으로 크기를 조정하므로 anchor만 설정
            contentRect.anchorMin = new Vector2(0f, 0f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.sizeDelta = Vector2.zero;
            contentRect.anchoredPosition = Vector2.zero;
            
            // Flexible width로 나머지 공간 차지
            LayoutElement layoutElement = _mainContentArea.AddComponent<LayoutElement>();
            layoutElement.flexibleWidth = 1f;
            layoutElement.preferredWidth = -1f;
            
            // VerticalLayoutGroup으로 헤더와 그리드를 수직으로 배치
            VerticalLayoutGroup verticalLayout = _mainContentArea.AddComponent<VerticalLayoutGroup>();
            verticalLayout.spacing = 0f;
            verticalLayout.padding = new RectOffset(0, 0, 0, 0);
            verticalLayout.childControlWidth = true;
            verticalLayout.childControlHeight = false; // 자식이 높이를 제어하도록 함
            verticalLayout.childForceExpandWidth = true;
            verticalLayout.childForceExpandHeight = false; // flexibleHeight를 사용하므로 false
        }
        
        /// <summary>
        /// 헤더 영역 생성 (타이틀, 탭, 검색)
        /// </summary>
        private void CreateHeaderArea()
        {
            if (_mainContentArea == null)
                return;
            
            // 타이틀 영역 (VerticalLayoutGroup의 첫 번째 자식으로 배치)
            GameObject titleArea = new GameObject("TitleArea");
            titleArea.transform.SetParent(_mainContentArea.transform, false);
            
            RectTransform titleAreaRect = titleArea.AddComponent<RectTransform>();
            titleAreaRect.anchorMin = new Vector2(0f, 1f);
            titleAreaRect.anchorMax = new Vector2(1f, 1f);
            titleAreaRect.sizeDelta = new Vector2(0f, 50f);
            titleAreaRect.anchoredPosition = Vector2.zero;
            
            LayoutElement titleAreaLayout = titleArea.AddComponent<LayoutElement>();
            titleAreaLayout.preferredHeight = 50f;
            titleAreaLayout.flexibleHeight = 0f;
            
            // 타이틀과 H 키 안내를 담을 HorizontalLayoutGroup
            HorizontalLayoutGroup titleLayout = titleArea.AddComponent<HorizontalLayoutGroup>();
            titleLayout.spacing = 10f;
            titleLayout.padding = new RectOffset(20, 20, 10, 0);
            titleLayout.childControlWidth = false;
            titleLayout.childControlHeight = true;
            titleLayout.childForceExpandWidth = false;
            titleLayout.childForceExpandHeight = true;
            
            // 창 타이틀 (왼쪽)
            GameObject titleObj = new GameObject("Title");
            titleObj.transform.SetParent(titleArea.transform, false);
            
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0.5f);
            titleRect.anchorMax = new Vector2(0f, 0.5f);
            titleRect.pivot = new Vector2(0f, 0.5f);
            titleRect.sizeDelta = new Vector2(300f, 40f);
            titleRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI titleText = titleObj.AddComponent<TextMeshProUGUI>();
            titleText.text = L.UI.MilestoneRecordTitle;
            titleText.fontSize = GetScaledFontSize(24);
            titleText.color = TEXT_COLOR;
            titleText.alignment = TextAlignmentOptions.Left;
            titleText.fontStyle = FontStyles.Bold;
            
            // H 키 안내 텍스트 (오른쪽) - Flexible width로 나머지 공간 차지
            GameObject helpTextObj = new GameObject("HelpText");
            helpTextObj.transform.SetParent(titleArea.transform, false);
            
            RectTransform helpTextRect = helpTextObj.AddComponent<RectTransform>();
            helpTextRect.anchorMin = new Vector2(1f, 0.5f);
            helpTextRect.anchorMax = new Vector2(1f, 0.5f);
            helpTextRect.pivot = new Vector2(1f, 0.5f);
            helpTextRect.sizeDelta = new Vector2(200f, 30f);
            helpTextRect.anchoredPosition = Vector2.zero;
            
            LayoutElement helpTextLayout = helpTextObj.AddComponent<LayoutElement>();
            helpTextLayout.flexibleWidth = 1f;
            helpTextLayout.preferredWidth = -1f;
            
            TextMeshProUGUI helpText = helpTextObj.AddComponent<TextMeshProUGUI>();
            helpText.text = L.UI.HelpKeyClose;
            helpText.fontSize = GetScaledFontSize(14);
            helpText.color = new Color(0.7f, 0.7f, 0.7f, 1f);
            helpText.alignment = TextAlignmentOptions.Right;
            
            // 목표 달성률 게이지 (상단) - 제거됨
            // CreateGoalGaugeArea();
            
            // 탭 영역
            CreateTabArea();
            
            // 검색 영역
            CreateSearchArea();
        }
        
        /// <summary>
        /// 목표 달성률 게이지 영역 생성
        /// </summary>
        private void CreateGoalGaugeArea()
        {
            if (_mainContentArea == null)
                return;
            
            _goalGaugePanel = new GameObject("GoalGaugeArea");
            _goalGaugePanel.transform.SetParent(_mainContentArea.transform, false);
            
            RectTransform gaugeAreaRect = _goalGaugePanel.AddComponent<RectTransform>();
            // VerticalLayoutGroup이 자동으로 배치하므로 anchor는 기본값 사용
            gaugeAreaRect.anchorMin = new Vector2(0f, 1f);
            gaugeAreaRect.anchorMax = new Vector2(1f, 1f);
            gaugeAreaRect.sizeDelta = new Vector2(0f, 60f);
            gaugeAreaRect.anchoredPosition = Vector2.zero;
            
            // LayoutElement로 고정 높이 설정
            LayoutElement gaugeLayout = _goalGaugePanel.AddComponent<LayoutElement>();
            gaugeLayout.preferredHeight = 60f;
            gaugeLayout.flexibleHeight = 0f;
            
            Image gaugeBg = _goalGaugePanel.AddComponent<Image>();
            gaugeBg.color = new Color(0.1f, 0.1f, 0.1f, 0.5f);
            gaugeBg.raycastTarget = true; // 레이캐스트 활성화
        }
        
        /// <summary>
        /// 목표 달성률 게이지 새로고침
        /// </summary>
        private void RefreshGoalGauge()
        {
            if (_goalGaugePanel == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] RefreshGoalGauge: _goalGaugePanel이 null입니다!");
#endif
                return;
            }
            
            // 기존 게이지 제거
            foreach (Transform child in _goalGaugePanel.transform)
            {
                if (child != null)
                {
                    Destroy(child.gameObject);
                }
            }
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] RefreshGoalGauge: PlayerProficiencySystem.Instance가 null입니다!");
#endif
                return;
            }
            
            var goalSystem = system.GetGoalSystem();
            if (goalSystem == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] RefreshGoalGauge: goalSystem이 null입니다!");
#endif
                return;
            }
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] RefreshGoalGauge: 선택된 탭 = {_selectedTab}");
#endif
            
            if (_selectedTab == "All")
            {
                // 전체 목표 달성률 표시
                CreateOverallGoalGauge(_goalGaugePanel);
            }
            else
            {
                // 선택된 무기 타입의 목표 달성률 표시
                CreateWeaponTypeGoalGauge(_goalGaugePanel, _selectedTab, goalSystem);
            }
        }
        
        /// <summary>
        /// 전체 등록된 무기 개수 게이지 생성
        /// 각 무기마다 개별 목표가 있으므로, 등록된 무기 수 = 목표 개수
        /// </summary>
        private void CreateOverallGoalGauge(GameObject parent)
        {
            // 등록된 무기 목록 가져오기
            var allWeapons = GetAllPlayerWeapons();
            int registeredCount = allWeapons.Count; // 등록된 무기 수 = 목표 개수
            
            // 전체 무기 중 100레벨 달성한 무기 수 계산 (달성한 목표 개수)
            int totalLevel100Count = 0;
            foreach (var weapon in allWeapons)
            {
                if (weapon != null && PlayerProficiencyUIHelper.HasReachedLevel100(weapon))
                {
                    totalLevel100Count++;
                }
            }
            
            // 목표치는 등록된 무기 수로 설정 (각 무기마다 목표가 있으므로)
            int targetCount = registeredCount;
            
            // 달성한 목표는 100레벨 달성한 무기 수
            int achievedCount = totalLevel100Count;
            
            float progress = targetCount > 0 ? (float)achievedCount / targetCount : 0f;
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateOverallGoalGauge: 전체 무기 - 등록된 무기(목표): {registeredCount}, 100레벨 달성: {totalLevel100Count} (진행률: {progress * 100f:F1}%)");
#endif
            
            CreateGoalGaugeItem(parent, L.UI.GaugeAllWeapons, progress, achievedCount, targetCount);
        }
        
        /// <summary>
        /// 무기 타입별 등록된 무기 개수 게이지 생성
        /// 각 무기마다 개별 목표가 있으므로, 등록된 무기 수 = 목표 개수
        /// </summary>
        private void CreateWeaponTypeGoalGauge(GameObject parent, string weaponType, PlayerProficiencyGoalSystem goalSystem)
        {
            // 등록된 무기 목록 가져오기
            var allWeapons = GetAllPlayerWeapons();
            
            // 해당 타입의 무기 필터링
            var filteredWeapons = PlayerProficiencyUIHelper.FilterWeaponsByType(allWeapons, weaponType);
            int registeredCount = filteredWeapons.Count; // 등록된 무기 수 = 목표 개수
            
            // 100레벨에 달성한 무기 수 계산 (달성한 목표 개수)
            int level100Count = 0;
            foreach (var weapon in filteredWeapons)
            {
                if (weapon != null && PlayerProficiencyUIHelper.HasReachedLevel100(weapon))
                {
                    level100Count++;
                }
            }
            
            // 목표치는 등록된 무기 수로 설정 (각 무기마다 목표가 있으므로)
            int targetCount = registeredCount;
            
            // 달성한 목표는 100레벨 달성한 무기 수
            int achievedCount = level100Count;
            
            float progress = targetCount > 0 ? (float)achievedCount / targetCount : 0f;
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateWeaponTypeGoalGauge: {weaponType} 무기 - 등록된 무기(목표): {registeredCount}, 100레벨 달성: {level100Count} (진행률: {progress * 100f:F1}%)");
#endif
            
            CreateGoalGaugeItem(parent, string.Format(L.UI.GaugeWeaponType, weaponType), progress, achievedCount, targetCount);
        }
        
        /// <summary>
        /// 목표 달성률 게이지 아이템 생성
        /// </summary>
        private void CreateGoalGaugeItem(GameObject parent, string label, float progress, int achieved, int total)
        {
            GameObject gaugeItem = new GameObject($"Gauge_{label}");
            gaugeItem.transform.SetParent(parent.transform, false);
            
            RectTransform gaugeRect = gaugeItem.AddComponent<RectTransform>();
            gaugeRect.anchorMin = new Vector2(0f, 0f);
            gaugeRect.anchorMax = new Vector2(1f, 1f);
            gaugeRect.sizeDelta = Vector2.zero;
            gaugeRect.anchoredPosition = Vector2.zero;
            
            HorizontalLayoutGroup layout = gaugeItem.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.padding = new RectOffset(10, 10, 5, 5);
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = true;
            
            // 라벨
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(gaugeItem.transform, false);
            
            RectTransform labelRect = labelObj.AddComponent<RectTransform>();
            labelRect.sizeDelta = new Vector2(100f, 0f);
            
            TextMeshProUGUI labelText = labelObj.AddComponent<TextMeshProUGUI>();
            labelText.text = label;
            labelText.fontSize = GetScaledFontSize(12);
            labelText.color = TEXT_COLOR;
            labelText.alignment = TextAlignmentOptions.Left;
            
            // 게이지 배경
            GameObject gaugeBgObj = new GameObject("GaugeBackground");
            gaugeBgObj.transform.SetParent(gaugeItem.transform, false);
            
            RectTransform gaugeBgRect = gaugeBgObj.AddComponent<RectTransform>();
            gaugeBgRect.sizeDelta = new Vector2(300f, 20f);
            
            Image gaugeBg = gaugeBgObj.AddComponent<Image>();
            gaugeBg.color = new Color(0.2f, 0.2f, 0.2f, 1f);
            
            // 게이지 Fill
            GameObject gaugeFillObj = new GameObject("GaugeFill");
            gaugeFillObj.transform.SetParent(gaugeBgObj.transform, false);
            
            RectTransform gaugeFillRect = gaugeFillObj.AddComponent<RectTransform>();
            gaugeFillRect.anchorMin = new Vector2(0f, 0f);
            gaugeFillRect.anchorMax = new Vector2(0f, 1f);
            gaugeFillRect.pivot = new Vector2(0f, 0.5f);
            gaugeFillRect.sizeDelta = new Vector2(0f, 0f);
            gaugeFillRect.anchoredPosition = Vector2.zero;
            
            Image gaugeFill = gaugeFillObj.AddComponent<Image>();
            gaugeFill.color = progress >= 1f ? new Color(0f, 1f, 0f, 1f) : new Color(0.2f, 0.6f, 1f, 1f);
            
            // 게이지 Fill 크기 설정
            gaugeFillRect.anchorMax = new Vector2(progress, 1f);
            gaugeFillRect.sizeDelta = Vector2.zero;
            
            // 텍스트 (달성 수)
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(gaugeItem.transform, false);
            
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.sizeDelta = new Vector2(80f, 0f);
            
            TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
            text.text = $"{achieved} / {total} ({progress * 100f:F1}%)";
            text.fontSize = GetScaledFontSize(11);
            text.color = TEXT_COLOR;
            text.alignment = TextAlignmentOptions.Right;
        }
        
        /// <summary>
        /// 탭 영역 생성
        /// </summary>
        private void CreateTabArea()
        {
            if (_mainContentArea == null)
                return;
            
            GameObject tabArea = new GameObject("TabArea");
            tabArea.transform.SetParent(_mainContentArea.transform, false);
            
            RectTransform tabAreaRect = tabArea.AddComponent<RectTransform>();
            // VerticalLayoutGroup이 자동으로 배치하므로 anchor는 기본값 사용
            tabAreaRect.anchorMin = new Vector2(0f, 1f);
            tabAreaRect.anchorMax = new Vector2(1f, 1f);
            tabAreaRect.sizeDelta = new Vector2(0f, 35f);
            tabAreaRect.anchoredPosition = Vector2.zero;
            
            // LayoutElement로 고정 높이 설정
            LayoutElement tabLayoutElement = tabArea.AddComponent<LayoutElement>();
            tabLayoutElement.preferredHeight = 35f;
            tabLayoutElement.flexibleHeight = 0f;
            
            HorizontalLayoutGroup tabLayout = tabArea.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 5f;
            tabLayout.padding = new RectOffset(10, 10, 0, 0);
            tabLayout.childControlWidth = false;
            tabLayout.childControlHeight = true;
            tabLayout.childForceExpandWidth = false;
            tabLayout.childForceExpandHeight = true;
            
            // 각 탭 버튼 생성
            foreach (string tabType in WEAPON_TYPES)
            {
                CreateTabButton(tabArea, tabType);
            }
        }
        
        /// <summary>
        /// 탭 버튼 생성
        /// </summary>
        private void CreateTabButton(GameObject parent, string tabType)
        {
            GameObject tabButtonObj = new GameObject($"Tab_{tabType}");
            tabButtonObj.transform.SetParent(parent.transform, false);
            
            RectTransform tabButtonRect = tabButtonObj.AddComponent<RectTransform>();
            tabButtonRect.sizeDelta = new Vector2(80f, 35f); // 고정 크기
            
            // LayoutElement 추가하여 레이아웃 그룹에서 제대로 배치되도록
            LayoutElement layoutElement = tabButtonObj.AddComponent<LayoutElement>();
            layoutElement.preferredWidth = 80f;
            layoutElement.flexibleWidth = 0f;
            
            Image tabImage = tabButtonObj.AddComponent<Image>();
            tabImage.color = tabType == _selectedTab ? TAB_ACTIVE_COLOR : TAB_NORMAL_COLOR;
            tabImage.raycastTarget = true; // 레이캐스트 활성화
            
            Button tabButton = tabButtonObj.AddComponent<Button>();
            tabButton.onClick.AddListener(() => OnTabClicked(tabType));
            // Button의 Image는 자동으로 raycastTarget이 true로 설정됨
            
            // 탭 텍스트
            GameObject tabTextObj = new GameObject("Text");
            tabTextObj.transform.SetParent(tabButtonObj.transform, false);
            
            RectTransform tabTextRect = tabTextObj.AddComponent<RectTransform>();
            tabTextRect.anchorMin = Vector2.zero;
            tabTextRect.anchorMax = Vector2.one;
            tabTextRect.sizeDelta = Vector2.zero;
            tabTextRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI tabText = tabTextObj.AddComponent<TextMeshProUGUI>();
            tabText.text = tabType;
            tabText.fontSize = GetScaledFontSize(12);
            tabText.color = TEXT_COLOR;
            tabText.alignment = TextAlignmentOptions.Center;
            tabText.overflowMode = TextOverflowModes.Truncate; // 텍스트 오버플로우 처리
            
            _tabButtons[tabType] = tabButton;
        }
        
        /// <summary>
        /// 검색 영역 생성
        /// </summary>
        private void CreateSearchArea()
        {
            if (_mainContentArea == null)
                return;
            
            GameObject searchArea = new GameObject("SearchArea");
            searchArea.transform.SetParent(_mainContentArea.transform, false);
            
            RectTransform searchAreaRect = searchArea.AddComponent<RectTransform>();
            // VerticalLayoutGroup이 자동으로 배치하므로 anchor는 기본값 사용
            searchAreaRect.anchorMin = new Vector2(0f, 1f);
            searchAreaRect.anchorMax = new Vector2(1f, 1f);
            searchAreaRect.sizeDelta = new Vector2(0f, 30f);
            searchAreaRect.anchoredPosition = Vector2.zero;
            
            // LayoutElement로 고정 높이 설정
            LayoutElement searchLayoutElement = searchArea.AddComponent<LayoutElement>();
            searchLayoutElement.preferredHeight = 30f;
            searchLayoutElement.flexibleHeight = 0f;
            
            HorizontalLayoutGroup searchLayout = searchArea.AddComponent<HorizontalLayoutGroup>();
            searchLayout.spacing = 5f; // 간격을 10f에서 5f로 줄임
            searchLayout.padding = new RectOffset(0, 0, 0, 0);
            
            // 검색 라벨
            GameObject searchLabelObj = new GameObject("SearchLabel");
            searchLabelObj.transform.SetParent(searchArea.transform, false);
            
            RectTransform searchLabelRect = searchLabelObj.AddComponent<RectTransform>();
            // ContentSizeFitter로 텍스트 크기에 맞게 자동 조정
            ContentSizeFitter labelFitter = searchLabelObj.AddComponent<ContentSizeFitter>();
            labelFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            labelFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            
            TextMeshProUGUI searchLabel = searchLabelObj.AddComponent<TextMeshProUGUI>();
            searchLabel.text = L.UI.SearchLabel;
            searchLabel.fontSize = GetScaledFontSize(14);
            searchLabel.color = TEXT_COLOR;
            searchLabel.alignment = TextAlignmentOptions.Left;
            
            // LayoutElement로 최소 너비만 설정 (텍스트 크기에 맞게 자동 조정)
            LayoutElement labelLayout = searchLabelObj.AddComponent<LayoutElement>();
            labelLayout.preferredHeight = 30f;
            labelLayout.flexibleWidth = 0f;
            
            // 검색 입력 필드
            GameObject searchInputObj = new GameObject("SearchInput");
            searchInputObj.transform.SetParent(searchArea.transform, false);
            
            RectTransform searchInputRect = searchInputObj.AddComponent<RectTransform>();
            searchInputRect.sizeDelta = new Vector2(300f, 30f);
            
            Image searchInputBg = searchInputObj.AddComponent<Image>();
            searchInputBg.color = new Color(0.2f, 0.2f, 0.2f, 1f);
            searchInputBg.raycastTarget = true; // 레이캐스트 활성화
            
            _searchInput = searchInputObj.AddComponent<TMP_InputField>();
            _searchInput.onValueChanged.AddListener((value) => { _searchText = value; RefreshWeaponGrid(); });
            // TMP_InputField는 자동으로 raycastTarget이 true로 설정됨
            
            // 검색 입력 필드 텍스트 영역
            GameObject searchTextObj = new GameObject("Text");
            searchTextObj.transform.SetParent(searchInputObj.transform, false);
            
            RectTransform searchTextRect = searchTextObj.AddComponent<RectTransform>();
            searchTextRect.anchorMin = Vector2.zero;
            searchTextRect.anchorMax = Vector2.one;
            searchTextRect.sizeDelta = new Vector2(-10f, -10f);
            searchTextRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI searchText = searchTextObj.AddComponent<TextMeshProUGUI>();
            searchText.fontSize = GetScaledFontSize(14);
            searchText.color = TEXT_COLOR;
            _searchInput.textComponent = searchText;
        }
        
        /// <summary>
        /// 무기 그리드 영역 생성
        /// </summary>
        private void CreateWeaponGridArea()
        {
            if (_mainContentArea == null)
            {
#if DEBUG
                Debug.LogError("[PlayerProficiency] CreateWeaponGridArea: _mainContentArea가 null입니다!");
#endif
                return;
            }
            
            GameObject gridArea = new GameObject("WeaponGridArea");
            gridArea.transform.SetParent(_mainContentArea.transform, false);
            
            RectTransform gridAreaRect = gridArea.AddComponent<RectTransform>();
            // VerticalLayoutGroup이 자동으로 배치하므로 anchor는 상단 고정
            gridAreaRect.anchorMin = new Vector2(0f, 1f);
            gridAreaRect.anchorMax = new Vector2(1f, 1f);
            gridAreaRect.sizeDelta = Vector2.zero;
            gridAreaRect.anchoredPosition = Vector2.zero;
            
            // GridArea 배경 - 메인 배경과 동일한 색상
            Image gridAreaBg = gridArea.AddComponent<Image>();
            gridAreaBg.color = BACKGROUND_COLOR;
            gridAreaBg.raycastTarget = false;
            
            // LayoutElement로 나머지 공간 차지
            LayoutElement gridLayout = gridArea.AddComponent<LayoutElement>();
            gridLayout.flexibleHeight = 1f; // 나머지 공간을 모두 차지
            gridLayout.preferredHeight = -1f; // preferredHeight는 사용하지 않음
            gridLayout.minHeight = 100f; // 최소 높이 설정
            
            // ScrollRect
            _weaponScrollRect = gridArea.AddComponent<ScrollRect>();
            _weaponScrollRect.horizontal = false;
            _weaponScrollRect.vertical = true;
            
            // Viewport
            GameObject viewport = new GameObject("Viewport");
            viewport.transform.SetParent(gridArea.transform, false);
            
            RectTransform viewportRect = viewport.AddComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.sizeDelta = Vector2.zero;
            viewportRect.anchoredPosition = Vector2.zero;
            
            Image viewportImage = viewport.AddComponent<Image>();
            // Viewport 배경 - 메인 배경과 동일한 색상 (마스크를 위해 필요)
            viewportImage.color = BACKGROUND_COLOR;
            viewportImage.raycastTarget = false; // 마스크를 위해 raycastTarget 비활성화
            
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = true; // 테스트를 위해 마스크 그래픽 표시
            
            _weaponScrollRect.viewport = viewportRect;
            _weaponViewport = viewport; // 참조 저장
            
            // Content
            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            
            RectTransform contentRect = content.AddComponent<RectTransform>();
            // Content는 Viewport의 전체 너비를 사용하도록 설정
            // GridLayoutGroup은 왼쪽 위부터 시작하므로 anchor를 왼쪽 위로 설정
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f); // 가로로 전체 너비 사용
            contentRect.pivot = new Vector2(0f, 1f); // 왼쪽 위 pivot
            contentRect.sizeDelta = Vector2.zero; // anchor가 (0,1) ~ (1,1)이므로 sizeDelta는 0
            contentRect.anchoredPosition = Vector2.zero;
            
            // Content 배경 - 메인 배경과 동일한 색상
            Image contentBg = content.AddComponent<Image>();
            contentBg.color = BACKGROUND_COLOR;
            contentBg.raycastTarget = false;
            
            // GridLayoutGroup으로 가로로 배열하고 공간이 부족하면 다음 줄로
            _weaponGrid = content.AddComponent<GridLayoutGroup>();
            const float CARD_WIDTH = 150f; // 절반 크기로 줄임
            const float CARD_HEIGHT = 140f;
            _weaponGrid.cellSize = new Vector2(CARD_WIDTH, CARD_HEIGHT); // 카드 크기
            _weaponGrid.spacing = new Vector2(10f, 10f); // 카드 간 간격 (가로, 세로)
            _weaponGrid.padding = new RectOffset(10, 10, 10, 10); // 패딩
            _weaponGrid.startCorner = GridLayoutGroup.Corner.UpperLeft; // 왼쪽 위부터 시작
            _weaponGrid.startAxis = GridLayoutGroup.Axis.Horizontal; // 가로로 먼저 배치
            _weaponGrid.childAlignment = TextAnchor.UpperLeft; // 왼쪽 위 정렬
            _weaponGrid.constraint = GridLayoutGroup.Constraint.Flexible; // 유연한 배치 (자동 줄바꿈)
            
            ContentSizeFitter contentFitter = content.AddComponent<ContentSizeFitter>();
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize; // 세로는 자동 크기
            contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained; // 가로는 anchor로 제어
            
            _weaponScrollRect.content = contentRect;
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateWeaponGridArea: 무기 그리드 영역 생성 완료. _weaponGrid = {(_weaponGrid != null ? "생성됨" : "null")}");
            Debug.Log($"[PlayerProficiency] CreateWeaponGridArea: GridArea rect = {gridAreaRect.rect}, sizeDelta = {gridAreaRect.sizeDelta}");
            Debug.Log($"[PlayerProficiency] CreateWeaponGridArea: Viewport rect = {viewportRect.rect}, sizeDelta = {viewportRect.sizeDelta}");
            Debug.Log($"[PlayerProficiency] CreateWeaponGridArea: Content rect = {contentRect.rect}, sizeDelta = {contentRect.sizeDelta}");
#endif
        }
        
        /// <summary>
        /// 사이드바 생성 (왼쪽 통계 표시)
        /// </summary>
        private void CreateSidebars()
        {
            if (_mainPanel == null)
                return;
            
            // 왼쪽 사이드바만 생성
            CreateLeftSidebar();
        }
        
        /// <summary>
        /// 왼쪽 사이드바 생성 (통계 정보)
        /// </summary>
        private void CreateLeftSidebar()
        {
            if (_contentContainer == null)
                return;
            
            _leftSidebarPanel = new GameObject("LeftSidebar");
            _leftSidebarPanel.transform.SetParent(_contentContainer.transform, false);
            
            RectTransform sidebarRect = _leftSidebarPanel.AddComponent<RectTransform>();
            // HorizontalLayoutGroup이 자동으로 배치하므로 anchor만 설정
            sidebarRect.anchorMin = new Vector2(0f, 0f);
            sidebarRect.anchorMax = new Vector2(0f, 1f);
            sidebarRect.sizeDelta = new Vector2(250f, 0f);
            sidebarRect.anchoredPosition = Vector2.zero;
            
            // LayoutElement로 고정 너비 설정
            LayoutElement layoutElement = _leftSidebarPanel.AddComponent<LayoutElement>();
            layoutElement.preferredWidth = 250f;
            layoutElement.flexibleWidth = 0f;
            
            Image sidebarImage = _leftSidebarPanel.AddComponent<Image>();
            sidebarImage.color = new Color(0.1f, 0.15f, 0.2f, 0.9f);
            
            // 축소 버튼 생성
            CreateSidebarToggleButton();
            
            // 통계 내용 생성
            RefreshLeftSidebar();
        }
        
        /// <summary>
        /// 사이드바 토글 버튼 생성
        /// </summary>
        private void CreateSidebarToggleButton()
        {
            if (_leftSidebarPanel == null)
                return;
            
            GameObject toggleButtonObj = new GameObject("ToggleButton");
            toggleButtonObj.transform.SetParent(_leftSidebarPanel.transform, false);
            
            RectTransform toggleRect = toggleButtonObj.AddComponent<RectTransform>();
            toggleRect.anchorMin = new Vector2(1f, 0.5f);
            toggleRect.anchorMax = new Vector2(1f, 0.5f);
            toggleRect.sizeDelta = new Vector2(30f, 60f);
            toggleRect.anchoredPosition = new Vector2(-15f, 0f); // 사이드바 안쪽으로 이동
            
            Image toggleImage = toggleButtonObj.AddComponent<Image>();
            toggleImage.color = new Color(0.2f, 0.3f, 0.4f, 0.9f);
            
            _leftSidebarToggleButton = toggleButtonObj.AddComponent<Button>();
            _leftSidebarToggleButton.onClick.AddListener(() => ToggleLeftSidebar());
            
            // 버튼 텍스트 (화살표)
            GameObject toggleTextObj = new GameObject("Text");
            toggleTextObj.transform.SetParent(toggleButtonObj.transform, false);
            
            RectTransform toggleTextRect = toggleTextObj.AddComponent<RectTransform>();
            toggleTextRect.anchorMin = Vector2.zero;
            toggleTextRect.anchorMax = Vector2.one;
            toggleTextRect.sizeDelta = Vector2.zero;
            toggleTextRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI toggleText = toggleTextObj.AddComponent<TextMeshProUGUI>();
            toggleText.text = "◀";
            toggleText.fontSize = GetScaledFontSize(16);
            toggleText.color = TEXT_COLOR;
            toggleText.alignment = TextAlignmentOptions.Center;
        }
        
        /// <summary>
        /// 왼쪽 사이드바 토글
        /// </summary>
        private void ToggleLeftSidebar()
        {
            if (_leftSidebarPanel == null)
                return;
            
            _isLeftSidebarCollapsed = !_isLeftSidebarCollapsed;
            
            RectTransform sidebarRect = _leftSidebarPanel.GetComponent<RectTransform>();
            if (sidebarRect != null)
            {
                if (_isLeftSidebarCollapsed)
                {
                    // 축소: 너비를 30px로
                    sidebarRect.sizeDelta = new Vector2(30f, 0f);
                    sidebarRect.anchoredPosition = new Vector2(0f, 0f);
                    
                    // 내용 숨기기
                    foreach (Transform child in _leftSidebarPanel.transform)
                    {
                        if (child.name != "ToggleButton")
                        {
                            child.gameObject.SetActive(false);
                        }
                    }
                    
                    // 토글 버튼 텍스트 변경
                    var toggleText = _leftSidebarToggleButton?.GetComponentInChildren<TextMeshProUGUI>();
                    if (toggleText != null)
                    {
                        toggleText.text = "▶";
                    }
                    
                    // LayoutElement 업데이트
                    LayoutElement layoutElement = _leftSidebarPanel.GetComponent<LayoutElement>();
                    if (layoutElement != null)
                    {
                        layoutElement.preferredWidth = 30f;
                    }
                }
                else
                {
                    // 확장: 너비를 250px로
                    sidebarRect.sizeDelta = new Vector2(250f, 0f);
                    sidebarRect.anchoredPosition = Vector2.zero;
                    
                    // 내용 보이기
                    foreach (Transform child in _leftSidebarPanel.transform)
                    {
                        if (child.name != "ToggleButton")
                        {
                            child.gameObject.SetActive(true);
                        }
                    }
                    
                    // 토글 버튼 텍스트 변경
                    var toggleText = _leftSidebarToggleButton?.GetComponentInChildren<TextMeshProUGUI>();
                    if (toggleText != null)
                    {
                        toggleText.text = "◀";
                    }
                    
                    // LayoutElement 업데이트
                    LayoutElement layoutElement = _leftSidebarPanel.GetComponent<LayoutElement>();
                    if (layoutElement != null)
                    {
                        layoutElement.preferredWidth = 250f;
                    }
                }
            }
        }
        
        /// <summary>
        /// 오른쪽 사이드바 생성 (통계 정보) - 제거됨, 왼쪽 사이드바로 통합
        /// </summary>
        private void CreateRightSidebar()
        {
            // 오른쪽 사이드바는 더 이상 사용하지 않음
            // 통계 정보는 왼쪽 사이드바에 통합됨
        }
        
        /// <summary>
        /// 왼쪽 사이드바 내용 새로고침
        /// </summary>
        private void RefreshLeftSidebar()
        {
            if (_leftSidebarPanel == null)
                return;
            
            // 기존 내용 제거
            foreach (Transform child in _leftSidebarPanel.transform)
            {
                if (child != null)
                {
                    Destroy(child.gameObject);
                }
            }
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return;
            
            var data = PlayerProficiencyDataManager.Instance.GetData();
            var tracker = system.GetMilestoneTracker();
            
            // 전체 레이아웃 패딩 (상단, 좌우)
            const float LAYOUT_PADDING_TOP = 20f;
            
            float currentY = -LAYOUT_PADDING_TOP;
            
            // 헤더
            CreateSidebarHeader(_leftSidebarPanel, L.UI.SidebarTotalStats, ref currentY);
            // CreateSidebarHeader에서 이미 y 위치를 조정하므로 추가 spacing 불필요
            
            // 집계 통계 계산 (milestoneStats.itemStats에서 합산)
            int totalKills = 0;
            int totalHeadshots = 0;
            int totalMeleeAttacks = 0;
            int totalDamage = 0;
            int weaponsAt100 = 0;
            
            if (data.milestoneStats?.itemStats != null)
            {
                foreach (var itemStat in data.milestoneStats.itemStats.Values)
                {
                    totalKills += itemStat.kills;
                    totalHeadshots += itemStat.headshots;
                    totalMeleeAttacks += itemStat.meleeAttacks;
                    totalDamage += itemStat.damage;
                    if (itemStat.maxLevel >= 100)
                    {
                        weaponsAt100++;
                    }
                }
            }
            
            CreateSidebarStatItem(_leftSidebarPanel, L.UI.SidebarTotalKills, totalKills.ToString("N0"), ref currentY);
            // CreateSidebarStatItem에서 이미 y 위치를 조정하므로 추가 spacing 불필요
            
            // 전체 헤드샷 수
            CreateSidebarStatItem(_leftSidebarPanel, L.UI.SidebarTotalHeadshots, totalHeadshots.ToString("N0"), ref currentY);
            
            // 전체 근접 공격
            CreateSidebarStatItem(_leftSidebarPanel, L.UI.SidebarTotalMeleeAttacks, totalMeleeAttacks.ToString("N0"), ref currentY);
            
            // 전체 데미지
            CreateSidebarStatItem(_leftSidebarPanel, L.UI.SidebarTotalDamage, totalDamage.ToString("N0"), ref currentY);
            
            // 100레벨 달성 무기 수
            CreateSidebarStatItem(_leftSidebarPanel, L.UI.SidebarWeaponsAt100, weaponsAt100.ToString(), ref currentY);
            
            // 최고 데미지 기록 섹션
            CreateSidebarHeader(_leftSidebarPanel, L.UI.SidebarMaxDamageRecord, ref currentY);
            
            if (system != null)
            {
                var maxDamageTracker = system.GetMaxDamageTracker();
                var records = maxDamageTracker.GetAllMaxDamageRecords();
                
                if (records.Count == 0)
                {
                    CreateSidebarStatItem(_leftSidebarPanel, "기록 없음", "", ref currentY);
                }
                else
                {
                    int count = 0;
                    foreach (var record in records.Values.Take(8))
                    {
                        if (count >= 8)
                            break;
                        
                        string recordText = $"{record.weaponType}: {record.maxDamage:F1}";
                        if (!string.IsNullOrEmpty(record.weaponName))
                        {
                            recordText += $" ({record.weaponName})";
                        }
                        CreateSidebarStatItem(_leftSidebarPanel, recordText, "", ref currentY);
                        // CreateSidebarStatItem에서 이미 y 위치를 조정하므로 추가 spacing 불필요
                        count++;
                    }
                }
            }
        }
        
        /// <summary>
        /// 오른쪽 사이드바 내용 새로고침 - 제거됨, 왼쪽 사이드바로 통합
        /// </summary>
        private void RefreshRightSidebar()
        {
            // 오른쪽 사이드바는 더 이상 사용하지 않음
            // 최고 데미지 기록은 왼쪽 사이드바에 통합됨
        }
        
        /// <summary>
        /// 사이드바 헤더 생성
        /// </summary>
        private void CreateSidebarHeader(GameObject parent, string title, ref float y)
        {
            const float LAYOUT_PADDING_LEFT = 15f;
            const float LAYOUT_PADDING_RIGHT = 15f;
            const float HEADER_PADDING_TOP = 8f;
            const float HEADER_HEIGHT = 30f;
            const float HEADER_SPACING = 12f; // 헤더와 다음 항목 사이 간격
            
            GameObject headerObj = new GameObject("Header");
            headerObj.transform.SetParent(parent.transform, false);
            
            RectTransform headerRect = headerObj.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.sizeDelta = new Vector2(-(LAYOUT_PADDING_LEFT + LAYOUT_PADDING_RIGHT), HEADER_HEIGHT);
            headerRect.anchoredPosition = new Vector2(LAYOUT_PADDING_LEFT, y - HEADER_PADDING_TOP);
            
            TextMeshProUGUI headerText = headerObj.AddComponent<TextMeshProUGUI>();
            headerText.text = title;
            headerText.fontSize = GetScaledFontSize(16);
            headerText.color = TEXT_COLOR;
            headerText.fontStyle = FontStyles.Bold;
            headerText.alignment = TextAlignmentOptions.Left;
            headerText.raycastTarget = false;
            
            // 헤더 높이와 간격을 고려하여 y 위치 조정
            y -= (HEADER_HEIGHT + HEADER_PADDING_TOP + HEADER_SPACING);
        }
        
        /// <summary>
        /// 사이드바 통계 아이템 생성
        /// </summary>
        private void CreateSidebarStatItem(GameObject parent, string label, string value, ref float y)
        {
            const float LAYOUT_PADDING_LEFT = 15f;
            const float LAYOUT_PADDING_RIGHT = 15f;
            const float ITEM_PADDING_HORIZONTAL = 12f; // 각 항목의 좌우 패딩
            const float ITEM_HEIGHT = 24f;
            const float ITEM_SPACING = 8f; // 항목 간 간격
            const float LABEL_VALUE_SPACING = 15f; // 라벨과 값 사이 간격
            
            GameObject itemObj = new GameObject("StatItem");
            itemObj.transform.SetParent(parent.transform, false);
            
            RectTransform itemRect = itemObj.AddComponent<RectTransform>();
            itemRect.anchorMin = new Vector2(0f, 1f);
            itemRect.anchorMax = new Vector2(1f, 1f);
            // 좌우 패딩을 고려한 너비
            itemRect.sizeDelta = new Vector2(-(LAYOUT_PADDING_LEFT + LAYOUT_PADDING_RIGHT), ITEM_HEIGHT);
            // 좌측 패딩을 고려한 위치
            itemRect.anchoredPosition = new Vector2(LAYOUT_PADDING_LEFT, y);
            
            // 라벨
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(itemObj.transform, false);
            
            RectTransform labelRect = labelObj.AddComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0.5f);
            labelRect.anchorMax = new Vector2(0f, 0.5f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.anchoredPosition = new Vector2(ITEM_PADDING_HORIZONTAL, 0f);
            
            // ContentSizeFitter로 텍스트 크기에 맞게 자동 조정
            ContentSizeFitter labelFitter = labelObj.AddComponent<ContentSizeFitter>();
            labelFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            labelFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            
            TextMeshProUGUI labelText = labelObj.AddComponent<TextMeshProUGUI>();
            labelText.text = label;
            labelText.fontSize = GetScaledFontSize(12);
            labelText.color = TEXT_COLOR;
            labelText.alignment = TextAlignmentOptions.Left;
            labelText.raycastTarget = false;
            labelText.enableWordWrapping = false; // 줄바꿈 비활성화
            
            // 값
            if (!string.IsNullOrEmpty(value))
            {
                GameObject valueObj = new GameObject("Value");
                valueObj.transform.SetParent(itemObj.transform, false);
                
                RectTransform valueRect = valueObj.AddComponent<RectTransform>();
                valueRect.anchorMin = new Vector2(1f, 0.5f);
                valueRect.anchorMax = new Vector2(1f, 0.5f);
                valueRect.pivot = new Vector2(1f, 0.5f);
                valueRect.anchoredPosition = new Vector2(-ITEM_PADDING_HORIZONTAL, 0f);
                
                // ContentSizeFitter로 텍스트 크기에 맞게 자동 조정
                ContentSizeFitter valueFitter = valueObj.AddComponent<ContentSizeFitter>();
                valueFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                valueFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                
                TextMeshProUGUI valueText = valueObj.AddComponent<TextMeshProUGUI>();
                valueText.text = value;
                valueText.fontSize = GetScaledFontSize(12);
                valueText.color = new Color(0.8f, 0.9f, 1f, 1f);
                valueText.alignment = TextAlignmentOptions.Right;
                valueText.raycastTarget = false;
                valueText.enableWordWrapping = false; // 줄바꿈 비활성화
                
                // 레이아웃 강제 업데이트 (텍스트 크기 계산)
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(labelRect);
                LayoutRebuilder.ForceRebuildLayoutImmediate(valueRect);
                
                // 라벨과 값이 겹치지 않도록 확인 및 조정
                float labelWidth = labelRect.rect.width;
                float valueWidth = valueRect.rect.width;
                float availableWidth = itemRect.rect.width - (ITEM_PADDING_HORIZONTAL * 2);
                
                if (labelWidth + LABEL_VALUE_SPACING + valueWidth > availableWidth)
                {
                    // 공간이 부족하면 라벨 너비 제한
                    float maxLabelWidth = availableWidth - LABEL_VALUE_SPACING - valueWidth;
                    if (maxLabelWidth > 0)
                    {
                        labelRect.sizeDelta = new Vector2(maxLabelWidth, ITEM_HEIGHT);
                        labelText.enableWordWrapping = true;
                        labelText.overflowMode = TextOverflowModes.Ellipsis;
                    }
                }
            }
            
            // 다음 항목을 위한 y 위치 조정 (항목 높이 + 간격)
            y -= (ITEM_HEIGHT + ITEM_SPACING);
        }
        
    }
}
