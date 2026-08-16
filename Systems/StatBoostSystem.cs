using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ItemStatsSystem;
using GunMaster.Helpers;

namespace GunMaster.Systems
{
    /// <summary>
    /// 능력치 상승 시스템 (증가 스탯만 강화)
    /// </summary>
    public static class StatBoostSystem
    {
        /// <summary>
        /// 감소해야 좋은 스탯들 (값이 줄어들어야 성능 향상) - 강화 제외
        /// </summary>
        public static readonly HashSet<int> DecreaseStats = new HashSet<int>
        {
            "ReloadTime".GetHashCode(),           // 장전 시간
            "ADSTime".GetHashCode(),              // 조준 시간
            "ScatterFactor".GetHashCode(),        // 탄퍼짐 계수
            "ScatterFactorADS".GetHashCode(),     // 조준 시 탄퍼짐 계수
            "DefaultScatter".GetHashCode(),       // 기본 탄퍼짐
            "DefaultScatterADS".GetHashCode(),    // 조준 시 기본 탄퍼짐
            "MaxScatter".GetHashCode(),           // 최대 탄퍼짐
            "MaxScatterADS".GetHashCode(),        // 조준 시 최대 탄퍼짐
            "ScatterGrow".GetHashCode(),          // 탄퍼짐 증가량
            "ScatterGrowADS".GetHashCode(),       // 조준 시 탄퍼짐 증가량
            "RecoilScaleV".GetHashCode(),         // 수직 반동 배율
            "RecoilScaleH".GetHashCode(),         // 수평 반동 배율
            "RecoilTime".GetHashCode(),           // 반동 시간
            "RecoilRecoverTime".GetHashCode(),    // 반동 회복 시간
            "SoundRange".GetHashCode(),           // 소음 범위 (값이 낮을수록 좋음, 강화 시 값 감소)
            "Weight".GetHashCode()                // 무게 (가벼워지는 것이 좋음)
        };
        
        /// <summary>
        /// 강화에서 제외할 스탯들 (치명타율, 문서 기준 제외 스탯)
        /// 문서 기준: 총 13개 스탯만 강화 가능 (증가 7개 + 감소 6개)
        /// 이동 관련 스탯은 이제 강화 가능 (MoveSpeedMultiplier, AdsWalkSpeedMultiplier)
        /// </summary>
        public static readonly HashSet<int> ExcludedStats = new HashSet<int>
        {
            "CritRate".GetHashCode(),                  // 치명타율 (수정 금지)
            "ArmorPiercing".GetHashCode(),            // 방어구 관통 레벨 (강화 불가)
            "Stability".GetHashCode(),                // 안정성 (강화 불가)
            "Accuracy".GetHashCode(),                 // 정확도 (강화 불가)
            "BulletCount".GetHashCode(),              // 탄환 수 (강화 불가)
            "MaxAmmo".GetHashCode()                   // 최대 탄약 수 (강화 불가)
        };
        
        /// <summary>
        /// 고정 증가량 스탯들 (절대값으로 증가하는 스탯)
        /// - MoveSpeedMultiplier: 0.01~0.05 범위 랜덤 증가
        /// - AdsWalkSpeedMultiplier: 0.01~0.05 범위 랜덤 증가
        /// </summary>
        public static readonly HashSet<int> FixedIncrementStats = new HashSet<int>
        {
            "MoveSpeedMultiplier".GetHashCode(),      // 이동 속도 배율 (0.01~0.05 범위 랜덤 증가)
            "AdsWalkSpeedMultiplier".GetHashCode()    // 조준 이동 배율 (0.01~0.05 범위 랜덤 증가, 최대 이동속도의 80%)
        };
        
        /// <summary>
        /// 포인트를 제곱으로 소모하는 스탯들 (1, 4, 9, 16, 25, 36...)
        /// </summary>
        public static readonly HashSet<int> DoubleCostStats = new HashSet<int>
        {
            "MoveSpeedMultiplier".GetHashCode()      // 이동 속도 배율 (포인트 제곱으로 소모)
        };
        
        /// <summary>
        /// 정수 단위로 강화되는 스탯들 (퍼센트가 아닌 정수 값으로 강화)
        /// </summary>
        public static readonly HashSet<int> IntegerStats = new HashSet<int>
        {
            "Capacity".GetHashCode()                  // 탄창 용량 (강화당 +1, 나중에 1~5 범위로 확장 가능)
        };
        
        /// <summary>
        /// 강화량을 절반으로 줄이는 스탯들 (다른 스탯 대비 50% 강화량)
        /// </summary>
        public static readonly HashSet<int> HalfBoostStats = new HashSet<int>
        {
            "Damage".GetHashCode(),                   // 데미지
            "CritDamageFactor".GetHashCode(),         // 치명타 대미지 배율
            "ScatterFactor".GetHashCode()             // 지향사격 탄퍼짐
        };

        /// <summary>
        /// 근접 무기 전용 스탯 목록 (7개)
        /// </summary>
        private static readonly int[] MeleeWeaponStats = new[]
        {
            "Damage".GetHashCode(),              // 대미지
            "AttackSpeed".GetHashCode(),         // 공격 속도
            "AttackRange".GetHashCode(),         // 공격 범위
            "CritRate".GetHashCode(),            // 치명타율
            "CritDamageFactor".GetHashCode(),    // 치명타 대미지 배율
            "ArmorPiercing".GetHashCode(),       // 방어구 관통
            "BleedChance".GetHashCode()          // 출혈 확률
        };

        /// <summary>
        /// 근접 무기 전용 스탯 목록 가져오기 (UI 필터링용)
        /// </summary>
        public static HashSet<int> GetMeleeWeaponStats()
        {
            return new HashSet<int>(MeleeWeaponStats);
        }


        /// <summary>
        /// 아이템에서 사용 가능한 증가 스탯 목록 가져오기
        /// 총기 또는 근접 무기가 실제로 가지고 있는 모든 스탯을 확인하여 증가 스탯만 반환
        /// </summary>
        public static List<int> GetAvailableIncreaseStats(Item item)
        {
            var availableStats = new List<int>();
            
            if (item == null)
                return availableStats;

            // 근접 무기인지 확인
            bool isMeleeWeapon = GunMaster.Helpers.GunHelper.IsMeleeWeapon(item);
            
            // 근접 무기인 경우 근접 무기 전용 스탯 목록 사용
            if (isMeleeWeapon)
            {
                return GetAvailableMeleeWeaponStats(item);
            }

            // 알려진 모든 가능한 스탯 목록 (확장 가능)
            // 이 목록은 총기가 가질 수 있는 모든 스탯을 포함합니다
            var allPossibleStats = new[]
            {
                // 데미지 관련
                "Damage".GetHashCode(),
                "CritRate".GetHashCode(),
                "CritDamageFactor".GetHashCode(),
                "ArmorPiercing".GetHashCode(),
                
                // 탄환 관련
                "BulletSpeed".GetHashCode(),
                "BulletDistance".GetHashCode(),
                "BulletCount".GetHashCode(),
                
                // 이동 관련 (이제 강화 가능)
                "MoveSpeedMultiplier".GetHashCode(),      // 이동 속도 배율
                "AdsWalkSpeedMultiplier".GetHashCode(),   // 조준 이동 배율
                
                // 특수
                "SoundRange".GetHashCode(), // 소음 범위 (값이 낮을수록 좋음, 강화 시 값 감소)
                
                // 추가 가능한 스탯들
                "ShootSpeed".GetHashCode(),      // 발사 속도 (Stat_ShootSpeed)
                "Capacity".GetHashCode(),        // 탄창 용량 (Stat_Capacity)
                "MaxAmmo".GetHashCode(),
                "Stability".GetHashCode(),
                "Accuracy".GetHashCode(),
                
                // 감소해야 좋은 스탯들 (강화 시 값이 감소하도록 처리)
                "ReloadTime".GetHashCode(),           // 재장전 시간 (강화 시 감소)
                "ADSTime".GetHashCode(),              // 조준 시간 (강화 시 감소)
                "ScatterFactor".GetHashCode(),        // 탄퍼짐 계수 (강화 시 감소)
                "ScatterFactorADS".GetHashCode(),     // 조준 시 탄퍼짐 계수 (강화 시 감소)
                "RecoilScaleV".GetHashCode(),         // 수직 반동 배율 (강화 시 감소)
                "RecoilScaleH".GetHashCode(),         // 수평 반동 배율 (강화 시 감소)
            };

            // 아이템에 실제로 존재하는 모든 스탯 확인
            // 리플렉션을 사용하여 Item 객체의 모든 스탯을 가져오려고 시도
            HashSet<int> itemStats = new HashSet<int>();
            
            try
            {
                // 방법 1: 알려진 스탯 목록에서 확인
                foreach (int statHash in allPossibleStats)
                {
                    // 제외된 스탯은 건너뛰기
                    if (ExcludedStats.Contains(statHash))
                        continue;
                    
                    // 모든 스탯 포함 (감소 스탯도 포함, 강화 시 값이 감소하도록 처리)
                    var currentStat = item.GetStat(statHash);
                    if (currentStat != null)
                    {
                        // ShootSpeed와 Capacity는 BaseValue가 0이어도 포함 (일부 총기는 기본값이 0일 수 있음)
                        bool shouldInclude = false;
                        if (statHash == "ShootSpeed".GetHashCode() || statHash == "Capacity".GetHashCode())
                        {
                            // ShootSpeed와 Capacity는 null이 아니면 포함
                            shouldInclude = true;
#if DEBUG
                            // UnityEngine.Debug.Log($"[GunMaster] GetAvailableIncreaseStats: ShootSpeed/Capacity 감지됨 - statHash={statHash}, BaseValue={currentStat.BaseValue}");
#endif
                        }
                        else
                        {
                            // 다른 스탯은 BaseValue가 0이 아니어야 포함
                            shouldInclude = currentStat.BaseValue != 0;
                        }
                        
                        if (shouldInclude)
                        {
                            itemStats.Add(statHash);
                        }
                    }
#if DEBUG
                    else
                    {
                        // ShootSpeed와 Capacity가 null인 경우 디버그 로그
                        if (statHash == "ShootSpeed".GetHashCode() || statHash == "Capacity".GetHashCode())
                        {
                            // UnityEngine.Debug.LogWarning($"[GunMaster] GetAvailableIncreaseStats: ShootSpeed/Capacity가 null입니다 - statHash={statHash}, itemId={item.TypeID}");
                        }
                    }
#endif
                }
                
                // 방법 2: 리플렉션을 사용하여 Item 객체의 모든 속성/메서드 확인
                // ItemStatsSystem의 Item 타입에서 모든 스탯을 가져오는 방법 시도
                var itemType = item.GetType();
                
                // Stats 속성이 있는지 확인
                var statsProperty = itemType.GetProperty("Stats", 
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                
                if (statsProperty != null)
                {
                    var statsValue = statsProperty.GetValue(item);
                    if (statsValue is System.Collections.IEnumerable statsEnumerable)
                    {
                        foreach (var statObj in statsEnumerable)
                        {
                            if (statObj == null)
                                continue;
                            
                            // Stat 객체에서 해시코드 가져오기 시도
                            var statType = statObj.GetType();
                            var hashProperty = statType.GetProperty("Hash") ?? 
                                             statType.GetProperty("StatHash") ?? 
                                             statType.GetProperty("HashCode");
                            
                            if (hashProperty != null)
                            {
                                var hashValue = hashProperty.GetValue(statObj);
                                if (hashValue is int statHash)
                                {
                                    // 제외된 스탯은 건너뛰기
                                    if (ExcludedStats.Contains(statHash))
                                        continue;
                                    
                                    // 모든 스탯 포함 (감소 스탯도 포함, 강화 시 값이 감소하도록 처리)
                                    // 단, 알려지지 않은 스탯은 제외 (예: 폭발 데미지 배율 등)
                                    // BaseValue 확인
                                    var baseValueProperty2 = statType.GetProperty("BaseValue");
                                    if (baseValueProperty2 != null)
                                    {
                                        var baseValue = baseValueProperty2.GetValue(statObj);
                                        if (baseValue is float baseValueFloat)
                                        {
                                            // ShootSpeed와 Capacity는 BaseValue가 0이어도 포함
                                            bool shouldInclude = false;
                                            if (statHash == "ShootSpeed".GetHashCode() || statHash == "Capacity".GetHashCode())
                                            {
                                                shouldInclude = true;
                                            }
                                            else
                                            {
                                                // 알려진 스탯만 포함 (allPossibleStats에 있는 스탯만)
                                                // 리플렉션으로 발견된 알 수 없는 스탯은 제외
                                                bool isKnownStat = false;
                                                foreach (int knownStatHash in allPossibleStats)
                                                {
                                                    if (knownStatHash == statHash)
                                                    {
                                                        isKnownStat = true;
                                                        break;
                                                    }
                                                }
                                                
                                                // 알려진 스탯이고 BaseValue가 0이 아니면 포함
                                                shouldInclude = isKnownStat && baseValueFloat != 0;
                                            }
                                            
                                            if (shouldInclude)
                                            {
                                                itemStats.Add(statHash);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] GetAvailableIncreaseStats: 리플렉션 오류 (무시됨): {ex.Message}");
#endif
            }

            // 최종적으로 알려진 스탯 목록에서도 확인 (리플렉션이 실패한 경우를 대비)
            // 리플렉션으로 발견된 스탯 중 알려진 스탯만 최종 목록에 포함
            HashSet<int> finalStats = new HashSet<int>();
            foreach (int statHash in itemStats)
            {
                // 알려진 스탯만 포함 (allPossibleStats에 있는 스탯만)
                bool isKnownStat = false;
                foreach (int knownStatHash in allPossibleStats)
                {
                    if (knownStatHash == statHash)
                    {
                        isKnownStat = true;
                        break;
                    }
                }
                
                if (isKnownStat)
                {
                    finalStats.Add(statHash);
                }
            }
            
            // 리플렉션으로 발견된 스탯이 없거나 모두 알려지지 않은 경우, 폴백 사용
            if (finalStats.Count == 0)
            {
                // 폴백: 알려진 스탯 목록에서 확인
                foreach (int statHash in allPossibleStats)
                {
                    // 제외된 스탯은 건너뛰기
                    if (ExcludedStats.Contains(statHash))
                        continue;
                    
                    // 모든 스탯 포함 (감소 스탯도 포함, 강화 시 값이 감소하도록 처리)
                    var fallbackStat = item.GetStat(statHash);
                    if (fallbackStat != null)
                    {
                        // ShootSpeed와 Capacity는 BaseValue가 0이어도 포함
                        bool shouldInclude = false;
                        if (statHash == "ShootSpeed".GetHashCode() || statHash == "Capacity".GetHashCode())
                        {
                            shouldInclude = true;
                        }
                        else
                        {
                            shouldInclude = fallbackStat.BaseValue != 0;
                        }
                        
                        if (shouldInclude)
                        {
                            finalStats.Add(statHash);
                        }
                    }
                }
            }
            
            // 중복 제거를 위해 HashSet 사용
            HashSet<int> uniqueStats = new HashSet<int>(finalStats);
            
            // itemStats도 추가 (이미 finalStats에 포함되어 있을 수 있지만 HashSet이므로 중복 자동 제거)
            foreach (int statHash in itemStats)
            {
                uniqueStats.Add(statHash);
            }
            
            // 최종 리스트로 변환
            availableStats = uniqueStats.ToList();
            
#if DEBUG
            if (availableStats.Count > 0)
            {
                var statNames = availableStats.Select(hash => 
                {
                    string? name = GunMaster.Systems.StatLocalizationHelper.GetLocalizedStatName(hash);
                    return name ?? $"Stat_{hash}";
                }).ToList();
                // UnityEngine.Debug.Log($"[GunMaster] GetAvailableIncreaseStats: 총기 {item.TypeID}에서 {availableStats.Count}개의 증가 스탯 발견: {string.Join(", ", statNames)}");
            }
            else
            {
                // UnityEngine.Debug.LogWarning($"[GunMaster] GetAvailableIncreaseStats: 총기 {item.TypeID}에서 증가 스탯을 찾을 수 없음");
            }
#endif

            return availableStats;
        }

        /// <summary>
        /// 근접 무기에서 사용 가능한 증가 스탯 목록 가져오기
        /// </summary>
        private static List<int> GetAvailableMeleeWeaponStats(Item item)
        {
            var availableStats = new List<int>();
            
            if (item == null)
                return availableStats;

            // 근접 무기 전용 스탯 목록 확인
            HashSet<int> itemStats = new HashSet<int>();
            
            try
            {
                foreach (int statHash in MeleeWeaponStats)
                {
                    // 근접 무기 전용 스탯은 ExcludedStats 체크를 건너뜀
                    // (CritRate와 ArmorPiercing은 총기에서는 제외되지만 근접 무기에서는 강화 가능)
                    
                    var currentStat = item.GetStat(statHash);
                    // BaseValue가 0이 아니거나, 스탯이 존재하면 포함
                    // (일부 스탯은 BaseValue가 0일 수 있지만 강화 가능)
                    if (currentStat != null)
                    {
                        // BaseValue가 0이 아닌 경우 또는 CritRate/ArmorPiercing인 경우 포함
                        bool isCritRateOrArmorPiercing = statHash == "CritRate".GetHashCode() || 
                                                          statHash == "ArmorPiercing".GetHashCode();
                        
                        if (currentStat.BaseValue != 0 || isCritRateOrArmorPiercing)
                        {
                            itemStats.Add(statHash);
#if DEBUG
                            string statName = GunMaster.Systems.StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                            UnityEngine.Debug.Log($"[GunMaster] GetAvailableMeleeWeaponStats: 스탯 {statName} (해시:{statHash}) 추가됨 - BaseValue: {currentStat.BaseValue}");
#endif
                        }
#if DEBUG
                        else
                        {
                            string statName = GunMaster.Systems.StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                            UnityEngine.Debug.LogWarning($"[GunMaster] GetAvailableMeleeWeaponStats: 스탯 {statName} (해시:{statHash}) 제외됨 - BaseValue가 0: {currentStat.BaseValue}");
                        }
#endif
                    }
#if DEBUG
                    else
                    {
                        string statName = GunMaster.Systems.StatLocalizationHelper.GetLocalizedStatName(statHash) ?? $"Stat_{statHash}";
                        UnityEngine.Debug.LogWarning($"[GunMaster] GetAvailableMeleeWeaponStats: 스탯 {statName} (해시:{statHash}) 제외됨 - currentStat이 null");
                    }
#endif
                }
                
                // 리플렉션을 사용하여 추가 스탯 확인
                var itemType = item.GetType();
                var statsProperty = itemType.GetProperty("Stats", 
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                
                if (statsProperty != null)
                {
                    var statsValue = statsProperty.GetValue(item);
                    if (statsValue is System.Collections.IEnumerable statsEnumerable)
                    {
                        foreach (var statObj in statsEnumerable)
                        {
                            if (statObj == null)
                                continue;
                            
                            var statType = statObj.GetType();
                            var hashProperty = statType.GetProperty("Hash") ?? 
                                             statType.GetProperty("StatHash") ?? 
                                             statType.GetProperty("HashCode");
                            
                            if (hashProperty != null)
                            {
                                var hashValue = hashProperty.GetValue(statObj);
                                if (hashValue is int statHash)
                                {
                                    // 근접 무기 전용 스탯 목록에 있는지 확인
                                    if (Array.Exists(MeleeWeaponStats, s => s == statHash))
                                    {
                                        // 근접 무기 전용 스탯은 ExcludedStats 체크를 건너뜀
                                        // (CritRate와 ArmorPiercing은 총기에서는 제외되지만 근접 무기에서는 강화 가능)
                                        var baseValueProperty = statType.GetProperty("BaseValue");
                                        if (baseValueProperty != null)
                                        {
                                            var baseValue = baseValueProperty.GetValue(statObj);
                                            if (baseValue is float baseValueFloat && baseValueFloat != 0)
                                            {
                                                itemStats.Add(statHash);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] GetAvailableMeleeWeaponStats: 리플렉션 오류 (무시됨): {ex.Message}");
#endif
            }

            // 최종 리스트로 변환
            availableStats = itemStats.ToList();
            
#if DEBUG
            if (availableStats.Count > 0)
            {
                var statNames = availableStats.Select(hash => 
                {
                    string? name = GunMaster.Systems.StatLocalizationHelper.GetLocalizedStatName(hash);
                    return name ?? $"Stat_{hash}";
                }).ToList();
                UnityEngine.Debug.Log($"[GunMaster] GetAvailableMeleeWeaponStats: 근접 무기 {item.TypeID}에서 {availableStats.Count}개의 증가 스탯 발견: {string.Join(", ", statNames)}");
            }
            else
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] GetAvailableMeleeWeaponStats: 근접 무기 {item.TypeID}에서 증가 스탯을 찾을 수 없음");
            }
#endif

            return availableStats;
        }

        /// <summary>
        /// 총기 또는 근접 무기 타입별 능력치 상승량 범위 (모든 스탯 강화, 문서 기준)
        /// 평균 강화량의 ±35% 범위로 계산됨
        /// 근접 무기의 경우 "Melee" 타입 사용
        /// </summary>
        public static (float minIncrease, float maxIncrease) GetStatBoostRange(string? gunType)
        {
            return gunType switch
            {
                "BR" => (0.52f, 1.08f),           // 목표 80%: 평균 +0.8%, 범위 +0.52% ~ +1.08%
                "AR" => (0.52f, 1.08f),           // 목표 80%: 평균 +0.8%, 범위 +0.52% ~ +1.08%
                "SNP" => (0.72f, 1.49f),          // 목표 110%: 평균 +1.1%, 범위 +0.72% ~ +1.49%
                "SMG" => (0.78f, 1.62f),          // 목표 120%: 평균 +1.2%, 범위 +0.78% ~ +1.62%
                "SHT" => (0.78f, 1.62f),          // 목표 120%: 평균 +1.2%, 범위 +0.78% ~ +1.62%
                "PST" => (1.30f, 2.70f),          // 목표 200%: 평균 +2.0%, 범위 +1.30% ~ +2.70%
                "MAG" => (0.98f, 2.03f),          // 목표 150%: 평균 +1.5%, 범위 +0.98% ~ +2.03%
                "PWS" => (0.98f, 2.03f),          // 목표 150%: 평균 +1.5%, 범위 +0.98% ~ +2.03%
                "ARR" => (1.63f, 3.38f),          // 목표 250%: 평균 +2.5%, 범위 +1.63% ~ +3.38%
                "DMR" => (0.52f, 1.08f),          // AR과 동일 (목표 80%)
                "LMG" => (0.78f, 1.62f),          // SMG와 동일 (목표 120%)
                "Rocket" => (0.98f, 2.03f),       // 매그넘과 동일 (목표 150%: 평균 +1.5%, 범위 +0.98% ~ +2.03%)
                "Melee" => (1.00f, 2.00f),        // 근접 무기: 목표 150% (평균 +1.5%, 범위 +1.0% ~ +2.0%)
                _ => (0.78f, 1.62f)                // 기본값 (SMG/SHT와 동일)
            };
        }

    }
}

