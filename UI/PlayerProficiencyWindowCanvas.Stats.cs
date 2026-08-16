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
    /// 목표 진행도/최대 데미지 표시 및 무기 조회 헬퍼
    /// (PlayerProficiencyWindowCanvas 의 partial 분할 파일 - 동작 변경 없음)
    /// </summary>
    public partial class PlayerProficiencyWindowCanvas
    {
        /// <summary>
        /// 목표 진행도 새로고침
        /// </summary>
        private void RefreshGoalProgress()
        {
            if (_goalProgressPanel == null || _selectedTab == "All")
                return;
            
            // 기존 내용 제거
            foreach (Transform child in _goalProgressPanel.transform)
            {
                if (child != null)
                {
                    Destroy(child.gameObject);
                }
            }
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return;
            
            var goalSystem = system.GetGoalSystem();
            var goals = goalSystem.GetGoalsForWeaponType(_selectedTab);
            
            if (goals.Count == 0)
                return;
            
            // 헤더
            GameObject headerObj = new GameObject("Header");
            headerObj.transform.SetParent(_goalProgressPanel.transform, false);
            
            RectTransform headerRect = headerObj.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.sizeDelta = new Vector2(-20f, 25f);
            headerRect.anchoredPosition = new Vector2(0f, -10f);
            
            TextMeshProUGUI headerText = headerObj.AddComponent<TextMeshProUGUI>();
            headerText.text = $"{_selectedTab} 목표 진행도";
            headerText.fontSize = 14;
            headerText.color = TEXT_COLOR;
            headerText.fontStyle = FontStyles.Bold;
            headerText.alignment = TextAlignmentOptions.Left;
            
            // 목표 목록
            float currentY = -40f;
            int count = 0;
            foreach (var goal in goals.Take(5)) // 최대 5개만 표시
            {
                if (count >= 5)
                    break;
                
                CreateGoalProgressItem(_goalProgressPanel, goal, goalSystem, ref currentY);
                currentY -= 30f;
                count++;
            }
        }
        
        /// <summary>
        /// 목표 진행도 아이템 생성
        /// </summary>
        private void CreateGoalProgressItem(GameObject parent, GoalDefinition goal, PlayerProficiencyGoalSystem goalSystem, ref float y)
        {
            GameObject itemObj = new GameObject($"Goal_{goal.goalId}");
            itemObj.transform.SetParent(parent.transform, false);
            
            RectTransform itemRect = itemObj.AddComponent<RectTransform>();
            itemRect.anchorMin = new Vector2(0f, 1f);
            itemRect.anchorMax = new Vector2(1f, 1f);
            itemRect.sizeDelta = new Vector2(-20f, 25f);
            itemRect.anchoredPosition = new Vector2(0f, y);
            
            VerticalLayoutGroup layout = itemObj.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 3f;
            layout.padding = new RectOffset(10, 10, 0, 0);
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            
            // 목표 이름
            GameObject nameObj = new GameObject("Name");
            nameObj.transform.SetParent(itemObj.transform, false);
            
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            nameRect.sizeDelta = new Vector2(0f, 12f);
            
            TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
            string goalName = GetGoalName(goal);
            nameText.text = goalName;
            nameText.fontSize = 10;
            nameText.color = TEXT_COLOR;
            nameText.alignment = TextAlignmentOptions.Left;
            
            // 진행도 바
            GameObject progressBarObj = new GameObject("ProgressBar");
            progressBarObj.transform.SetParent(itemObj.transform, false);
            
            RectTransform progressBarRect = progressBarObj.AddComponent<RectTransform>();
            progressBarRect.sizeDelta = new Vector2(0f, 8f);
            
            Image progressBarBg = progressBarObj.AddComponent<Image>();
            progressBarBg.color = new Color(0.1f, 0.1f, 0.1f, 1f);
            
            // 진행도 Fill
            GameObject progressFillObj = new GameObject("Fill");
            progressFillObj.transform.SetParent(progressBarObj.transform, false);
            
            RectTransform progressFillRect = progressFillObj.AddComponent<RectTransform>();
            progressFillRect.anchorMin = new Vector2(0f, 0f);
            progressFillRect.anchorMax = new Vector2(0f, 1f);
            progressFillRect.pivot = new Vector2(0f, 0.5f);
            progressFillRect.sizeDelta = Vector2.zero;
            progressFillRect.anchoredPosition = Vector2.zero;
            
            float progress = goalSystem.GetGoalProgress(goal);
            int currentValue = GetGoalCurrentValue(goal);
            
            progressFillRect.anchorMax = new Vector2(progress, 1f);
            
            Image progressFill = progressFillObj.AddComponent<Image>();
            progressFill.color = progress >= 1f ? new Color(0f, 1f, 0f, 1f) : new Color(0.2f, 0.6f, 1f, 1f);
            
            // 진행도 텍스트
            GameObject progressTextObj = new GameObject("ProgressText");
            progressTextObj.transform.SetParent(itemObj.transform, false);
            
            RectTransform progressTextRect = progressTextObj.AddComponent<RectTransform>();
            progressTextRect.sizeDelta = new Vector2(0f, 10f);
            
            TextMeshProUGUI progressText = progressTextObj.AddComponent<TextMeshProUGUI>();
            progressText.text = $"{currentValue:N0} / {goal.targetValue:N0} ({progress * 100f:F1}%)";
            progressText.fontSize = 9;
            progressText.color = new Color(0.8f, 0.8f, 0.8f, 1f);
            progressText.alignment = TextAlignmentOptions.Right;
        }
        
        /// <summary>
        /// 목표 이름 가져오기
        /// </summary>
        private string GetGoalName(GoalDefinition goal)
        {
            if (goal == null)
                return "Unknown";
            
            if (!string.IsNullOrEmpty(goal.name))
            {
                return goal.name;
            }
            
            switch (goal.goalType)
            {
                case GoalType.TotalKills:
                    return L.UI.GoalTotalKills;
                case GoalType.TotalHeadshots:
                    return L.UI.GoalTotalHeadshots;
                case GoalType.TotalMeleeAttacks:
                    return L.UI.GoalTotalMeleeAttacks;
                case GoalType.TotalDamage:
                    return L.UI.GoalTotalDamage;
                default:
                    return L.UI.GoalDefault;
            }
        }
        
        /// <summary>
        /// 목표 현재 값 가져오기 (weaponType별 합계)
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
        /// 목표 현재 값 가져오기 (weaponId별)
        /// </summary>
        private int GetGoalCurrentValueForWeaponId(GoalDefinition goal, string weaponId, PlayerProficiencyData data)
        {
            if (goal == null || string.IsNullOrEmpty(weaponId) || data?.milestoneStats?.itemStats == null)
                return 0;
            
            if (!data.milestoneStats.itemStats.ContainsKey(weaponId))
                return 0;
            
            var itemStats = data.milestoneStats.itemStats[weaponId];
            
            switch (goal.goalType)
            {
                case GoalType.TotalKills:
                    return itemStats.kills;
                case GoalType.TotalHeadshots:
                    return itemStats.headshots;
                case GoalType.TotalMeleeAttacks:
                    return itemStats.meleeAttacks;
                case GoalType.TotalRocketAttacks:
                    return itemStats.rocketAttacks;
                case GoalType.TotalDamage:
                    return itemStats.damage;
                default:
                    return 0;
            }
        }
        
        /// <summary>
        /// 최고 데미지 새로고침
        /// </summary>
        private void RefreshMaxDamage()
        {
            if (_maxDamagePanel == null)
                return;
            
            // 기존 내용 제거
            foreach (Transform child in _maxDamagePanel.transform)
            {
                if (child != null)
                {
                    Destroy(child.gameObject);
                }
            }
            
            var system = PlayerProficiencySystem.Instance;
            if (system == null)
                return;
            
            var maxDamageTracker = system.GetMaxDamageTracker();
            var records = maxDamageTracker.GetAllMaxDamageRecords();
            
            if (records.Count == 0)
                return;
            
            // 헤더
            GameObject headerObj = new GameObject("Header");
            headerObj.transform.SetParent(_maxDamagePanel.transform, false);
            
            RectTransform headerRect = headerObj.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.sizeDelta = new Vector2(-20f, 25f);
            headerRect.anchoredPosition = new Vector2(0f, -10f);
            
            TextMeshProUGUI headerText = headerObj.AddComponent<TextMeshProUGUI>();
            headerText.text = L.UI.SidebarMaxDamageRecord;
            headerText.fontSize = 14;
            headerText.color = TEXT_COLOR;
            headerText.fontStyle = FontStyles.Bold;
            headerText.alignment = TextAlignmentOptions.Left;
            
            // 기록 목록
            float currentY = -40f;
            int count = 0;
            foreach (var record in records.Values.Take(5)) // 최대 5개만 표시
            {
                if (count >= 5)
                    break;
                
                CreateMaxDamageItem(_maxDamagePanel, record, ref currentY);
                currentY -= 20f;
                count++;
            }
        }
        
        /// <summary>
        /// 최고 데미지 아이템 생성
        /// </summary>
        private void CreateMaxDamageItem(GameObject parent, MaxDamageRecord record, ref float y)
        {
            GameObject itemObj = new GameObject($"Record_{record.weaponType}");
            itemObj.transform.SetParent(parent.transform, false);
            
            RectTransform itemRect = itemObj.AddComponent<RectTransform>();
            itemRect.anchorMin = new Vector2(0f, 1f);
            itemRect.anchorMax = new Vector2(1f, 1f);
            itemRect.sizeDelta = new Vector2(-20f, 18f);
            itemRect.anchoredPosition = new Vector2(0f, y);
            
            TextMeshProUGUI itemText = itemObj.AddComponent<TextMeshProUGUI>();
            string recordText = $"{record.weaponType}: {record.maxDamage:F1}";
            if (!string.IsNullOrEmpty(record.weaponName))
            {
                recordText += $" ({record.weaponName})";
            }
            if (!string.IsNullOrEmpty(record.targetName))
            {
                recordText += $" - {record.targetName}";
            }
            itemText.text = recordText;
            itemText.fontSize = 10;
            itemText.color = TEXT_COLOR;
            itemText.alignment = TextAlignmentOptions.Left;
        }
        
        /// <summary>
        /// 플레이어의 모든 무기 가져오기 (milestoneStats.itemStats 기준)
        /// ItemAssetsCollection.GetMetaData를 사용하여 메타데이터로만 확인
        /// </summary>
        private List<Item> GetAllPlayerWeapons()
        {
            var weapons = new List<Item>();
            var processedTypeIds = new HashSet<int>();
            
            try
            {
                // milestoneStats.itemStats를 기준으로 사용
                var dataManager = PlayerProficiencyDataManager.Instance;
                var data = dataManager.GetData();
                
                if (data?.milestoneStats?.itemStats == null)
                {
#if DEBUG
                    Debug.Log("[PlayerProficiency] GetAllPlayerWeapons: milestoneStats.itemStats가 null입니다.");
#endif
                    return weapons;
                }
                
                // milestoneStats.itemStats에서 등록된 모든 무기 TypeID 가져오기
                foreach (var kvp in data.milestoneStats.itemStats)
                {
                    var itemStats = kvp.Value;
                    if (itemStats == null || itemStats.itemId <= 0)
                        continue;
                    
                    int typeId = itemStats.itemId;
                    if (processedTypeIds.Contains(typeId))
                        continue;
                    
                    // ItemAssetsCollection.GetMetaData로 메타데이터 확인
                    // 메타데이터를 찾지 못해도 TypeID는 처리된 것으로 표시 (로컬라이제이션 문제일 수 있음)
                    bool metaDataValid = false;
                    try
                    {
                        var metaData = ItemAssetsCollection.GetMetaData(typeId);
                        if (metaData.id > 0)
                        {
                            metaDataValid = true;
#if DEBUG
                            Debug.Log($"[PlayerProficiency] GetAllPlayerWeapons: TypeID {typeId} 메타데이터 확인됨 - {metaData.DisplayName ?? metaData.Name ?? "Unknown"}");
#endif
                        }
                        else
                        {
#if DEBUG
                            Debug.LogWarning($"[PlayerProficiency] GetAllPlayerWeapons: TypeID {typeId}의 메타데이터가 유효하지 않습니다. (로컬라이제이션 문제일 수 있음)");
#endif
                        }
                    }
                    catch (Exception metaEx)
                    {
#if DEBUG
                        Debug.LogWarning($"[PlayerProficiency] GetAllPlayerWeapons: TypeID {typeId}의 메타데이터 가져오기 실패: {metaEx.Message} (로컬라이제이션 문제일 수 있음)");
#endif
                    }
                    
                    // 메타데이터를 찾지 못해도 TypeID는 처리된 것으로 표시
                    // (나중에 milestoneStats.itemStats에서 카드를 생성할 때 중복 체크용)
                    processedTypeIds.Add(typeId);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] GetAllPlayerWeapons 오류: {ex}");
            }
            
#if DEBUG
            if (processedTypeIds.Count > 0)
            {
                Debug.Log($"[PlayerProficiency] GetAllPlayerWeapons: milestoneStats에서 {processedTypeIds.Count}개의 유효한 무기 TypeID를 찾았습니다.");
            }
#endif
            if (processedTypeIds.Count == 0)
            {
                Debug.LogWarning("[PlayerProficiency] GetAllPlayerWeapons: 처리된 TypeID가 없습니다. milestoneStats.itemStats를 확인하세요.");
            }
            
            return weapons;
        }
        
        
        /// <summary>
        /// 무기 아이콘 가져오기 (ItemAssetsCollection.GetMetaData 사용)
        /// </summary>
        private Sprite? GetWeaponIcon(Item weapon)
        {
            if (weapon == null)
                return null;
            
            try
            {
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
        /// 무기 이름 가져오기
        /// </summary>
        private string GetWeaponName(Item weapon)
        {
            if (weapon == null)
                return "Unknown";
            
            try
            {
                var metaData = ItemAssetsCollection.GetMetaData(weapon.TypeID);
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
        /// 무기 고유 ID 가져오기
        /// ItemUniqueIdHelper를 사용하여 마일스톤과 동일한 키를 생성
        /// </summary>
        private string GetWeaponUniqueId(Item weapon)
        {
            if (weapon == null)
                return "";
            
            // ItemUniqueIdHelper를 사용하여 런타임 uniqueId 생성
            // 이렇게 하면 마일스톤 통계와 weaponMaxLevels가 같은 키를 사용하게 됨
            try
            {
                string uniqueId = GunMaster.Helpers.ItemUniqueIdHelper.GetUniqueId(weapon);
                if (!string.IsNullOrEmpty(uniqueId))
                {
                    return uniqueId;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerProficiency] ItemUniqueIdHelper.GetUniqueId 실패: {ex.Message}");
            }
            
            // ItemUniqueIdHelper 실패 시 ItemVariablesHelper 사용
            string? variablesUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(weapon);
            if (!string.IsNullOrEmpty(variablesUniqueId))
            {
                return variablesUniqueId;
            }
            
            return weapon.TypeID.ToString();
        }
        
        /// <summary>
        /// TypeID로 Item 객체 찾기 (인벤토리 및 슬롯에서 검색)
        /// </summary>
        private Item? FindItemByTypeId(int typeId)
        {
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return null;
                
                // 인벤토리에서 검색
                if (player.CharacterItem.Inventory != null)
                {
                    var inventoryContent = player.CharacterItem.Inventory.Content;
                    if (inventoryContent != null)
                    {
                        foreach (var item in inventoryContent)
                        {
                            if (item != null && item.TypeID == typeId)
                            {
                                return item;
                            }
                        }
                    }
                }
                
                // 슬롯에서 검색
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && slot.Content.TypeID == typeId)
                        {
                            return slot.Content;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.LogWarning($"[PlayerProficiency] FindItemByTypeId 오류: {ex.Message}");
#endif
            }
            
            return null;
        }
    }
}
