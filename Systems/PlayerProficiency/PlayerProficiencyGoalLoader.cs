using System;
using System.Collections.Generic;
using UnityEngine;
using GunMaster.Settings;
using Ducky.Sdk.Localizations;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 목표 정의 로더
    /// 목표 정의를 로드하고 관리합니다.
    /// </summary>
    public class PlayerProficiencyGoalLoader
    {
        /// <summary>
        /// 디버그 모드에서 목표값 조정 (1/1000로 적용)
        /// </summary>
        private static int AdjustTargetValueForDebug(int value)
        {
#if DEBUG
            if (ProficiencySettings.DevModeInstantLevelUp)
            {
                return value / 1000;
            }
#endif
            return value;
        }

        /// <summary>
        /// 기본 목표 정의 생성 (하드코딩)
        /// TODO: 나중에 JSON 파일에서 로드하도록 변경
        /// </summary>
        public static List<GoalDefinition> LoadDefaultGoals()
        {
            var goals = new List<GoalDefinition>();

            // 총 킬 수 목표 (총기 타입별)
            goals.AddRange(CreateKillGoals());
            
            // 총 헤드샷 수 목표 (총기 타입별)
            goals.AddRange(CreateHeadshotGoals());
            
            // 근접 공격 횟수 목표
            goals.AddRange(CreateMeleeAttackGoals());
            
            // 총 데미지 목표 (총기 타입별)
            goals.AddRange(CreateDamageGoals());

            return goals;
        }

        /// <summary>
        /// 킬 수 목표 생성
        /// </summary>
        private static List<GoalDefinition> CreateKillGoals()
        {
            var goals = new List<GoalDefinition>();

            // SMG: 6,600킬
            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_smg",
                name = L.UI.GoalNameKillMasterSmg,
                description = L.UI.GoalDescKillMasterSmg,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(6600),
                targetGunType = "SMG",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // AR, SHT: 5,250킬
            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_ar",
                name = L.UI.GoalNameKillMasterAr,
                description = L.UI.GoalDescKillMasterAr,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(5250),
                targetGunType = "AR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_sht",
                name = L.UI.GoalNameKillMasterSht,
                description = L.UI.GoalDescKillMasterSht,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(5250),
                targetGunType = "SHT",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // BR, SNP, MAG: 4,400킬
            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_br",
                name = L.UI.GoalNameKillMasterBr,
                description = L.UI.GoalDescKillMasterBr,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(4400),
                targetGunType = "BR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_snp",
                name = L.UI.GoalNameKillMasterSnp,
                description = L.UI.GoalDescKillMasterSnp,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(4400),
                targetGunType = "SNP",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_mag",
                name = L.UI.GoalNameKillMasterMag,
                description = L.UI.GoalDescKillMasterMag,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(4400),
                targetGunType = "MAG",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // PST, ARR, PWS, Melee: 2,600킬
            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_pst",
                name = L.UI.GoalNameKillMasterPst,
                description = L.UI.GoalDescKillMasterPst,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(2600),
                targetGunType = "PST",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_arr",
                name = L.UI.GoalNameKillMasterArr,
                description = L.UI.GoalDescKillMasterArr,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(2600),
                targetGunType = "ARR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_pws",
                name = L.UI.GoalNameKillMasterPws,
                description = L.UI.GoalDescKillMasterPws,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(2600),
                targetGunType = "PWS",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_kills_melee",
                name = L.UI.GoalNameKillMasterMelee,
                description = L.UI.GoalDescKillMasterMelee,
                goalType = GoalType.TotalKills,
                targetValue = AdjustTargetValueForDebug(2600),
                targetGunType = "Melee",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            return goals;
        }

        /// <summary>
        /// 헤드샷 수 목표 생성
        /// </summary>
        private static List<GoalDefinition> CreateHeadshotGoals()
        {
            var goals = new List<GoalDefinition>();

            // SNP, MAG, SHT: 2,500헤드샷
            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_snp",
                name = L.UI.GoalNameHeadshotMasterSnp,
                description = L.UI.GoalDescHeadshotMasterSnp,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(2500),
                targetGunType = "SNP",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_mag",
                name = L.UI.GoalNameHeadshotMasterMag,
                description = L.UI.GoalDescHeadshotMasterMag,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(2500),
                targetGunType = "MAG",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_sht",
                name = L.UI.GoalNameHeadshotMasterSht,
                description = L.UI.GoalDescHeadshotMasterSht,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(2500),
                targetGunType = "SHT",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // ARR, PWS, PST: 5,000헤드샷
            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_arr",
                name = L.UI.GoalNameHeadshotMasterArr,
                description = L.UI.GoalDescHeadshotMasterArr,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(5000),
                targetGunType = "ARR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_pws",
                name = L.UI.GoalNameHeadshotMasterPws,
                description = L.UI.GoalDescHeadshotMasterPws,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(5000),
                targetGunType = "PWS",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_pst",
                name = L.UI.GoalNameHeadshotMasterPst,
                description = L.UI.GoalDescHeadshotMasterPst,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(5000),
                targetGunType = "PST",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // AR, SMG, BR: 9,000헤드샷
            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_ar",
                name = L.UI.GoalNameHeadshotMasterAr,
                description = L.UI.GoalDescHeadshotMasterAr,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(9000),
                targetGunType = "AR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_smg",
                name = L.UI.GoalNameHeadshotMasterSmg,
                description = L.UI.GoalDescHeadshotMasterSmg,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(9000),
                targetGunType = "SMG",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_headshots_br",
                name = L.UI.GoalNameHeadshotMasterBr,
                description = L.UI.GoalDescHeadshotMasterBr,
                goalType = GoalType.TotalHeadshots,
                targetValue = AdjustTargetValueForDebug(9000),
                targetGunType = "BR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            return goals;
        }

        /// <summary>
        /// 근접 공격 횟수 목표 생성
        /// </summary>
        private static List<GoalDefinition> CreateMeleeAttackGoals()
        {
            var goals = new List<GoalDefinition>();

            goals.Add(new GoalDefinition
            {
                goalId = "total_melee_attacks",
                name = L.UI.GoalNameMeleeAttackMaster,
                description = L.UI.GoalDescMeleeAttackMaster,
                goalType = GoalType.TotalMeleeAttacks,
                targetValue = AdjustTargetValueForDebug(7777),
                targetGunType = "Melee",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            return goals;
        }

        /// <summary>
        /// 데미지 목표 생성
        /// </summary>
        private static List<GoalDefinition> CreateDamageGoals()
        {
            var goals = new List<GoalDefinition>();

            // SMG, AR, BR, SHT: 200,000 데미지
            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_smg",
                name = L.UI.GoalNameDamageMasterSmg,
                description = L.UI.GoalDescDamageMasterSmg,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(200000),
                maxDamageValue = AdjustTargetValueForDebug(250000),
                targetGunType = "SMG",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_ar",
                name = L.UI.GoalNameDamageMasterAr,
                description = L.UI.GoalDescDamageMasterAr,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(200000),
                maxDamageValue = AdjustTargetValueForDebug(250000),
                targetGunType = "AR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_br",
                name = L.UI.GoalNameDamageMasterBr,
                description = L.UI.GoalDescDamageMasterBr,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(200000),
                maxDamageValue = AdjustTargetValueForDebug(250000),
                targetGunType = "BR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_sht",
                name = L.UI.GoalNameDamageMasterSht,
                description = L.UI.GoalDescDamageMasterSht,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(200000),
                maxDamageValue = AdjustTargetValueForDebug(250000),
                targetGunType = "SHT",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // MAG, PWS, Melee: 150,000 데미지
            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_mag",
                name = L.UI.GoalNameDamageMasterMag,
                description = L.UI.GoalDescDamageMasterMag,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(150000),
                maxDamageValue = AdjustTargetValueForDebug(200000),
                targetGunType = "MAG",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_pws",
                name = L.UI.GoalNameDamageMasterPws,
                description = L.UI.GoalDescDamageMasterPws,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(150000),
                maxDamageValue = AdjustTargetValueForDebug(200000),
                targetGunType = "PWS",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_melee",
                name = L.UI.GoalNameDamageMasterMelee,
                description = L.UI.GoalDescDamageMasterMelee,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(150000),
                maxDamageValue = AdjustTargetValueForDebug(200000),
                targetGunType = "Melee",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // PST, ARR, SNP: 100,000 데미지
            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_pst",
                name = L.UI.GoalNameDamageMasterPst,
                description = L.UI.GoalDescDamageMasterPst,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(100000),
                maxDamageValue = AdjustTargetValueForDebug(150000),
                targetGunType = "PST",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_arr",
                name = L.UI.GoalNameDamageMasterArr,
                description = L.UI.GoalDescDamageMasterArr,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(100000),
                maxDamageValue = AdjustTargetValueForDebug(150000),
                targetGunType = "ARR",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_snp",
                name = L.UI.GoalNameDamageMasterSnp,
                description = L.UI.GoalDescDamageMasterSnp,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(100000),
                maxDamageValue = AdjustTargetValueForDebug(150000),
                targetGunType = "SNP",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // Rocket: 총 데미지 150,000 (중간 목표)
            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_rocket_150k",
                name = L.UI.GoalNameDamageMasterRocket150k,
                description = L.UI.GoalDescDamageMasterRocket150k,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(150000),
                maxDamageValue = AdjustTargetValueForDebug(200000),
                targetGunType = "Rocket",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // Rocket: 총 데미지 300,000 (최종 목표)
            goals.Add(new GoalDefinition
            {
                goalId = "total_damage_rocket_300k",
                name = L.UI.GoalNameDamageMasterRocket300k,
                description = L.UI.GoalDescDamageMasterRocket300k,
                goalType = GoalType.TotalDamage,
                targetValue = AdjustTargetValueForDebug(300000),
                maxDamageValue = AdjustTargetValueForDebug(400000),
                targetGunType = "Rocket",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            // Rocket: 공격 횟수 1,000회
            goals.Add(new GoalDefinition
            {
                goalId = "total_rocket_attacks",
                name = L.UI.GoalNameRocketAttackMaster,
                description = L.UI.GoalDescRocketAttackMaster,
                goalType = GoalType.TotalRocketAttacks,
                targetValue = AdjustTargetValueForDebug(1000),
                targetGunType = "Rocket",
                rewardFreePoints = 1,
                isRepeatable = false
            });

            return goals;
        }
    }
}
