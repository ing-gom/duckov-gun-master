using System;
using System.Collections;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using Duckov;
using Duckov.Utilities;
using GunMaster.Helpers;
using GunMaster.Systems;

namespace GunMaster.Systems.PlayerProficiency
{
    /// <summary>
    /// 플레이어 귀속 숙련도 메인 시스템
    /// 모든 하위 시스템을 통합하고 게임 이벤트를 구독합니다.
    /// </summary>
    public class PlayerProficiencySystem
    {
        private static PlayerProficiencySystem? _instance;
        public static PlayerProficiencySystem Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new PlayerProficiencySystem();
                }
                return _instance;
            }
        }

        private PlayerProficiencyDataManager _dataManager;
        private PlayerProficiencyGoalSystem _goalSystem;
        private PlayerProficiencyMilestoneTracker _milestoneTracker;
        private PlayerProficiencyXPBonusSystem _xpBonusSystem;
        private PlayerProficiencyMaxDamageTracker _maxDamageTracker;
        private PlayerProficiencyFreePointSystem _freePointSystem;

        private bool _isInitialized = false;
        private bool _isSubscribed = false;

        private PlayerProficiencySystem()
        {
            _dataManager = PlayerProficiencyDataManager.Instance;
            _goalSystem = new PlayerProficiencyGoalSystem(_dataManager);
            _milestoneTracker = new PlayerProficiencyMilestoneTracker(_dataManager);
            _xpBonusSystem = new PlayerProficiencyXPBonusSystem(_dataManager);
            _maxDamageTracker = new PlayerProficiencyMaxDamageTracker(_dataManager);
            _freePointSystem = new PlayerProficiencyFreePointSystem(_dataManager);
        }

        /// <summary>
        /// 시스템 초기화 및 이벤트 구독
        /// </summary>
        public void Initialize()
        {
            if (_isInitialized)
                return;

            try
            {
                // 데이터 매니저 초기화
                _dataManager.Initialize();

                // 목표 시스템 초기화
                _goalSystem.Initialize();

                // 이벤트 구독
                SubscribeToEvents();

                _isInitialized = true;

#if DEBUG
                Debug.Log("[PlayerProficiency] 시스템 초기화 완료");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 초기화 오류: {ex}");
            }
        }

        /// <summary>
        /// 이벤트 구독
        /// </summary>
        private void SubscribeToEvents()
        {
            if (_isSubscribed)
                return;

            try
            {
                // Health 이벤트 구독
                Health.OnHurt += OnEnemyHurt;
                Health.OnDead += OnEnemyKilled;

                // 씬 초기화 이벤트 구독
                SceneLoader.onAfterSceneInitialize += OnSceneInitialize;

                // WeaponProficiencySystem의 레벨업 감지를 위해 패치 필요
                // 일단 이벤트 기반으로 처리

                _isSubscribed = true;

#if DEBUG
                Debug.Log("[PlayerProficiency] 이벤트 구독 완료");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 이벤트 구독 오류: {ex}");
            }
        }

        /// <summary>
        /// 이벤트 구독 해제
        /// </summary>
        private void UnsubscribeFromEvents()
        {
            if (!_isSubscribed)
                return;

            try
            {
                Health.OnHurt -= OnEnemyHurt;
                Health.OnDead -= OnEnemyKilled;
                SceneLoader.onAfterSceneInitialize -= OnSceneInitialize;

                _isSubscribed = false;

#if DEBUG
                Debug.Log("[PlayerProficiency] 이벤트 구독 해제 완료");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 이벤트 구독 해제 오류: {ex}");
            }
        }

        /// <summary>
        /// 적이 데미지를 받았을 때 호출
        /// </summary>
        private void OnEnemyHurt(Health health, DamageInfo damageInfo)
        {
            try
            {
                // 플레이어가 공격한 것인지 확인
                if (damageInfo.fromCharacter == null || !damageInfo.fromCharacter.IsMainCharacter)
                    return;

                int weaponItemId = damageInfo.fromWeaponItemID;
                if (weaponItemId <= 0 || !GunHelper.IsWeapon(weaponItemId))
                    return;

                // 현재 장착된 무기 확인
                var player = CharacterMainControl.Main;
                Item? currentWeapon = player?.CurrentHoldItemAgent?.Item;

                if (currentWeapon == null || currentWeapon.TypeID != weaponItemId || !GunHelper.IsWeapon(currentWeapon))
                    return;

                string? weaponType = GunHelper.GetWeaponType(currentWeapon);
                bool isMelee = GunHelper.IsMeleeWeapon(currentWeapon);
                bool isHeadshot = damageInfo.critRate >= 0.99f;

                // 경험치 컨텍스트 설정 (패치에서 사용)
                Patches.PlayerProficiencyPatches.SetXPContext(currentWeapon, isHeadshot, false);

                // 데미지 추적
                _milestoneTracker.TrackDamage(currentWeapon, weaponItemId, damageInfo.finalDamage);

                // 최고 데미지 기록 업데이트
                string targetName = GetTargetName(health);
                int targetId = health.GetInstanceID();
                _maxDamageTracker.UpdateMaxDamageRecord(currentWeapon, damageInfo.finalDamage, targetName, targetId);

                // 헤드샷 추적 (총기만, 근접무기 제외)
                if (isHeadshot && !isMelee)
                {
                    _milestoneTracker.TrackHeadshot(currentWeapon, weaponItemId);
                }

                // 근접 공격 추적 (근접무기만, 킬이 아닌 경우)
                if (isMelee && !isHeadshot)
                {
                    _milestoneTracker.TrackMeleeAttack(currentWeapon, weaponItemId);
                }

                // 마일스톤 목표 확인 (실제 사용된 무기 전달)
                if (!string.IsNullOrEmpty(weaponType))
                {
                    _goalSystem.CheckMilestoneGoals(weaponType, currentWeapon);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] OnEnemyHurt 오류: {ex}");
            }
        }

        /// <summary>
        /// 적이 죽었을 때 호출
        /// </summary>
        private void OnEnemyKilled(Health health, DamageInfo damageInfo)
        {
            try
            {
                // 플레이어가 공격한 것인지 확인
                if (damageInfo.fromCharacter == null || !damageInfo.fromCharacter.IsMainCharacter)
                    return;

                int weaponItemId = damageInfo.fromWeaponItemID;
                if (weaponItemId <= 0 || !GunHelper.IsWeapon(weaponItemId))
                    return;

                // 현재 장착된 무기 확인
                var player = CharacterMainControl.Main;
                Item? currentWeapon = player?.CurrentHoldItemAgent?.Item;

                if (currentWeapon == null || currentWeapon.TypeID != weaponItemId || !GunHelper.IsWeapon(currentWeapon))
                    return;

                string? weaponType = GunHelper.GetWeaponType(currentWeapon);
                bool isHeadshotKill = damageInfo.critRate >= 0.99f;

                // 경험치 컨텍스트 설정 (패치에서 사용)
                Patches.PlayerProficiencyPatches.SetXPContext(currentWeapon, isHeadshotKill, true);

                // 킬 수 추적
                _milestoneTracker.TrackKill(currentWeapon, weaponItemId);

                // 마일스톤 목표 확인 (실제 사용된 무기 전달)
                if (!string.IsNullOrEmpty(weaponType))
                {
                    _goalSystem.CheckMilestoneGoals(weaponType, currentWeapon);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] OnEnemyKilled 오류: {ex}");
            }
        }

        /// <summary>
        /// 씬 초기화 후 호출
        /// </summary>
        private void OnSceneInitialize(SceneLoadingContext context)
        {
            try
            {
                // 현재 씬이 베이스 씬인지 확인
                bool isBaseScene = IsBaseScene();
                
                // 데이터 캐시 무효화 (슬롯 변경 시)
                _dataManager.InvalidateCache();
                
                // 데이터 재로드 (슬롯 변경 또는 씬 변경 시 저장된 데이터를 다시 로드)
                var data = _dataManager.LoadData();
                
                // 베이스 씬 진입 시 데이터가 없으면 초기화
                if (isBaseScene && data != null)
                {
#if DEBUG
                    bool isNewlyCreated = _dataManager.IsNewlyCreated();
                    int itemStatsCount = data.milestoneStats?.itemStats?.Count ?? 0;
                    int achievedGoalsCount = CountAchievedGoals(data);
                    Debug.Log($"[PlayerProficiency] 베이스 씬 진입 - isNewlyCreated={isNewlyCreated}, itemStatsCount={itemStatsCount}, achievedGoalsCount={achievedGoalsCount}");
#endif
                    
                    // 데이터가 새로 생성되었거나 비어있는 경우 인벤토리에서 초기값 설정
                    if (_dataManager.IsNewlyCreated())
                    {
#if DEBUG
                        Debug.Log("[PlayerProficiency] 새로 생성된 데이터 감지, 플레이어 준비 대기 후 초기화 시작");
#endif
                        // 플레이어가 준비될 때까지 대기하는 코루틴 시작
                        CoroutineHelper.StartCoroutine(WaitForPlayerAndInitialize(data));
                    }
                    else
                    {
#if DEBUG
                        Debug.Log($"[PlayerProficiency] 기존 데이터 사용 (새로 생성되지 않음) - itemStatsCount={itemStatsCount}, achievedGoalsCount={achievedGoalsCount}");
#endif
                    }
                }
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] 씬 초기화 후 데이터 재로드 완료 (베이스 씬: {isBaseScene})");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] OnSceneInitialize 오류: {ex}");
            }
        }

        /// <summary>
        /// 플레이어가 준비될 때까지 대기한 후 데이터 초기화
        /// </summary>
        private IEnumerator WaitForPlayerAndInitialize(PlayerProficiencyData data)
        {
            const int maxRetries = 30; // 최대 3초 대기 (0.1초 * 30)
            int retryCount = 0;

            while (retryCount < maxRetries)
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem != null)
                {
                    // 플레이어가 준비되었으므로 초기화 실행
#if DEBUG
                    int beforeInitItemStatsCount = data.milestoneStats?.itemStats?.Count ?? 0;
                    int beforeInitAchievedGoalsCount = CountAchievedGoals(data);
                    Debug.Log($"[PlayerProficiency] WaitForPlayerAndInitialize - 초기화 전 데이터: itemStatsCount={beforeInitItemStatsCount}, achievedGoalsCount={beforeInitAchievedGoalsCount}");
#endif
                    
                    _dataManager.InitializeDataFromInventory(data);
                    
#if DEBUG
                    int afterInitItemStatsCount = data.milestoneStats?.itemStats?.Count ?? 0;
                    int afterInitAchievedGoalsCount = CountAchievedGoals(data);
                    Debug.Log($"[PlayerProficiency] 베이스 씬 진입 시 데이터 초기화 완료 (재시도 횟수: {retryCount}) - 초기화 후: itemStatsCount={afterInitItemStatsCount}, achievedGoalsCount={afterInitAchievedGoalsCount}");
                    
                    if (afterInitItemStatsCount == 0 && beforeInitItemStatsCount == 0)
                    {
                        Debug.LogWarning("[PlayerProficiency] 초기화 후에도 아이템 통계가 비어있습니다! 인벤토리에 무기가 없거나 초기화에 실패했을 수 있습니다.");
                    }
#endif
                    yield break;
                }

                // 0.1초 대기 후 재시도
                yield return new WaitForSeconds(0.1f);
                retryCount++;
            }

            // 최대 재시도 횟수에 도달했지만 플레이어가 준비되지 않음
#if DEBUG
            Debug.LogWarning($"[PlayerProficiency] 플레이어가 준비되지 않아 데이터 초기화를 건너뜁니다. (최대 재시도 횟수: {maxRetries})");
#endif
        }

        /// <summary>
        /// 현재 씬이 베이스 씬인지 확인
        /// </summary>
        private bool IsBaseScene()
        {
            // 씬 이름 부분 매칭 대신 SceneHelper 사용 (전투맵 오판 방지)
            return SceneHelper.IsBaseScene();
        }

        /// <summary>
        /// 레벨업 감지 (WeaponProficiencySystem에서 호출)
        /// </summary>
        public void OnWeaponLevelUp(Item weapon, int newLevel, int oldLevel)
        {
            try
            {
                if (weapon == null)
                    return;

                // 최고 레벨 업데이트
                _xpBonusSystem.UpdateMaxLevel(weapon, newLevel);

                // 레벨 기반 목표 확인
                _goalSystem.CheckLevelGoals(weapon, newLevel, oldLevel);
                
                // 데이터가 수정되었음을 표시 (새로 생성된 빈 데이터가 아님)
                _dataManager.MarkDataModified();
                
                // 레벨업 시 즉시 저장 (중요한 이벤트)
                _dataManager.SaveData();
                
#if DEBUG
                Debug.Log($"[PlayerProficiency] 레벨업 처리 완료: {weapon.TypeID} 레벨 {oldLevel} -> {newLevel}");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] OnWeaponLevelUp 오류: {ex}");
            }
        }

        /// <summary>
        /// 스탯 투자 시 호출 (WeaponProficiencySystem에서 호출)
        /// </summary>
        public void OnStatInvested(Item weapon, int statHash, float currentBoostPercent)
        {
            try
            {
                if (weapon == null)
                    return;

                // 스탯 강화 목표 확인
                _goalSystem.CheckStatBoostGoal(weapon, statHash, currentBoostPercent);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] OnStatInvested 오류: {ex}");
            }
        }

        /// <summary>
        /// 경험치 보너스 적용 (WeaponProficiencySystem에서 호출)
        /// </summary>
        public int ApplyXPBonus(Item weapon, int baseXP, int currentLevel, bool isHeadshot, bool isKill)
        {
            try
            {
                if (weapon == null)
                    return baseXP;

                return _xpBonusSystem.CalculateXPWithBonus(weapon, baseXP, currentLevel, isHeadshot, isKill);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] ApplyXPBonus 오류: {ex}");
                return baseXP;
            }
        }

        /// <summary>
        /// 경험치 보너스 시스템 가져오기
        /// </summary>
        public PlayerProficiencyXPBonusSystem GetXPBonusSystem()
        {
            return _xpBonusSystem;
        }

        /// <summary>
        /// 타겟 이름 가져오기
        /// </summary>
        private string GetTargetName(Health health)
        {
            try
            {
                if (health == null)
                    return "";

                var character = health.TryGetCharacter();
                if (character == null)
                    return "";

                if (character.characterPreset != null)
                {
                    return character.characterPreset.DisplayName ?? "";
                }

                return "";
            }
            catch
            {
                return "";
            }
        }

        /// <summary>
        /// 시스템 정리
        /// </summary>
        public void Cleanup()
        {
            try
            {
                UnsubscribeFromEvents();
                _isInitialized = false;

#if DEBUG
                Debug.Log("[PlayerProficiency] 시스템 정리 완료");
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlayerProficiency] 정리 오류: {ex}");
            }
        }

        /// <summary>
        /// 자유 포인트 시스템 가져오기
        /// </summary>
        public PlayerProficiencyFreePointSystem GetFreePointSystem()
        {
            return _freePointSystem;
        }

        /// <summary>
        /// 목표 시스템 가져오기
        /// </summary>
        public PlayerProficiencyGoalSystem GetGoalSystem()
        {
            return _goalSystem;
        }

        /// <summary>
        /// 마일스톤 추적 시스템 가져오기
        /// </summary>
        public PlayerProficiencyMilestoneTracker GetMilestoneTracker()
        {
            return _milestoneTracker;
        }

        /// <summary>
        /// 최고 데미지 추적 시스템 가져오기
        /// </summary>
        public PlayerProficiencyMaxDamageTracker GetMaxDamageTracker()
        {
            return _maxDamageTracker;
        }

        /// <summary>
        /// 달성한 목표 개수 계산 (디버그용)
        /// </summary>
        private int CountAchievedGoals(PlayerProficiencyData data)
        {
            if (data?.achievedGoals == null)
                return 0;
            
            int count = 0;
            
            // statBoost 목표 개수
            if (data.achievedGoals.statBoost != null)
            {
                foreach (var weaponKvp in data.achievedGoals.statBoost)
                {
                    foreach (var statKvp in weaponKvp.Value)
                    {
                        count += statKvp.Value.Count;
                    }
                }
            }
            
            // otherGoals 개수
            if (data.achievedGoals.otherGoals != null)
            {
                foreach (var weaponKvp in data.achievedGoals.otherGoals)
                {
                    if (weaponKvp.Value != null)
                    {
                        count += weaponKvp.Value.Count;
                    }
                }
            }
            
            return count;
        }
    }
}
