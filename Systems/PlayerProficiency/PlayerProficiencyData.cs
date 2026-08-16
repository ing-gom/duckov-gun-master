using System;
using System.Collections.Generic;
using UnityEngine;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 데이터
    /// </summary>
    [Serializable]
    public class PlayerProficiencyData
    {
        // 데이터 버전 (마이그레이션용)
        public int dataVersion = 4; // achievedGoals 구조화로 버전 증가
        
        // 플레이어 식별자 (저장 슬롯 기반)
        public string playerId = ""; // 저장 슬롯 ID
        
        // 목표 달성 기록 (구조화된 형식)
        // stat_boost: 아이템 타입별 스탯 강화 목표
        //   - Key1: weaponId (TypeID 문자열)
        //   - Key2: statHash (문자열)
        //   - Key3: percentage (문자열, "40" 또는 "50")
        //   - Value: 달성 여부
        // 기타 목표: 레벨 목표 등 (예: "weapon_100_level_254": true)
        public AchievedGoalsData achievedGoals = new AchievedGoalsData();
        
        // 마일스톤 통계 (각 총기별 통계 및 최대 레벨, 스탯 강화 수치 포함)
        public PlayerMilestoneStats milestoneStats = new PlayerMilestoneStats();
        
        // 총기 타입별 최고 데미지 기록
        // Key: 총기 타입 (PST, AR, BR 등)
        // Value: 해당 타입의 최고 데미지 기록
        public Dictionary<string, MaxDamageRecord> maxDamageRecords = new Dictionary<string, MaxDamageRecord>();
    }

    /// <summary>
    /// 총기 타입별 최고 데미지 기록
    /// </summary>
    [Serializable]
    public class MaxDamageRecord
    {
        public string weaponType = ""; // 총기 타입 (PST, AR, BR 등)
        public string weaponUniqueId = ""; // 최고 데미지를 기록한 총기의 고유 ID
        public string weaponName = ""; // 최고 데미지를 기록한 총기의 이름
        public float maxDamage = 0f; // 최고 데미지 값 (소수점 포함)
        public string targetName = ""; // 타격한 몹의 이름 (또는 타입)
        public int targetId = 0; // 타격한 몹의 ID (선택적)
    }

    /// <summary>
    /// 개별 아이템별 마일스톤 통계
    /// 각 아이템 타입(TypeID)별로 통계를 집계
    /// </summary>
    [Serializable]
    public class ItemMilestoneStats
    {
        public string uniqueId = ""; // TypeID (문자열)
        public int itemId = 0; // 아이템 TypeID
        public string weaponType = ""; // 총기 타입 (PST, AR, BR 등) 또는 "Melee"
        
        // 누적 통계
        public int kills = 0; // 이 타입의 무기로 획득한 총 킬 수
        public int headshots = 0; // 이 타입의 무기로 획득한 총 헤드샷 수 (총기만)
        public int meleeAttacks = 0; // 이 타입의 무기로 획득한 총 일반 공격 횟수 (근접무기만)
        public int damage = 0; // 이 타입의 무기로 입힌 총 데미지
        public int rocketAttacks = 0; // 이 타입의 무기로 발사한 총 공격 횟수 (로켓만)
        
        // 최대 달성 정보
        public int maxLevel = 0; // 이 타입의 무기로 달성한 최대 레벨
        public Dictionary<int, float> maxStatBoosts = new Dictionary<int, float>(); // 각 스탯의 최대 강화 수치 (Key: statHash, Value: 최대 강화 비율)
    }

    /// <summary>
    /// 플레이어 전체 마일스톤 통계
    /// </summary>
    [Serializable]
    public class PlayerMilestoneStats
    {
        // 개별 아이템 타입별 통계 저장 (TypeID를 키로 사용)
        // Key: TypeID (문자열)
        // Value: 해당 타입의 통계
        public Dictionary<string, ItemMilestoneStats> itemStats = new Dictionary<string, ItemMilestoneStats>();
    }

    /// <summary>
    /// 목표 정의
    /// </summary>
    [Serializable]
    public class GoalDefinition
    {
        public string goalId;             // 목표 고유 ID
        public string name;               // 목표 이름 (로컬라이제이션 키)
        public string description;         // 목표 설명 (로컬라이제이션 키)
        public GoalType goalType;         // 목표 타입
        public int targetValue;           // 목표 값
        public string targetWeaponId;     // 대상 총기 ID (null이면 모든 총기)
        public string targetGunType;      // 대상 총기 분류 (null이면 모든 총기)
        public int targetStatHash;       // 대상 스탯 해시 (스탯 강화 목표일 때)
        public float targetStatBoost;     // 목표 스탯 강화 비율 (50%, 60% 등)
        public int rewardFreePoints;      // 보상 자유 포인트
        public bool isRepeatable;          // 반복 가능 여부
        public int? maxDamageValue;       // 최대 데미지 값 (옵셔널, TotalDamage 목표용)
    }

    /// <summary>
    /// 목표 달성 기록 데이터 (구조화된 형식)
    /// </summary>
    [Serializable]
    public class AchievedGoalsData
    {
        // 아이템 타입별 스탯 강화 목표
        // Key1: weaponId (TypeID 문자열)
        // Key2: statHash (문자열)
        // Key3: percentage (문자열, "40" 또는 "50")
        // Value: 달성 여부
        public Dictionary<string, Dictionary<string, Dictionary<string, bool>>> statBoost = new Dictionary<string, Dictionary<string, Dictionary<string, bool>>>();
        
        // 기타 목표 (레벨 목표, 마일스톤 목표 등)
        // Key1: weaponId (TypeID 문자열) 또는 weaponType (PST, AR 등)
        // Key2: goalType (예: "weapon_100_level", "total_kills" 등)
        // Value: 달성 여부
        public Dictionary<string, Dictionary<string, bool>> otherGoals = new Dictionary<string, Dictionary<string, bool>>();
    }

    /// <summary>
    /// 목표 타입
    /// </summary>
    public enum GoalType
    {
        WeaponLevel100,          // 총기 100레벨 달성
        WeaponLevel101,          // 총기 101레벨 달성 (새로운 시작)
        WeaponLevel120,          // 총기 120레벨 달성
        StatBoost50,             // 스탯 50% 강화 달성 (총기/근접무기)
        StatBoost40,             // 스탯 40% 강화 달성 (근접무기)
        TotalKills,              // 총 킬 수
        TotalHeadshots,          // 총 헤드샷 수
        TotalMeleeAttacks,       // 총 근접 공격 횟수
        TotalRocketAttacks,      // 총 로켓 공격 횟수
        TotalDamage,             // 총 데미지
        PerfectKillCount,         // 퍼펙트 킬 수
        WeaponTypeMastery        // 총기 분류별 마스터리
    }
}
