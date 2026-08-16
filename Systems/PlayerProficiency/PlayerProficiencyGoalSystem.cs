using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using GunMaster.Helpers;
using GunMaster.Systems;
using GunMaster.UI;
using Ducky.Sdk.Localizations;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 목표 달성 감지 시스템
    /// </summary>
    public class PlayerProficiencyGoalSystem
    {
        private PlayerProficiencyDataManager _dataManager;
        private List<GoalDefinition> _goalDefinitions = new List<GoalDefinition>();
        private bool _isInitialized = false;

        public PlayerProficiencyGoalSystem(PlayerProficiencyDataManager dataManager)
        {
            _dataManager = dataManager;
        }

        /// <summary>
        /// 초기화 및 목표 정의 로드
        /// </summary>
        public void Initialize()
        {
            if (_isInitialized)
                return;

            LoadGoalDefinitions();
            _isInitialized = true;
        }

        /// <summary>
        /// 목표 정의 로드 (임시로 하드코딩, 나중에 JSON으로 변경)
        /// </summary>
        private void LoadGoalDefinitions()
        {
            // 기본 목표 로드
            _goalDefinitions = PlayerProficiencyGoalLoader.LoadDefaultGoals();
        }

        /// <summary>
        /// 레벨 기반 목표 확인 (100, 101레벨)
        /// </summary>
        public void CheckLevelGoals(Item weapon, int newLevel, int oldLevel)
        {
            if (weapon == null)
            {
#if DEBUG
                Debug.LogWarning("[PlayerProficiency] CheckLevelGoals: weapon이 null입니다.");
#endif
                return;
            }

            var data = _dataManager.GetData();
            string weaponId = GetWeaponIdentifier(weapon);

#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckLevelGoals 호출: weaponId={weaponId}, TypeID={weapon.TypeID}, oldLevel={oldLevel}, newLevel={newLevel}");
#endif

            // 100레벨 목표 달성 확인
            if (newLevel >= 100 && oldLevel < 100)
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] CheckLevelGoals: 100레벨 달성 확인 - weaponId={weaponId}");
#endif
                CheckWeaponLevelGoal(weapon, weaponId, 100, GoalType.WeaponLevel100, false);
            }

            // 101레벨 목표 달성 확인
            if (newLevel >= 101 && oldLevel < 101)
            {
#if DEBUG
                Debug.Log($"[PlayerProficiency] CheckLevelGoals: 101레벨 달성 확인 - weaponId={weaponId}");
#endif
                CheckWeaponLevelGoal(weapon, weaponId, 101, GoalType.WeaponLevel101, false);
            }

            // 최고 레벨 업데이트 (milestoneStats에 저장)
            bool maxLevelUpdated = false;
            if (!data.milestoneStats.itemStats.ContainsKey(weaponId))
            {
                // 통계가 없으면 새로 생성
                var newItemStats = new ItemMilestoneStats
                {
                    uniqueId = weaponId,
                    itemId = weapon.TypeID,
                    weaponType = GunHelper.GetWeaponType(weapon) ?? "",
                    maxLevel = newLevel,
                    maxStatBoosts = new Dictionary<int, float>()
                };
                data.milestoneStats.itemStats[weaponId] = newItemStats;
                maxLevelUpdated = true;
#if DEBUG
                Debug.Log($"[PlayerProficiency] maxLevel 생성 (GoalSystem): weaponId={weaponId}, TypeID={weapon.TypeID}, newLevel={newLevel}");
#endif
            }
            else
            {
                // 기존 통계가 있으면 maxLevel 업데이트
                var itemStats = data.milestoneStats.itemStats[weaponId];
                int oldMaxLevel = itemStats.maxLevel;
                if (itemStats.maxLevel < newLevel)
                {
                    itemStats.maxLevel = newLevel;
                    maxLevelUpdated = true;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] maxLevel 업데이트 (GoalSystem): weaponId={weaponId}, TypeID={weapon.TypeID}, oldLevel={oldMaxLevel}, newLevel={newLevel}");
#endif
                }
            }
            
            // maxLevel이 업데이트되었으면 저장 (OnWeaponLevelUp에서도 저장하지만, 여기서도 저장하여 확실히 함)
            if (maxLevelUpdated)
            {
                _dataManager.MarkDataModified();
                _dataManager.SaveData();
#if DEBUG
                Debug.Log($"[PlayerProficiency] CheckLevelGoals: maxLevel 업데이트 후 저장 완료 - weaponId={weaponId}, newLevel={newLevel}");
#endif
            }
        }

        /// <summary>
        /// 레벨 목표 확인
        /// </summary>
        private void CheckWeaponLevelGoal(Item weapon, string weaponId, int targetLevel, GoalType goalType, bool isRepeatable)
        {
            var data = _dataManager.GetData();
            string goalId = $"weapon_{targetLevel}_level_{weaponId}";

#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckWeaponLevelGoal 호출: weaponId={weaponId}, targetLevel={targetLevel}, goalType={goalType}, weapon={(weapon != null ? weapon.TypeID.ToString() : "null")}");
#endif

            // goalId에서 weaponId와 goalType 추출
            var (parsedWeaponId, parsedGoalType) = ParseGoalId(goalId);
            
            // 반복 불가능한 목표는 이미 달성했는지 확인
            if (!isRepeatable)
            {
                if (IsOtherGoalAchieved(data, parsedWeaponId, parsedGoalType))
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckWeaponLevelGoal: 이미 달성한 목표 - weaponId={parsedWeaponId}, goalType={parsedGoalType}");
#endif
                    return; // 이미 달성함
                }
            }

#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckWeaponLevelGoal: 목표 달성 처리 시작 - goalId={goalId}");
#endif

            // 목표 달성 처리
            OnGoalAchieved(goalId, weapon, new GoalDefinition
            {
                goalId = goalId,
                goalType = goalType,
                targetValue = targetLevel,
                rewardFreePoints = 1,
                isRepeatable = isRepeatable
            });
        }

        /// <summary>
        /// 스탯 강화 목표 확인 (40%, 50%)
        /// </summary>
        public void CheckStatBoostGoal(Item weapon, int statHash, float currentBoostPercent)
        {
            if (weapon == null)
                return;

            var data = _dataManager.GetData();
            string weaponId = GetWeaponIdentifier(weapon);
            bool isMelee = GunHelper.IsMeleeWeapon(weapon);
            bool maxStatBoostUpdated = false; // maxStatBoosts 업데이트 여부 추적
            
#if DEBUG
            string statName = StatLocalizationHelper.GetLocalizedStatName(statHash, weapon) ?? $"Stat_{statHash}";
            bool isIntegerStatDebug = StatBoostSystem.IntegerStats.Contains(statHash);
            Debug.Log($"[PlayerProficiency] CheckStatBoostGoal 호출: 무기={weaponId}, 스탯={statName} (해시:{statHash}), 정수스탯={isIntegerStatDebug}, 파라미터값={currentBoostPercent}");
#endif
            
            // milestoneStats.itemStats에 통계가 없으면 생성
            if (!data.milestoneStats.itemStats.ContainsKey(weaponId))
            {
                var newItemStats = new ItemMilestoneStats
                {
                    uniqueId = weaponId,
                    itemId = weapon.TypeID,
                    weaponType = GunHelper.GetWeaponType(weapon) ?? "",
                    maxLevel = 0,
                    maxStatBoosts = new Dictionary<int, float>()
                };
                data.milestoneStats.itemStats[weaponId] = newItemStats;
            }
            
            var itemStats = data.milestoneStats.itemStats[weaponId];
            
            // 실제 강화 수치 가져오기 및 강화 비율 계산 (WeaponProficiencyDataManager에서)
            // 마일스톤 기록은 TypeID만 사용하므로, 스탯 강화 값도 TypeID로 먼저 시도
            float actualBoostPercent = 0f;
            float maxBoostValue = 0f; // maxStatBoosts 업데이트용 최대값
            
            // 먼저 파라미터로 받은 currentBoostPercent를 사용 (가장 최신 값)
            if (currentBoostPercent > 0f)
            {
                maxBoostValue = currentBoostPercent;
                actualBoostPercent = currentBoostPercent;
            }
            
            var weaponDataManager = WeaponProficiencyDataManager.Instance;
            if (weaponDataManager != null)
            {
                // 마일스톤 기록과 동일하게 TypeID를 우선 사용
                // TypeID로 찾지 못하면 유니크 ID로 시도
                var fullData = weaponDataManager.GetWeaponProficiencyFullData(weaponId);
                
                // TypeID로 찾지 못한 경우 유니크 ID로 시도
                if (fullData == null)
                {
                    string weaponUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(weapon);
                    if (!string.IsNullOrEmpty(weaponUniqueId))
                    {
                        fullData = weaponDataManager.GetWeaponProficiencyFullData(weaponUniqueId);
                    }
                }
                
                if (fullData != null && fullData.statBoosts != null && fullData.statBoosts.ContainsKey(statHash))
                {
                    float currentBoost = fullData.statBoosts[statHash];
                    
                    // 파라미터로 받은 값과 fullData의 값 중 더 큰 값을 사용
                    if (currentBoost > maxBoostValue)
                    {
                        maxBoostValue = currentBoost;
                    }
                    
                    // actualBoostPercent가 0이면 fullData의 값을 사용
                    if (actualBoostPercent <= 0f)
                    {
                        actualBoostPercent = currentBoost;
                    }
                }
            }
            
            // maxStatBoosts에 최대 강화 수치 저장 (파라미터로 받은 값 또는 fullData의 값 중 더 큰 값 사용)
            if (maxBoostValue > 0f)
            {
                if (!itemStats.maxStatBoosts.ContainsKey(statHash) || 
                    itemStats.maxStatBoosts[statHash] < maxBoostValue)
                {
                    itemStats.maxStatBoosts[statHash] = maxBoostValue;
                    maxStatBoostUpdated = true;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] maxStatBoosts 업데이트: weaponId={weaponId}, statHash={statHash}, maxBoostValue={maxBoostValue}, currentBoostPercent={currentBoostPercent}");
#endif
                }
            }
            
            // fullData가 있는 경우 원본 값 가져오기 (일반 스탯의 경우 필요)
            // fullData는 이미 위에서 가져왔으므로 재사용
            var fullDataForOriginal = weaponDataManager?.GetWeaponProficiencyFullData(weaponId);
            if (fullDataForOriginal == null)
            {
                string weaponUniqueId = GunMaster.Helpers.ItemVariablesHelper.GetUniqueId(weapon);
                if (!string.IsNullOrEmpty(weaponUniqueId))
                {
                    fullDataForOriginal = weaponDataManager?.GetWeaponProficiencyFullData(weaponUniqueId);
                }
            }
            
            if (fullDataForOriginal != null)
            {
                // 원본 값 가져오기 (일반 스탯의 경우 필요)
                float originalValue = 0f;
                if (fullDataForOriginal.originalStats != null && fullDataForOriginal.originalStats.ContainsKey(statHash))
                {
                    originalValue = fullDataForOriginal.originalStats[statHash];
                }
                else
                {
                    var stat = weapon.GetStat(statHash);
                    if (stat != null)
                    {
                        originalValue = stat.BaseValue;
                    }
                }
                
                // 정수 스탯인지 확인 (Capacity 등)
                bool isIntegerStatLocal = StatBoostSystem.IntegerStats.Contains(statHash);
                
                // 고정 증가량 스탯인지 확인 (이동속도 계수, 조준 이동 계수)
                bool isFixedIncrementStat = StatBoostSystem.FixedIncrementStats.Contains(statHash);
                
                // 감소 스탯인지 확인 (조준시간, 재장전시간 등)
                bool isDecreaseStat = StatBoostSystem.DecreaseStats.Contains(statHash);
                
                // 실제 강화 비율 계산 (퍼센트)
                // fullDataForOriginal에서 현재 강화 수치 가져오기
                float currentBoostFromData = 0f;
                if (fullDataForOriginal.statBoosts != null && fullDataForOriginal.statBoosts.ContainsKey(statHash))
                {
                    currentBoostFromData = fullDataForOriginal.statBoosts[statHash];
                }
                
                if (isIntegerStatLocal)
                {
                    // 정수 스탯(Capacity 등): statBoosts에는 절대값이 저장되어 있음
                    // 정수 스탯은 비율이 아니라 절대값 기준으로 판단
                    // 50% 목표 대신 +50 목표로 변경
                    // actualBoostPercent에 절대값을 저장하여 나중에 비교 시 사용
                    if (actualBoostPercent <= 0f)
                    {
                        actualBoostPercent = currentBoostFromData; // 절대값 그대로 저장
                    }
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 정수 스탯: statHash={statHash}, 절대강화량={currentBoostFromData}, 원본값={originalValue}");
#endif
                }
                else if (isFixedIncrementStat && originalValue > 0f)
                {
                    // 고정 증가량 스탯 (이동속도 계수, 조준 이동 계수): statBoosts에는 절대값 증가량이 저장되어 있음
                    // 하지만 목표 달성 체크는 비율(%)로 해야 하므로 원본값과 현재값을 비교하여 비율 계산
                    var currentStat = weapon.GetStat(statHash);
                    float currentValue = currentStat?.BaseValue ?? originalValue;
                    
                    // 증가 비율 계산: (현재 - 원본) / 원본 * 100
                    // 예: 원본 0.5, 현재 0.75이면 (0.75 - 0.5) / 0.5 * 100 = 50%
                    float increasePercent = ((currentValue - originalValue) / originalValue) * 100f;
                    actualBoostPercent = increasePercent;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 고정 증가량 스탯: statHash={statHash}, 원본값={originalValue}, 현재값={currentValue}, 증가비율={increasePercent}%, statBoosts절대값={currentBoostFromData}");
#endif
                }
                else if (isDecreaseStat && originalValue > 0f)
                {
                    // 감소 스탯: 원본 값과 현재 값을 비교하여 실제 감소 비율 계산
                    // statBoosts에는 감소 퍼센트가 양수로 저장되어 있음 (예: 50% = 50.0)
                    // 하지만 실제로는 원본 값 대비 감소 비율을 확인해야 함
                    var currentStat = weapon.GetStat(statHash);
                    float currentValue = currentStat?.BaseValue ?? originalValue;
                    
                    // 감소 비율 계산: (원본 - 현재) / 원본 * 100
                    // 예: 원본 0.30, 현재 0.15이면 (0.30 - 0.15) / 0.30 * 100 = 50%
                    float decreasePercent = ((originalValue - currentValue) / originalValue) * 100f;
                    actualBoostPercent = decreasePercent;
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 감소 스탯: statHash={statHash}, 원본값={originalValue}, 현재값={currentValue}, 감소비율={decreasePercent}%, statBoosts값={currentBoostFromData}%");
#endif
                }
                else if (originalValue > 0f)
                {
                    // 일반 증가 스탯: statBoosts에는 비율(%)이 저장되어 있음
                    // 이미 퍼센트 값이므로 그대로 사용
                    if (actualBoostPercent <= 0f)
                    {
                        actualBoostPercent = currentBoostFromData;
                    }
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 일반 증가 스탯: statHash={statHash}, 강화비율={currentBoostFromData}%, 원본값={originalValue}");
#endif
                }
            }
            
            // 정수 스탯인지 확인
            bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
            
            // 고정 증가량 스탯인지 확인 (이동속도 계수, 조준 이동 계수 - 총기에만 있는 스탯)
            bool isFixedIncrementStatForGoal = StatBoostSystem.FixedIncrementStats.Contains(statHash);
            
            // 파라미터로 받은 값과 실제 계산한 값 중 더 정확한 값 사용
            // (실제 계산한 값이 있으면 우선 사용, 없으면 파라미터 값 사용)
            float finalBoostValue = actualBoostPercent > 0f ? actualBoostPercent : currentBoostPercent;

#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 최종값: actualBoostPercent={actualBoostPercent}, currentBoostPercent={currentBoostPercent}, finalBoostValue={finalBoostValue}, isIntegerStat={isIntegerStat}, isFixedIncrementStat={isFixedIncrementStatForGoal}");
#endif

            // 고정 증가량 스탯(이동계수, 조준이동)은 총기에만 있는 스탯이므로 50% 마일스톤만 확인
            if (isFixedIncrementStatForGoal)
            {
                // 고정 증가량 스탯: 50%만 확인 (총기 전용 스탯)
#if DEBUG
                Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 고정 증가량 스탯 (총기 전용): finalBoostValue={finalBoostValue}%, 50% 체크={finalBoostValue >= 50.0f}");
#endif
                if (finalBoostValue >= 50.0f)
                {
                    bool alreadyAchieved = IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 고정 증가량 스탯 50% 목표: finalBoostValue={finalBoostValue}% >= 50%, 이미달성={alreadyAchieved}");
#endif
                    if (!alreadyAchieved)
                    {
                        OnStatBoostGoalAchieved(data, weapon, weaponId, statHash, "50", new GoalDefinition
                        {
                            goalId = $"stat_boost_{statHash}_50_{weaponId}",
                            goalType = GoalType.StatBoost50,
                            targetStatHash = statHash,
                            targetStatBoost = 0.5f,
                            rewardFreePoints = 1,
                            isRepeatable = false
                        });
                    }
                }
                return; // 고정 증가량 스탯은 여기서 종료
            }
            
            if (isIntegerStat)
            {
                // 정수 스탯: 절대값 기준으로 판단 (+50 목표)
                // 근접무기: +40, +50 확인
                if (isMelee)
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 정수 스탯 (근접무기): finalBoostValue={finalBoostValue}, +40 체크={finalBoostValue >= 40f}, +50 체크={finalBoostValue >= 50f}");
#endif
                    if (finalBoostValue >= 40f)
                    {
                        bool alreadyAchieved = IsStatBoostGoalAchieved(data, weaponId, statHash, "40");
#if DEBUG
                        Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 정수 스탯 +40 목표: finalBoostValue={finalBoostValue} >= 40, 이미달성={alreadyAchieved}");
#endif
                        if (!alreadyAchieved)
                        {
                            OnStatBoostGoalAchieved(data, weapon, weaponId, statHash, "40", new GoalDefinition
                            {
                                goalId = $"stat_boost_{statHash}_40_{weaponId}",
                                goalType = GoalType.StatBoost40,
                                targetStatHash = statHash,
                                targetStatBoost = 0.4f,
                                rewardFreePoints = 1,
                                isRepeatable = false
                            });
                        }
                    }

                    if (finalBoostValue >= 50f)
                    {
                        bool alreadyAchieved = IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
#if DEBUG
                        Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 정수 스탯 +50 목표: finalBoostValue={finalBoostValue} >= 50, 이미달성={alreadyAchieved}");
#endif
                        if (!alreadyAchieved)
                        {
                            OnStatBoostGoalAchieved(data, weapon, weaponId, statHash, "50", new GoalDefinition
                            {
                                goalId = $"stat_boost_{statHash}_50_{weaponId}",
                                goalType = GoalType.StatBoost50,
                                targetStatHash = statHash,
                                targetStatBoost = 0.5f,
                                rewardFreePoints = 1,
                                isRepeatable = false
                            });
                        }
                    }
                }
                else
                {
                    // 총기: +50만 확인
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 정수 스탯 (총기): finalBoostValue={finalBoostValue}, +50 체크={finalBoostValue >= 50f}");
#endif
                    if (finalBoostValue >= 50f)
                    {
                        bool alreadyAchieved = IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
#if DEBUG
                        Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 정수 스탯 +50 목표: finalBoostValue={finalBoostValue} >= 50, 이미달성={alreadyAchieved}");
#endif
                        if (!alreadyAchieved)
                        {
                            OnStatBoostGoalAchieved(data, weapon, weaponId, statHash, "50", new GoalDefinition
                            {
                                goalId = $"stat_boost_{statHash}_50_{weaponId}",
                                goalType = GoalType.StatBoost50,
                                targetStatHash = statHash,
                                targetStatBoost = 0.5f,
                                rewardFreePoints = 1,
                                isRepeatable = false
                            });
                        }
                    }
                }
            }
            else
            {
                // 일반 스탯: 비율(%) 기준으로 판단 (40%, 50%)
                // 근접무기: 40%, 50% 확인 (퍼센트 값으로 비교: 40.0, 50.0)
                if (isMelee)
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 일반 스탯 (근접무기): finalBoostValue={finalBoostValue}%, 40% 체크={finalBoostValue >= 40.0f}, 50% 체크={finalBoostValue >= 50.0f}");
#endif
                    if (finalBoostValue >= 40.0f)
                    {
                        bool alreadyAchieved = IsStatBoostGoalAchieved(data, weaponId, statHash, "40");
#if DEBUG
                        Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 일반 스탯 40% 목표: finalBoostValue={finalBoostValue}% >= 40%, 이미달성={alreadyAchieved}");
#endif
                        if (!alreadyAchieved)
                        {
                            OnStatBoostGoalAchieved(data, weapon, weaponId, statHash, "40", new GoalDefinition
                            {
                                goalId = $"stat_boost_{statHash}_40_{weaponId}",
                                goalType = GoalType.StatBoost40,
                                targetStatHash = statHash,
                                targetStatBoost = 0.4f,
                                rewardFreePoints = 1,
                                isRepeatable = false
                            });
                        }
                    }

                    if (finalBoostValue >= 50.0f)
                    {
                        bool alreadyAchieved = IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
#if DEBUG
                        Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 일반 스탯 50% 목표: finalBoostValue={finalBoostValue}% >= 50%, 이미달성={alreadyAchieved}");
#endif
                        if (!alreadyAchieved)
                        {
                            OnStatBoostGoalAchieved(data, weapon, weaponId, statHash, "50", new GoalDefinition
                            {
                                goalId = $"stat_boost_{statHash}_50_{weaponId}",
                                goalType = GoalType.StatBoost50,
                                targetStatHash = statHash,
                                targetStatBoost = 0.5f,
                                rewardFreePoints = 1,
                                isRepeatable = false
                            });
                        }
                    }
                }
                else
                {
                    // 총기: 50%만 확인 (퍼센트 값으로 비교: 50.0)
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 일반 스탯 (총기): finalBoostValue={finalBoostValue}%, 50% 체크={finalBoostValue >= 50.0f}");
#endif
                    if (finalBoostValue >= 50.0f)
                    {
                        bool alreadyAchieved = IsStatBoostGoalAchieved(data, weaponId, statHash, "50");
#if DEBUG
                        Debug.Log($"[PlayerProficiency] CheckStatBoostGoal - 일반 스탯 50% 목표: finalBoostValue={finalBoostValue}% >= 50%, 이미달성={alreadyAchieved}");
#endif
                        if (!alreadyAchieved)
                        {
                            OnStatBoostGoalAchieved(data, weapon, weaponId, statHash, "50", new GoalDefinition
                            {
                                goalId = $"stat_boost_{statHash}_50_{weaponId}",
                                goalType = GoalType.StatBoost50,
                                targetStatHash = statHash,
                                targetStatBoost = 0.5f,
                                rewardFreePoints = 1,
                                isRepeatable = false
                            });
                        }
                    }
                }
            }
            
            // maxStatBoosts가 업데이트되었으면 저장
            if (maxStatBoostUpdated)
            {
                _dataManager.MarkDataModified();
                _dataManager.SaveData();
#if DEBUG
                Debug.Log($"[PlayerProficiency] CheckStatBoostGoal: maxStatBoosts 업데이트 후 저장 완료 - weaponId={weaponId}, statHash={statHash}");
#endif
            }
        }

        /// <summary>
        /// 마일스톤 목표 확인 (킬, 헤드샷, 데미지, 근접 공격)
        /// weaponType에 해당하는 모든 weaponId에 대해 마일스톤 목표를 확인하고 저장
        /// </summary>
        public void CheckMilestoneGoals(string weaponType, Item weapon = null)
        {
            if (string.IsNullOrEmpty(weaponType))
                return;

            var data = _dataManager.GetData();
            
#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckMilestoneGoals 호출: weaponType={weaponType}, weapon={(weapon != null ? weapon.TypeID.ToString() : "null")}, itemStats 개수={data.milestoneStats.itemStats.Count}");
#endif
            
            // weaponType에 해당하는 모든 weaponId 찾기
            var weaponIds = new List<string>();
            if (weapon != null)
            {
                // 실제 사용된 무기의 weaponId 추가
                string weaponId = weapon.TypeID.ToString();
                if (!weaponIds.Contains(weaponId))
                {
                    weaponIds.Add(weaponId);
                }
            }
            
            // weaponType에 해당하는 모든 무기의 weaponId 추가
            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType && !string.IsNullOrEmpty(itemStats.uniqueId))
                {
                    if (!weaponIds.Contains(itemStats.uniqueId))
                    {
                        weaponIds.Add(itemStats.uniqueId);
                    }
                }
            }
            
            // weaponId를 찾지 못한 경우 weaponType을 그대로 사용 (마이그레이션 호환성)
            if (weaponIds.Count == 0)
            {
                weaponIds.Add(weaponType);
            }

            // 마일스톤 통계는 weaponType별로 집계되므로 한 번만 확인
            bool milestoneAchieved = false;
            GoalDefinition? achievedGoal = null;
            string? achievedGoalType = null;

            // 모든 마일스톤 목표 확인
            foreach (var goal in _goalDefinitions)
            {
                if (goal.targetGunType != weaponType)
                    continue;

                // goalId에서 goalType 추출
                var (parsedWeaponId, parsedGoalType) = ParseGoalId(goal.goalId);
                
                // 마일스톤 통계는 weaponType별로 집계되므로 한 번만 확인
                bool achieved = false;

                switch (goal.goalType)
                {
                    case GoalType.TotalKills:
                        achieved = CheckTotalKillsGoal(goal, weaponType);
                        break;
                    case GoalType.TotalHeadshots:
                        achieved = CheckTotalHeadshotsGoal(goal, weaponType);
                        break;
                    case GoalType.TotalMeleeAttacks:
                        achieved = CheckTotalMeleeAttacksGoal(goal, weaponType);
                        break;
                    case GoalType.TotalRocketAttacks:
                        achieved = CheckTotalRocketAttacksGoal(goal, weaponType);
                        break;
                    case GoalType.TotalDamage:
                        achieved = CheckTotalDamageGoal(goal, weaponType);
                        break;
                }

                if (achieved)
                {
                    milestoneAchieved = true;
                    achievedGoal = goal;
                    var (_, goalType) = ParseGoalId(goal.goalId);
                    achievedGoalType = goalType;
                    break; // 첫 번째 달성한 목표만 처리 (같은 weaponType의 목표는 하나만 달성 가능)
                }
            }

            // 마일스톤 목표가 달성되었으면 모든 weaponId에 대해 저장
            if (milestoneAchieved && achievedGoal != null && !string.IsNullOrEmpty(achievedGoalType))
            {
                foreach (string weaponId in weaponIds)
                {
                    // 이미 달성한 목표는 스킵
                    if (IsOtherGoalAchieved(data, weaponId, achievedGoalType))
                        continue;
                    
#if DEBUG
                    Debug.Log($"[PlayerProficiency] CheckMilestoneGoals: 목표 달성! goalId={achievedGoal.goalId}, goalType={achievedGoal.goalType}, weaponType={weaponType}, weaponId={weaponId}");
#endif
                    
                    // goalId를 수정하여 weaponId를 포함하도록 함
                    string modifiedGoalId = achievedGoal.goalId;
                    
                    // goalId가 "total_kills_pst" 형식이면 "total_kills_{weaponId}" 형식으로 변경
                    // "total_rocket_attacks" 형식이면 "total_rocket_attacks_{weaponId}" 형식으로 변경
                    // "total_damage_rocket_150k" 형식은 그대로 유지 (목표값 포함하여 구분)
                    if (achievedGoal.goalId.StartsWith("total_"))
                    {
                        string[] parts = achievedGoal.goalId.Split('_');
                        if (parts.Length >= 3)
                        {
                            // "total_rocket_attacks" 형식 처리
                            if (parts.Length >= 3 && parts[1] == "rocket" && parts[2] == "attacks")
                            {
                                modifiedGoalId = $"{parts[0]}_{parts[1]}_{parts[2]}_{weaponId}"; // "total_rocket_attacks_{weaponId}"
                            }
                            // "total_damage_rocket_150k" 또는 "total_damage_rocket_300k" 형식은 그대로 유지
                            // (목표값 포함하여 두 목표를 구분하므로)
                            else if (parts.Length >= 4 && parts[1] == "damage" && parts[2] == "rocket")
                            {
                                // goalId를 그대로 사용 (목표값 포함)
                                modifiedGoalId = achievedGoal.goalId; // "total_damage_rocket_150k" 또는 "total_damage_rocket_300k"
                            }
                            // 일반 형식: "total_kills_pst" -> "total_kills_{weaponId}"
                            else
                            {
                                modifiedGoalId = $"{parts[0]}_{parts[1]}_{weaponId}";
                            }
                        }
                    }
                    
                    OnGoalAchieved(modifiedGoalId, null, achievedGoal);
                }
            }
        }

        /// <summary>
        /// 총 킬 수 목표 확인
        /// </summary>
        private bool CheckTotalKillsGoal(GoalDefinition goal, string weaponType)
        {
            var data = _dataManager.GetData();
            int totalKills = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    totalKills += itemStats.kills;
                }
            }

#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckTotalKillsGoal: weaponType={weaponType}, totalKills={totalKills}, targetValue={goal.targetValue}, achieved={totalKills >= goal.targetValue}");
#endif

            return totalKills >= goal.targetValue;
        }

        /// <summary>
        /// 총 헤드샷 수 목표 확인
        /// </summary>
        private bool CheckTotalHeadshotsGoal(GoalDefinition goal, string weaponType)
        {
            var data = _dataManager.GetData();
            int totalHeadshots = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    totalHeadshots += itemStats.headshots;
                }
            }

#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckTotalHeadshotsGoal: weaponType={weaponType}, totalHeadshots={totalHeadshots}, targetValue={goal.targetValue}, achieved={totalHeadshots >= goal.targetValue}");
#endif

            return totalHeadshots >= goal.targetValue;
        }

        /// <summary>
        /// 총 근접 공격 횟수 목표 확인
        /// </summary>
        private bool CheckTotalMeleeAttacksGoal(GoalDefinition goal, string weaponType)
        {
            var data = _dataManager.GetData();
            int totalAttacks = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    totalAttacks += itemStats.meleeAttacks;
                }
            }

            return totalAttacks >= goal.targetValue;
        }

        /// <summary>
        /// 총 로켓 공격 횟수 목표 확인
        /// </summary>
        private bool CheckTotalRocketAttacksGoal(GoalDefinition goal, string weaponType)
        {
            var data = _dataManager.GetData();
            int totalAttacks = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    totalAttacks += itemStats.rocketAttacks;
                }
            }

#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckTotalRocketAttacksGoal: weaponType={weaponType}, totalAttacks={totalAttacks}, targetValue={goal.targetValue}, achieved={totalAttacks >= goal.targetValue}");
#endif

            return totalAttacks >= goal.targetValue;
        }

        /// <summary>
        /// 총 데미지 목표 확인
        /// </summary>
        private bool CheckTotalDamageGoal(GoalDefinition goal, string weaponType)
        {
            var data = _dataManager.GetData();
            int totalDamage = 0;

            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    totalDamage += itemStats.damage;
                }
            }

#if DEBUG
            Debug.Log($"[PlayerProficiency] CheckTotalDamageGoal: weaponType={weaponType}, totalDamage={totalDamage}, targetValue={goal.targetValue}, achieved={totalDamage >= goal.targetValue}");
#endif

            return totalDamage >= goal.targetValue;
        }

        /// <summary>
        /// 스탯 강화 목표 달성 여부 확인 (구조화된 형식)
        /// PlayerProficiencyDataManager의 정적 메서드 사용
        /// </summary>
        private bool IsStatBoostGoalAchieved(PlayerProficiencyData data, string weaponId, int statHash, string percentage)
        {
            bool result = PlayerProficiencyDataManager.IsStatBoostGoalAchieved(data, weaponId, statHash, percentage);
#if DEBUG
            string statName = StatLocalizationHelper.GetLocalizedStatName(statHash, null) ?? $"Stat_{statHash}";
            bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
            Debug.Log($"[PlayerProficiency] IsStatBoostGoalAchieved: 무기={weaponId}, 스탯={statName} (해시:{statHash}), 목표={percentage}%, 정수스탯={isIntegerStat}, 달성여부={result}");
#endif
            return result;
        }

        /// <summary>
        /// 스탯 강화 목표 달성 처리 (구조화된 형식)
        /// achievedGoals.statBoost에 저장
        /// </summary>
        private void OnStatBoostGoalAchieved(PlayerProficiencyData data, Item weapon, string weaponId, int statHash, string percentage, GoalDefinition goal)
        {
            // 구조화된 필드에 저장
            if (data.achievedGoals == null)
            {
                data.achievedGoals = new AchievedGoalsData();
            }
            
            if (data.achievedGoals.statBoost == null)
            {
                data.achievedGoals.statBoost = new Dictionary<string, Dictionary<string, Dictionary<string, bool>>>();
            }
            
            if (!data.achievedGoals.statBoost.ContainsKey(weaponId))
            {
                data.achievedGoals.statBoost[weaponId] = new Dictionary<string, Dictionary<string, bool>>();
            }
            
            string statHashStr = statHash.ToString();
            if (!data.achievedGoals.statBoost[weaponId].ContainsKey(statHashStr))
            {
                data.achievedGoals.statBoost[weaponId][statHashStr] = new Dictionary<string, bool>();
            }
            
            // 이미 달성한 목표는 스킵
            if (data.achievedGoals.statBoost[weaponId][statHashStr].ContainsKey(percentage) && 
                data.achievedGoals.statBoost[weaponId][statHashStr][percentage])
            {
                return;
            }
            
            // 달성 기록 (구조화된 필드에 명시적으로 true 설정)
            data.achievedGoals.statBoost[weaponId][statHashStr][percentage] = true;
            
            // 데이터가 수정되었음을 표시
            _dataManager.MarkDataModified();
            
            // 저장
            _dataManager.SaveData();
            
            // UI 알림
            var freePointSystem = PlayerProficiencySystem.Instance?.GetFreePointSystem();
            int currentFreePoints = freePointSystem != null ? freePointSystem.GetFreePoints() : 0;
            int maxFreePoints = freePointSystem != null ? freePointSystem.GetMaxFreePoints() : 20;
#if DEBUG
            Debug.Log($"[PlayerProficiency] 목표 달성: {goal.goalId}, 보상 자유 포인트: {goal.rewardFreePoints} (현재: {currentFreePoints}/{maxFreePoints})");
#endif
            
            // UI가 열려있으면 즉시 새로고침하여 자유 포인트 업데이트
            try
            {
                var uiWindow = PlayerProficiencyWindowCanvas.Instance;
                if (uiWindow != null && uiWindow.IsOpen)
                {
                    uiWindow.RefreshUI();
#if DEBUG
                    Debug.Log($"[PlayerProficiency] UI 새로고침 완료 - 자유 포인트 업데이트: {currentFreePoints}/{maxFreePoints}");
#endif
                }
            }
            catch (Exception uiEx)
            {
#if DEBUG
                Debug.LogWarning($"[PlayerProficiency] UI 새로고침 오류 (무시됨): {uiEx.Message}");
#endif
            }
            
            // 화면 알림 표시
            try
            {
                // 스탯명 가져오기
                string statName = StatLocalizationHelper.GetLocalizedStatName(statHash, weapon) ?? $"Stat_{statHash}";
                
                // 정수 스탯인지 확인
                bool isIntegerStat = StatBoostSystem.IntegerStats.Contains(statHash);
                
                // 무기 타입명 가져오기 (DisplayName 우선 사용)
                string weaponTypeName = weaponId;
                if (weapon != null)
                {
                    // Item의 DisplayName 속성을 직접 사용 (로컬라이제이션된 이름)
                    try
                    {
                        var displayNameProp = weapon.GetType().GetProperty("DisplayName");
                        if (displayNameProp != null)
                        {
                            var displayName = displayNameProp.GetValue(weapon) as string;
                            if (!string.IsNullOrEmpty(displayName))
                            {
                                weaponTypeName = displayName;
                            }
                        }
                    }
                    catch
                    {
                        // DisplayName 속성 접근 실패 시 ItemMetaData 사용
                    }
                    
                    // DisplayName이 없으면 ItemMetaData의 DisplayName 사용
                    if (string.IsNullOrEmpty(weaponTypeName) || weaponTypeName == weaponId)
                    {
                        var itemMeta = new ItemMetaData(weapon);
                        if (!string.IsNullOrEmpty(itemMeta.DisplayName))
                        {
                            weaponTypeName = itemMeta.DisplayName;
                        }
                    }
                }
                else if (int.TryParse(weaponId, out int typeId))
                {
                    // TypeID만 있는 경우 ItemAssetsCollection을 사용하여 메타데이터 가져오기
                    try
                    {
                        var itemAssetsType = Type.GetType("ItemStatsSystem.ItemAssetsCollection, ItemStatsSystem");
                        if (itemAssetsType != null)
                        {
                            var getMetaDataMethod = itemAssetsType.GetMethod("GetMetaData", new[] { typeof(int) });
                            if (getMetaDataMethod != null)
                            {
                                var itemMeta = getMetaDataMethod.Invoke(null, new object[] { typeId });
                                if (itemMeta != null)
                                {
                                    var displayNameProp = itemMeta.GetType().GetProperty("DisplayName");
                                    
                                    // DisplayName 우선 사용
                                    if (displayNameProp != null)
                                    {
                                        var displayName = displayNameProp.GetValue(itemMeta) as string;
                                        if (!string.IsNullOrEmpty(displayName))
                                        {
                                            weaponTypeName = displayName;
                                        }
                                    }
                                    
                                    // DisplayName이 없으면 Name 사용
                                    if (string.IsNullOrEmpty(weaponTypeName) || weaponTypeName == weaponId)
                                    {
                                        var nameProp = itemMeta.GetType().GetProperty("Name");
                                        if (nameProp != null)
                                        {
                                            var name = nameProp.GetValue(itemMeta) as string;
                                            if (!string.IsNullOrEmpty(name))
                                            {
                                                weaponTypeName = name;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                        // 실패 시 weaponId 그대로 사용
                    }
                }
                
                // "(Clone)" 텍스트 제거 (혹시 모를 경우를 대비)
                if (weaponTypeName.Contains("(Clone)"))
                {
                    weaponTypeName = weaponTypeName.Replace("(Clone)", "").Trim();
                }
                
                // 알림 메시지 생성
                string notificationMessage = string.Format(L.UI.NotificationGoalAchievedStat, weaponTypeName, statName);
                
                Duckov.UI.NotificationText.Push(notificationMessage);
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.LogError($"[PlayerProficiency] 알림 표시 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// goalId에서 weaponId와 goalType 추출
        /// </summary>
        private (string weaponId, string goalType) ParseGoalId(string goalId)
        {
            // 레벨 목표: "weapon_100_level_783" -> weaponId: "783", goalType: "weapon_100_level"
            if (goalId.StartsWith("weapon_") && goalId.Contains("_level_"))
            {
                string[] parts = goalId.Split('_');
                if (parts.Length >= 4)
                {
                    // "weapon", "100", "level", "783" -> goalType: "weapon_100_level", weaponId: "783"
                    string goalType = $"{parts[0]}_{parts[1]}_{parts[2]}"; // "weapon_100_level"
                    string weaponId = parts[3]; // "783"
                    return (weaponId, goalType);
                }
            }
            
            // 마일스톤 목표 파싱
            // "total_kills_783" -> weaponId: "783", goalType: "total_kills"
            // "total_rocket_attacks_783" -> weaponId: "783", goalType: "total_rocket_attacks"
            // "total_damage_rocket_150k" -> weaponId: "rocket", goalType: "total_damage_rocket_150k" (목표값 포함하여 구분)
            // "total_damage_rocket_300k" -> weaponId: "rocket", goalType: "total_damage_rocket_300k" (목표값 포함하여 구분)
            if (goalId.StartsWith("total_"))
            {
                string[] parts = goalId.Split('_');
                if (parts.Length >= 3)
                {
                    // "total_rocket_attacks_783" 형식 처리
                    if (parts.Length >= 4 && parts[1] == "rocket" && parts[2] == "attacks")
                    {
                        // "total", "rocket", "attacks", "783" -> goalType: "total_rocket_attacks", weaponId: "783"
                        string goalType = $"{parts[0]}_{parts[1]}_{parts[2]}"; // "total_rocket_attacks"
                        string weaponId = parts[3]; // "783"
                        return (weaponId, goalType);
                    }
                    // "total_damage_rocket_150k" 또는 "total_damage_rocket_300k" 형식 처리
                    // 목표값(150k, 300k)을 포함하여 goalType으로 사용하여 두 목표를 구분
                    else if (parts.Length >= 4 && parts[1] == "damage" && parts[2] == "rocket")
                    {
                        // "total", "damage", "rocket", "150k" -> goalType: "total_damage_rocket_150k", weaponId: "rocket"
                        string goalType = goalId; // "total_damage_rocket_150k" (전체 goalId를 goalType으로 사용하여 구분)
                        string weaponId = parts[2]; // "rocket" (weaponType)
                        return (weaponId, goalType);
                    }
                    // 일반 형식: "total", "kills", "783" -> goalType: "total_kills", weaponId: "783"
                    else
                    {
                        string goalType = $"{parts[0]}_{parts[1]}"; // "total_kills"
                        string weaponId = parts[2]; // "783" (TypeID)
                        return (weaponId, goalType);
                    }
                }
            }
            
            // 기본값: goalId를 그대로 사용
            return ("", goalId);
        }

        /// <summary>
        /// 목표 달성 여부 확인 (새로운 구조)
        /// </summary>
        private bool IsOtherGoalAchieved(PlayerProficiencyData data, string weaponId, string goalType)
        {
            if (data?.achievedGoals?.otherGoals == null)
                return false;
            
            if (!data.achievedGoals.otherGoals.ContainsKey(weaponId))
                return false;
            
            if (data.achievedGoals.otherGoals[weaponId] == null)
                return false;
            
            return data.achievedGoals.otherGoals[weaponId].ContainsKey(goalType) && 
                   data.achievedGoals.otherGoals[weaponId][goalType];
        }

        /// <summary>
        /// 목표 달성 처리
        /// </summary>
        private void OnGoalAchieved(string goalId, Item weapon, GoalDefinition goal)
        {
            var data = _dataManager.GetData();

#if DEBUG
            Debug.Log($"[PlayerProficiency] OnGoalAchieved 호출: goalId={goalId}, goalType={goal.goalType}, targetValue={goal.targetValue}, isRepeatable={goal.isRepeatable}");
#endif

            // goalId에서 weaponId와 goalType 추출
            var (weaponId, goalType) = ParseGoalId(goalId);
            
            // weaponId가 없으면 weapon에서 추출 시도
            if (string.IsNullOrEmpty(weaponId) && weapon != null)
            {
                weaponId = GetWeaponIdentifier(weapon);
            }
            
            // weaponId가 여전히 없으면 goalId를 그대로 사용 (마이그레이션 호환성)
            if (string.IsNullOrEmpty(weaponId))
            {
                weaponId = goalId;
                goalType = goalId;
            }

#if DEBUG
            Debug.Log($"[PlayerProficiency] OnGoalAchieved: 파싱 결과 - weaponId={weaponId}, goalType={goalType}");
#endif

            // 이미 달성한 목표는 스킵 (반복 가능 목표 제외)
            if (!goal.isRepeatable)
            {
                if (IsOtherGoalAchieved(data, weaponId, goalType))
                {
#if DEBUG
                    Debug.Log($"[PlayerProficiency] OnGoalAchieved: 이미 달성한 목표 - weaponId={weaponId}, goalType={goalType}");
#endif
                    return;
                }
            }

            // 달성 기록 (otherGoals에 저장: otherGoals[weaponId][goalType] = true)
            if (data.achievedGoals == null)
            {
                data.achievedGoals = new AchievedGoalsData();
            }
            
            if (data.achievedGoals.otherGoals == null)
            {
                data.achievedGoals.otherGoals = new Dictionary<string, Dictionary<string, bool>>();
            }
            
            if (!data.achievedGoals.otherGoals.ContainsKey(weaponId))
            {
                data.achievedGoals.otherGoals[weaponId] = new Dictionary<string, bool>();
            }
            
            data.achievedGoals.otherGoals[weaponId][goalType] = true;

            // 자유 포인트는 achievedGoals에서 계산되므로 여기서는 저장만 함
            // 데이터가 수정되었음을 표시 (새로 생성된 빈 데이터가 아님)
            _dataManager.MarkDataModified();
            
            // 저장
            _dataManager.SaveData();

            // UI 알림
            var freePointSystem = PlayerProficiencySystem.Instance?.GetFreePointSystem();
            int currentFreePoints = freePointSystem != null ? freePointSystem.GetFreePoints() : 0;
            int maxFreePoints = freePointSystem != null ? freePointSystem.GetMaxFreePoints() : 20;
#if DEBUG
            Debug.Log($"[PlayerProficiency] 목표 달성: {goalId}, 보상 자유 포인트: {goal.rewardFreePoints} (현재: {currentFreePoints}/{maxFreePoints})");
#endif
            
            // UI가 열려있으면 즉시 새로고침하여 자유 포인트 업데이트
            try
            {
                var uiWindow = PlayerProficiencyWindowCanvas.Instance;
                if (uiWindow != null && uiWindow.IsOpen)
                {
                    uiWindow.RefreshUI();
#if DEBUG
                    Debug.Log($"[PlayerProficiency] UI 새로고침 완료 - 자유 포인트 업데이트: {currentFreePoints}/{maxFreePoints}");
#endif
                }
            }
            catch (Exception uiEx)
            {
#if DEBUG
                Debug.LogWarning($"[PlayerProficiency] UI 새로고침 오류 (무시됨): {uiEx.Message}");
#endif
            }
            
            // 화면 알림 표시
            try
            {
                string notificationMessage = "";
                
                // goalId에서 무기 정보 추출 (예: "weapon_100_level_254")
                // 이미 위에서 파싱한 weaponId 사용
                string extractedWeaponId = weaponId;
                if (string.IsNullOrEmpty(extractedWeaponId) && goalId.StartsWith("weapon_"))
                {
                    // "weapon_100_level_254" 형식에서 weaponId 추출
                    string[] parts = goalId.Split('_');
                    if (parts.Length >= 4)
                    {
                        extractedWeaponId = parts[3]; // "254"
                    }
                }
                
                // 무기 타입명 가져오기 (DisplayName 우선 사용)
                string weaponTypeName = extractedWeaponId;
                if (weapon != null)
                {
                    // Item의 DisplayName 속성을 직접 사용 (로컬라이제이션된 이름)
                    try
                    {
                        var displayNameProp = weapon.GetType().GetProperty("DisplayName");
                        if (displayNameProp != null)
                        {
                            var displayName = displayNameProp.GetValue(weapon) as string;
                            if (!string.IsNullOrEmpty(displayName))
                            {
                                weaponTypeName = displayName;
                            }
                        }
                    }
                    catch
                    {
                        // DisplayName 속성 접근 실패 시 ItemMetaData 사용
                    }
                    
                    // DisplayName이 없으면 ItemMetaData의 DisplayName 사용
                    if (string.IsNullOrEmpty(weaponTypeName) || weaponTypeName == extractedWeaponId)
                    {
                        var itemMeta = new ItemMetaData(weapon);
                        if (!string.IsNullOrEmpty(itemMeta.DisplayName))
                        {
                            weaponTypeName = itemMeta.DisplayName;
                        }
                    }
                }
                else if (!string.IsNullOrEmpty(extractedWeaponId) && int.TryParse(extractedWeaponId, out int typeId))
                {
                    // TypeID만 있는 경우 ItemAssetsCollection을 직접 사용하여 메타데이터 가져오기
                    try
                    {
                        var metaData = ItemAssetsCollection.GetMetaData(typeId);
                        if (metaData.id > 0)
                        {
                            if (!string.IsNullOrEmpty(metaData.DisplayName))
                            {
                                weaponTypeName = metaData.DisplayName;
                            }
                            else if (!string.IsNullOrEmpty(metaData.Name))
                            {
                                weaponTypeName = metaData.Name;
                            }
                        }
                    }
                    catch (Exception metaEx)
                    {
#if DEBUG
                        Debug.LogWarning($"[PlayerProficiency] ItemAssetsCollection.GetMetaData 실패: {metaEx.Message}");
#endif
                        // 실패 시 weaponId 그대로 사용
                    }
                }
                
                // "(Clone)" 텍스트 제거 (혹시 모를 경우를 대비)
                if (weaponTypeName.Contains("(Clone)"))
                {
                    weaponTypeName = weaponTypeName.Replace("(Clone)", "").Trim();
                }
                
                // 목표 타입에 따라 메시지 생성
                switch (goal.goalType)
                {
                    case GoalType.WeaponLevel100:
                        notificationMessage = string.Format(L.UI.NotificationGoalAchievedLevel100, weaponTypeName);
                        break;
                    case GoalType.WeaponLevel101:
                        notificationMessage = string.Format(L.UI.NotificationGoalAchievedLevel101, weaponTypeName);
                        break;
                    case GoalType.WeaponLevel120:
                        // 10레벨 단위 목표 (10, 20, 30, 40, 50, 60, 70, 80, 90, 110, 120...)
                        // goalId에서 레벨 추출 (예: "weapon_50_level_254")
                        // goal.targetValue에 레벨이 저장되어 있으므로 이를 사용
                        if (goal.targetValue > 0)
                        {
                            notificationMessage = string.Format(L.UI.NotificationGoalAchievedLevel, weaponTypeName, goal.targetValue);
                        }
                        else
                        {
                            // goal.targetValue가 없으면 goalId에서 파싱 시도
                            if (goalId.StartsWith("weapon_") && goalId.Contains("_level_"))
                            {
                                string[] parts = goalId.Split('_');
                                if (parts.Length >= 2 && int.TryParse(parts[1], out int level))
                                {
                                    notificationMessage = string.Format(L.UI.NotificationGoalAchievedLevel, weaponTypeName, level);
                                }
                                else
                                {
                                    notificationMessage = string.Format(L.UI.NotificationGoalAchievedLevelGeneric, weaponTypeName);
                                }
                            }
                            else
                            {
                                notificationMessage = string.Format(L.UI.NotificationGoalAchievedLevelGeneric, weaponTypeName);
                            }
                        }
                        break;
                    case GoalType.TotalKills:
                        notificationMessage = string.Format(L.UI.NotificationGoalAchievedTotalKills, goal.targetValue);
                        break;
                    case GoalType.TotalHeadshots:
                        notificationMessage = string.Format(L.UI.NotificationGoalAchievedTotalHeadshots, goal.targetValue);
                        break;
                    case GoalType.TotalMeleeAttacks:
                        notificationMessage = string.Format(L.UI.NotificationGoalAchievedTotalMelee, goal.targetValue);
                        break;
                    case GoalType.TotalRocketAttacks:
                        notificationMessage = string.Format(L.UI.NotificationGoalAchievedTotalRocket, goal.targetValue);
                        break;
                    case GoalType.TotalDamage:
                        notificationMessage = string.Format(L.UI.NotificationGoalAchievedTotalDamage, goal.targetValue);
                        break;
                    default:
                        notificationMessage = $"목표 달성: {goalId}";
                        break;
                }
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] OnGoalAchieved 알림 생성: goalId={goalId}, goalType={goal.goalType}, weaponTypeName={weaponTypeName}, notificationMessage={notificationMessage}");
#endif
                
                if (!string.IsNullOrEmpty(notificationMessage))
                {
                    try
                    {
#if DEBUG
                        Debug.Log($"[PlayerProficiency] 알림 푸시 시도: {notificationMessage}");
#endif
                        Duckov.UI.NotificationText.Push(notificationMessage);
#if DEBUG
                        Debug.Log($"[PlayerProficiency] 알림 푸시 완료: {notificationMessage}");
#endif
                    }
                    catch (Exception pushEx)
                    {
#if DEBUG
                        Debug.LogError($"[PlayerProficiency] NotificationText.Push 오류: {pushEx}");
                        Debug.LogError($"[PlayerProficiency] 스택 트레이스: {pushEx.StackTrace}");
#endif
                    }
                }
                else
                {
#if DEBUG
                    Debug.LogWarning($"[PlayerProficiency] 알림 메시지가 비어있음: goalId={goalId}, goalType={goal.goalType}");
#endif
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                Debug.LogError($"[PlayerProficiency] 알림 표시 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 무기 식별자 가져오기 (목표 달성 마일스톤용)
        /// 마일스톤 통계와 동일하게 TypeID만 사용하여 같은 타입의 무기들이 하나의 목표 달성 기록을 공유
        /// </summary>
        private string GetWeaponIdentifier(Item weapon)
        {
            if (weapon == null)
                return "";

            // 마일스톤 통계와 동일하게 TypeID만 사용
            return weapon.TypeID.ToString();
        }

        /// <summary>
        /// 목표 정의 추가 (외부에서 호출 가능)
        /// </summary>
        public void AddGoalDefinition(GoalDefinition goal)
        {
            if (goal == null)
                return;

            // 중복 확인
            if (_goalDefinitions.Any(g => g.goalId == goal.goalId))
            {
#if DEBUG
                Debug.LogWarning($"[PlayerProficiency] 목표 정의 중복: {goal.goalId}");
#endif
                return;
            }

            _goalDefinitions.Add(goal);
        }

        /// <summary>
        /// 모든 목표 정의 가져오기
        /// </summary>
        public List<GoalDefinition> GetGoalDefinitions()
        {
            return new List<GoalDefinition>(_goalDefinitions);
        }
        
        /// <summary>
        /// 목표 진행도 가져오기 (0.0 ~ 1.0)
        /// </summary>
        public float GetGoalProgress(GoalDefinition goal)
        {
            if (goal == null)
                return 0f;
            
            var data = _dataManager.GetData();
            int currentValue = 0;
            
            switch (goal.goalType)
            {
                case GoalType.TotalKills:
                    currentValue = GetTotalKillsForType(goal.targetGunType);
                    break;
                case GoalType.TotalHeadshots:
                    currentValue = GetTotalHeadshotsForType(goal.targetGunType);
                    break;
                case GoalType.TotalMeleeAttacks:
                    currentValue = GetTotalMeleeAttacksForType(goal.targetGunType);
                    break;
                case GoalType.TotalRocketAttacks:
                    currentValue = GetTotalRocketAttacksForType(goal.targetGunType);
                    break;
                case GoalType.TotalDamage:
                    currentValue = GetTotalDamageForType(goal.targetGunType);
                    break;
                default:
                    return 0f;
            }
            
            if (goal.targetValue <= 0)
                return 0f;
            
            return Mathf.Clamp01((float)currentValue / goal.targetValue);
        }
        
        /// <summary>
        /// 총기 타입별 총 킬 수 가져오기
        /// </summary>
        public int GetTotalKillsForType(string weaponType)
        {
            if (string.IsNullOrEmpty(weaponType))
                return 0;
            
            var data = _dataManager.GetData();
            int total = 0;
            
            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.kills;
                }
            }
            
            return total;
        }
        
        /// <summary>
        /// 총기 타입별 총 헤드샷 수 가져오기
        /// </summary>
        public int GetTotalHeadshotsForType(string weaponType)
        {
            if (string.IsNullOrEmpty(weaponType))
                return 0;
            
            var data = _dataManager.GetData();
            int total = 0;
            
            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.headshots;
                }
            }
            
            return total;
        }
        
        /// <summary>
        /// 총기 타입별 총 근접 공격 횟수 가져오기
        /// </summary>
        public int GetTotalMeleeAttacksForType(string weaponType)
        {
            if (string.IsNullOrEmpty(weaponType))
                return 0;
            
            var data = _dataManager.GetData();
            int total = 0;
            
            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.meleeAttacks;
                }
            }
            
            return total;
        }
        
        /// <summary>
        /// 총기 타입별 총 로켓 공격 횟수 가져오기
        /// </summary>
        public int GetTotalRocketAttacksForType(string weaponType)
        {
            if (string.IsNullOrEmpty(weaponType))
                return 0;
            
            var data = _dataManager.GetData();
            int total = 0;
            
            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.rocketAttacks;
                }
            }
            
            return total;
        }
        
        /// <summary>
        /// 총기 타입별 총 데미지 가져오기
        /// </summary>
        public int GetTotalDamageForType(string weaponType)
        {
            if (string.IsNullOrEmpty(weaponType))
                return 0;
            
            var data = _dataManager.GetData();
            int total = 0;
            
            foreach (var itemStats in data.milestoneStats.itemStats.Values)
            {
                if (itemStats.weaponType == weaponType)
                {
                    total += itemStats.damage;
                }
            }
            
            return total;
        }
        
        /// <summary>
        /// 총기 타입별 목표 정의 가져오기
        /// </summary>
        public List<GoalDefinition> GetGoalsForWeaponType(string weaponType)
        {
            if (string.IsNullOrEmpty(weaponType))
                return new List<GoalDefinition>();
            
            return _goalDefinitions.Where(g => g.targetGunType == weaponType).ToList();
        }
        
        /// <summary>
        /// 모든 목표 정의 가져오기
        /// </summary>
        public List<GoalDefinition> GetAllGoalDefinitions()
        {
            return _goalDefinitions;
        }
    }
}
