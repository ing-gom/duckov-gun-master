using Ducky.Sdk.ModBehaviours;
using Ducky.Sdk.GameApis;
using UnityEngine;
using Duckov;
using Duckov.Modding;
using Duckov.Options;
using GunMaster.Systems;
using GunMaster.Systems.PlayerProficiency;
using GunMaster.Patches;
using GunMaster.UI;
using GunMaster.Settings;
using GunMaster.Helpers;
using ItemStatsSystem;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Duckov.UI;
using Saves;

namespace GunMaster
{
    /// <summary>
    /// GunMaster 모드 메인 클래스
    /// 총기 숙련도 시스템: 경험치를 획득하여 숙련도를 증가시키고, 능력치를 향상시키는 모드
    /// </summary>
    public class ModBehaviour : ModBehaviourBase
    {
        private WeaponProficiencySystem? _proficiencySystem;
        private PlayerProficiencySystem? _playerProficiencySystem;
        private GameObject? _playerProficiencyWindowObj;
        
        // 씬 스캔 관련
        private GameObject? _cachedTrophyBuilding = null; // 캐시된 트로피 건물 (SpecialAttachment_Jeff)
        private bool _jeffIntegrationAttempted = false; // Jeff 통합 시도 여부
        private float _nextJeffIntegrationAttempt = 0f; // 다음 Jeff 통합 시도 시간
        private const float JEFF_INTEGRATION_INTERVAL = 5f; // Jeff 통합 시도 간격 (초)
        
        /// <summary>
        /// 플레이어 귀속 숙련도 창 생성 (Canvas 기반)
        /// </summary>
        private void CreatePlayerProficiencyWindow()
        {
            if (_playerProficiencyWindowObj != null)
                return;
            
            try
            {
                _playerProficiencyWindowObj = new GameObject("PlayerProficiencyWindow");
                _playerProficiencyWindowObj.AddComponent<PlayerProficiencyWindowCanvas>();
                DontDestroyOnLoad(_playerProficiencyWindowObj);
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] CreatePlayerProficiencyWindow 오류: {ex}");
#endif
            }
        }
        private SystemLanguage _lastKnownLanguage = SystemLanguage.Unknown;
        private bool _wasInBaseScene = false; // 이전 씬이 Base 씬이었는지 추적
        
        // ModInfo 저장 (Setup 메서드에서 설정됨)
        private static Duckov.Modding.ModInfo? _savedModInfo = null;
        
        // 화면 메시지 관련
        private Queue<ScreenMessage> _messageQueue = new Queue<ScreenMessage>();
        private ScreenMessage? _currentMessage = null;
        private const float MESSAGE_DURATION = 3.0f; // 메시지 표시 시간 (초)
        
        /// <summary>
        /// 화면 메시지 데이터
        /// </summary>
        private class ScreenMessage
        {
            public string Text { get; set; }
            public Color Color { get; set; }
            public float DisplayTime { get; set; }
            public float StartTime { get; set; }
            
            public ScreenMessage(string text, Color color, float displayTime)
            {
                Text = text;
                Color = color;
                DisplayTime = displayTime;
                StartTime = Time.time;
            }
        }

        /// <summary>
        /// Awake - MonoBehaviour가 활성화될 때마다 호출 (씬 변경 시에도 호출됨)
        /// NumericalStats 모드처럼 여기서 설정을 로드하여 씬 변경 후에도 설정이 로드되도록 함
        /// </summary>
        private void Awake()
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ModBehaviour Awake");
#endif
                // 설정 로드 (씬 변경 시에도 다시 로드됨)
                LoadSettings();
                
                // 설정 탭 추가 플래그 리셋 (씬 변경 시 UI가 재생성되므로 탭을 다시 추가할 수 있도록)
                ProficiencySettings.ResetSettingsTabFlag();
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] Awake 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }

        /// <summary>
        /// 모드가 활성화될 때 호출
        /// </summary>
        protected override void ModEnabled()
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] 모드 활성화");
#endif

                // 로컬라이제이션 헬퍼 초기화 (언어 감지 및 로컬라이제이션 로드)
                StatLocalizationHelper.Initialize();
                
                // 현재 언어 초기화
                try
                {
                    _lastKnownLanguage = SodaCraft.Localizations.LocalizationManager.CurrentLanguage;
                }
                catch
                {
                    _lastKnownLanguage = Application.systemLanguage;
                }
                
                // 숙련도 시스템 초기화
                _proficiencySystem = WeaponProficiencySystem.Instance;
                _proficiencySystem.Initialize();

                // 플레이어 귀속 숙련도 시스템 초기화
                _playerProficiencySystem = PlayerProficiencySystem.Instance;
                _playerProficiencySystem.Initialize();
                
                // 게임 시작 시 데이터 로드 (지연 로드 - SavesSystem 준비 대기)
                StartCoroutine(DelayedInitialDataLoad());
                
                // 플레이어 귀속 숙련도 패치 적용
                PlayerProficiencyPatches.ApplyPatches();
                
                // InteractableBase 패치 적용 (SpecialAttachment_Jeff 상호작용 옵션 추가)
                Patches.InteractableBasePatch.ApplyPatches();

                // UI 표시 시스템 초기화 (아이템 이름에 숙련도 표시만 활성화)
                WeaponProficiencyUIDisplay.Instance.Initialize();
                
                // Harmony 패치 적용 (ItemDisplay.Setup/Refresh 후킹)
                InventoryBadgePatches.ApplyPatches();
                
                // ItemOperationMenu 패치 적용
                Patches.ItemOperationMenuPatches.ApplyPatches();
                
                // ModBehaviour.Setup 패치 적용 (ModInfo 저장)
                Patches.ModBehaviourSetupPatch.ApplyPatches();
                
                // OptionsPanel 패치 적용 (설정 UI 추가)
                Patches.OptionsPanelPatches.ApplyPatches();
                
                // ProficiencyStatWindow 초기화
                UI.ProficiencyStatWindow.Instance.Initialize();
                
                // Health.OnHurt 이벤트 구독 (플레이어 피격 시 스텟창 닫기)
                Health.OnHurt += OnPlayerHurt;
                
                // ModInfo를 리플렉션으로 찾아서 ProficiencySettings에 저장
                // ModInfo는 나중에 AddKeyBindingUI에서 사용됨
                Duckov.Modding.ModInfo? modInfo = null;
                try
                {
                    // ModInfo를 속성 또는 필드로 찾기 시도
                    var modInfoProperty = typeof(ModBehaviourBase).GetProperty("ModInfo", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    System.Reflection.PropertyInfo? modInfoProp = modInfoProperty;
                    
                    // 속성을 찾지 못하면 필드로 시도
                    if (modInfoProp == null)
                    {
                        var modInfoField = typeof(ModBehaviourBase).GetField("ModInfo", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        if (modInfoField != null)
                        {
                            var modInfoValue = modInfoField.GetValue(this);
                            if (modInfoValue is Duckov.Modding.ModInfo info)
                            {
                                modInfo = info;
                            }
                        }
                    }
                    else
                    {
                        var modInfoValue = modInfoProp.GetValue(this);
                        if (modInfoValue is Duckov.Modding.ModInfo info)
                        {
                            modInfo = info;
                        }
                    }
                    
                    // ProficiencySettings에 ModInfo 저장
                    if (modInfo != null)
                    {
                        ProficiencySettings.SetModInfo(modInfo.Value);
                    }
                }
                catch (System.Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] ModInfo 저장 실패: {ex.Message}");
#endif
                }
                
                // ProficiencySettings 초기화
                ProficiencySettings.Init(modInfo);
#if DEBUG
                if (modInfo != null)
                {
                    UnityEngine.Debug.Log("[GunMaster] ModBehaviour: ProficiencySettings 초기화 완료 (ModInfo 포함)");
                }
                else
                {
                    UnityEngine.Debug.LogWarning("[GunMaster] ModBehaviour: ProficiencySettings 초기화 완료 (ModInfo 없음)");
                }
#endif
                
                // WeaponProficiencyBarView를 GameplayUIManager에 등록 (View 시스템 통합)
                // GameplayUIManager가 준비될 때까지 대기 후 등록
                StartCoroutine(RegisterProficiencyBarViewCoroutine());
                
                // 경험치 바 업데이트 코루틴 시작
                StartCoroutine(UpdateProficiencyBarCoroutine());
                
                // 배치 저장 코루틴 시작
                StartCoroutine(BatchSaveCoroutine());
                
                // 게임 저장 시점에 맞춰 데이터 저장 (씬 변경 전, 게임 종료 시)
                SubscribeToGameSaveEvents();

#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] 모드 초기화 완료");
                UnityEngine.Debug.Log("[GunMaster] 키보드 단축키:");
                UnityEngine.Debug.Log("[GunMaster]   9: 모든 숙련도 데이터 초기화");
                UnityEngine.Debug.Log("[GunMaster]   0: 근접 무기 데이터만 초기화 (테스트용)");
#endif
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ModEnabled 오류: {ex}");
#endif
            }
        }
        

        /// <summary>
        /// 화면에 경험치 증가량 표시 (OnGUI)
        /// </summary>
        private void OnGUI()
        {
            try
            {
                // 스탯 분배 UI 창을 먼저 렌더링 (NotificationText가 위에 표시되도록)
                ProficiencyStatWindow.Instance.OnGUI();
                
                // WeaponProficiencyUIDisplay의 화면 표시 메서드 호출
                WeaponProficiencyUIDisplay.Instance.OnGUI();
                
                // 플레이어 귀속 숙련도 창은 Canvas 기반이므로 OnGUI에서 호출하지 않음
                
                // 화면 메시지 표시
                DrawScreenMessage();
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] OnGUI 오류 (무시됨): {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 화면 메시지를 그립니다
        /// </summary>
        private void DrawScreenMessage()
        {
            if (_currentMessage == null)
            {
                // 다음 메시지 표시
                if (_messageQueue.Count > 0)
                {
                    _currentMessage = _messageQueue.Dequeue();
                }
                else
                {
                    return;
                }
            }
            
            // 메시지 표시 시간 확인
            float elapsed = Time.time - _currentMessage.StartTime;
            if (elapsed >= _currentMessage.DisplayTime)
            {
                _currentMessage = null;
                return;
            }
            
            // 메시지 스타일 설정
            GUIStyle messageStyle = new GUIStyle(GUI.skin.label);
            messageStyle.fontSize = 24;
            messageStyle.fontStyle = FontStyle.Bold;
            messageStyle.alignment = TextAnchor.MiddleCenter;
            messageStyle.normal.textColor = _currentMessage.Color;
            
            // 메시지 위치 (화면 상단 중앙)
            float messageWidth = 600f;
            float messageHeight = 60f;
            Rect messageRect = new Rect(
                (Screen.width - messageWidth) / 2f,
                50f, // 화면 상단에서 50픽셀 아래
                messageWidth,
                messageHeight
            );
            
            // 배경 박스 (반투명)
            Color backgroundColor = new Color(0f, 0f, 0f, 0.7f);
            Texture2D bgTexture = new Texture2D(1, 1);
            bgTexture.SetPixel(0, 0, backgroundColor);
            bgTexture.Apply();
            GUI.DrawTexture(messageRect, bgTexture);
            
            // 메시지 텍스트
            GUI.Label(messageRect, _currentMessage.Text, messageStyle);
        }
        
        /// <summary>
        /// 화면에 메시지를 표시합니다
        /// </summary>
        /// <param name="message">표시할 메시지</param>
        /// <param name="color">메시지 색상</param>
        /// <param name="duration">표시 시간 (초, 기본값 3초)</param>
        public void ShowScreenMessage(string message, Color color, float duration = MESSAGE_DURATION)
        {
            if (string.IsNullOrEmpty(message))
                return;
                
            _messageQueue.Enqueue(new ScreenMessage(message, color, duration));
        }
        
        /// <summary>
        /// 화면에 성공 메시지를 표시합니다
        /// </summary>
        /// <param name="message">표시할 메시지</param>
        public void ShowSuccessMessage(string message)
        {
            ShowScreenMessage(message, Color.green, MESSAGE_DURATION);
        }
        
        /// <summary>
        /// 화면에 실패 메시지를 표시합니다
        /// </summary>
        /// <param name="message">표시할 메시지</param>
        public void ShowErrorMessage(string message)
        {
            ShowScreenMessage(message, Color.red, MESSAGE_DURATION * 1.5f); // 실패 메시지는 더 오래 표시
        }

        /// <summary>
        /// 모드가 비활성화될 때 호출
        /// </summary>
        protected override void ModDisabled()
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] 모드 비활성화");
#endif

                // 시스템 정리
                if (_proficiencySystem != null)
                {
                    _proficiencySystem.Cleanup();
                }
                // 플레이어 귀속 숙련도 시스템 정리
                if (_playerProficiencySystem != null)
                {
                    _playerProficiencySystem.Cleanup();
                }
                
                // 플레이어 귀속 숙련도 패치 제거
                PlayerProficiencyPatches.RemovePatches();

                // InteractableBase 패치 제거 (모드를 꺼도 후킹이 남지 않도록)
                Patches.InteractableBasePatch.RemovePatches();

                // UI 표시 시스템 정리
                WeaponProficiencyUIDisplay.Instance.Cleanup();

                // Harmony 패치 제거
                InventoryBadgePatches.RemovePatches();
                
                // ItemOperationMenu 패치 정리
                Patches.ItemOperationMenuPatches.RemovePatches();
                
                // ModBehaviour.Setup 패치 정리
                Patches.ModBehaviourSetupPatch.RemovePatches();
                
                // OptionsPanel 패치 정리
                Patches.OptionsPanelPatches.RemovePatches();
                
                // 설정 정리
                ProficiencySettings.Clear();
                
                // ProficiencyStatWindow 정리
                UI.ProficiencyStatWindow.Instance.Cleanup();
                
                // Health.OnHurt 이벤트 구독 해제
                Health.OnHurt -= OnPlayerHurt;
                
                // 게임 저장 이벤트 구독 해제
                UnsubscribeFromGameSaveEvents();

                // 최종 데이터 저장 (강제 저장)
                var dataManager = WeaponProficiencyDataManager.Instance;
                dataManager.SaveData(force: true);
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] ModDisabled 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 게임 저장 시점에 맞춰 데이터 저장 이벤트 구독
        /// </summary>
        private void SubscribeToGameSaveEvents()
        {
            try
            {
                // 씬 로딩 시작 전 저장 (Base로 돌아갈 때, 메인 메뉴로 돌아갈 때 등)
                SceneLoader.onStartedLoadingScene += OnSceneStartedLoading;
                
                // 씬 초기화 후 저장 슬롯 변경 확인 및 데이터 재로드
                SceneLoader.onAfterSceneInitialize += OnSceneInitialized;
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] 게임 저장 이벤트 구독 완료");
                UnityEngine.Debug.Log("[GunMaster]   - SceneLoader.onStartedLoadingScene 구독됨");
                UnityEngine.Debug.Log("[GunMaster]   - SceneLoader.onAfterSceneInitialize 구독됨");
#endif
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 게임 저장 이벤트 구독 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 게임 저장 이벤트 구독 해제
        /// </summary>
        private void UnsubscribeFromGameSaveEvents()
        {
            try
            {
                SceneLoader.onStartedLoadingScene -= OnSceneStartedLoading;
                SceneLoader.onAfterSceneInitialize -= OnSceneInitialized;
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] 게임 저장 이벤트 구독 해제 오류 (무시됨): {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 현재 씬이 base 기지인지 확인
        /// </summary>
        private bool IsBaseScene()
        {
            // 씬 이름 부분 매칭은 "Level_SnowMilitaryBase"(37번 실험 구역) 같은 전투맵을
            // 기지로 오판하므로 SceneHelper(LevelConfig 플래그 우선)를 사용한다.
            return SceneHelper.IsBaseScene();
        }
        
        /// <summary>
        /// 씬 초기화 후 호출 (데이터 로드)
        /// </summary>
        private void OnSceneInitialized(SceneLoadingContext context)
        {
            try
            {
                // 설정 재로드 (맵 진입 후 설정이 로드되지 않는 문제 해결)
                ProficiencySettings.ReloadSettings();
                
                // 설정 탭 추가 플래그 리셋 (씬 변경 시 UI가 재생성되므로 탭을 다시 추가할 수 있도록)
                ProficiencySettings.ResetSettingsTabFlag();
                
                // 현재 씬이 Base 씬인지 확인
                bool isCurrentSceneBase = IsBaseScene();
                _wasInBaseScene = isCurrentSceneBase;
                
                // 베이스 씬에서만 데이터 로드 수행
                if (!isCurrentSceneBase)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 베이스 씬이 아니므로 데이터 로드 스킵");
#endif
                    return;
                }
                
                // 베이스 씬 진입 시 데이터 로드 및 병합 (런타임 데이터 보존)
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager != null)
                {
                    // 베이스 씬 복귀 시 런타임 데이터 보존하면서 병합
                    // 전투맵에서 얻은 경험치가 손실되지 않도록 함
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 베이스 씬 진입 감지, 런타임 데이터 보존하며 데이터 병합");
#endif
                    dataManager.LoadAndMergeData();
                    // 베이스 씬 복귀 시 모든 아이템의 강화수치를 반영 (비동기 처리로 씬 전환 블로킹 방지)
                    if (_proficiencySystem != null)
                    {
                        StartCoroutine(DelayedApplyLoadedDataToItemsAsync());
                    }
                }
                
                // 플레이어 귀속 숙련도 데이터 재로드 (씬 변경 시 저장된 데이터를 다시 로드)
                var playerDataManager = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.Instance;
                if (playerDataManager != null)
                {
                    // 캐시 무효화 후 재로드
                    playerDataManager.InvalidateCache();
                    
                    // 지연 로드 (SavesSystem이 완전히 준비될 때까지 대기)
                    StartCoroutine(DelayedPlayerProficiencyDataLoad(playerDataManager));
                }
                
                // 베이스 씬 진입 시 상호작용 가능한 오브젝트 스캔 (한 번만)
                if (isCurrentSceneBase)
                {
                    // 씬 스캔 캐시 초기화
                    _cachedTrophyBuilding = null;
                    
                    // 지연 스캔 (씬이 완전히 로드된 후)
                    StartCoroutine(DelayedSceneScan());
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 씬 초기화 후 처리 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 게임 시작 시 초기 데이터 로드 코루틴
        /// SavesSystem이 완전히 준비될 때까지 대기한 후 데이터를 로드합니다.
        /// </summary>
        private IEnumerator DelayedInitialDataLoad()
        {
            // 최대 5초까지 대기 (SavesSystem이 준비될 때까지)
            float timeout = 5f;
            float elapsed = 0f;
            
            while (elapsed < timeout)
            {
                try
                {
                    // SavesSystem이 준비되었는지 확인
                    int currentSlot = SavesSystem.CurrentSlot;
                    if (currentSlot >= 0)
                    {
                        // SavesSystem이 준비됨 - 데이터 로드
                        var playerDataManager = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.Instance;
                        if (playerDataManager != null)
                        {
                            playerDataManager.InvalidateCache();
                            playerDataManager.LoadData();
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] 게임 시작 시 플레이어 귀속 숙련도 데이터 로드 완료 (대기 시간: {elapsed:F2}초)");
#endif
                        }
                        yield break;
                    }
                }
                catch
                {
                    // SavesSystem이 아직 준비되지 않음 - 계속 대기
                }
                
                yield return new WaitForSeconds(0.1f); // 0.1초마다 확인
                elapsed += 0.1f;
            }
            
            // 타임아웃 - 강제로 로드 시도
#if DEBUG
            UnityEngine.Debug.LogWarning($"[GunMaster] 게임 시작 시 플레이어 귀속 숙련도 데이터 로드 타임아웃, 강제 로드 시도");
#endif
            try
            {
                var playerDataManager = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.Instance;
                if (playerDataManager != null)
                {
                    playerDataManager.InvalidateCache();
                    playerDataManager.LoadData();
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 게임 시작 시 플레이어 귀속 숙련도 데이터 강제 로드 실패: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 플레이어 귀속 숙련도 데이터 지연 로드 코루틴
        /// SavesSystem이 완전히 준비될 때까지 대기한 후 데이터를 로드합니다.
        /// </summary>
        private IEnumerator DelayedPlayerProficiencyDataLoad(GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager dataManager)
        {
            // 최대 5초까지 대기 (SavesSystem이 준비될 때까지)
            float timeout = 5f;
            float elapsed = 0f;
            
            while (elapsed < timeout)
            {
                try
                {
                    // SavesSystem이 준비되었는지 확인
                    int currentSlot = SavesSystem.CurrentSlot;
                    if (currentSlot >= 0)
                    {
                        // SavesSystem이 준비됨 - 데이터 로드
                        dataManager.LoadData();
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] 플레이어 귀속 숙련도 데이터 재로드 완료 (대기 시간: {elapsed:F2}초)");
#endif
                        yield break;
                    }
                }
                catch
                {
                    // SavesSystem이 아직 준비되지 않음 - 계속 대기
                }
                
                yield return new WaitForSeconds(0.1f); // 0.1초마다 확인
                elapsed += 0.1f;
            }
            
            // 타임아웃 - 강제로 로드 시도
#if DEBUG
            UnityEngine.Debug.LogWarning($"[GunMaster] 플레이어 귀속 숙련도 데이터 로드 타임아웃, 강제 로드 시도");
#endif
            try
            {
                dataManager.LoadData();
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 플레이어 귀속 숙련도 데이터 강제 로드 실패: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 씬 로딩 시작 전 호출 (게임 저장 시점)
        /// 배치 저장 대기 중인 모든 변경사항을 디스크/클라우드에 저장합니다.
        /// 저장을 코루틴으로 수행하여 로딩 시작 콜백 프레임을 블로킹하지 않습니다 (로딩 지연 완화).
        /// </summary>
        private void OnSceneStartedLoading(SceneLoadingContext context)
        {
            try
            {
                string sceneName = context.sceneName;
                bool wasInBaseScene = _wasInBaseScene;
                bool isNextSceneBase = false;
                try
                {
                    // 로딩 시작 시점에는 다음 레벨의 LevelConfig가 아직 없으므로 씬 이름으로만 판별한다.
                    // Contains 매칭은 "Level_SnowMilitaryBase_Main"(37번 실험 구역)을 기지로 오판하므로 금지.
                    isNextSceneBase = SceneHelper.IsBaseSceneName(sceneName);
                }
                catch
                {
                    isNextSceneBase = false;
                }
                _wasInBaseScene = isNextSceneBase;
                // 저장을 코루틴으로 실행하여 로딩 시작 프레임을 블로킹하지 않음 (进图撤出加载超慢 완화)
                StartCoroutine(SaveDataOnSceneLoadCoroutine(wasInBaseScene, isNextSceneBase, sceneName));
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 씬 변경 시 저장 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 씬 로딩 시 저장을 한 프레임 뒤에 수행하여 로딩 콜백 프레임 블로킹을 방지합니다.
        /// </summary>
        private IEnumerator SaveDataOnSceneLoadCoroutine(bool wasInBaseScene, bool isNextSceneBase, string sceneName)
        {
            yield return null; // 로딩 시작 콜백 프레임을 블로킹하지 않도록 한 프레임 대기
            try
            {
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager == null)
                    yield break;
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] 씬 변경 저장 실행 (씬: {sceneName})");
#endif
                if (isNextSceneBase)
                {
                    dataManager.SaveData(force: true, saveSlot: null, createBackup: false);
                    var playerProficiencyDataManager = PlayerProficiencyDataManager.Instance;
                    if (playerProficiencyDataManager != null)
                        playerProficiencyDataManager.SaveData(createBackup: false);
                }
                else if (wasInBaseScene)
                {
                    dataManager.SaveData(force: true, saveSlot: null, createBackup: false);
                    var playerProficiencyDataManager = PlayerProficiencyDataManager.Instance;
                    if (playerProficiencyDataManager != null)
                        playerProficiencyDataManager.SaveData(createBackup: false);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] Base 씬에서 나감 - 저장 완료 (다음 씬: {sceneName})");
#endif
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 씬 변경 저장 코루틴 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 게임 종료 시 호출 (Unity 생명주기)
        /// 배치 저장 대기 중인 모든 변경사항을 즉시 디스크/클라우드에 저장
        /// </summary>
        private void OnApplicationQuit()
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] 게임 종료 감지 - 배치 저장 대기 항목 포함 최종 저장 시작");
#endif
                // 최종 저장 (배치 저장 대기 중인 항목 포함, 디스크 및 클라우드)
                // 게임 종료 시에는 백업 생성하지 않음
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager != null)
                {
                    dataManager.SaveOnCriticalEvent(createBackup: false);
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 게임 종료: 최종 저장 완료 (백업 생성 없음)");
#endif
                }
                
                // PlayerProficiencyData도 함께 저장 (게임 종료 시)
                var playerProficiencyDataManager = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.Instance;
                if (playerProficiencyDataManager != null)
                {
                    playerProficiencyDataManager.SaveData(createBackup: false);
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 게임 종료: PlayerProficiencyData 최종 저장 완료");
#endif
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 게임 종료 시 저장 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 객체 파괴 시 호출 (Unity 생명주기)
        /// 배치 저장 대기 중인 모든 변경사항을 즉시 디스크/클라우드에 저장
        /// </summary>
        private void OnDestroy()
        {
            try
            {
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] 객체 파괴 감지 - 배치 저장 대기 항목 포함 최종 저장 시작");
#endif
                // 최종 저장 (배치 저장 대기 중인 항목 포함, 디스크 및 클라우드)
                // 객체 파괴 시에는 백업 생성하지 않음
                var dataManager = WeaponProficiencyDataManager.Instance;
                if (dataManager != null)
                {
                    dataManager.SaveOnCriticalEvent(createBackup: false);
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 객체 파괴: 최종 저장 완료 (백업 생성 없음)");
#endif
                }
                
                // PlayerProficiencyData도 함께 저장 (객체 파괴 시)
                var playerProficiencyDataManager = GunMaster.Systems.PlayerProficiency.PlayerProficiencyDataManager.Instance;
                if (playerProficiencyDataManager != null)
                {
                    playerProficiencyDataManager.SaveData(createBackup: false);
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 객체 파괴: PlayerProficiencyData 최종 저장 완료");
#endif
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 객체 파괴 시 저장 오류: {ex}");
#endif
            }
        }

        /// <summary>
        /// 모든 숙련도 데이터 초기화 (테스트용)
        /// 디버그 모드에서만 사용 가능
        /// </summary>
        public void ResetAllProficiencyData()
        {
#if DEBUG
            try
            {
                if (_proficiencySystem != null)
                {
                    _proficiencySystem.ResetAllData();
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 모든 숙련도 데이터가 초기화되었습니다.");
#endif
                }
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] 데이터 초기화 오류: {ex}");
            }
#else
            // 릴리스 모드에서는 사용 불가
            UnityEngine.Debug.LogWarning("[GunMaster] 데이터 초기화는 디버그 모드에서만 사용 가능합니다.");
#endif
        }

        /// <summary>
        /// 특정 총기의 숙련도 데이터 초기화 (테스트용)
        /// 디버그 모드에서만 사용 가능
        /// </summary>
        public void ResetWeaponProficiencyData(int weaponItemId)
        {
#if DEBUG
            try
            {
                if (_proficiencySystem != null)
                {
                    // Item 객체 찾기
                    var player = CharacterMainControl.Main;
                    Item? foundItem = null;
                    
                    if (player?.CharacterItem?.Slots != null)
                    {
                        foreach (var slot in player.CharacterItem.Slots)
                        {
                            if (slot?.Content != null && slot.Content.TypeID == weaponItemId)
                            {
                                foundItem = slot.Content;
                                break;
                            }
                        }
                    }
                    
                    if (foundItem == null && player?.CharacterItem?.Inventory != null)
                    {
                        foreach (Item item in player.CharacterItem.Inventory)
                        {
                            if (item != null && item.TypeID == weaponItemId)
                            {
                                foundItem = item;
                                break;
                            }
                        }
                    }
                    
                    if (foundItem != null)
                    {
                        _proficiencySystem.ResetWeaponData(foundItem);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] 총기 {weaponItemId}의 숙련도 데이터가 초기화되었습니다.");
#endif
                    }
                    else
                    {
                        UnityEngine.Debug.LogWarning($"[GunMaster] 총기 {weaponItemId}를 찾을 수 없어 데이터 초기화를 건너뜁니다.");
                    }
                }
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] 데이터 초기화 오류: {ex}");
            }
#else
            // 릴리스 모드에서는 사용 불가
            UnityEngine.Debug.LogWarning("[GunMaster] 데이터 초기화는 디버그 모드에서만 사용 가능합니다.");
#endif
        }

        /// <summary>
        /// Unity Update 메서드 - 키보드 입력 감지 및 언어 변경 감지
        /// </summary>
        void Update()
        {
            try
            {
                // DailyQuestMod 패턴: 주기적으로 Jeff 통합 시도
                if (!_jeffIntegrationAttempted)
                {
                    if (Time.time >= _nextJeffIntegrationAttempt)
                    {
                        _nextJeffIntegrationAttempt = Time.time + JEFF_INTEGRATION_INTERVAL; // 5초마다 시도
                        ScanAllInteractableObjects();
                        _jeffIntegrationAttempted = true;
                    }
                }
                // 언어 변경 감지
                CheckLanguageChange();
                
                // 상태창 단축키 처리 (K 키)
                HandleStatWindowHotkey();
                
                // 플레이어 귀속 숙련도 창 단축키 처리 (H 키)
                HandlePlayerProficiencyWindowHotkey();
                
                // 플레이어 귀속 숙련도 데이터는 이제 실시간으로 저장되므로 배치 저장 처리 불필요
                // (모든 데이터 변경 시 즉시 SaveData() 호출)
                
#if DEBUG
                HandleKeyboardInput();
#endif
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] Update 오류 (무시됨): {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 상태창 단축키 처리
        /// 총기나 근접무기를 들고 있을 때 설정된 키를 누르면 상태창을 열거나 닫습니다.
        /// </summary>
        private void HandleStatWindowHotkey()
        {
            // 키 바인딩 중이면 스텟창을 열지 않음
            if (ProficiencySettings.IsKeyBindingRebinding())
            {
                return;
            }
            
            // 메뉴가 열려있으면 스텟창을 열지 않음
            if (IsAnyMenuOpen())
            {
                return;
            }
            
            // 게임이 일시정지된 경우 스텟창을 열지 않음
            if (IsGamePaused())
            {
                return;
            }
            
            // K키 단축키 활성화 여부 확인
            if (!ProficiencySettings.EnableKKeyShortcut)
            {
                return;
            }
            
            // 설정된 키 입력 확인
            KeyCode hotkey = ProficiencySettings.StatWindowHotkey;
            
            // 키가 None이면 처리하지 않음
            if (hotkey == KeyCode.None)
            {
                return;
            }
            
            if (Input.GetKeyDown(hotkey))
            {
                try
                {
                    // 플레이어 확인
                    var player = CharacterMainControl.Main;
                    if (player == null || player.agentHolder == null)
                        return;
                    
                    // 현재 들고 있는 아이템 확인
                    var currentAgent = player.agentHolder.CurrentHoldItemAgent;
                    if (currentAgent == null || currentAgent.Item == null)
                        return;
                    
                    var currentItem = currentAgent.Item;
                    
                    // 총기나 근접무기인지 확인
                    if (!GunHelper.IsWeapon(currentItem))
                        return;
                    
                    // 상태창이 이미 열려있는지 확인
                    if (ProficiencyStatWindow.Instance.IsOpen)
                    {
                        // 열려있으면 닫기
                        ProficiencyStatWindow.Instance.Close();
                    }
                    else
                    {
                        // 닫혀있으면 열기
                        ProficiencyStatWindow.Instance.Open(currentItem);
                    }
                }
                catch (System.Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 상태창 단축키 처리 오류: {ex.Message}");
#endif
                }
            }
        }
        
        /// <summary>
        /// 메뉴가 열려있는지 확인 (OptionsPanel, ItemOperationMenu, ItemHoveringUI 등)
        /// </summary>
        private bool IsAnyMenuOpen()
        {
            try
            {
                // OptionsPanel 확인
                var optionsPanelType = System.Type.GetType("Duckov.Options.UI.OptionsPanel, Assembly-CSharp");
                if (optionsPanelType != null)
                {
                    var instanceProperty = optionsPanelType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance != null)
                        {
                            var gameObjectProperty = instance.GetType().GetProperty("gameObject");
                            if (gameObjectProperty != null)
                            {
                                var gameObject = gameObjectProperty.GetValue(instance) as UnityEngine.GameObject;
                                if (gameObject != null && gameObject.activeSelf)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
                
                // ItemOperationMenu 확인
                var itemOperationMenuType = System.Type.GetType("Duckov.UI.ItemOperationMenu, Assembly-CSharp");
                if (itemOperationMenuType != null)
                {
                    var instanceProperty = itemOperationMenuType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance != null)
                        {
                            var gameObjectProperty = instance.GetType().GetProperty("gameObject");
                            if (gameObjectProperty != null)
                            {
                                var gameObject = gameObjectProperty.GetValue(instance) as UnityEngine.GameObject;
                                if (gameObject != null && gameObject.activeSelf)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
                
                // ItemHoveringUI 확인
                var itemHoveringUIType = System.Type.GetType("Duckov.UI.ItemHoveringUI, Assembly-CSharp");
                if (itemHoveringUIType != null)
                {
                    var instanceProperty = itemHoveringUIType.GetProperty("Instance", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (instanceProperty != null)
                    {
                        var instance = instanceProperty.GetValue(null);
                        if (instance != null)
                        {
                            var gameObjectProperty = instance.GetType().GetProperty("gameObject");
                            if (gameObjectProperty != null)
                            {
                                var gameObject = gameObjectProperty.GetValue(instance) as UnityEngine.GameObject;
                                if (gameObject != null && gameObject.activeSelf)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] IsAnyMenuOpen 오류: {ex.Message}");
#endif
            }
            
            return false;
        }
        
        /// <summary>
        /// 게임이 일시정지되었는지 확인
        /// </summary>
        private bool IsGamePaused()
        {
            try
            {
                // Time.timeScale이 0이면 일시정지 상태
                if (Time.timeScale <= 0f)
                {
                    return true;
                }
                
                // GameManager.Paused 확인 (PauseMenu.Shown을 확인)
                var gameManagerType = System.Type.GetType("GameManager, Assembly-CSharp");
                if (gameManagerType != null)
                {
                    var pausedProperty = gameManagerType.GetProperty("Paused", 
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (pausedProperty != null)
                    {
                        var isPaused = (bool)(pausedProperty.GetValue(null) ?? false);
                        if (isPaused)
                            return true;
                    }
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] IsGamePaused 오류: {ex.Message}");
#endif
            }
            
            return false;
        }
        
        /// <summary>
        /// 플레이어가 피격당했을 때 호출되는 이벤트 핸들러
        /// 스텟창이 열려있으면 닫습니다.
        /// </summary>
        private void OnPlayerHurt(Health health, DamageInfo damageInfo)
        {
            try
            {
                // 플레이어의 Health인지 확인
                if (health == null || !health.IsMainCharacterHealth)
                {
                    return;
                }
                
                // 스텟창이 열려있으면 닫기
                if (ProficiencyStatWindow.Instance != null && ProficiencyStatWindow.Instance.IsOpen)
                {
                    ProficiencyStatWindow.Instance.Close();
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 플레이어 피격 감지: 스텟창 닫기");
#endif
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] OnPlayerHurt 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// 현재 씬이 기지인지 여부를 반환합니다.
        /// 마일스톤 기록관 H키 단축키는 기지에서만 열 수 있도록 할 때 사용합니다.
        /// 전투맵에서 이 창이 열리면 UI 전용 씬이 활성 씬을 가로채 적 스폰이 멈추므로
        /// 반드시 SceneHelper(LevelConfig 플래그 우선)로 판별해야 한다.
        /// </summary>
        private static bool IsInBaseScene()
        {
            return SceneHelper.IsBaseScene();
        }
        
        /// <summary>
        /// 플레이어 귀속 숙련도 창 단축키 처리
        /// H 키를 누르면 창을 열거나 닫습니다. 열기는 기지에서만 동작합니다.
        /// </summary>
        private void HandlePlayerProficiencyWindowHotkey()
        {
            // 키 바인딩 중이면 창을 열지 않음
            if (ProficiencySettings.IsKeyBindingRebinding())
            {
                return;
            }
            
            // 메뉴가 열려있으면 창을 열지 않음
            if (IsAnyMenuOpen())
            {
                return;
            }
            
            // 게임이 일시정지된 경우 창을 열지 않음
            if (IsGamePaused())
            {
                return;
            }
            
            // H 키 입력 확인 (H키 단축키 활성화 여부 확인)
            if (ProficiencySettings.EnableHKeyShortcut && Input.GetKeyDown(KeyCode.H))
            {
                try
                {
                    var window = PlayerProficiencyWindowCanvas.Instance;
                    if (window == null)
                    {
                        // Canvas 기반 UI 생성
                        CreatePlayerProficiencyWindow();
                        CreateExperienceInheritanceWindow();
                        window = PlayerProficiencyWindowCanvas.Instance;
                    }
                    
                    if (window != null)
                    {
                        if (window.IsOpen)
                        {
                            window.Close();
                        }
                        else
                        {
                            // 마일스톤 기록관은 기지에서만 H키로 열 수 있음
                            if (IsInBaseScene())
                            {
                                window.Open();
                            }
                        }
                    }
                }
                catch (System.Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 플레이어 귀속 숙련도 창 단축키 처리 오류: {ex.Message}");
#endif
                }
            }
        }
        
        /// <summary>
        /// 씬 스캔 지연 코루틴 (씬이 완전히 로드된 후 실행)
        /// </summary>
        private IEnumerator DelayedSceneScan()
        {
            // 1초 대기 (씬이 완전히 로드될 때까지)
            yield return new WaitForSeconds(1f);
            
            // 모든 상호작용 가능한 오브젝트 스캔
            ScanAllInteractableObjects();
        }
        
        /// <summary>
        /// 로드된 데이터를 아이템에 적용하는 지연 코루틴 (씬 전환 블로킹 방지)
        /// </summary>
        /// <summary>
        /// 로드된 데이터를 아이템에 비동기로 적용 (여러 프레임에 분산하여 게임 멈춤 방지)
        /// </summary>
        private IEnumerator DelayedApplyLoadedDataToItemsAsync()
        {
            // 씬이 완전히 로드될 때까지 대기 (최대 2초)
            float timeout = 2f;
            float elapsed = 0f;
            
            while (elapsed < timeout)
            {
                // 플레이어가 준비되었는지 확인
                try
                {
                    var player = CharacterMainControl.Main;
                    if (player != null && player.CharacterItem != null)
                    {
                        // 플레이어가 준비되었으므로 데이터 적용 시작
                        break;
                    }
                }
                catch
                {
                    // 플레이어가 아직 준비되지 않음
                }
                
                yield return new WaitForSeconds(0.1f);
                elapsed += 0.1f;
            }
            
            // 추가 대기 (씬이 완전히 초기화될 때까지)
            yield return new WaitForSeconds(0.5f);
            
            // 데이터 적용 (플레이어 인벤토리와 슬롯만 처리하므로 동기적으로 처리 가능)
            try
            {
                if (_proficiencySystem != null)
                {
                    _proficiencySystem.ApplyLoadedDataToItems();
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 지연된 데이터 적용 완료");
#endif
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] 지연된 데이터 적용 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// GameObject의 계층 경로를 반환하는 헬퍼 메서드
        /// </summary>
        private string GetGameObjectPath(Transform transform)
        {
            if (transform == null)
                return "";
            
            string path = transform.name;
            Transform current = transform.parent;
            
            while (current != null)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }
            
            return path;
        }
        
        /// <summary>
        /// 모든 상호작용 가능한 오브젝트 스캔 (기지 씬에서만 실행, 전투맵 로딩 시 부하 방지)
        /// </summary>
        private void ScanAllInteractableObjects()
        {
            // 기지가 아닌 씬에서는 스캔하지 않음 (FindObjectsOfType 부하로 인한 로딩 지연 방지)
            if (!IsBaseScene())
                return;
            
            try
            {
                // InteractableBase 타입 찾기 (TypeCache: 이름당 1회만 어셈블리 탐색)
                System.Type? interactableType = TypeCache.Find("InteractableBase");

                if (interactableType == null)
                    return;
                
                // SpecialAttachment_Jeff 찾기 (기지 씬에서만 실행되므로 FindObjectsOfType 사용)
                GameObject[] allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();
                List<GameObject> specialAttachmentJeffObjects = new List<GameObject>();
                foreach (var obj in allObjects)
                {
                    if (obj == null) continue;
                    if (obj.name.Contains("SpecialAttachment_Jeff", System.StringComparison.OrdinalIgnoreCase))
                        specialAttachmentJeffObjects.Add(obj);
                }
                
                // SpecialAttachment_Jeff에 직접 인터렉션 추가
                bool allIntegrated = true;
                foreach (var specialAttachmentJeff in specialAttachmentJeffObjects)
                {
                    // 이미 통합되었는지 확인 (창고 방식: 자식 GameObject에서 확인)
                    bool foundProficiency = false;
                    bool foundInheritance = false;
                    for (int i = 0; i < specialAttachmentJeff.transform.childCount; i++)
                    {
                        var child = specialAttachmentJeff.transform.GetChild(i);
                        if (child.name == "PlayerProficiencyGiver")
                        {
                            var existingGiver = child.GetComponent<GunMaster.Components.PlayerProficiencyGiver>();
                            if (existingGiver != null)
                                foundProficiency = true;
                        }
                        else if (child.name == "ExperienceInheritanceGiver")
                        {
                            var existingGiver = child.GetComponent<GunMaster.Components.ExperienceInheritanceGiver>();
                            if (existingGiver != null)
                                foundInheritance = true;
                        }
                    }

                    if (!foundProficiency)
                    {
                        allIntegrated = false;
                        AddProficiencyInteractionToJeff(specialAttachmentJeff);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] {specialAttachmentJeff.name}에 마일스톤 인터렉션 추가 완료");
#endif
                    }
                    if (!foundInheritance)
                    {
                        allIntegrated = false;
                        AddExperienceInheritanceInteractionToJeff(specialAttachmentJeff);
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] {specialAttachmentJeff.name}에 경험치 이전 인터렉션 추가 완료");
#endif
                    }
                }
                
                // 모든 SpecialAttachment_Jeff 오브젝트에 통합이 완료되면 플래그 설정
                if (specialAttachmentJeffObjects.Count > 0 && allIntegrated)
                {
                    _jeffIntegrationAttempted = true;
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] 모든 SpecialAttachment_Jeff 오브젝트에 PlayerProficiencyGiver 통합 완료");
#endif
                }
                
                // 첫 번째 SpecialAttachment_Jeff 오브젝트를 캐시 (이전 버전과의 호환성)
                if (specialAttachmentJeffObjects.Count > 0)
                {
                    _cachedTrophyBuilding = specialAttachmentJeffObjects[0];
                }
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] ========== 씬 스캔 완료 ==========");
#endif
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] 씬 스캔 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
        
        /// <summary>
        /// SpecialAttachment_Jeff 오브젝트 찾기 (캐시된 결과 사용)
        /// </summary>
        
        /// <summary>
        /// Jeff 오브젝트에 플레이어 귀속 숙련도 인터렉션 추가
        /// DailyQuestMod의 AddDailyQuestGiver 패턴을 따릅니다.
        /// </summary>
        private void AddProficiencyInteractionToJeff(GameObject jeffObject)
        {
            try
            {
                if (jeffObject == null)
                    return;
                
                // InteractableBase 타입 찾기 (TypeCache: 이름당 1회만 어셈블리 탐색)
                System.Type interactableBaseType = TypeCache.Find("InteractableBase");

                if (interactableBaseType == null)
                {
                    return;
                }
                
                // 자식 GameObject 이름
                string childObjectName = "PlayerProficiencyGiver";
                
                // 이미 자식 GameObject가 있는지 확인
                Transform existingChild = null;
                for (int i = 0; i < jeffObject.transform.childCount; i++)
                {
                    var child = jeffObject.transform.GetChild(i);
                    if (child.name == childObjectName)
                    {
                        existingChild = child;
                        break;
                    }
                }
                
                GameObject proficiencyGiverObject;
                if (existingChild != null)
                {
                    proficiencyGiverObject = existingChild.gameObject;
                }
                else
                {
                    // 자식 GameObject 생성
                    proficiencyGiverObject = new GameObject(childObjectName);
                    proficiencyGiverObject.transform.SetParent(jeffObject.transform);
                    proficiencyGiverObject.transform.localPosition = Vector3.zero;
                    proficiencyGiverObject.transform.localRotation = Quaternion.identity;
                    proficiencyGiverObject.transform.localScale = Vector3.one;
                }
                
                // 자식 GameObject에 PlayerProficiencyGiver 추가
                var existingGiverOnChild = proficiencyGiverObject.GetComponent<GunMaster.Components.PlayerProficiencyGiver>();
                GunMaster.Components.PlayerProficiencyGiver proficiencyGiver;
                if (existingGiverOnChild == null)
                {
                    proficiencyGiver = proficiencyGiverObject.AddComponent<GunMaster.Components.PlayerProficiencyGiver>();
                }
                else
                {
                    proficiencyGiver = existingGiverOnChild;
                }
                
                // 부모 GameObject의 기존 InteractableBase를 찾아서 otherInterablesInGroup에 추가
                var parentInteractables = jeffObject.GetComponents(interactableBaseType);
                foreach (var parentInteractable in parentInteractables)
                {
                    if (parentInteractable == null)
                        continue;
                    
                    // InteractableBaseHelper를 사용하여 otherInterablesInGroup에 추가
                    bool success = Helpers.InteractableBaseHelper.AddToInteractableGroup(parentInteractable, proficiencyGiver);
                    if (!success)
                    {
                        UnityEngine.Debug.LogWarning($"[GunMaster] {jeffObject.name}: PlayerProficiencyGiver 추가 실패");
                    }
                }
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] AddProficiencyInteractionToJeff 오류: {ex.Message}");
            }
        }

        /// <summary>
        /// 작업대(Jeff) 오브젝트에 경험치 이전 인터렉션 추가
        /// AddProficiencyInteractionToJeff와 동일한 방식으로 자식 GameObject에 ExperienceInheritanceGiver를 붙인다.
        /// </summary>
        private void AddExperienceInheritanceInteractionToJeff(GameObject jeffObject)
        {
            try
            {
                if (jeffObject == null)
                    return;

                System.Type interactableBaseType = TypeCache.Find("InteractableBase");

                if (interactableBaseType == null)
                    return;

                const string childObjectName = "ExperienceInheritanceGiver";

                Transform existingChild = null;
                for (int i = 0; i < jeffObject.transform.childCount; i++)
                {
                    var child = jeffObject.transform.GetChild(i);
                    if (child.name == childObjectName)
                    {
                        existingChild = child;
                        break;
                    }
                }

                GameObject giverObject;
                if (existingChild != null)
                {
                    giverObject = existingChild.gameObject;
                }
                else
                {
                    giverObject = new GameObject(childObjectName);
                    giverObject.transform.SetParent(jeffObject.transform);
                    giverObject.transform.localPosition = Vector3.zero;
                    giverObject.transform.localRotation = Quaternion.identity;
                    giverObject.transform.localScale = Vector3.one;
                }

                var existingGiver = giverObject.GetComponent<GunMaster.Components.ExperienceInheritanceGiver>();
                GunMaster.Components.ExperienceInheritanceGiver giver;
                if (existingGiver == null)
                    giver = giverObject.AddComponent<GunMaster.Components.ExperienceInheritanceGiver>();
                else
                    giver = existingGiver;

                var parentInteractables = jeffObject.GetComponents(interactableBaseType);
                foreach (var parentInteractable in parentInteractables)
                {
                    if (parentInteractable == null)
                        continue;
                    bool success = Helpers.InteractableBaseHelper.AddToInteractableGroup(parentInteractable, giver);
                    if (!success)
                        UnityEngine.Debug.LogWarning($"[GunMaster] {jeffObject.name}: ExperienceInheritanceGiver 그룹 추가 실패");
                }
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] AddExperienceInheritanceInteractionToJeff 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// PlayerProficiencyWindow 열기
        /// </summary>
        public void OpenPlayerProficiencyWindow()
        {
            try
            {
                var window = PlayerProficiencyWindowCanvas.Instance;
                if (window == null)
                {
                    // Canvas 기반 UI 생성
                    CreatePlayerProficiencyWindow();
                    window = PlayerProficiencyWindowCanvas.Instance;
                }
                
                if (window != null && !window.IsOpen)
                {
                    window.Open();
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] PlayerProficiencyWindow 열기 오류: {ex.Message}");
#endif
            }
        }

        private GameObject? _experienceInheritanceWindowObj;
        
        /// <summary>
        /// 경험치 이전(상속) 전용 창 생성
        /// </summary>
        private void CreateExperienceInheritanceWindow()
        {
            if (_experienceInheritanceWindowObj != null)
                return;
            
            try
            {
                _experienceInheritanceWindowObj = new GameObject("ExperienceInheritanceWindow");
                _experienceInheritanceWindowObj.AddComponent<UI.ExperienceInheritanceWindowCanvas>();
                DontDestroyOnLoad(_experienceInheritanceWindowObj);
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] CreateExperienceInheritanceWindow 오류: {ex}");
#endif
            }
        }
        
        /// <summary>
        /// 경험치 이전(상속) 전용 창 열기.
        /// 1.4 설계대로 전용 UI가 구현되면 여기서 해당 Canvas/창을 생성·오픈한다.
        /// </summary>
        public void OpenExperienceInheritanceWindow()
        {
            try
            {
                // 창이 없으면 생성
                if (_experienceInheritanceWindowObj == null)
                {
                    CreateExperienceInheritanceWindow();
                }
                
                // Instance 확인 및 열기
                var window = UI.ExperienceInheritanceWindowCanvas.Instance;
                if (window == null)
                {
                    UnityEngine.Debug.LogWarning("[GunMaster] ExperienceInheritanceWindowCanvas.Instance가 null입니다.");
                    return;
                }
                
                window.Open();
                UnityEngine.Debug.Log("[GunMaster] 경험치 이전 창 열기 완료");
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] OpenExperienceInheritanceWindow 오류: {ex}");
            }
        }
        
        /// <summary>
        /// 언어 변경 감지 및 설정 재로드
        /// </summary>
        private void CheckLanguageChange()
        {
            try
            {
                // 현재 언어 가져오기
                SystemLanguage currentLanguage = SystemLanguage.Unknown;
                try
                {
                    currentLanguage = SodaCraft.Localizations.LocalizationManager.CurrentLanguage;
                }
                catch
                {
                    // LocalizationManager 접근 실패 시 시스템 언어 사용
                    currentLanguage = Application.systemLanguage;
                }
                
                // 언어가 변경되었는지 확인
                if (_lastKnownLanguage != SystemLanguage.Unknown && _lastKnownLanguage != currentLanguage)
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 언어 변경 감지: {_lastKnownLanguage} -> {currentLanguage}");
#endif
                    
                    // 설정 재로드
                    ProficiencySettings.ReloadSettings();
                    
                    // 현재 열려 있는 OptionsPanel이 있으면 UI 갱신
                    try
                    {
                        var activeOptionsPanel = UnityEngine.Object.FindObjectOfType<Duckov.Options.UI.OptionsPanel>();
                        if (activeOptionsPanel != null)
                        {
                            ProficiencySettings.RefreshUI(activeOptionsPanel);
#if DEBUG
                            UnityEngine.Debug.Log("[GunMaster] 언어 변경 시 열려 있는 OptionsPanel UI 갱신 완료");
#endif
                        }
                    }
                    catch (System.Exception ex)
                    {
#if DEBUG
                        UnityEngine.Debug.LogWarning($"[GunMaster] OptionsPanel 찾기 오류 (무시됨): {ex.Message}");
#endif
                    }
                    
                    // 현재 언어 저장
                    _lastKnownLanguage = currentLanguage;
                }
                else if (_lastKnownLanguage == SystemLanguage.Unknown)
                {
                    // 첫 번째 실행 시 현재 언어 저장
                    _lastKnownLanguage = currentLanguage;
                }
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] 언어 변경 감지 오류 (무시됨): {ex.Message}");
#endif
            }
        }

#if DEBUG
        /// <summary>
        /// 키보드 입력 처리 (디버그 모드 전용)
        /// 9: 모든 숙련도 데이터 초기화
        /// 0: 근접 무기 데이터만 초기화 (테스트용)
        /// </summary>
        private void HandleKeyboardInput()
        {
            // 9: 모든 숙련도 데이터 초기화
            if (Input.GetKeyDown(KeyCode.Alpha9))
            {
                ResetAllProficiencyData();
            }
            
            // 0: 근접 무기 데이터만 초기화 (테스트용)
            if (Input.GetKeyDown(KeyCode.Alpha0))
            {
                ResetMeleeWeaponData();
            }
        }
        
        /// <summary>
        /// 근접 무기 데이터만 초기화 (테스트용)
        /// 디버그 모드에서만 사용 가능
        /// </summary>
        public void ResetMeleeWeaponData()
        {
#if DEBUG
            try
            {
                if (_proficiencySystem != null)
                {
                    _proficiencySystem.ResetMeleeWeaponData();
                    UnityEngine.Debug.Log("[GunMaster] 근접 무기 데이터가 초기화되었습니다.");
                }
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] 근접 무기 데이터 초기화 오류: {ex}");
            }
#else
            // 릴리스 모드에서는 사용 불가
            UnityEngine.Debug.LogWarning("[GunMaster] 근접 무기 데이터 초기화는 디버그 모드에서만 사용 가능합니다.");
#endif
        }
#endif
        
        /// <summary>
        /// 설정 로드 (OptionsManager 사용)
        /// NumericalStats 모드처럼 매번 설정을 로드하도록 ReloadSettings 사용
        /// </summary>
        private void LoadSettings()
        {
            try
            {
                // ReloadSettings를 사용하여 매번 설정을 로드 (씬 변경 시에도 정상 작동)
                ProficiencySettings.ReloadSettings();
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] LoadSettings 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// WeaponProficiencyBarView를 GameplayUIManager에 등록하는 코루틴
        /// GameplayUIManager가 준비될 때까지 대기합니다.
        /// </summary>
        private System.Collections.IEnumerator RegisterProficiencyBarViewCoroutine()
        {
            // GameplayUIManager가 준비될 때까지 대기
            int maxWaitFrames = 60; // 최대 1초 대기 (60프레임)
            int waitFrame = 0;
            
            while (GameplayUIManager.Instance == null && waitFrame < maxWaitFrames)
            {
                yield return null;
                waitFrame++;
            }
            
            if (GameplayUIManager.Instance == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning("[GunMaster] GameplayUIManager를 찾을 수 없어 WeaponProficiencyBarView를 등록할 수 없습니다.");
#endif
                yield break;
            }
            
            // 추가 대기 (GameplayUIManager의 Awake가 완료될 때까지)
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            
            // WeaponProficiencyBarView 등록
            try
            {
                UI.WeaponProficiencyBarView.RegisterWithGameplayUIManager();
            }
            catch (System.Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] WeaponProficiencyBarView 등록 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
        
        /// <summary>
        /// 경험치 바 업데이트 코루틴 (주기적으로 업데이트)
        /// 무기를 들었을 때만 경험치 바를 표시합니다.
        /// </summary>
        private System.Collections.IEnumerator UpdateProficiencyBarCoroutine()
        {
            // 초기 대기 (플레이어가 준비될 때까지)
            yield return new WaitForSeconds(1.0f);
            
            while (true)
            {
                yield return new WaitForSeconds(0.1f); // 0.1초마다 업데이트 (더 빠른 반응)
                
                try
                {
                    var player = CharacterMainControl.Main;
                    if (player == null || player.agentHolder == null)
                        continue;
                    
                    // 현재 들고 있는 무기 확인
                    var currentAgent = player.agentHolder.CurrentHoldItemAgent;
                    Item? currentWeapon = null;
                    
                    if (currentAgent != null)
                    {
                        currentWeapon = currentAgent.Item;
                    }
                    
                    // 무기를 들고 있고 무기인 경우 경험치 바 요청
                    if (currentWeapon != null && GunMaster.Helpers.GunHelper.IsWeapon(currentWeapon))
                    {
                        // WeaponProficiencyBarManager가 없으면 생성
                        var manager = UI.WeaponProficiencyBarManager.Instance;
                        if (manager == null)
                        {
                            // Manager가 없으면 View를 통해 생성 시도
                            var view = UI.WeaponProficiencyBarView.GetInstance();
                            if (view != null)
                            {
                                manager = view.BarManager;
                            }
                            
                            // 여전히 없으면 직접 생성
                            if (manager == null)
                            {
                                GameObject managerObj = new GameObject("WeaponProficiencyBarManager");
                                manager = managerObj.AddComponent<UI.WeaponProficiencyBarManager>();
                            }
                        }
                        
                        // 경험치 바 요청
                        if (manager != null)
                        {
                            UI.WeaponProficiencyBarManager.RequestProficiencyBar(currentWeapon);
                        }
                    }
                    else
                    {
                        // 무기를 들고 있지 않으면 경험치 바 제거
                        var manager = UI.WeaponProficiencyBarManager.Instance;
                        if (manager != null)
                        {
                            // Manager의 현재 바 확인 및 제거
                            var currentBar = manager.GetActiveProficiencyBar(null);
                            if (currentBar != null)
                            {
                                manager.ReleaseBar(currentBar);
                            }
                        }
                    }
                }
                catch (System.Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 경험치 바 업데이트 오류 (무시됨): {ex.Message}");
#endif
                }
            }
        }
        
        /// <summary>
        /// 배치 저장 코루틴 (주기적으로 자동 저장)
        /// </summary>
        private System.Collections.IEnumerator BatchSaveCoroutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(5.0f); // 5초마다 체크
                
                try
                {
                    var dataManager = WeaponProficiencyDataManager.Instance;
                    dataManager.CheckAndSaveBatch();
                }
                catch (System.Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning($"[GunMaster] 배치 저장 오류 (무시됨): {ex.Message}");
#endif
                }
            }
        }
        
    }
}
