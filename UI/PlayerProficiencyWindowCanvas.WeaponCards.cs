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
    /// 무기 그리드와 무기 카드 (페이지네이션 포함)
    /// (PlayerProficiencyWindowCanvas 의 partial 분할 파일 - 동작 변경 없음)
    /// </summary>
    public partial class PlayerProficiencyWindowCanvas
    {
        /// <summary>
        /// 무기 그리드 새로고침
        /// </summary>
        private void RefreshWeaponGrid()
        {
            if (_weaponGrid == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] RefreshWeaponGrid: _weaponGrid가 null입니다!");
#endif
                return;
            }
            
            // 기존 카드 제거
            foreach (var cardObj in _allWeaponCardObjects)
            {
                if (cardObj != null)
                {
                    Destroy(cardObj);
                }
            }
            _allWeaponCardObjects.Clear();
            _weaponCardObjects.Clear();
            
            // 빈 메시지 제거
            if (_emptyMessageObj != null)
            {
                Destroy(_emptyMessageObj);
                _emptyMessageObj = null;
            }
            
            // 무기 목록 가져오기
            var weapons = GetAllPlayerWeapons();
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: 전체 무기 수 = {weapons.Count}, 선택된 탭 = {_selectedTab}");
#endif
            // 필터링
            var filteredWeapons = PlayerProficiencyUIHelper.FilterWeaponsByType(weapons, _selectedTab);
            filteredWeapons = PlayerProficiencyUIHelper.FilterWeaponsBySearch(filteredWeapons, _searchText);
            
            // milestoneStats.itemStats에서 아이템 객체를 찾지 못한 TypeID도 카드 생성
            var dataManager = PlayerProficiencyDataManager.Instance;
            var data = dataManager.GetData();
            
            if (data?.milestoneStats?.itemStats != null)
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: milestoneStats.itemStats에 {data.milestoneStats.itemStats.Count}개의 항목이 있습니다.");
#endif
            {
                var processedTypeIds = new HashSet<int>();
                foreach (var weapon in filteredWeapons)
                {
                    if (weapon != null)
                    {
                        processedTypeIds.Add(weapon.TypeID);
                    }
                }
                
                // milestoneStats.itemStats에서 아이템 객체를 찾지 못한 TypeID 찾기
                foreach (var kvp in data.milestoneStats.itemStats)
                {
                    var itemStats = kvp.Value;
                    if (itemStats != null && itemStats.itemId > 0 && !processedTypeIds.Contains(itemStats.itemId))
                    {
                        // weaponType 필터링 확인
                        string weaponType = itemStats.weaponType ?? "";
                        if (!string.IsNullOrEmpty(_selectedTab) && _selectedTab != "All" && weaponType != _selectedTab)
                        {
                            continue;
                        }
                        
                        // 검색어 필터링 확인
                        if (!string.IsNullOrEmpty(_searchText))
                        {
                            try
                            {
                                var metaData = ItemAssetsCollection.GetMetaData(itemStats.itemId);
                                if (metaData.id <= 0)
                                {
                                    // 메타데이터를 찾을 수 없어도 검색 필터링만 건너뛰고 카드는 생성
                                    // (로컬라이제이션 문제로 메타데이터를 찾지 못할 수 있음)
                                    Debug.LogWarning($"[PlayerProficiency] RefreshWeaponGrid: TypeID {itemStats.itemId}의 메타데이터를 찾을 수 없습니다. 검색 필터링만 건너뜁니다.");
                                }
                                else
                                {
                                    string displayName = metaData.DisplayName ?? metaData.Name ?? "";
                                    if (!displayName.ToLower().Contains(_searchText.ToLower()))
                                    {
                                        continue;
                                    }
                                }
                            }
                            catch (Exception metaEx)
                            {
                                // 예외 발생 시에도 카드는 생성 (로컬라이제이션 문제일 수 있음)
                                Debug.LogWarning($"[PlayerProficiency] RefreshWeaponGrid: TypeID {itemStats.itemId}의 메타데이터 가져오기 실패: {metaEx.Message}. 검색 필터링만 건너뜁니다.");
                            }
                        }
                        
                        // 카드 생성 (메타데이터를 찾지 못해도 생성)
#if DEBUG
                        Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: TypeID {itemStats.itemId} 카드 생성 시도 (weaponType: {itemStats.weaponType})");
#endif
                        // 아이템 객체가 없어도 카드 생성 (TypeID와 메타데이터 사용)
                        try
                        {
                            CreateWeaponCardForTypeId(itemStats.itemId, itemStats);
                            processedTypeIds.Add(itemStats.itemId);
#if DEBUG
                            Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: TypeID {itemStats.itemId} 카드 생성 완료");
#endif
                        }
                        catch (Exception cardEx)
                        {
                            Debug.LogError($"[PlayerProficiency] RefreshWeaponGrid: TypeID {itemStats.itemId} 카드 생성 실패: {cardEx.Message}\n{cardEx.StackTrace}");
                        }
                    }
                }
            }
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: 필터링된 무기 수 = {filteredWeapons.Count}, 생성된 카드 수 = {_allWeaponCardObjects.Count}");
#endif
            // 테스트용: 더미 카드 생성 (스크롤 테스트)
            if (ENABLE_TEST_DUMMY_CARDS)
            {
                CreateTestDummyCards();
            }

            // 모든 카드를 _allWeaponCardObjects에 저장 (페이지네이션용)
            _allWeaponCardObjects.AddRange(_weaponCardObjects);
            _weaponCardObjects.Clear();

            // 무기 카드 생성
            if (filteredWeapons.Count == 0 && _allWeaponCardObjects.Count == 0)
                {
                    // 빈 목록 메시지 표시
                    Debug.LogWarning("[PlayerProficiency] RefreshWeaponGrid: 무기 카드가 없어 빈 메시지를 표시합니다.");
                    CreateEmptyMessage();
                }
                else
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: 무기 카드 생성 시작. _weaponGrid = {(_weaponGrid != null ? "존재" : "null")}, filteredWeapons.Count = {filteredWeapons.Count}, _allWeaponCardObjects.Count = {_allWeaponCardObjects.Count}");
#endif
                    // 모든 무기 카드 생성 (모두 _allWeaponCardObjects에 저장)
                    foreach (var weapon in filteredWeapons)
                    {
                        if (weapon == null)
                            continue;

                        CreateWeaponCard(weapon);
                    }
                    
                    // 모든 카드를 _allWeaponCardObjects에 추가
                    _allWeaponCardObjects.AddRange(_weaponCardObjects);
                    _weaponCardObjects.Clear();
                    
                    // 페이지네이션 적용: 현재 페이지에 해당하는 카드만 표시
                    ApplyWeaponCardPagination();

                    // Content의 width를 명시적으로 설정 (카드가 width를 가질 수 있도록)
                    if (_weaponGrid != null && _weaponGrid.transform.parent != null)
                    {
                        var contentRect = _weaponGrid.transform.parent as RectTransform;
                        if (contentRect != null)
                        {
                            // Viewport의 width 가져오기
                            float viewportWidth = 0f;
                            if (_weaponScrollRect != null && _weaponScrollRect.viewport != null)
                            {
                                var viewportRect = _weaponScrollRect.viewport as RectTransform;
                                if (viewportRect != null)
                                {
                                    viewportWidth = viewportRect.rect.width;
                                }
                            }

                            // Content의 width가 0이면 Viewport의 width 사용
                            if (contentRect.rect.width <= 0.01f && viewportWidth > 0.01f)
                            {
                                // Content의 anchor가 (0,1) ~ (1,1)이므로 sizeDelta는 0으로 유지
                                // 대신 ContentSizeFitter가 자동으로 처리하도록 함
                                Canvas.ForceUpdateCanvases();
                                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                            }
                        }
                    }

                    // 모든 카드 생성 후 위치 재계산
                    UpdateWeaponCardPositions();

                    // 카드 생성 후 레이아웃 업데이트를 코루틴으로 지연 실행
                    StartCoroutine(DelayedWeaponGridLayoutUpdate());

                    // 최상위 레이아웃부터 강제 업데이트 (상위에서 하위로)
                    if (_contentContainer != null)
                    {
                        var containerRect = _contentContainer.GetComponent<RectTransform>();
                        if (containerRect != null)
                        {
                            LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
                        }
                    }

                    // _mainContentArea 레이아웃 강제 업데이트
                    if (_mainContentArea != null)
                    {
                        var mainContentRect = _mainContentArea.GetComponent<RectTransform>();
                        if (mainContentRect != null)
                        {
                            LayoutRebuilder.ForceRebuildLayoutImmediate(mainContentRect);

                            // _mainContentArea의 width가 0이면 수동으로 계산
                            if (mainContentRect.rect.width <= 0.01f && _contentContainer != null)
                            {
                                var containerRect = _contentContainer.GetComponent<RectTransform>();
                                if (containerRect != null && containerRect.rect.width > 0.01f)
                                {
                                    // 사이드바 너비 계산
                                    float sidebarWidth = 0f;
                                    if (_leftSidebarPanel != null)
                                    {
                                        var sidebarRect = _leftSidebarPanel.GetComponent<RectTransform>();
                                        if (sidebarRect != null)
                                        {
                                            sidebarWidth = sidebarRect.rect.width;
                                            if (sidebarWidth <= 0.01f)
                                            {
                                                var sidebarLayout = _leftSidebarPanel.GetComponent<LayoutElement>();
                                                if (sidebarLayout != null && sidebarLayout.preferredWidth > 0f)
                                                {
                                                    sidebarWidth = sidebarLayout.preferredWidth;
                                                }
                                                else
                                                {
                                                    sidebarWidth = _isLeftSidebarCollapsed ? 30f : 250f;
                                                }
                                            }
                                        }
                                    }

                                    float mainContentWidth = containerRect.rect.width - sidebarWidth;
                                    if (mainContentWidth > 0f)
                                    {
                                        // _mainContentArea의 width를 수동으로 설정
                                        mainContentRect.sizeDelta = new Vector2(mainContentWidth, mainContentRect.sizeDelta.y);
                                        LayoutRebuilder.ForceRebuildLayoutImmediate(mainContentRect);

#if DEBUG
                                    Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: _mainContentArea width 수동 설정 - width: {mainContentWidth}, containerWidth: {containerRect.rect.width}, sidebarWidth: {sidebarWidth}");
#endif
                                    }
                                }
                            }
                        }
                    }

                    // 레이아웃 강제 업데이트
                    if (_weaponGrid != null)
                    {
                        // VerticalLayoutGroup 강제 업데이트
                        var gridRect = _weaponGrid.transform as RectTransform;
                        if (gridRect != null)
                        {
                            LayoutRebuilder.ForceRebuildLayoutImmediate(gridRect);
                        }

                        // ContentSizeFitter 강제 업데이트 및 Content 높이 재계산
                        if (_weaponGrid.transform.parent != null)
                        {
                            var contentRect = _weaponGrid.transform.parent as RectTransform;
                            if (contentRect != null)
                            {
                                // GridLayoutGroup이 모든 카드를 배치한 후 Content 높이를 강제로 계산
                                Canvas.ForceUpdateCanvases();
                                LayoutRebuilder.ForceRebuildLayoutImmediate(_weaponGrid.transform as RectTransform);
                                
                                // Content 높이를 수동으로 계산하여 설정
                                if (_weaponCardObjects.Count > 0 && _weaponGrid != null)
                                {
                                    float cardHeight = _weaponGrid.cellSize.y;
                                    float spacingY = _weaponGrid.spacing.y;
                                    float paddingTop = _weaponGrid.padding.top;
                                    float paddingBottom = _weaponGrid.padding.bottom;
                                    
                                    // Viewport 너비로 가로 열 수 계산
                                    float viewportWidth = 0f;
                                    if (_weaponScrollRect != null && _weaponScrollRect.viewport != null)
                                    {
                                        var viewportRect = _weaponScrollRect.viewport as RectTransform;
                                        if (viewportRect != null)
                                        {
                                            viewportWidth = viewportRect.rect.width;
                                        }
                                    }
                                    
                                    if (viewportWidth > 0.01f)
                                    {
                                        float cardWidth = _weaponGrid.cellSize.x;
                                        float spacingX = _weaponGrid.spacing.x;
                                        float paddingLeft = _weaponGrid.padding.left;
                                        float paddingRight = _weaponGrid.padding.right;
                                        
                                        float availableWidth = viewportWidth - paddingLeft - paddingRight;
                                        int cardsPerRow = Mathf.FloorToInt((availableWidth + spacingX) / (cardWidth + spacingX));
                                        if (cardsPerRow <= 0) cardsPerRow = 1;
                                        
                                        int rows = Mathf.CeilToInt((float)_weaponCardObjects.Count / (float)cardsPerRow);
                                        float calculatedHeight = rows * cardHeight + (rows > 0 ? (rows - 1) * spacingY : 0f) + paddingTop + paddingBottom;
                                        
                                        // Content 높이 설정 (anchor가 (0,1) ~ (1,1)이므로 sizeDelta.y만 설정)
                                        contentRect.sizeDelta = new Vector2(0f, calculatedHeight);
#if DEBUG
                                        Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: Content 높이 수동 설정 - 카드 수: {_weaponCardObjects.Count}, 행 수: {rows}, 높이: {calculatedHeight}");
#endif
                                    }
                                }
                                
                                var contentFitter = contentRect.GetComponent<ContentSizeFitter>();
                                if (contentFitter != null)
                                {
                                    LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                                }
                                else
                                {
                                    // ContentSizeFitter가 없어도 레이아웃 업데이트
                                    LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                                }
                            }
                        }
                    }

                    // GridArea와 Viewport 크기 확인 및 설정
                    if (_weaponScrollRect != null)
                    {
                        var gridAreaRect = _weaponScrollRect.GetComponent<RectTransform>();
                        if (gridAreaRect != null)
                        {
                            var parentRect = gridAreaRect.parent as RectTransform;
                            if (parentRect != null)
                            {
                                // 부모 레이아웃 강제 업데이트
                                LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);

                                // GridArea 크기 설정
                                if (parentRect.rect.width > 0.01f && parentRect.rect.height > 0.01f)
                                {
                                    // 부모의 높이에서 헤더 영역 높이를 빼서 GridArea 높이 계산
                                    float headerHeight = 0f;
                                    if (_goalGaugePanel != null)
                                    {
                                        var gaugeRect = _goalGaugePanel.GetComponent<RectTransform>();
                                        if (gaugeRect != null) headerHeight += gaugeRect.rect.height;
                                    }
                                    if (_tabButtons != null && _tabButtons.Count > 0)
                                    {
                                        headerHeight += 35f; // 탭 영역 높이
                                    }
                                    if (_searchInput != null)
                                    {
                                        headerHeight += 30f; // 검색 영역 높이
                                    }

                                    float gridAreaHeight = parentRect.rect.height - headerHeight;
                                    if (gridAreaHeight > 0f)
                                    {
                                        // GridArea는 부모의 전체 크기를 사용
                                        gridAreaRect.anchorMin = new Vector2(0f, 0f);
                                        gridAreaRect.anchorMax = new Vector2(1f, 1f);
                                        gridAreaRect.sizeDelta = Vector2.zero;
                                        gridAreaRect.anchoredPosition = Vector2.zero;
                                        LayoutRebuilder.ForceRebuildLayoutImmediate(gridAreaRect);

                                        // Viewport 크기 확인 및 설정
                                        if (_weaponScrollRect.viewport != null)
                                        {
                                            var viewportRect = _weaponScrollRect.viewport;
                                            LayoutRebuilder.ForceRebuildLayoutImmediate(viewportRect);

                                            // Viewport가 제대로 크기를 가지지 못하면 강제 설정
                                            if (viewportRect.rect.width <= 0.01f || viewportRect.rect.height <= 0.01f)
                                            {
                                                viewportRect.anchorMin = Vector2.zero;
                                                viewportRect.anchorMax = Vector2.one;
                                                viewportRect.sizeDelta = Vector2.zero;
                                                viewportRect.anchoredPosition = Vector2.zero;
                                                LayoutRebuilder.ForceRebuildLayoutImmediate(viewportRect);

                                                // Viewport의 height가 여전히 0이면 GridArea의 height를 사용
                                                if (viewportRect.rect.height <= 0.01f && gridAreaRect.rect.height > 0.01f)
                                                {
                                                    viewportRect.sizeDelta = new Vector2(0f, gridAreaRect.rect.height);
                                                    LayoutRebuilder.ForceRebuildLayoutImmediate(viewportRect);
                                                }
                                            }

                                            // Content 업데이트
                                            if (_weaponScrollRect.content != null)
                                            {
                                                var scrollContentRect = _weaponScrollRect.content;

                                                // Content의 anchor를 확실히 설정 (Viewport의 전체 너비 사용)
                                                scrollContentRect.anchorMin = new Vector2(0f, 1f);
                                                scrollContentRect.anchorMax = new Vector2(1f, 1f);
                                                scrollContentRect.pivot = new Vector2(0.5f, 1f);
                                                scrollContentRect.sizeDelta = Vector2.zero; // anchor가 (0,1) ~ (1,1)이므로 sizeDelta는 0
                                                scrollContentRect.anchoredPosition = Vector2.zero; // Viewport의 왼쪽 상단에 위치

                                                LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContentRect);

                                                // Content의 위치가 잘못되었으면 수정
                                                if (Mathf.Abs(scrollContentRect.anchoredPosition.x) > 1f || Mathf.Abs(scrollContentRect.anchoredPosition.y) > 1f)
                                                {
                                                    scrollContentRect.anchoredPosition = Vector2.zero;
                                                    LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContentRect);
                                                }

                                                // ScrollRect의 verticalNormalizedPosition을 조정하여 상단으로 스크롤
                                                _weaponScrollRect.verticalNormalizedPosition = 1f;

#if DEBUG
                                            Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: Content 업데이트 후 - sizeDelta: {scrollContentRect.sizeDelta}, rect: {scrollContentRect.rect}, anchoredPosition: {scrollContentRect.anchoredPosition}, viewportWidth: {viewportRect.rect.width}, viewportHeight: {viewportRect.rect.height}, gridAreaWidth: {gridAreaRect.rect.width}, gridAreaHeight: {gridAreaRect.rect.height}, parentWidth: {parentRect.rect.width}, parentHeight: {parentRect.rect.height}");
#endif
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                
                // 레이아웃 최종 업데이트 (릴리즈 모드에서도 실행되어야 함)
                if (_weaponGrid != null && _weaponGrid.transform.parent != null)
                {
                    var contentRect = _weaponGrid.transform.parent as RectTransform;
                    if (contentRect != null)
                    {
                        // Content의 width나 height가 0이거나 sizeDelta가 0이면 최종적으로 강제 설정
                        if (_weaponScrollRect != null && _weaponScrollRect.viewport != null)
                        {
                            float viewportWidth = _weaponScrollRect.viewport.rect.width;
                            bool needsRestore = false;
                            
                            // Content의 width가 0이거나 Viewport의 width와 다르면 복원 필요
                            if (contentRect.rect.width <= 0.01f || 
                                (viewportWidth > 0.01f && Mathf.Abs(contentRect.rect.width - viewportWidth) > 1f))
                            {
                                needsRestore = true;
                            }
                            
                            // Content의 sizeDelta.x가 0이면 복원 필요
                            if (contentRect.sizeDelta.x <= 0.01f && viewportWidth > 0.01f)
                            {
                                needsRestore = true;
                            }
                            
                            // Content의 height가 0이거나 sizeDelta.y가 0이면 복원 필요
                            if (contentRect.rect.height <= 0.01f || contentRect.sizeDelta.y <= 0.01f)
                            {
                                needsRestore = true;
                            }
                            
                            if (needsRestore && viewportWidth > 0.01f)
                            {
                                // Content의 height를 다시 계산
                                float contentHeight = 0f;
                                if (_weaponCardObjects.Count > 0 && _weaponGrid != null)
                                {
                                    // GridLayoutGroup의 경우: 실제 행 수 계산 (가로 열 수 고려)
                                    float cardWidth = _weaponGrid.cellSize.x;
                                    float cardHeight = _weaponGrid.cellSize.y;
                                    float spacingX = _weaponGrid.spacing.x;
                                    float spacingY = _weaponGrid.spacing.y;
                                    float paddingLeft = _weaponGrid.padding.left;
                                    float paddingRight = _weaponGrid.padding.right;
                                    
                                    // 가로로 배치할 수 있는 카드 개수 계산
                                    float availableWidth = viewportWidth - paddingLeft - paddingRight;
                                    int cardsPerRow = Mathf.FloorToInt((availableWidth + spacingX) / (cardWidth + spacingX));
                                    if (cardsPerRow <= 0) cardsPerRow = 1; // 최소 1개
                                    
                                    // 실제 행 수 계산
                                    int rows = Mathf.CeilToInt((float)_weaponCardObjects.Count / (float)cardsPerRow);
                                    
                                    // Content 높이 계산: (행 수 * 카드 높이) + (행 간격 * (행 수 - 1)) + 상하 패딩
                                    contentHeight = rows * cardHeight + (rows > 0 ? (rows - 1) * spacingY : 0f) + _weaponGrid.padding.top + _weaponGrid.padding.bottom;
#if DEBUG
                                    Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: Content 높이 계산 - 카드 수: {_weaponCardObjects.Count}, 가로 열 수: {cardsPerRow}, 행 수: {rows}, 계산된 높이: {contentHeight}");
#endif
                                }
                                // height가 0이면 기존 rect.height 사용
                                if (contentHeight <= 0.01f && contentRect.rect.height > 0.01f)
                                {
                                    contentHeight = contentRect.rect.height;
                                }
                                // 그래도 0이면 최소값 설정
                                if (contentHeight <= 0.01f)
                                {
                                    contentHeight = 160f; // 최소 높이
                                }
                                
                                // Content의 anchor를 (0,1) ~ (1,1)로 설정 (가로는 전체 너비 사용)
                                contentRect.anchorMin = new Vector2(0f, 1f);
                                contentRect.anchorMax = new Vector2(1f, 1f);
                                contentRect.pivot = new Vector2(0f, 1f);
                                // Content의 anchor가 (0,1) ~ (1,1)이므로 sizeDelta.y만 설정하면 높이가 설정됨
                                // width는 anchor로 자동 설정되므로 sizeDelta.x는 0으로 유지
                                contentRect.sizeDelta = new Vector2(0f, contentHeight);
                                
                                // 레이아웃 강제 업데이트
                                Canvas.ForceUpdateCanvases();
                                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
#if DEBUG
                                Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: Content width/height 최종 강제 복원 - viewportWidth: {viewportWidth}, contentHeight: {contentHeight}, sizeDelta: {contentRect.sizeDelta}, rect: {contentRect.rect}");
#endif
                            }
                        }
#if DEBUG
                        Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: Content 크기 - sizeDelta: {contentRect.sizeDelta}, rect: {contentRect.rect}");
#endif
                    }
                }
#if DEBUG
                Debug.Log($"[PlayerProficiency] RefreshWeaponGrid: 무기 카드 생성 완료. 총 {_allWeaponCardObjects.Count}개 카드 생성됨, 현재 페이지: {_currentWeaponPage + 1}, 표시된 카드: {_weaponCardObjects.Count}개");
#endif
                // 페이지 버튼 생성/업데이트
                UpdateWeaponPageButtons();
            }
        }
        
        /// <summary>
        /// 무기 카드 페이지네이션 적용 (현재 페이지에 해당하는 카드만 표시)
        /// </summary>
        private void ApplyWeaponCardPagination()
        {
            if (_allWeaponCardObjects.Count == 0)
                return;
            
            // 총 페이지 수 계산
            int totalPages = Mathf.CeilToInt((float)_allWeaponCardObjects.Count / WEAPONS_PER_PAGE);
            
            // 현재 페이지 범위 체크
            if (_currentWeaponPage >= totalPages) _currentWeaponPage = Mathf.Max(0, totalPages - 1);
            if (_currentWeaponPage < 0) _currentWeaponPage = 0;
            
            // 현재 페이지에 해당하는 카드 인덱스 범위
            int startIndex = _currentWeaponPage * WEAPONS_PER_PAGE;
            int endIndex = Mathf.Min(startIndex + WEAPONS_PER_PAGE, _allWeaponCardObjects.Count);
            
            // 모든 카드를 숨기고, 현재 페이지에 해당하는 카드만 표시
            for (int i = 0; i < _allWeaponCardObjects.Count; i++)
            {
                if (_allWeaponCardObjects[i] != null)
                {
                    bool shouldShow = (i >= startIndex && i < endIndex);
                    _allWeaponCardObjects[i].SetActive(shouldShow);
                    
                    if (shouldShow)
                    {
                        _weaponCardObjects.Add(_allWeaponCardObjects[i]);
                    }
                }
            }
#if DEBUG
            Debug.Log($"[PlayerProficiency] ApplyWeaponCardPagination: 페이지 {_currentWeaponPage + 1}/{totalPages}, 표시된 카드 {endIndex - startIndex}개 (인덱스 {startIndex}~{endIndex - 1})");
#endif
        }
        /// <summary>
        /// 무기 카드 페이지 버튼 생성/업데이트
        /// </summary>
        private void UpdateWeaponPageButtons()
        {
            // 기존 페이지 버튼 패널 제거
            if (_weaponPageButtonPanel != null)
            {
                Destroy(_weaponPageButtonPanel);
                _weaponPageButtonPanel = null;
            }
            
            // 50개 미만이면 페이지 버튼 표시 안 함
            if (_allWeaponCardObjects.Count < WEAPONS_PER_PAGE)
            {
                return;
            }
            
            // 총 페이지 수 계산
            int totalPages = Mathf.CeilToInt((float)_allWeaponCardObjects.Count / WEAPONS_PER_PAGE);
            
            // 페이지 버튼 패널 생성 (_mainPanel의 자식으로 절대 좌표로 하단 고정 배치)
            if (_mainPanel == null)
                return;
            
            _weaponPageButtonPanel = new GameObject("WeaponPageButtonPanel");
            MoveToUIRoot(_weaponPageButtonPanel);
            // _mainPanel의 자식으로 직접 배치하여 모든 레이아웃 그룹의 영향을 받지 않음
            _weaponPageButtonPanel.transform.SetParent(_mainPanel.transform, false);
            // 맨 마지막 자식으로 배치 (z-order 최상위)
            _weaponPageButtonPanel.transform.SetAsLastSibling();
            
            RectTransform panelRect = _weaponPageButtonPanel.AddComponent<RectTransform>();
            float panelHeight = 50f * GetScaleFactor();
            
            // _mainPanel의 하단에 절대 좌표로 고정 배치
            panelRect.anchorMin = new Vector2(0f, 0f);
            panelRect.anchorMax = new Vector2(1f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.sizeDelta = new Vector2(0f, panelHeight);
            panelRect.anchoredPosition = new Vector2(0f, 0f); // _mainPanel의 하단에 고정
            
            // 배경
            Image panelBg = _weaponPageButtonPanel.AddComponent<Image>();
            panelBg.color = new Color(0.1f, 0.15f, 0.2f, 0.9f);
            panelBg.raycastTarget = false;
            
            // HorizontalLayoutGroup
            HorizontalLayoutGroup layout = _weaponPageButtonPanel.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            
            // 이전 버튼
            GameObject prevButtonObj = new GameObject("PrevButton");
            prevButtonObj.transform.SetParent(_weaponPageButtonPanel.transform, false);
            
            Button prevButton = prevButtonObj.AddComponent<Button>();
            Image prevButtonImage = prevButtonObj.AddComponent<Image>();
            prevButtonImage.color = _currentWeaponPage > 0 ? TAB_NORMAL_COLOR : new Color(0.1f, 0.1f, 0.1f, 0.5f);
            prevButtonImage.raycastTarget = true;
            
            RectTransform prevButtonRect = prevButtonObj.GetComponent<RectTransform>();
            prevButtonRect.sizeDelta = new Vector2(80f, 30f);
            
            LayoutElement prevLayoutElement = prevButtonObj.AddComponent<LayoutElement>();
            prevLayoutElement.preferredWidth = 80f;
            prevLayoutElement.preferredHeight = 30f;
            prevLayoutElement.flexibleWidth = 0f;
            prevLayoutElement.flexibleHeight = 0f;
            
            GameObject prevButtonTextObj = new GameObject("Text");
            prevButtonTextObj.transform.SetParent(prevButtonObj.transform, false);
            
            RectTransform prevButtonTextRect = prevButtonTextObj.AddComponent<RectTransform>();
            prevButtonTextRect.anchorMin = Vector2.zero;
            prevButtonTextRect.anchorMax = Vector2.one;
            prevButtonTextRect.sizeDelta = Vector2.zero;
            prevButtonTextRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI prevButtonText = prevButtonTextObj.AddComponent<TextMeshProUGUI>();
            prevButtonText.text = L.UI.PagePrev;
            prevButtonText.fontSize = GetScaledFontSize(14);
            prevButtonText.color = Color.white;
            prevButtonText.alignment = TextAlignmentOptions.Center;
            prevButtonText.raycastTarget = false;
            
            prevButton.interactable = _currentWeaponPage > 0;
            prevButton.onClick.AddListener(() =>
            {
                if (_currentWeaponPage > 0)
                {
                    _currentWeaponPage--;
                    RefreshWeaponGrid();
                }
            });
            
            // 페이지 번호 표시
            GameObject pageTextObj = new GameObject("PageText");
            pageTextObj.transform.SetParent(_weaponPageButtonPanel.transform, false);
            
            RectTransform pageTextRect = pageTextObj.AddComponent<RectTransform>();
            pageTextRect.sizeDelta = new Vector2(120f, 30f);
            
            LayoutElement pageLayoutElement = pageTextObj.AddComponent<LayoutElement>();
            pageLayoutElement.preferredWidth = 120f;
            pageLayoutElement.preferredHeight = 30f;
            pageLayoutElement.flexibleWidth = 0f;
            pageLayoutElement.flexibleHeight = 0f;
            
            TextMeshProUGUI pageText = pageTextObj.AddComponent<TextMeshProUGUI>();
            pageText.text = $"{_currentWeaponPage + 1} / {totalPages}";
            pageText.fontSize = GetScaledFontSize(14);
            pageText.color = Color.white;
            pageText.alignment = TextAlignmentOptions.Center;
            pageText.raycastTarget = false;
            
            // 다음 버튼
            GameObject nextButtonObj = new GameObject("NextButton");
            nextButtonObj.transform.SetParent(_weaponPageButtonPanel.transform, false);
            
            Button nextButton = nextButtonObj.AddComponent<Button>();
            Image nextButtonImage = nextButtonObj.AddComponent<Image>();
            nextButtonImage.color = _currentWeaponPage < totalPages - 1 ? TAB_NORMAL_COLOR : new Color(0.1f, 0.1f, 0.1f, 0.5f);
            nextButtonImage.raycastTarget = true;
            
            RectTransform nextButtonRect = nextButtonObj.GetComponent<RectTransform>();
            nextButtonRect.sizeDelta = new Vector2(80f, 30f);
            
            LayoutElement nextLayoutElement = nextButtonObj.AddComponent<LayoutElement>();
            nextLayoutElement.preferredWidth = 80f;
            nextLayoutElement.preferredHeight = 30f;
            nextLayoutElement.flexibleWidth = 0f;
            nextLayoutElement.flexibleHeight = 0f;
            
            GameObject nextButtonTextObj = new GameObject("Text");
            nextButtonTextObj.transform.SetParent(nextButtonObj.transform, false);
            
            RectTransform nextButtonTextRect = nextButtonTextObj.AddComponent<RectTransform>();
            nextButtonTextRect.anchorMin = Vector2.zero;
            nextButtonTextRect.anchorMax = Vector2.one;
            nextButtonTextRect.sizeDelta = Vector2.zero;
            nextButtonTextRect.anchoredPosition = Vector2.zero;
            
            TextMeshProUGUI nextButtonText = nextButtonTextObj.AddComponent<TextMeshProUGUI>();
            nextButtonText.text = L.UI.PageNext;
            nextButtonText.fontSize = GetScaledFontSize(14);
            nextButtonText.color = Color.white;
            nextButtonText.alignment = TextAlignmentOptions.Center;
            nextButtonText.raycastTarget = false;
            
            nextButton.interactable = _currentWeaponPage < totalPages - 1;
            nextButton.onClick.AddListener(() =>
            {
                if (_currentWeaponPage < totalPages - 1)
                {
                    _currentWeaponPage++;
                    RefreshWeaponGrid();
                }
            });
        }
        
        /// <summary>
        /// 빈 목록 메시지 생성
        /// </summary>
        private void CreateEmptyMessage()
        {
            if (_weaponViewport == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] CreateEmptyMessage: _weaponViewport가 null입니다!");
#endif
                return;
            }
            
            GameObject emptyMsgObj = new GameObject("EmptyMessage");
            MoveToUIRoot(emptyMsgObj);
            emptyMsgObj.transform.SetParent(_weaponViewport.transform, false);
            
            RectTransform emptyRect = emptyMsgObj.AddComponent<RectTransform>();
            // Viewport 중앙에 배치
            emptyRect.anchorMin = new Vector2(0.5f, 0.5f);
            emptyRect.anchorMax = new Vector2(0.5f, 0.5f);
            emptyRect.pivot = new Vector2(0.5f, 0.5f);
            emptyRect.sizeDelta = new Vector2(600f, 100f);
            emptyRect.anchoredPosition = Vector2.zero; // 중앙 정렬
            
            TextMeshProUGUI emptyText = emptyMsgObj.AddComponent<TextMeshProUGUI>();
            emptyText.text = L.UI.NoItemsRegistered;
            emptyText.fontSize = 18;
            emptyText.color = TEXT_COLOR;
            emptyText.alignment = TextAlignmentOptions.Center;
            
            _emptyMessageObj = emptyMsgObj;
            
#if DEBUG
            Debug.Log("[PlayerProficiency] CreateEmptyMessage: 빈 목록 메시지 생성 완료");
#endif
        }
        
        /// <summary>
        /// 테스트용: 더미 카드 생성 (스크롤 테스트)
        /// </summary>
        private void CreateTestDummyCards()
        {
            Debug.Log($"[PlayerProficiency] CreateTestDummyCards: 테스트용 더미 카드 {TEST_DUMMY_CARD_COUNT}개 생성 시작");
            
            string[] weaponTypes = new string[] { "PST", "SMG", "AR", "BR", "SNP", "SHT", "MAG", "PWS", "ARR", "Rocket", "Melee" };
            
            for (int i = 0; i < TEST_DUMMY_CARD_COUNT; i++)
            {
                // 더미 TypeID 생성 (10000부터 시작하여 실제 TypeID와 겹치지 않도록)
                int dummyTypeId = 10000 + i;
                
                // 더미 ItemMilestoneStats 생성
                var dummyItemStats = new GunMaster.Systems.PlayerProficiency.ItemMilestoneStats
                {
                    itemId = dummyTypeId,
                    weaponType = weaponTypes[i % weaponTypes.Length],
                    maxLevel = UnityEngine.Random.Range(1, 10),
                    damage = UnityEngine.Random.Range(100, 10000),
                    kills = UnityEngine.Random.Range(0, 1000),
                    headshots = UnityEngine.Random.Range(0, 500)
                };
                
                // 카드 생성
                try
                {
                    CreateWeaponCardForTypeId(dummyTypeId, dummyItemStats);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[PlayerProficiency] CreateTestDummyCards: 더미 카드 {i} 생성 실패: {ex.Message}");
                }
            }
            
            Debug.Log($"[PlayerProficiency] CreateTestDummyCards: 테스트용 더미 카드 생성 완료. 총 {_weaponCardObjects.Count}개 카드");
        }
        
        /// <summary>
        /// TypeID와 ItemMilestoneStats 정보만으로 무기 카드 생성 (아이템 객체가 없는 경우)
        /// </summary>
        private void CreateWeaponCardForTypeId(int typeId, GunMaster.Systems.PlayerProficiency.ItemMilestoneStats itemStats)
        {
            if (_weaponGrid == null)
            {
#if DEBUG
                Debug.LogWarning($"[PlayerProficiency] CreateWeaponCardForTypeId: _weaponGrid가 null입니다! TypeID: {typeId}");
#endif
                return;
            }
            
            GameObject cardObj = new GameObject($"WeaponCard_{typeId}");
            MoveToUIRoot(cardObj);
            cardObj.transform.SetParent(_weaponGrid.transform, false);
            cardObj.SetActive(true);
            
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            const float CARD_WIDTH = 150f;
            const float CARD_HEIGHT = 140f;
            
            cardRect.anchorMin = new Vector2(0f, 1f);
            cardRect.anchorMax = new Vector2(0f, 1f);
            cardRect.pivot = new Vector2(0f, 1f);
            cardRect.sizeDelta = new Vector2(CARD_WIDTH, CARD_HEIGHT);
            cardRect.anchoredPosition = Vector2.zero;
            
            // 카드 내용 생성 (TypeID와 메타데이터 사용)
            CreateWeaponCardContentForTypeId(cardObj, typeId, itemStats);
            
            // 배경 Image 생성
            GameObject backgroundObj = new GameObject("Background");
            backgroundObj.transform.SetParent(cardObj.transform, false);
            backgroundObj.transform.SetAsFirstSibling();
            
            RectTransform bgRect = backgroundObj.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            bgRect.anchoredPosition = Vector2.zero;
            
            Image cardImage = backgroundObj.AddComponent<Image>();
            cardImage.color = TAB_NORMAL_COLOR;
            cardImage.raycastTarget = true; // 레이캐스트 활성화
            
            // 보더 라인 추가 (무기 카드 구분)
            Color borderColor = new Color(0.4f, 0.5f, 0.6f, 1f);
            CreateBorderLine(cardObj, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), 1f, borderColor);
            CreateBorderLine(cardObj, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), 1f, borderColor);
            CreateBorderLine(cardObj, "LeftBorder", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), 1f, borderColor);
            CreateBorderLine(cardObj, "RightBorder", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), 1f, borderColor);
            
            // 호버 이펙트를 위한 EventTrigger 추가 (카드 자체에 추가)
            UnityEngine.EventSystems.EventTrigger trigger = cardObj.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            
            // OnPointerEnter 이벤트
            var pointerEnter = new UnityEngine.EventSystems.EventTrigger.Entry();
            pointerEnter.eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter;
            pointerEnter.callback.AddListener((data) => OnWeaponCardHoverEnter(cardObj, cardImage, borderColor));
            trigger.triggers.Add(pointerEnter);
            
            // OnPointerExit 이벤트
            var pointerExit = new UnityEngine.EventSystems.EventTrigger.Entry();
            pointerExit.eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit;
            pointerExit.callback.AddListener((data) => OnWeaponCardHoverExit(cardObj, cardImage, borderColor));
            trigger.triggers.Add(pointerExit);
            
            _allWeaponCardObjects.Add(cardObj);
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateWeaponCardForTypeId: 무기 카드 생성 완료 - TypeID: {typeId}, 카드 수: {_allWeaponCardObjects.Count}");
#endif
        }
        
        /// <summary>
        /// TypeID와 ItemMilestoneStats 정보만으로 무기 카드 내용 생성
        /// </summary>
        private void CreateWeaponCardContentForTypeId(GameObject cardObj, int typeId, GunMaster.Systems.PlayerProficiency.ItemMilestoneStats itemStats)
        {
            float padding = 8f;
            float currentY = -padding;
            
            // 클릭 이벤트 추가 (TypeID와 ItemMilestoneStats 사용)
            Button cardButton = cardObj.AddComponent<Button>();
            cardButton.onClick.AddListener(() => {
                OnWeaponCardClicked(typeId, itemStats);
            });
            cardButton.transition = Selectable.Transition.ColorTint;
            var colors = cardButton.colors;
            colors.normalColor = TAB_NORMAL_COLOR;
            colors.highlightedColor = TAB_ACTIVE_COLOR;
            colors.pressedColor = new Color(0.3f, 0.5f, 0.7f, 0.95f);
            cardButton.colors = colors;
            
            // 무기 아이콘 (TypeID로 메타데이터에서 가져오기)
            CreateWeaponIconForTypeId(cardObj, typeId, padding, ref currentY);
            currentY -= 60f;
            
            // 무기 이름 (TypeID로 메타데이터에서 가져오기)
            CreateWeaponNameForTypeId(cardObj, typeId, padding, ref currentY);
            currentY -= 25f;
            
            // 달성 목표 수 표시 (ItemMilestoneStats 정보 사용)
            CreateWeaponGoalCountForTypeId(cardObj, typeId, itemStats, padding, ref currentY);
        }
        
        /// <summary>
        /// TypeID로 무기 아이콘 생성
        /// </summary>
        private void CreateWeaponIconForTypeId(GameObject parent, int typeId, float padding, ref float y)
        {
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(parent.transform, false);
            iconObj.SetActive(true);
            
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 1f);
            iconRect.anchorMax = new Vector2(0.5f, 1f);
            iconRect.pivot = new Vector2(0.5f, 1f);
            iconRect.sizeDelta = new Vector2(60f, 60f);
            iconRect.anchoredPosition = new Vector2(0f, y);
            
            Image iconImage = iconObj.AddComponent<Image>();
            
            // ItemAssetsCollection에서 아이콘 가져오기
            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(typeId);
                if (metaData.id > 0 && metaData.icon != null)
                {
                    iconImage.sprite = metaData.icon;
                    iconImage.color = Color.white;
                }
                else
                {
                    iconImage.color = new Color(1f, 0f, 0f, 1f);
                }
            }
            catch (Exception ex)
            {
                iconImage.color = new Color(1f, 0f, 0f, 1f);
                Debug.LogWarning($"[PlayerProficiency] CreateWeaponIconForTypeId: TypeID {typeId}의 아이콘 가져오기 실패: {ex.Message}");
            }
            
            iconObj.transform.SetAsLastSibling();
        }
        
        /// <summary>
        /// TypeID로 무기 이름 생성
        /// </summary>
        private void CreateWeaponNameForTypeId(GameObject parent, int typeId, float padding, ref float y)
        {
            GameObject nameObj = new GameObject("Name");
            nameObj.transform.SetParent(parent.transform, false);
            nameObj.SetActive(true);
            
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 1f);
            nameRect.sizeDelta = new Vector2(-padding * 2, 22f);
            nameRect.anchoredPosition = new Vector2(padding, y);
            
            TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
            string weaponName = GetWeaponNameForTypeId(typeId);
            nameText.text = weaponName;
            nameText.fontSize = 12;
            nameText.color = Color.white;
            nameText.alignment = TextAlignmentOptions.Left;
            nameText.enableWordWrapping = true;
            nameText.fontStyle = FontStyles.Bold;
            nameText.raycastTarget = false;
        }
        
        /// <summary>
        /// TypeID로 무기 이름 가져오기
        /// </summary>
        private string GetWeaponNameForTypeId(int typeId)
        {
            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(typeId);
                if (metaData.id > 0)
                {
                    return metaData.DisplayName ?? $"Item_{typeId}";
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] GetWeaponNameForTypeId 오류: {ex.Message}");
            }
            
            return $"Item_{typeId}";
        }
        
        /// <summary>
        /// TypeID와 ItemMilestoneStats 정보로 무기별 달성 목표 수 생성
        /// </summary>
        private void CreateWeaponGoalCountForTypeId(GameObject parent, int typeId, GunMaster.Systems.PlayerProficiency.ItemMilestoneStats itemStats, float padding, ref float y)
        {
            GameObject goalCountObj = new GameObject("GoalCount");
            goalCountObj.transform.SetParent(parent.transform, false);
            goalCountObj.SetActive(true);
            
            RectTransform goalCountRect = goalCountObj.AddComponent<RectTransform>();
            goalCountRect.anchorMin = new Vector2(0f, 1f);
            goalCountRect.anchorMax = new Vector2(1f, 1f);
            goalCountRect.pivot = new Vector2(0f, 1f);
            goalCountRect.sizeDelta = new Vector2(-padding * 2, 18f);
            goalCountRect.anchoredPosition = new Vector2(padding, y);
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return;
            
            var goalSystem = system.GetGoalSystem();
            string weaponType = itemStats.weaponType ?? "";
            string weaponId = typeId.ToString();
            var data = PlayerProficiencyDataManager.Instance.GetData();
            
            int achievedCount = 0;
            bool isMelee = weaponType == "Melee";
            
            // 총 목표 개수: 총기 20개, 근접무기 19개
            int totalCount = isMelee ? 19 : 20;
            
            // 달성한 목표 카운트
            // 1. 무기 타입별 목표
            var goals = goalSystem.GetGoalsForWeaponType(weaponType);
            foreach (var goal in goals)
            {
                string targetWeaponId = weaponId;
                string targetGoalType = goal.goalId;
                
                if (goal.goalId.StartsWith("total_"))
                {
                    string[] parts = goal.goalId.Split('_');
                    if (parts.Length >= 3)
                    {
                        targetWeaponId = weaponId; // TypeID 사용
                        targetGoalType = $"{parts[0]}_{parts[1]}";
                    }
                }
                
                if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, targetWeaponId, targetGoalType))
                {
                    achievedCount++;
                }
            }
            
            // 2. 레벨 목표 (100레벨, 101레벨)
            if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_100_level"))
            {
                achievedCount++;
            }
            if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_101_level"))
            {
                achievedCount++;
            }
            
            // 3. 스탯 강화 목표
            if (data?.achievedGoals?.statBoost != null && data.achievedGoals.statBoost.ContainsKey(weaponId))
            {
                var weaponStatBoosts = data.achievedGoals.statBoost[weaponId];
                if (weaponStatBoosts != null)
                {
                    foreach (var statKvp in weaponStatBoosts)
                    {
                        foreach (var boostKvp in statKvp.Value)
                        {
                            if (boostKvp.Value)
                            {
                                achievedCount++;
                            }
                        }
                    }
                }
            }
            
            TextMeshProUGUI goalCountText = goalCountObj.AddComponent<TextMeshProUGUI>();
            goalCountText.text = $"{achievedCount}/{totalCount}";
            goalCountText.fontSize = 10;
            goalCountText.color = achievedCount == totalCount ? Color.green : Color.white;
            goalCountText.alignment = TextAlignmentOptions.Left;
            goalCountText.raycastTarget = false;
        }
        
        /// <summary>
        /// 무기 카드 생성
        /// </summary>
        private void CreateWeaponCard(Item weapon)
        {
            if (_weaponGrid == null)
            {
#if DEBUG
                Debug.LogWarning($"[PlayerProficiency] CreateWeaponCard: _weaponGrid가 null입니다! 무기 TypeID: {weapon?.TypeID}");
#endif
                return;
            }
            
            if (weapon == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] CreateWeaponCard: weapon이 null입니다!");
#endif
                return;
            }
            
            GameObject cardObj = new GameObject($"WeaponCard_{weapon.TypeID}");
            MoveToUIRoot(cardObj); // 부모가 UI 씬에 있지만 명시적으로 이동
            cardObj.transform.SetParent(_weaponGrid.transform, false);
            
            // 카드가 활성화되어 있는지 확인
            cardObj.SetActive(true);
            
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            // 카드 크기를 고정적으로 설정
            // 아이콘(60x60) + 패딩(8*2) + 여유공간을 고려하여 고정 크기 설정
            const float CARD_WIDTH = 150f;  // 절반 크기로 줄임
            const float CARD_HEIGHT = 140f; // 고정 높이 (아이콘 60 + 이름 25 + 목표수 18 + 패딩 37)
            
            // GridLayoutGroup이 자동으로 위치와 크기를 조정하므로, anchor를 왼쪽 위로 설정
            cardRect.anchorMin = new Vector2(0f, 1f);
            cardRect.anchorMax = new Vector2(0f, 1f);
            cardRect.pivot = new Vector2(0f, 1f); // 왼쪽 상단 pivot
            cardRect.sizeDelta = new Vector2(CARD_WIDTH, CARD_HEIGHT); // GridLayoutGroup이 cellSize로 제어하지만 명시적으로 설정
            cardRect.anchoredPosition = Vector2.zero; // GridLayoutGroup이 자동으로 위치 조정
            
            // 카드 내용을 먼저 생성 (렌더링 순서를 위해)
            CreateWeaponCardContent(cardObj, weapon);
            
            // 배경 Image를 별도 GameObject로 생성하여 자식 요소들 뒤에 배치
            GameObject backgroundObj = new GameObject("Background");
            backgroundObj.transform.SetParent(cardObj.transform, false);
            backgroundObj.transform.SetAsFirstSibling(); // 가장 뒤에 렌더링되도록
            
            RectTransform bgRect = backgroundObj.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            bgRect.anchoredPosition = Vector2.zero;
            
            Image cardImage = backgroundObj.AddComponent<Image>();
            // 카드 배경색 - 메인 배경과 구분되는 색상
            cardImage.color = TAB_NORMAL_COLOR; // 탭 색상 사용
            cardImage.raycastTarget = true; // 레이캐스트 활성화
            
            // 보더 라인 추가 (무기 카드 구분) - 배경 위에 배치
            Color borderColor = new Color(0.4f, 0.5f, 0.6f, 1f);
            CreateBorderLine(cardObj, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), 1f, borderColor);
            CreateBorderLine(cardObj, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), 1f, borderColor);
            CreateBorderLine(cardObj, "LeftBorder", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), 1f, borderColor);
            CreateBorderLine(cardObj, "RightBorder", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), 1f, borderColor);
            
            // 호버 이펙트를 위한 EventTrigger 추가 (카드 자체에 추가)
            UnityEngine.EventSystems.EventTrigger trigger = cardObj.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            
            // OnPointerEnter 이벤트
            var pointerEnter = new UnityEngine.EventSystems.EventTrigger.Entry();
            pointerEnter.eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter;
            pointerEnter.callback.AddListener((data) => OnWeaponCardHoverEnter(cardObj, cardImage, borderColor));
            trigger.triggers.Add(pointerEnter);
            
            // OnPointerExit 이벤트
            var pointerExit = new UnityEngine.EventSystems.EventTrigger.Entry();
            pointerExit.eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit;
            pointerExit.callback.AddListener((data) => OnWeaponCardHoverExit(cardObj, cardImage, borderColor));
            trigger.triggers.Add(pointerExit);
            
            // 카드가 확실히 보이도록 레이어 순서 확인
            cardObj.transform.SetAsLastSibling(); // 가장 위에 표시되도록
            
            _allWeaponCardObjects.Add(cardObj);
            
            // Canvas 강제 업데이트 (레이아웃 계산을 위해)
            Canvas.ForceUpdateCanvases();
            
            // 카드 생성 직후 레이아웃 강제 업데이트
            LayoutRebuilder.ForceRebuildLayoutImmediate(cardRect);
            
            // Content의 width가 설정되었는지 확인하고 카드 크기 업데이트
            if (_weaponGrid != null && _weaponGrid.transform.parent != null)
            {
                var contentRect = _weaponGrid.transform.parent as RectTransform;
                if (contentRect != null)
                {
                    // Viewport의 width를 사용하여 Content의 width 설정
                    float viewportWidth = 0f;
                    if (_weaponScrollRect != null && _weaponScrollRect.viewport != null)
                    {
                        var viewportRect = _weaponScrollRect.viewport as RectTransform;
                        if (viewportRect != null)
                        {
                            viewportWidth = viewportRect.rect.width;
                        }
                    }
                    
                    // Content의 width가 0이면 Viewport의 width 사용
                    if (contentRect.rect.width <= 0.01f && viewportWidth > 0.01f)
                    {
                        // Content의 anchor가 (0,1) ~ (1,1)이므로 sizeDelta는 0으로 유지
                        // 대신 레이아웃 업데이트를 강제
                        Canvas.ForceUpdateCanvases();
                        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                    }
                    
                    LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                    
                    // Content의 width가 설정되었으면 카드 크기도 업데이트
                    if (contentRect.rect.width > 0.01f && cardRect.rect.width <= 0.01f)
                    {
                        // anchor가 (0,1) ~ (1,1)이므로 sizeDelta.x는 0으로 유지
                        // VerticalLayoutGroup이 자동으로 width를 설정하도록 함
                        Canvas.ForceUpdateCanvases();
                        LayoutRebuilder.ForceRebuildLayoutImmediate(cardRect);
                    }
                }
            }
            
            // 카드 크기와 위치 확인 (항상 로그 출력)
            Debug.Log($"[PlayerProficiency] CreateWeaponCard: 무기 카드 생성 완료 - TypeID: {weapon.TypeID}, 카드 수: {_allWeaponCardObjects.Count}");
            Debug.Log($"[PlayerProficiency] CreateWeaponCard: 카드 RectTransform - sizeDelta: {cardRect.sizeDelta}, rect: {cardRect.rect}, anchoredPosition: {cardRect.anchoredPosition}, active: {cardObj.activeSelf}, activeInHierarchy: {cardObj.activeInHierarchy}");
            Debug.Log($"[PlayerProficiency] CreateWeaponCard: 카드 부모 - {cardObj.transform.parent?.name}, 부모 active: {cardObj.transform.parent?.gameObject.activeSelf}");
            if (_weaponGrid != null)
            {
                var gridRect = _weaponGrid.transform as RectTransform;
                if (gridRect != null)
                {
                    Debug.Log($"[PlayerProficiency] CreateWeaponCard: Grid RectTransform - sizeDelta: {gridRect.sizeDelta}, rect: {gridRect.rect}, anchoredPosition: {gridRect.anchoredPosition}, active: {_weaponGrid.gameObject.activeSelf}");
                    Debug.Log($"[PlayerProficiency] CreateWeaponCard: Grid 부모 - {_weaponGrid.transform.parent?.name}, 부모 active: {_weaponGrid.transform.parent?.gameObject.activeSelf}");
                }
            }
            else
            {
                Debug.LogError("[PlayerProficiency] CreateWeaponCard: _weaponGrid가 null입니다!");
            }
        }
        
        /// <summary>
        /// 무기 카드 내용 생성 (간소화 버전: 아이콘, 이름, 달성 목표 수만 표시)
        /// </summary>
        private void CreateWeaponCardContent(GameObject cardObj, Item weapon)
        {
            float padding = 8f;
            // 카드의 pivot이 (0.5, 1)이고 anchor가 (0, 1) ~ (1, 1)이므로
            // 카드 내부 좌표계는 중앙 상단이 (0, 0) 기준
            // 카드 높이 140, 패딩 8이므로 시작 위치는 -8 (중앙 상단에서 아래로 8픽셀)
            float currentY = -padding;
            
            // 클릭 이벤트 추가
            Button cardButton = cardObj.AddComponent<Button>();
            cardButton.onClick.AddListener(() => OnWeaponCardClicked(weapon));
            cardButton.transition = Selectable.Transition.ColorTint;
            var colors = cardButton.colors;
            colors.normalColor = TAB_NORMAL_COLOR;
            colors.highlightedColor = TAB_ACTIVE_COLOR;
            colors.pressedColor = new Color(0.3f, 0.5f, 0.7f, 0.95f);
            cardButton.colors = colors;
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 시작 - TypeID: {weapon?.TypeID}, padding: {padding}, currentY: {currentY}");
            var cardRect = cardObj.GetComponent<RectTransform>();
            if (cardRect != null)
            {
                Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 카드 정보 - rect: {cardRect.rect}, sizeDelta: {cardRect.sizeDelta}, pivot: {cardRect.pivot}, anchorMin: {cardRect.anchorMin}, anchorMax: {cardRect.anchorMax}");
            }
#endif
            
            // 무기 아이콘 (더 크게)
            Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 아이콘 생성 전 - TypeID: {weapon?.TypeID}, currentY: {currentY}");
            CreateWeaponIcon(cardObj, weapon, padding, ref currentY);
            currentY -= 60f;
            Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 아이콘 생성 후 - TypeID: {weapon?.TypeID}, currentY: {currentY}");
            
            // 무기 이름
            Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 이름 생성 전 - TypeID: {weapon?.TypeID}, currentY: {currentY}");
            CreateWeaponName(cardObj, weapon, padding, ref currentY);
            currentY -= 25f;
            Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 이름 생성 후 - TypeID: {weapon?.TypeID}, currentY: {currentY}");
            
            // 달성 목표 수 표시
            Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 목표 수 생성 전 - TypeID: {weapon?.TypeID}, currentY: {currentY}");
            CreateWeaponGoalCount(cardObj, weapon, padding, ref currentY);
            Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 목표 수 생성 후 - TypeID: {weapon?.TypeID}, currentY: {currentY}");
            
            Debug.Log($"[PlayerProficiency] CreateWeaponCardContent: 완료 - TypeID: {weapon?.TypeID}, 최종 currentY: {currentY}");
        }
        
        /// <summary>
        /// 무기별 달성 목표 수 생성
        /// </summary>
        private void CreateWeaponGoalCount(GameObject parent, Item weapon, float padding, ref float y)
        {
            GameObject goalCountObj = new GameObject("GoalCount");
            goalCountObj.transform.SetParent(parent.transform, false);
            goalCountObj.SetActive(true);
            
            RectTransform goalCountRect = goalCountObj.AddComponent<RectTransform>();
            goalCountRect.anchorMin = new Vector2(0f, 1f);
            goalCountRect.anchorMax = new Vector2(1f, 1f);
            goalCountRect.pivot = new Vector2(0f, 1f);
            goalCountRect.sizeDelta = new Vector2(-padding * 2, 18f);
            // 카드의 anchor가 (0, 1) ~ (1, 1)이므로, 텍스트의 anchoredPosition은 카드의 왼쪽 상단 기준
            goalCountRect.anchoredPosition = new Vector2(padding, y);
            
            // 목표 수 텍스트 배경 제거 (디버깅용 색상 제거)
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return;
            
            var goalSystem = system.GetGoalSystem();
            string weaponType = GunHelper.GetWeaponType(weapon) ?? "";
            // 마일스톤 통계와 동일하게 TypeID 사용
            string weaponId = weapon != null ? weapon.TypeID.ToString() : "";
            var data = PlayerProficiencyDataManager.Instance.GetData();
            
            // 이 무기와 관련된 목표 개수 계산
            int achievedCount = 0;
            bool isMelee = GunHelper.IsMeleeWeapon(weapon);
            
            // 총 목표 개수: 총기 20개, 근접무기 19개
            int totalCount = isMelee ? 19 : 20;
            
            // 달성한 목표 카운트
            // 1. 무기 타입별 목표 가져오기 (킬, 헤드샷, 데미지 등)
            var goals = goalSystem.GetGoalsForWeaponType(weaponType);
            foreach (var goal in goals)
            {
                string targetWeaponId = weaponId;
                string targetGoalType = goal.goalId;
                
                if (goal.goalId.StartsWith("total_"))
                {
                    string[] parts = goal.goalId.Split('_');
                    if (parts.Length >= 3)
                    {
                        foreach (var itemStats in data.milestoneStats.itemStats.Values)
                        {
                            if (itemStats.weaponType == parts[2])
                            {
                                targetWeaponId = itemStats.uniqueId;
                                break;
                            }
                        }
                        targetGoalType = $"{parts[0]}_{parts[1]}";
                    }
                }
                
                if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, targetWeaponId, targetGoalType))
                {
                    achievedCount++;
                }
            }
            
            // 2. 레벨 목표 (100레벨, 101레벨)
            if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_100_level"))
            {
                achievedCount++;
            }
            if (GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.IsOtherGoalAchieved(data, weaponId, "weapon_101_level"))
            {
                achievedCount++;
            }
            
            // 3. 스탯 강화 목표
            if (data?.achievedGoals?.statBoost != null && data.achievedGoals.statBoost.ContainsKey(weaponId))
            {
                var weaponStatBoosts = data.achievedGoals.statBoost[weaponId];
                if (weaponStatBoosts != null)
                {
                    foreach (var statKvp in weaponStatBoosts)
                    {
                        foreach (var boostKvp in statKvp.Value)
                        {
                            if (boostKvp.Value)
                            {
                                achievedCount++;
                            }
                        }
                    }
                }
            }
            
            // 5. 마일스톤 목표 (기획에 따라 추가될 수 있음)
            // TODO: 마일스톤 목표가 있다면 여기에 추가
            
            TextMeshProUGUI goalCountText = goalCountObj.AddComponent<TextMeshProUGUI>();
            string goalCountTextStr = $"{achievedCount} / {totalCount}"; // "목표 달성:" 제거
            goalCountText.text = goalCountTextStr;
            goalCountText.fontSize = 10;
            goalCountText.color = Color.white; // 밝은 흰색으로 명확하게 표시
            goalCountText.alignment = TextAlignmentOptions.Left; // 왼쪽 정렬
            goalCountText.raycastTarget = false;
            
            Debug.Log($"[PlayerProficiency] CreateWeaponGoalCount: 텍스트 생성 완료 - TypeID: {weapon?.TypeID}, text: '{goalCountTextStr}', rect: {goalCountRect.rect}, anchoredPosition: {goalCountRect.anchoredPosition}, sizeDelta: {goalCountRect.sizeDelta}, pivot: {goalCountRect.pivot}, active: {goalCountObj.activeSelf}, activeInHierarchy: {goalCountObj.activeInHierarchy}, color: {goalCountText.color}");
            
            // 부모 카드 정보 확인
            if (parent != null)
            {
                var parentRect = parent.GetComponent<RectTransform>();
                if (parentRect != null)
                {
                    Debug.Log($"[PlayerProficiency] CreateWeaponGoalCount: 부모 카드 정보 - rect: {parentRect.rect}, sizeDelta: {parentRect.sizeDelta}, anchoredPosition: {parentRect.anchoredPosition}, pivot: {parentRect.pivot}, active: {parent.activeSelf}");
                }
            }
        }
        
        /// <summary>
        /// 무기별 자유 포인트 정보 생성
        /// </summary>
        private void CreateWeaponFreePoints(GameObject parent, Item weapon, float padding, ref float y)
        {
            GameObject freePointsObj = new GameObject("FreePoints");
            freePointsObj.transform.SetParent(parent.transform, false);
            
            RectTransform freePointsRect = freePointsObj.AddComponent<RectTransform>();
            freePointsRect.anchorMin = new Vector2(0f, 1f);
            freePointsRect.anchorMax = new Vector2(1f, 1f);
            freePointsRect.sizeDelta = new Vector2(-padding * 2, 10f);
            freePointsRect.anchoredPosition = new Vector2(0f, y);
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return;
            
            var goalSystem = system.GetGoalSystem();
            string weaponType = GunHelper.GetWeaponType(weapon) ?? "";
            // 마일스톤 통계와 동일하게 TypeID 사용
            string weaponId = weapon != null ? weapon.TypeID.ToString() : "";
            
            // 이 무기로 획득한 자유 포인트 계산
            int weaponFreePoints = 0;
            var data = PlayerProficiencyDataManager.Instance.GetData();
            
            // 1. statBoost에서 달성한 목표 계산
            if (data?.achievedGoals?.statBoost != null && data.achievedGoals.statBoost.ContainsKey(weaponId))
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
            if (data?.achievedGoals?.otherGoals != null && data.achievedGoals.otherGoals.ContainsKey(weaponId))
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
            
            TextMeshProUGUI freePointsText = freePointsObj.AddComponent<TextMeshProUGUI>();
            freePointsText.text = $"자유 포인트: {weaponFreePoints}";
            freePointsText.fontSize = 8;
            freePointsText.color = new Color(0.8f, 0.8f, 0.4f, 1f);
            freePointsText.alignment = TextAlignmentOptions.Center;
        }
        
        /// <summary>
        /// 무기 아이콘 생성
        /// </summary>
        private void CreateWeaponIcon(GameObject parent, Item weapon, float padding, ref float y)
        {
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(parent.transform, false);
            iconObj.SetActive(true);
            
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            // 카드의 anchor가 (0, 1) ~ (1, 1)이고 pivot이 (0.5, 1)이므로
            // 카드 내부 좌표계는 왼쪽 상단이 (0, 0)이 아니라 중앙 상단이 기준점
            // 하지만 카드가 stretch되므로, 카드 내부에서 중앙에 위치하려면 anchor를 (0.5, 1)로 설정
            iconRect.anchorMin = new Vector2(0.5f, 1f);
            iconRect.anchorMax = new Vector2(0.5f, 1f);
            iconRect.pivot = new Vector2(0.5f, 1f); // 아이콘의 pivot은 중앙 상단
            iconRect.sizeDelta = new Vector2(60f, 60f); // 더 크게
            // 카드의 중앙 상단 기준으로 y 위치 설정 (카드의 pivot이 (0.5, 1)이므로 x는 0)
            iconRect.anchoredPosition = new Vector2(0f, y);
            
            Image iconImage = iconObj.AddComponent<Image>();
            iconImage.raycastTarget = false; // 레이캐스트 비활성화 (클릭 이벤트가 카드로 전달되도록)
            
            Sprite? weaponIcon = GetWeaponIcon(weapon);
            if (weaponIcon != null)
            {
                iconImage.sprite = weaponIcon;
                iconImage.preserveAspect = true;
                iconImage.color = new Color(1f, 1f, 1f, 1f); // 완전히 불투명한 흰색
                Debug.Log($"[PlayerProficiency] CreateWeaponIcon: 아이콘 생성 완료 - TypeID: {weapon?.TypeID}, sprite: {weaponIcon.name}, rect: {iconRect.rect}, anchoredPosition: {iconRect.anchoredPosition}, sizeDelta: {iconRect.sizeDelta}, active: {iconObj.activeSelf}, activeInHierarchy: {iconObj.activeInHierarchy}");
            }
            else
            {
                // 아이콘이 없을 때 빨간색으로 표시 (디버깅용)
                iconImage.color = new Color(1f, 0f, 0f, 1f); // 완전한 빨간색
                Debug.LogWarning($"[PlayerProficiency] CreateWeaponIcon: 아이콘을 찾을 수 없음 - TypeID: {weapon?.TypeID}, rect: {iconRect.rect}, anchoredPosition: {iconRect.anchoredPosition}, sizeDelta: {iconRect.sizeDelta}, active: {iconObj.activeSelf}");
            }
            
            // 아이콘이 확실히 보이도록 렌더링 순서 조정
            iconObj.transform.SetAsLastSibling(); // 가장 위에 표시되도록
            
            // 부모 카드 정보 확인
            if (parent != null)
            {
                var parentRect = parent.GetComponent<RectTransform>();
                if (parentRect != null)
                {
                    Debug.Log($"[PlayerProficiency] CreateWeaponIcon: 부모 카드 정보 - rect: {parentRect.rect}, sizeDelta: {parentRect.sizeDelta}, anchoredPosition: {parentRect.anchoredPosition}, pivot: {parentRect.pivot}, active: {parent.activeSelf}");
                }
            }
        }
        
        /// <summary>
        /// 무기 이름 생성
        /// </summary>
        private void CreateWeaponName(GameObject parent, Item weapon, float padding, ref float y)
        {
            GameObject nameObj = new GameObject("Name");
            nameObj.transform.SetParent(parent.transform, false);
            nameObj.SetActive(true);
            
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            // 카드의 anchor가 (0, 1) ~ (1, 1)이므로, 텍스트도 카드 기준으로 설정
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 1f);
            nameRect.sizeDelta = new Vector2(-padding * 2, 22f);
            // 카드의 anchor가 (0, 1) ~ (1, 1)이므로, 텍스트의 anchoredPosition은 카드의 왼쪽 상단 기준
            nameRect.anchoredPosition = new Vector2(padding, y);
            
            // 이름 텍스트 배경 제거 (디버깅용 색상 제거)
            
            TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
            string weaponName = GetWeaponName(weapon);
            nameText.text = weaponName;
            nameText.fontSize = 12;
            nameText.color = Color.white; // 밝은 흰색으로 명확하게 표시
            nameText.alignment = TextAlignmentOptions.Left; // 왼쪽 정렬
            nameText.enableWordWrapping = true;
            nameText.fontStyle = FontStyles.Bold;
            nameText.raycastTarget = false;
            
            Debug.Log($"[PlayerProficiency] CreateWeaponName: 텍스트 생성 완료 - TypeID: {weapon?.TypeID}, text: '{weaponName}', rect: {nameRect.rect}, anchoredPosition: {nameRect.anchoredPosition}, sizeDelta: {nameRect.sizeDelta}, pivot: {nameRect.pivot}, active: {nameObj.activeSelf}, activeInHierarchy: {nameObj.activeInHierarchy}, color: {nameText.color}");
            
            // 부모 카드 정보 확인
            if (parent != null)
            {
                var parentRect = parent.GetComponent<RectTransform>();
                if (parentRect != null)
                {
                    Debug.Log($"[PlayerProficiency] CreateWeaponName: 부모 카드 정보 - rect: {parentRect.rect}, sizeDelta: {parentRect.sizeDelta}, anchoredPosition: {parentRect.anchoredPosition}, pivot: {parentRect.pivot}, active: {parent.activeSelf}");
                }
            }
        }
        
        /// <summary>
        /// 무기 타입 생성
        /// </summary>
        private void CreateWeaponType(GameObject parent, Item weapon, float padding, ref float y)
        {
            GameObject typeObj = new GameObject("Type");
            typeObj.transform.SetParent(parent.transform, false);
            
            RectTransform typeRect = typeObj.AddComponent<RectTransform>();
            typeRect.anchorMin = new Vector2(0f, 1f);
            typeRect.anchorMax = new Vector2(1f, 1f);
            typeRect.sizeDelta = new Vector2(-padding * 2, 10f);
            typeRect.anchoredPosition = new Vector2(0f, y);
            
            TextMeshProUGUI typeText = typeObj.AddComponent<TextMeshProUGUI>();
            typeText.text = GunHelper.GetWeaponType(weapon) ?? "Unknown";
            typeText.fontSize = 8;
            typeText.color = new Color(0.7f, 0.7f, 0.7f, 1f);
            typeText.alignment = TextAlignmentOptions.Center;
        }
        
        /// <summary>
        /// 무기 레벨 생성
        /// </summary>
        private void CreateWeaponLevel(GameObject parent, Item weapon, float padding, ref float y)
        {
            GameObject levelObj = new GameObject("Level");
            levelObj.transform.SetParent(parent.transform, false);
            
            RectTransform levelRect = levelObj.AddComponent<RectTransform>();
            levelRect.anchorMin = new Vector2(0f, 1f);
            levelRect.anchorMax = new Vector2(1f, 1f);
            levelRect.sizeDelta = new Vector2(-padding * 2, 10f);
            levelRect.anchoredPosition = new Vector2(0f, y);
            
            int currentLevel = PlayerProficiencyUIHelper.GetWeaponLevel(weapon);
            int maxLevel = PlayerProficiencyUIHelper.GetWeaponMaxLevel(weapon);
            
            TextMeshProUGUI levelText = levelObj.AddComponent<TextMeshProUGUI>();
            string levelStr = $"Lv.{currentLevel}";
            if (maxLevel > currentLevel)
            {
                levelStr += $" (최고: {maxLevel})";
            }
            levelText.text = levelStr;
            levelText.fontSize = 9;
            levelText.color = TEXT_COLOR;
            levelText.alignment = TextAlignmentOptions.Center;
        }
        
        /// <summary>
        /// 무기 통계 생성
        /// </summary>
        private void CreateWeaponStats(GameObject parent, Item weapon, float padding, ref float y)
        {
            GameObject statsObj = new GameObject("Stats");
            statsObj.transform.SetParent(parent.transform, false);
            
            RectTransform statsRect = statsObj.AddComponent<RectTransform>();
            statsRect.anchorMin = new Vector2(0f, 1f);
            statsRect.anchorMax = new Vector2(1f, 1f);
            statsRect.sizeDelta = new Vector2(-padding * 2, 18f);
            statsRect.anchoredPosition = new Vector2(0f, y);
            
            string weaponType = GunHelper.GetWeaponType(weapon) ?? "";
            var system = PlayerProficiencySystem.Instance;
            if (system != null)
            {
                var tracker = system.GetMilestoneTracker();
                // 마일스톤 통계는 TypeID만 사용
                string weaponId = weapon != null ? weapon.TypeID.ToString() : "";
                
                var data = PlayerProficiencyDataManager.Instance.GetData();
                if (data.milestoneStats.itemStats != null && data.milestoneStats.itemStats.ContainsKey(weaponId))
                {
                    var itemStats = data.milestoneStats.itemStats[weaponId];
                    
                    TextMeshProUGUI statsText = statsObj.AddComponent<TextMeshProUGUI>();
                    string statsStr = string.Format(L.UI.DetailKills, itemStats.kills.ToString("N0"));
                    if (GunHelper.IsMeleeWeapon(weapon))
                    {
                        statsStr += $" | {string.Format(L.UI.DetailMeleeAttacks, itemStats.meleeAttacks.ToString("N0"))}";
                    }
                    else
                    {
                        statsStr += $" | {string.Format(L.UI.DetailHeadshots, itemStats.headshots.ToString("N0"))}";
                    }
                    statsText.text = statsStr;
                    statsText.fontSize = 8;
                    statsText.color = new Color(0.8f, 0.8f, 0.8f, 1f);
                    statsText.alignment = TextAlignmentOptions.Center;
                }
            }
        }
        
    }
}
