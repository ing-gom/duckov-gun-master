using UnityEngine;
using System;
using Duckov;
using Ducky.Sdk.Localizations;

namespace GunMaster.Components
{
    /// <summary>
    /// 플레이어 귀속 숙련도 창을 여는 InteractableBase 컴포넌트
    /// DailyQuestMod의 DailyQuestGiver 패턴을 따릅니다.
    /// InteractableBase를 직접 상속받아 DailyQuestGiver와 동일한 패턴을 사용합니다.
    /// </summary>
    public class PlayerProficiencyGiver : InteractableBase
    {
        /// <summary>
        /// DailyQuestGiver 패턴: Awake에서 base.Awake() 호출 전에 필요한 초기화 수행
        /// </summary>
        protected override void Awake()
        {
            // otherInterablesInGroup이 null일 수 있으므로 리플렉션으로 초기화
            try
            {
                var otherInterablesInGroupField = typeof(InteractableBase).GetField("otherInterablesInGroup",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                
                if (otherInterablesInGroupField != null)
                {
                    var currentValue = otherInterablesInGroupField.GetValue(this);
                    if (currentValue == null)
                    {
                        // List<InteractableBase> 생성
                        var listType = typeof(System.Collections.Generic.List<>).MakeGenericType(typeof(InteractableBase));
                        var newList = System.Activator.CreateInstance(listType);
                        otherInterablesInGroupField.SetValue(this, newList);
                    }
                }
            }
            catch (System.Exception e)
            {
                // 초기화 실패해도 계속 진행
                Debug.LogWarning($"[GunMaster] PlayerProficiencyGiver: otherInterablesInGroup 초기화 실패: {e.Message}");
            }

            try
            {
                base.Awake();
            }
            catch (System.Exception e)
            {
                // Handle Harmony patch conflicts gracefully
                Debug.LogWarning($"[GunMaster] PlayerProficiencyGiver: Base.Awake() threw exception: {e.Message}");
            }

            try
            {
                // Set interaction name with localization support using L. pattern
                overrideInteractName = true;
                InteractName ="proficiency_milestone_record_title";
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[GunMaster] PlayerProficiencyGiver: Error setting InteractName: {e}");
            }
        }

        /// <summary>
        /// DailyQuestGiver 패턴: Start를 오버라이드하지 않음
        /// DailyQuestGiver는 Start를 오버라이드하지 않고 MarkerActive도 설정하지 않습니다.
        /// MultiInteraction이 마커를 관리하므로 개별 마커는 자동으로 비활성화됩니다.
        /// </summary>

        /// <summary>
        /// DailyQuestGiver 패턴: OnDestroy에서 base.OnDestroy() 호출
        /// </summary>
        protected override void OnDestroy()
        {
            base.OnDestroy();
        }

        /// <summary>
        /// DailyQuestGiver 패턴: OnInteractStart 오버라이드
        /// Called when player starts interacting
        /// Opens the player proficiency UI
        /// </summary>
        protected override void OnInteractStart(CharacterMainControl interactCharacter)
        {
            try
            {
                base.OnInteractStart(interactCharacter);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] PlayerProficiencyGiver: Base.OnInteractStart() threw exception: {e.Message}");
            }

            // ModBehaviour를 찾아서 OpenPlayerProficiencyWindow 호출
            // 이렇게 하면 UI가 없으면 자동으로 생성됩니다
            try
            {
                var modBehaviour = UnityEngine.Object.FindObjectOfType<ModBehaviour>();
                if (modBehaviour != null)
                {
                    modBehaviour.OpenPlayerProficiencyWindow();
#if DEBUG
                    Debug.Log("[GunMaster] PlayerProficiencyGiver: Opened player proficiency UI");
#endif
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] PlayerProficiencyGiver: ModBehaviour를 찾지 못했습니다: {e.Message}");
            }

            // 대체 방법: 직접 UI 확인 및 생성
            var window = UI.PlayerProficiencyWindowCanvas.Instance;
            if (window == null)
            {
                Debug.LogWarning("[GunMaster] PlayerProficiencyGiver: PlayerProficiencyWindowCanvas.Instance is null, UI를 생성할 수 없습니다.");
                return;
            }

            try
            {
                window.Open();
#if DEBUG
                Debug.Log("[GunMaster] PlayerProficiencyGiver: Opened player proficiency UI");
#endif
            }
            catch (Exception e)
            {
                Debug.LogError($"[GunMaster] PlayerProficiencyGiver: Error opening UI: {e}");
            }
        }

        /// <summary>
        /// DailyQuestGiver 패턴: OnInteractStop 오버라이드
        /// Called when interaction stops
        /// Note: UI는 사용자가 직접 닫을 수 있으므로, 여기서는 자동으로 닫지 않습니다.
        /// 씬 전환으로 인한 OnInteractStop 호출을 방지하기 위해 UI 닫기 로직을 제거했습니다.
        /// </summary>
        protected override void OnInteractStop()
        {
            try
            {
                base.OnInteractStop();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] PlayerProficiencyGiver: Base.OnInteractStop() threw exception: {e.Message}");
            }

            // UI는 사용자가 직접 닫을 수 있으므로, OnInteractStop에서 자동으로 닫지 않습니다.
            // 씬 전환으로 인한 OnInteractStop 호출을 방지하기 위해 이 로직을 제거했습니다.
            // UI는 H 키나 ESC 키, 또는 배경 클릭으로 닫을 수 있습니다.
        }

        /// <summary>
        /// DailyQuestGiver 패턴: OnUpdate 오버라이드
        /// Called during Update while interacting
        /// Note: UI가 별도 씬에서 열리므로, 씬 전환 중 Instance가 null일 수 있습니다.
        /// 사용자가 직접 UI를 닫으면 OnInteractStop이 호출되므로 여기서는 체크하지 않습니다.
        /// </summary>
        protected override void OnUpdate(CharacterMainControl _interactCharacter, float deltaTime)
        {
            try
            {
                base.OnUpdate(_interactCharacter, deltaTime);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] PlayerProficiencyGiver: Base.OnUpdate() threw exception: {e.Message}");
            }

            // UI가 별도 씬에서 열리므로, 씬 전환 중 Instance가 null일 수 있습니다.
            // 사용자가 직접 UI를 닫으면 OnInteractStop이 호출되므로 여기서는 체크하지 않습니다.
            // 필요시 사용자가 직접 상호작용을 중지할 수 있습니다.
        }

    }
}
