using UnityEngine;
using System;

namespace GunMaster.Components
{
    /// <summary>
    /// 플레이어 귀속 숙련도 창을 여는 InteractableBase 래퍼 컴포넌트
    /// SpecialAttachment_Jeff에 추가되어 상호작용 목록에 표시됩니다.
    /// InteractableBase를 동적으로 추가하고 래핑합니다.
    /// </summary>
    public class PlayerProficiencyInteractable : MonoBehaviour
    {
        private static System.Type _interactableBaseType = null;
        private Component _interactableBaseComponent = null;

        private void Awake()
        {
            try
            {
                // InteractableBase 타입 찾기
                if (_interactableBaseType == null)
                {
                    // TypeCache: 이름당 1회만 어셈블리 탐색
                    _interactableBaseType = GunMaster.Helpers.TypeCache.Find("InteractableBase");
                }

                if (_interactableBaseType == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogError("[GunMaster] PlayerProficiencyInteractable: InteractableBase 타입을 찾을 수 없습니다.");
#endif
                    return;
                }

                // 기존 InteractableBase를 찾아서 같은 타입의 구체적인 구현 클래스를 찾습니다
                // 기존 InteractableBase를 재사용하지 않고, 새로운 인스턴스를 생성합니다
                var existingInteractable = gameObject.GetComponent(_interactableBaseType);
                System.Type concreteType = null;
                
                if (existingInteractable != null)
                {
                    // 기존 InteractableBase의 구체적인 타입을 사용
                    var existingType = existingInteractable.GetType();
                    
                    // QuestGiver는 특정 초기화가 필요하므로 사용하지 않습니다
                    if (existingType.Name == "QuestGiver")
                    {
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] PlayerProficiencyInteractable: QuestGiver는 특정 초기화가 필요하므로 다른 타입을 찾습니다.");
#endif
                        // QuestGiver를 사용하지 않고 다른 구현을 찾습니다
                        concreteType = null;
                    }
                    else
                    {
                        concreteType = existingType;
#if DEBUG
                        UnityEngine.Debug.Log($"[GunMaster] PlayerProficiencyInteractable: 기존 InteractableBase 타입 발견: {concreteType.Name}");
#endif
                    }
                }
                else
                {
                    // InteractableBase의 구체적인 구현 클래스를 찾습니다
                    foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        try
                        {
                            // QuestGiver 같은 구체적인 구현 클래스를 찾습니다
                            var types = assembly.GetTypes();
                            foreach (var type in types)
                            {
                                if (type != _interactableBaseType && 
                                    !type.IsAbstract && 
                                    _interactableBaseType.IsAssignableFrom(type))
                                {
                                    concreteType = type;
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] PlayerProficiencyInteractable: 구체적인 InteractableBase 타입 발견: {type.Name}");
#endif
                                    break;
                                }
                            }
                            if (concreteType != null)
                                break;
                        }
                        catch
                        {
                            // 어셈블리 접근 실패 시 무시
                        }
                    }
                }
                
                if (concreteType == null)
                {
                    // 구체적인 타입을 찾지 못하면 InteractableBase를 직접 시도
                    concreteType = _interactableBaseType;
                }
                
                // QuestGiver, Interact_CustomFace 같은 특정 타입은 직접 추가할 수 없을 수 있으므로
                // 더 간단한 InteractableBase 구현을 찾거나, InteractableBase를 직접 사용합니다
                var problematicTypes = new[] { "QuestGiver", "Interact_CustomFace" };
                if (concreteType != null && Array.Exists(problematicTypes, name => concreteType.Name == name))
                {
                    // 특정 초기화가 필요한 타입은 사용하지 않고, 다른 구현을 찾습니다
                    System.Type simpleType = null;
                    foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        try
                        {
                            var types = assembly.GetTypes();
                            foreach (var type in types)
                            {
                                if (type != _interactableBaseType && 
                                    !Array.Exists(problematicTypes, name => type.Name == name) &&
                                    !type.IsAbstract && 
                                    _interactableBaseType.IsAssignableFrom(type))
                                {
                                    simpleType = type;
#if DEBUG
                                    UnityEngine.Debug.Log($"[GunMaster] PlayerProficiencyInteractable: 간단한 InteractableBase 타입 발견: {type.Name}");
#endif
                                    break;
                                }
                            }
                            if (simpleType != null)
                                break;
                        }
                        catch
                        {
                            // 어셈블리 접근 실패 시 무시
                        }
                    }
                    
                    if (simpleType != null)
                    {
                        concreteType = simpleType;
                    }
                    else
                    {
                        // 간단한 타입을 찾지 못하면 InteractableBase를 직접 사용
                        concreteType = _interactableBaseType;
                    }
                }
                
                // 새로운 InteractableBase 컴포넌트 추가 (기존 것을 재사용하지 않음)
                try
                {
                    _interactableBaseComponent = gameObject.AddComponent(concreteType);
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] PlayerProficiencyInteractable: 새로운 {concreteType.Name} 컴포넌트 추가 성공");
#endif
                }
                catch (Exception ex)
                {
#if DEBUG
                    UnityEngine.Debug.LogError($"[GunMaster] PlayerProficiencyInteractable: {concreteType?.Name ?? "Unknown"} 추가 실패: {ex.Message}");
                    UnityEngine.Debug.LogError($"[GunMaster] PlayerProficiencyInteractable: 스택 트레이스: {ex.StackTrace}");
#endif
                    // InteractableBase 추가 실패 시 null로 설정하고 계속 진행
                    // MultiInteraction에 직접 추가할 수 없을 수 있지만, 다른 방법을 시도합니다
                    _interactableBaseComponent = null;
                    return;
                }
                
                // InteractableBase의 필수 필드/프로퍼티 설정
                SetupInteractableBase();
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] PlayerProficiencyInteractable.Awake 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }

        private void SetupInteractableBase()
        {
            try
            {
                if (_interactableBaseComponent == null)
                    return;

                // InteractableBase의 InteractName 프로퍼티 설정
                var interactNameProperty = _interactableBaseType.GetProperty("InteractName",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                
                if (interactNameProperty != null)
                {
                    interactNameProperty.SetValue(_interactableBaseComponent, "플레이어 귀속 숙련도");
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] PlayerProficiencyInteractable: InteractName 설정 완료");
#endif
                }
                else
                {
                    // 다른 가능한 이름들 시도
                    var possibleNames = new[] { "interactName", "name", "Name", "InteractionName" };
                    foreach (var name in possibleNames)
                    {
                        var prop = _interactableBaseType.GetProperty(name,
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (prop != null)
                        {
                            prop.SetValue(_interactableBaseComponent, "플레이어 귀속 숙련도");
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] PlayerProficiencyInteractable: {name} 설정 완료");
#endif
                            break;
                        }
                    }
                }

                // OnInteractStart 메서드 후킹 시도
                var onInteractStartMethod = _interactableBaseType.GetMethod("OnInteractStart",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                
                if (onInteractStartMethod != null)
                {
                    // Harmony 패치로 OnInteractStart를 후킹하여 우리의 메서드 호출
                    // 또는 리플렉션으로 직접 호출할 수 있도록 설정
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] PlayerProficiencyInteractable.SetupInteractableBase 오류: {ex.Message}");
#endif
            }
        }

   
    }
}
