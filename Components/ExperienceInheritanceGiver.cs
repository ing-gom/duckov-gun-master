using UnityEngine;
using System;
using Duckov;
using Ducky.Sdk.Localizations;

namespace GunMaster.Components
{
    /// <summary>
    /// 경험치 이전(상속) 전용 UI를 여는 InteractableBase 컴포넌트.
    /// 작업대(SpecialAttachment_Jeff 등) MultiInteraction 메뉴에 "경험치 이전" 항목으로 표시된다.
    /// PlayerProficiencyGiver와 동일한 패턴을 사용한다.
    /// </summary>
    public class ExperienceInheritanceGiver : InteractableBase
    {
        protected override void Awake()
        {
            try
            {
                var otherInterablesInGroupField = typeof(InteractableBase).GetField("otherInterablesInGroup",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

                if (otherInterablesInGroupField != null)
                {
                    var currentValue = otherInterablesInGroupField.GetValue(this);
                    if (currentValue == null)
                    {
                        var listType = typeof(System.Collections.Generic.List<>).MakeGenericType(typeof(InteractableBase));
                        var newList = System.Activator.CreateInstance(listType);
                        otherInterablesInGroupField.SetValue(this, newList);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] ExperienceInheritanceGiver: otherInterablesInGroup 초기화 실패: {e.Message}");
            }

            try
            {
                base.Awake();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] ExperienceInheritanceGiver: Base.Awake() threw exception: {e.Message}");
            }

            try
            {
                overrideInteractName = true;
                InteractName = "experience_inheritance_title";
            }
            catch (Exception e)
            {
                Debug.LogError($"[GunMaster] ExperienceInheritanceGiver: Error setting InteractName: {e}");
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
        }

        /// <summary>
        /// 상호작용 시작 시 경험치 이전 전용 창을 연다.
        /// </summary>
        protected override void OnInteractStart(CharacterMainControl interactCharacter)
        {
            try
            {
                base.OnInteractStart(interactCharacter);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] ExperienceInheritanceGiver: Base.OnInteractStart() threw exception: {e.Message}");
            }

            try
            {
                var modBehaviour = UnityEngine.Object.FindObjectOfType<ModBehaviour>();
                if (modBehaviour != null)
                {
                    modBehaviour.OpenExperienceInheritanceWindow();
#if DEBUG
                    Debug.Log("[GunMaster] ExperienceInheritanceGiver: Opened experience inheritance UI");
#endif
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] ExperienceInheritanceGiver: ModBehaviour를 찾지 못했습니다: {e.Message}");
            }

            Debug.LogWarning("[GunMaster] ExperienceInheritanceGiver: 경험치 이전 UI를 열 수 없습니다. ModBehaviour가 없습니다.");
        }

        protected override void OnInteractStop()
        {
            try
            {
                base.OnInteractStop();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] ExperienceInheritanceGiver: Base.OnInteractStop() threw exception: {e.Message}");
            }
        }

        protected override void OnUpdate(CharacterMainControl _interactCharacter, float deltaTime)
        {
            try
            {
                base.OnUpdate(_interactCharacter, deltaTime);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[GunMaster] ExperienceInheritanceGiver: Base.OnUpdate() threw exception: {e.Message}");
            }
        }
    }
}
