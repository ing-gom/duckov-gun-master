using System;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 자유 포인트 시스템
    /// 자유 포인트를 획득하고 사용하는 기능을 제공합니다.
    /// </summary>
    public class PlayerProficiencyFreePointSystem
    {
        private PlayerProficiencyDataManager _dataManager;

        public PlayerProficiencyFreePointSystem(PlayerProficiencyDataManager dataManager)
        {
            _dataManager = dataManager;
        }

        /// <summary>
        /// 현재 보유한 자유 포인트 가져오기 (achievedGoals에서 계산)
        /// </summary>
        public int GetFreePoints()
        {
            var data = _dataManager.GetData();
            return CalculateFreePointsFromGoals(data);
        }

        /// <summary>
        /// 최대 자유 포인트 가져오기 (계산)
        /// </summary>
        public int GetMaxFreePoints()
        {
            // 모든 무기 타입의 목표 개수 합계
            // 총기: 20개 목표, 근접무기: 19개 목표
            // 실제로는 모든 무기 타입의 목표를 합산
            return 20; // 임시값, 실제로는 계산 필요
        }

        /// <summary>
        /// achievedGoals에서 자유 포인트 계산
        /// 구조화된 achievedGoals.statBoost와 achievedGoals.otherGoals 모두 확인
        /// </summary>
        private int CalculateFreePointsFromGoals(PlayerProficiencyData data)
        {
            if (data?.achievedGoals == null)
            {
#if DEBUG
                UnityEngine.Debug.Log("[PlayerProficiency] CalculateFreePointsFromGoals: achievedGoals가 null입니다.");
#endif
                return 0;
            }

            int totalPoints = 0;
            int statBoostPoints = 0;
            int otherGoalsPoints = 0;
            
            // 구조화된 statBoost에서 계산
            if (data.achievedGoals.statBoost != null)
            {
                foreach (var weaponKvp in data.achievedGoals.statBoost)
                {
                    foreach (var statKvp in weaponKvp.Value)
                    {
                        foreach (var percentageKvp in statKvp.Value)
                        {
                            if (percentageKvp.Value) // 달성한 목표만
                            {
                                statBoostPoints += 1; // 각 스탯 강화 목표마다 1포인트
                            }
                        }
                    }
                }
            }
            
            // otherGoals에서 계산 (레벨 목표 등) - 새로운 구조: otherGoals[weaponId][goalType]
            if (data.achievedGoals.otherGoals != null)
            {
                foreach (var weaponKvp in data.achievedGoals.otherGoals)
                {
                    if (weaponKvp.Value != null)
                    {
                        foreach (var goalKvp in weaponKvp.Value)
                        {
                            if (goalKvp.Value) // 달성한 목표만
                            {
                                otherGoalsPoints += 1; // 레벨 목표 등
#if DEBUG
                                UnityEngine.Debug.Log($"[PlayerProficiency] CalculateFreePointsFromGoals: otherGoals에서 포인트 추가 - weaponId={weaponKvp.Key}, goalType={goalKvp.Key}, 포인트={otherGoalsPoints}");
#endif
                            }
                        }
                    }
                }
            }
            
            totalPoints = statBoostPoints + otherGoalsPoints;
            
#if DEBUG
            UnityEngine.Debug.Log($"[PlayerProficiency] CalculateFreePointsFromGoals: 총 자유 포인트={totalPoints} (statBoost={statBoostPoints}, otherGoals={otherGoalsPoints})");
#endif
            
            return totalPoints;
        }

        /// <summary>
        /// 자유 포인트 추가 (목표 달성 시 호출)
        /// 주의: achievedGoals에 저장되면 자동으로 계산되므로 여기서는 저장만 함
        /// </summary>
        public bool AddFreePoints(int amount)
        {
            // achievedGoals에서 자동으로 계산되므로 여기서는 저장만 함
            _dataManager.MarkDataModified();
            _dataManager.SaveData();
            return true;
        }

        /// <summary>
        /// 자유 포인트 사용 가능 여부 확인
        /// </summary>
        public bool CanUseFreePoints(int amount)
        {
            return GetFreePoints() >= amount;
        }

        /// <summary>
        /// 자유 포인트 사용
        /// 주의: achievedGoals에서 계산되므로, 사용한 포인트는 별도로 추적해야 함
        /// </summary>
        public bool UseFreePoints(int amount)
        {
            if (amount <= 0)
                return false;

            // TODO: 사용한 포인트를 별도로 추적하는 로직 필요
            // 현재는 achievedGoals에서 계산하므로, 사용한 포인트를 기록하는 필드가 필요할 수 있음
            // 일단은 사용 가능 여부만 확인
            if (!CanUseFreePoints(amount))
            {
                return false; // 포인트 부족
            }

            // TODO: 사용한 포인트 기록
            _dataManager.MarkDataModified();
            _dataManager.SaveData();
            return true;
        }

        /// <summary>
        /// 자유 포인트를 일반 스탯 포인트로 변환하여 사용
        /// WeaponProficiencySystem의 InvestStatPoint와 통합
        /// </summary>
        public bool InvestFreePointAsStatPoint(Item weapon, int statHash, int requiredPoints)
        {
            if (weapon == null || requiredPoints <= 0)
                return false;

            // 자유 포인트 확인
            if (!CanUseFreePoints(requiredPoints))
            {
                return false;
            }

            // 자유 포인트 사용
            if (!UseFreePoints(requiredPoints))
            {
                return false;
            }

            // WeaponProficiencySystem의 InvestStatPoint를 호출하여 스탯 투자
            // 이 부분은 PlayerProficiencySystem에서 통합 처리
            return true;
        }

        /// <summary>
        /// 자유 포인트 잔액 확인
        /// </summary>
        public int GetRemainingFreePoints()
        {
            return GetMaxFreePoints() - GetFreePoints();
        }
    }
}
