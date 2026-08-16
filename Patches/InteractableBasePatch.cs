using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Ducky.Sdk.Localizations;
using GunMaster.Helpers;

namespace GunMaster.Patches
{
    /// <summary>
    /// InteractableBase에 상호작용 옵션을 추가하는 Harmony 패치
    /// 작업대(SpecialAttachment_Jeff)와 상호작용 시: 플레이어 귀속 숙련도(마일스톤 기록관), 경험치 이전(상속) 옵션 추가
    /// </summary>
    public static class InteractableBasePatch
    {
        private const string HarmonyId = "GunMaster.InteractableBase";
        private static Harmony? _harmony = null;
        private static bool _patchesApplied = false;

        /// <summary>
        /// MarkerActive 프로퍼티 캐시 (InteractableBase 파생 타입별)
        /// Awake/Start/OnEnable 마다 리플렉션 조회가 반복되지 않도록 한다.
        /// </summary>
        private static readonly Dictionary<System.Type, System.Reflection.PropertyInfo?> s_markerActiveProperties =
            new Dictionary<System.Type, System.Reflection.PropertyInfo?>();

        /// <summary>
        /// 마커 GameObject를 담고 있는 필드/프로퍼티 캐시 (InteractableBase 파생 타입별)
        /// </summary>
        private static readonly Dictionary<System.Type, System.Reflection.MemberInfo?> s_markerMembers =
            new Dictionary<System.Type, System.Reflection.MemberInfo?>();

        private static readonly string[] MarkerFieldNames =
            new[] { "interactMarker", "_interactMarker", "marker", "_marker", "interactionMarker" };

        private static readonly string[] MarkerPropertyNames =
            new[] { "InteractMarker", "Marker", "InteractionMarker" };

        /// <summary>
        /// 패치 적용
        /// </summary>
        public static void ApplyPatches()
        {
            if (_patchesApplied)
                return;

            try
            {
                var harmony = new Harmony(HarmonyId);
                _harmony = harmony;

                // InteractableBase 타입 찾기 (TypeCache: 이름당 1회만 어셈블리 탐색)
                System.Type interactableBaseType = TypeCache.Find("InteractableBase");

                if (interactableBaseType == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] InteractableBase 타입을 찾을 수 없습니다. InteractableBase 패치를 적용할 수 없습니다.");
#endif
                    return;
                }

                // Awake 메서드 패치
                var awakeMethod = interactableBaseType.GetMethod("Awake",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

                if (awakeMethod != null)
                {
                    var postfix = typeof(InteractableBasePatch).GetMethod(
                        nameof(InteractableBaseAwakePostfix),
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static
                    );

                    if (postfix != null)
                    {
                        harmony.Patch(awakeMethod, postfix: new HarmonyMethod(postfix));
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] InteractableBase.Awake 패치 적용 완료");
#endif
                    }
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] InteractableBase.Awake 메서드를 찾을 수 없습니다.");
#endif
                }

                // Start 메서드 패치 (마커가 Start에서 표시될 수 있음)
                var startMethod = interactableBaseType.GetMethod("Start",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

                if (startMethod != null)
                {
                    var postfix = typeof(InteractableBasePatch).GetMethod(
                        nameof(InteractableBaseStartPostfix),
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static
                    );

                    if (postfix != null)
                    {
                        harmony.Patch(startMethod, postfix: new HarmonyMethod(postfix));
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] InteractableBase.Start 패치 적용 완료");
#endif
                    }
                }

                // OnEnable 메서드 패치 (마커가 OnEnable에서 표시될 수 있음)
                var onEnableMethod = interactableBaseType.GetMethod("OnEnable",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

                if (onEnableMethod != null)
                {
                    var postfix = typeof(InteractableBasePatch).GetMethod(
                        nameof(InteractableBaseOnEnablePostfix),
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static
                    );

                    if (postfix != null)
                    {
                        harmony.Patch(onEnableMethod, postfix: new HarmonyMethod(postfix));
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] InteractableBase.OnEnable 패치 적용 완료");
#endif
                    }
                }

                // OnInteractStart 메서드 패치 (상호작용 시작 시 호출)
                var onInteractStartMethod = interactableBaseType.GetMethod("OnInteractStart",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

                if (onInteractStartMethod != null)
                {
                    var prefix = typeof(InteractableBasePatch).GetMethod(
                        nameof(InteractableBaseOnInteractStartPrefix),
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static
                    );

                    if (prefix != null)
                    {
                        harmony.Patch(onInteractStartMethod, prefix: new HarmonyMethod(prefix));
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] InteractableBase.OnInteractStart 패치 적용 완료");
#endif
                    }
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] InteractableBase.OnInteractStart 메서드를 찾을 수 없습니다.");
                    // 다른 가능한 메서드 이름들 시도
                    var debugPossibleMethodNames = new[] { "TryInteract", "Interact", "OnInteract", "StartInteract" };
                    foreach (var methodName in debugPossibleMethodNames)
                    {
                        var method = interactableBaseType.GetMethod(methodName,
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (method != null)
                        {
                            UnityEngine.Debug.Log($"[GunMaster] InteractableBase.{methodName} 메서드 발견 (패치하지 않음, 참고용)");
                        }
                    }
#endif
                }

                _patchesApplied = true;
            }
            catch (Exception ex)
            {
                // 패치 실패를 조용히 삼키면 원인 추적이 불가능하므로 최소한 로그는 남긴다
                UnityEngine.Debug.LogError($"[GunMaster] InteractableBasePatch.ApplyPatches 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// InteractableBase.Awake 후킹
        /// MultiInteraction이 있을 때 개별 마커를 비활성화
        /// </summary>
        private static void InteractableBaseAwakePostfix(object __instance)
        {
            DisableMarkerIfMultiInteractionExists(__instance);
        }
        
        /// <summary>
        /// InteractableBase.Start 후킹
        /// MultiInteraction이 있을 때 개별 마커를 비활성화
        /// </summary>
        private static void InteractableBaseStartPostfix(object __instance)
        {
            DisableMarkerIfMultiInteractionExists(__instance);
        }
        
        /// <summary>
        /// InteractableBase.OnEnable 후킹
        /// MultiInteraction이 있을 때 개별 마커를 비활성화
        /// </summary>
        private static void InteractableBaseOnEnablePostfix(object __instance)
        {
            DisableMarkerIfMultiInteractionExists(__instance);
        }
        
        /// <summary>
        /// MarkerActive 프로퍼티 조회 (타입별 캐시)
        /// </summary>
        private static System.Reflection.PropertyInfo? GetMarkerActiveProperty(System.Type instanceType)
        {
            if (s_markerActiveProperties.TryGetValue(instanceType, out var cached))
                return cached;

            var property = instanceType.GetProperty("MarkerActive",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

            s_markerActiveProperties[instanceType] = property;
            return property;
        }

        /// <summary>
        /// 마커 GameObject를 담고 있는 필드/프로퍼티 조회 (타입별 캐시)
        /// 필드 후보를 먼저 확인하고, 없으면 프로퍼티 후보를 확인한다.
        /// </summary>
        private static System.Reflection.MemberInfo? GetMarkerMember(System.Type instanceType)
        {
            if (s_markerMembers.TryGetValue(instanceType, out var cached))
                return cached;

            System.Reflection.MemberInfo? member = null;

            foreach (var fieldName in MarkerFieldNames)
            {
                var field = instanceType.GetField(fieldName,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (field != null && typeof(GameObject).IsAssignableFrom(field.FieldType))
                {
                    member = field;
                    break;
                }
            }

            if (member == null)
            {
                foreach (var propName in MarkerPropertyNames)
                {
                    var property = instanceType.GetProperty(propName,
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (property != null && typeof(GameObject).IsAssignableFrom(property.PropertyType))
                    {
                        member = property;
                        break;
                    }
                }
            }

            s_markerMembers[instanceType] = member;
            return member;
        }

        /// <summary>
        /// 캐시된 멤버에서 마커 GameObject 값을 읽는다.
        /// </summary>
        private static GameObject? GetMarkerValue(System.Reflection.MemberInfo? member, object instance)
        {
            if (member == null)
                return null;

            if (member is System.Reflection.FieldInfo field)
                return field.GetValue(instance) as GameObject;

            if (member is System.Reflection.PropertyInfo property)
                return property.GetValue(instance) as GameObject;

            return null;
        }

        /// <summary>
        /// MultiInteraction이 있을 때 개별 마커를 비활성화하는 공통 로직
        /// </summary>
        private static void DisableMarkerIfMultiInteractionExists(object __instance)
        {
            try
            {
                if (__instance == null)
                    return;
                
                // GameObject 찾기
                GameObject gameObject = null;
                if (__instance is MonoBehaviour mb)
                {
                    gameObject = mb.gameObject;
                }
                else
                {
                    var gameObjectProperty = __instance.GetType().GetProperty("gameObject");
                    if (gameObjectProperty != null)
                    {
                        gameObject = gameObjectProperty.GetValue(__instance) as GameObject;
                    }
                }
                
                if (gameObject == null)
                    return;
                
                // MultiInteraction 확인 (자신 또는 부모 GameObject에서)
                // 이 메서드는 맵의 모든 InteractableBase에 대해 Awake/Start/OnEnable 3회 호출되므로
                // 타입/멤버 조회는 반드시 캐시를 사용한다 (전체 어셈블리 순회 금지)
                System.Type multiInteractionType = TypeCache.Find("MultiInteraction");

                if (multiInteractionType != null)
                {
                    // 자신의 GameObject에서 MultiInteraction 확인
                    var multiInteraction = gameObject.GetComponent(multiInteractionType);
                    
                    // 없으면 부모 GameObject에서 확인
                    if (multiInteraction == null && gameObject.transform.parent != null)
                    {
                        multiInteraction = gameObject.transform.parent.GetComponent(multiInteractionType);
                    }
                    
                    if (multiInteraction != null)
                    {
                        // MultiInteraction이 있으면 개별 마커 비활성화
                        var markerActiveProperty = GetMarkerActiveProperty(__instance.GetType());

                        if (markerActiveProperty != null)
                        {
                            var currentMarkerActive = (bool)markerActiveProperty.GetValue(__instance);
                            if (currentMarkerActive)
                            {
                                markerActiveProperty.SetValue(__instance, false);
#if DEBUG
                                var methodName = new System.Diagnostics.StackTrace().GetFrame(1)?.GetMethod()?.Name ?? "Unknown";
                                UnityEngine.Debug.Log($"[GunMaster] {__instance.GetType().Name}.{methodName}: MarkerActive를 false로 설정 (MultiInteraction이 마커 관리)");
#endif
                            }
                        }
                        
                        // 마커 GameObject도 직접 비활성화 시도 (멤버 조회 결과는 타입별로 캐시)
                        var markerMember = GetMarkerMember(__instance.GetType());
                        GameObject marker = GetMarkerValue(markerMember, __instance);

                        if (marker != null && marker.activeSelf)
                        {
                            marker.SetActive(false);
#if DEBUG
                            var methodName = new System.Diagnostics.StackTrace().GetFrame(1)?.GetMethod()?.Name ?? "Unknown";
                            UnityEngine.Debug.Log($"[GunMaster] {__instance.GetType().Name}.{methodName}: 마커 GameObject 비활성화 완료");
#endif
                        }
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] DisableMarkerIfMultiInteractionExists 오류: {ex.Message}");
#endif
            }
        }

        /// <summary>
        /// InteractableBase.OnInteractStart 후킹
        /// InteractName이 "플레이어 귀속 숙련도"인 경우 플레이어 귀속 숙련도 창 열기
        /// </summary>
        private static void InteractableBaseOnInteractStartPrefix(object __instance)
        {
            try
            {
                if (__instance == null)
                    return;

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] InteractableBase.OnInteractStart 호출됨: {__instance.GetType().Name}");
#endif

                // GameObject로 변환
                GameObject gameObject = null;
                
                if (__instance is MonoBehaviour mb)
                {
                    gameObject = mb.gameObject;
                }
                else
                {
                    var gameObjectProperty = __instance.GetType().GetProperty("gameObject");
                    if (gameObjectProperty != null)
                    {
                        gameObject = gameObjectProperty.GetValue(__instance) as GameObject;
                    }
                }

                if (gameObject == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] InteractableBase.OnInteractStart: GameObject를 찾을 수 없습니다.");
#endif
                    return;
                }

#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] InteractableBase.OnInteractStart: GameObject 이름 = {gameObject.name}");
#endif

                // InteractName 프로퍼티 확인
                var interactNameProperty = __instance.GetType().GetProperty("InteractName",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                
                if (interactNameProperty == null)
                {
                    // 다른 가능한 이름들 시도
                    var possibleNames = new[] { "interactName", "name", "Name", "InteractionName" };
                    foreach (var name in possibleNames)
                    {
                        interactNameProperty = __instance.GetType().GetProperty(name,
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (interactNameProperty != null)
                            break;
                    }
                }

                if (interactNameProperty == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] InteractableBase.OnInteractStart: InteractName 프로퍼티를 찾을 수 없습니다.");
#endif
                    return;
                }

                var interactName = interactNameProperty.GetValue(__instance) as string;
                
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] InteractableBase.OnInteractStart: InteractName = '{interactName}'");
#endif

                // SpecialAttachment_Jeff인 경우 MultiInteraction의 Interactables를 확인
                if (gameObject.name.Contains("SpecialAttachment_Jeff", StringComparison.OrdinalIgnoreCase))
                {
                    var multiInteraction = gameObject.GetComponent("MultiInteraction");
                    if (multiInteraction != null)
                    {
                        var interactablesProperty = multiInteraction.GetType().GetProperty("Interactables",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        
                        if (interactablesProperty != null)
                        {
                            var interactablesCollection = interactablesProperty.GetValue(multiInteraction);
                            if (interactablesCollection != null)
                            {
                                var collectionType = interactablesCollection.GetType();
                                
                                // 각 항목 확인
                                var enumeratorMethod = collectionType.GetMethod("GetEnumerator");
                                if (enumeratorMethod != null)
                                {
                                    var enumerator = enumeratorMethod.Invoke(interactablesCollection, null);
                                    var moveNextMethod = enumerator.GetType().GetMethod("MoveNext");
                                    var currentProperty = enumerator.GetType().GetProperty("Current");
                                    
                                    while ((bool)moveNextMethod.Invoke(enumerator, null))
                                    {
                                        var item = currentProperty.GetValue(enumerator);
                                        if (item == __instance)
                                        {
                                            // 현재 선택된 항목이 PlayerProficiencyGiver인지 확인
                                            var itemInteractNameProperty = item.GetType().GetProperty("InteractName",
                                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                                            if (itemInteractNameProperty != null)
                                            {
                                                var itemInteractName = itemInteractNameProperty.GetValue(item) as string;
                                                string cleanItemInteractName = itemInteractName?.Replace("*", "").Trim() ?? "";
                                                
                                                // 마일스톤 기록관인지 확인
                                                if (!string.IsNullOrEmpty(cleanItemInteractName) && 
                                                    cleanItemInteractName.Contains(L.UI.MilestoneRecordTitle, StringComparison.OrdinalIgnoreCase))
                                                {
                                                    // 플레이어 귀속 숙련도 창 열기
                                                    var proficiencyWindow = GunMaster.UI.PlayerProficiencyWindowCanvas.Instance;
                                                    if (proficiencyWindow != null)
                                                    {
                                                        proficiencyWindow.Open();
#if DEBUG
                                                        UnityEngine.Debug.Log("[GunMaster] InteractableBase.OnInteractStart: 마일스톤 기록관 창 열기 완료");
#endif
                                                    }
                                                    else
                                                    {
#if DEBUG
                                                        UnityEngine.Debug.LogWarning("[GunMaster] InteractableBase.OnInteractStart: PlayerProficiencyWindowCanvas.Instance가 null입니다.");
#endif
                                                    }
                                                    return; // 처리 완료
                                                }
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
                UnityEngine.Debug.LogError($"[GunMaster] InteractableBaseOnInteractStartPrefix 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }


        /// <summary>
        /// 기존 MultiInteraction에 추가 (외부에서 호출 가능)
        /// </summary>
        public static void AddToMultiInteractionForObject(Component multiInteraction, Component newInteractable)
        {
            try
            {
                var multiInteractionType = multiInteraction.GetType();

                // interactables 필드 찾기
                var interactablesField = multiInteractionType.GetField("interactables",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                if (interactablesField == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] MultiInteraction의 'interactables' 필드를 찾을 수 없습니다.");
#endif
                    return;
                }

                var interactablesList = interactablesField.GetValue(multiInteraction);
                if (interactablesList == null)
                    return;

                // InteractableBase 타입 찾기 (캐시)
                System.Type interactableBaseType = TypeCache.Find("InteractableBase");

                if (interactableBaseType == null)
                    return;
                
                // PlayerProficiencyGiver는 InteractableBase를 직접 상속받으므로
                // IsAssignableFrom으로 확인하면 됩니다.
                if (!interactableBaseType.IsAssignableFrom(newInteractable.GetType()))
                {
                    return;
                }

                // Add 메서드 호출
                var listType = interactablesList.GetType();
                var addMethod = listType.GetMethod("Add");
                var containsMethod = listType.GetMethod("Contains");
                
                // 이미 포함되어 있지 않으면 추가
                if (!(bool)containsMethod.Invoke(interactablesList, new object[] { newInteractable }))
                {
                    addMethod.Invoke(interactablesList, new object[] { newInteractable });
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] 기존 MultiInteraction에 {newInteractable.GetType().Name} 추가 완료.");
#endif
                }
                else
                {
#if DEBUG
                    UnityEngine.Debug.Log($"[GunMaster] {newInteractable.GetType().Name}는 이미 MultiInteraction에 포함되어 있습니다.");
#endif
                    return;
                }

                // Interactables 프로퍼티는 읽기 전용이므로 내부 필드만 업데이트합니다.
                // Interactables 프로퍼티는 내부 필드를 참조하는 ReadOnlyCollection을 반환하므로,
                // 내부 필드를 업데이트하면 프로퍼티도 자동으로 반영됩니다.
#if DEBUG
                var countProperty = listType.GetProperty("Count");
                int count = (int)countProperty.GetValue(interactablesList);
                UnityEngine.Debug.Log($"[GunMaster] 기존 MultiInteraction에 {newInteractable.GetType().Name} 추가 완료. 총 {count}개 항목.");
                
                // Interactables 프로퍼티 확인 (읽기 전용이므로 SetValue 불가)
                var interactablesProperty = multiInteractionType.GetProperty("Interactables",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (interactablesProperty != null)
                {
                    var interactablesCollection = interactablesProperty.GetValue(multiInteraction);
                    if (interactablesCollection != null)
                    {
                        var collectionType = interactablesCollection.GetType();
                        var collectionCountProperty = collectionType.GetProperty("Count");
                        int collectionCount = (int)collectionCountProperty.GetValue(interactablesCollection);
                        UnityEngine.Debug.Log($"[GunMaster] MultiInteraction의 Interactables 프로퍼티: {collectionCount}개 항목 (내부 필드: {count}개)");
                    }
                }
#endif

#if DEBUG
                // 추가 후 리스트 상태 확인
                var countProperty2 = listType.GetProperty("Count");
                int count2 = (int)countProperty2.GetValue(interactablesList);
                UnityEngine.Debug.Log($"[GunMaster] 기존 MultiInteraction에 PlayerProficiencyInteractable 추가 완료. 총 {count2}개 InteractableBase");
                
                // 각 InteractableBase의 InteractName 확인
                var getItemMethod = listType.GetMethod("get_Item", new[] { typeof(int) });
                if (getItemMethod != null)
                {
                    for (int i = 0; i < count2; i++)
                    {
                        var item = getItemMethod.Invoke(interactablesList, new object[] { i });
                        if (item != null)
                        {
                            var interactNameProperty = item.GetType().GetProperty("InteractName",
                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                            if (interactNameProperty != null)
                            {
                                var interactName = interactNameProperty.GetValue(item) as string;
                                UnityEngine.Debug.Log($"[GunMaster] MultiInteraction[{i}]: {item.GetType().Name}, InteractName: '{interactName}'");
                            }
                            else
                            {
                                UnityEngine.Debug.Log($"[GunMaster] MultiInteraction[{i}]: {item.GetType().Name}, InteractName: (프로퍼티 없음)");
                            }
                        }
                    }
                }
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] AddToMultiInteraction 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }


        /// <summary>
        /// 패치 제거
        /// </summary>
        public static void RemovePatches()
        {
            if (!_patchesApplied)
                return;

            try
            {
                var harmony = _harmony ?? new Harmony(HarmonyId);
                harmony.UnpatchAll(HarmonyId);
                _harmony = null;
                _patchesApplied = false;
                s_markerActiveProperties.Clear();
                s_markerMembers.Clear();
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] InteractableBase 패치 제거 완료");
#endif
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] InteractableBase 패치 제거 오류: {ex.Message}");
#endif
            }
        }

        
        /// <summary>
        /// MultiInteractionMenu.Setup Prefix 패치
        /// Setup 메서드가 호출되기 전에 Interactables를 확인하고 PlayerProficiencyGiver가 포함되어 있는지 확인
        /// MultiInteractionMenu.Setup(MultiInteraction target) 메서드와 동일한 시그니처
        /// </summary>
        private static void MultiInteractionMenuSetupPrefix(object __instance, object target)
        {
            // SetupAndShowPrefix와 동일한 로직 사용
            EnsurePlayerProficiencyGiverInInteractables(__instance, target);
        }
        
        /// <summary>
        /// MultiInteractionMenu.SetupAndShow Prefix 패치
        /// 메뉴가 표시되기 전에 Interactables를 확인하고 PlayerProficiencyGiver가 포함되어 있는지 확인
        /// 매개변수 이름이 target이므로 Harmony의 __0를 사용하거나 매개변수 이름을 target으로 변경
        /// </summary>
        private static void MultiInteractionMenuSetupAndShowPrefix(object __instance, object target)
        {
            EnsurePlayerProficiencyGiverInInteractables(__instance, target);
        }
        
        /// <summary>
        /// Interactables에 PlayerProficiencyGiver가 포함되어 있는지 확인하고 추가하는 공통 로직
        /// </summary>
        private static void EnsurePlayerProficiencyGiverInInteractables(object __instance, object multiInteraction)
        {
            try
            {
                if (multiInteraction == null)
                    return;
                
                // GameObject 찾기
                GameObject gameObject = null;
                if (multiInteraction is MonoBehaviour mb)
                {
                    gameObject = mb.gameObject;
                }
                else
                {
                    var gameObjectProperty = multiInteraction.GetType().GetProperty("gameObject");
                    if (gameObjectProperty != null)
                    {
                        gameObject = gameObjectProperty.GetValue(multiInteraction) as GameObject;
                    }
                }
                
                // SpecialAttachment_Jeff인 경우에만 처리 (MultiInteraction 사용)
                // PlayerStorage는 창고/창고 확장 패턴을 사용하므로 MultiInteraction을 사용하지 않음
                if (gameObject != null && gameObject.name.Contains("SpecialAttachment_Jeff", StringComparison.OrdinalIgnoreCase))
                {
                    // PlayerProficiencyGiver 확인 (부모 또는 자식 GameObject에서)
                    GunMaster.Components.PlayerProficiencyGiver proficiencyGiver = null;
                    
                    // 부모 GameObject에서 확인
                    proficiencyGiver = gameObject.GetComponent<GunMaster.Components.PlayerProficiencyGiver>();
                    
                    // 자식 GameObject에서 확인
                    if (proficiencyGiver == null)
                    {
                        for (int i = 0; i < gameObject.transform.childCount; i++)
                        {
                            var child = gameObject.transform.GetChild(i);
                            if (child.name == "PlayerProficiencyGiver")
                            {
                                proficiencyGiver = child.GetComponent<GunMaster.Components.PlayerProficiencyGiver>();
                                if (proficiencyGiver != null)
                                    break;
                            }
                        }
                    }
                    
                    if (proficiencyGiver != null)
                    {
                        // InteractName에서 * 제거 (표시 시 *가 추가되는 것을 방지)
                        var interactNameProperty = proficiencyGiver.GetType().GetProperty("InteractName",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (interactNameProperty != null)
                        {
                            string currentInteractName = interactNameProperty.GetValue(proficiencyGiver) as string ?? "";
                            // *가 포함되어 있으면 제거
                            if (currentInteractName.Contains("*"))
                            {
                                string cleanInteractName = currentInteractName.Replace("*", "").Trim();
                                interactNameProperty.SetValue(proficiencyGiver, cleanInteractName);
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] MultiInteractionMenu.SetupAndShow Prefix: {gameObject.name}의 PlayerProficiencyGiver InteractName에서 * 제거: '{currentInteractName}' -> '{cleanInteractName}'");
#endif
                            }
                        }
                        
                        // MarkerActive를 true로 설정 (메뉴에 표시되도록)
                        var markerActiveProperty = proficiencyGiver.GetType().GetProperty("MarkerActive",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (markerActiveProperty != null)
                        {
                            bool markerActive = (bool)markerActiveProperty.GetValue(proficiencyGiver);
                            
                            // false인 경우에만 true로 설정 (메뉴에 표시되도록)
                            if (!markerActive)
                            {
                                markerActiveProperty.SetValue(proficiencyGiver, true);
#if DEBUG
                                UnityEngine.Debug.Log($"[GunMaster] MultiInteractionMenu.SetupAndShow Prefix: {gameObject.name}의 PlayerProficiencyGiver MarkerActive를 true로 설정");
#endif
                            }
                        }
                        
                        // Interactables에 포함되어 있는지 확인
                        var interactablesProperty = multiInteraction.GetType().GetProperty("Interactables",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        
                        if (interactablesProperty != null)
                        {
                            var interactablesCollection = interactablesProperty.GetValue(multiInteraction);
                            if (interactablesCollection != null)
                            {
                                var collectionType = interactablesCollection.GetType();
                                var containsMethod = collectionType.GetMethod("Contains", new[] { typeof(object) });
                                
                                if (containsMethod != null)
                                {
                                    bool contains = (bool)containsMethod.Invoke(interactablesCollection, new object[] { proficiencyGiver });
                                    
                                    if (!contains)
                                    {
                                        // Interactables에 포함되지 않았으면 추가
                                        AddToMultiInteractionForObject(multiInteraction as Component, proficiencyGiver);
#if DEBUG
                                        UnityEngine.Debug.Log($"[GunMaster] MultiInteractionMenu.SetupAndShow Prefix: {gameObject.name}의 PlayerProficiencyGiver를 Interactables에 추가");
#endif
                                    }
                                }
                            }
                        }
                    }

                    // ExperienceInheritanceGiver(경험치 이전) 확인 및 메뉴에 추가
                    GunMaster.Components.ExperienceInheritanceGiver inheritanceGiver = null;
                    inheritanceGiver = gameObject.GetComponent<GunMaster.Components.ExperienceInheritanceGiver>();
                    if (inheritanceGiver == null)
                    {
                        for (int i = 0; i < gameObject.transform.childCount; i++)
                        {
                            var child = gameObject.transform.GetChild(i);
                            if (child.name == "ExperienceInheritanceGiver")
                            {
                                inheritanceGiver = child.GetComponent<GunMaster.Components.ExperienceInheritanceGiver>();
                                if (inheritanceGiver != null)
                                    break;
                            }
                        }
                    }

                    if (inheritanceGiver != null)
                    {
                        var interactNameProperty = inheritanceGiver.GetType().GetProperty("InteractName",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (interactNameProperty != null)
                        {
                            string currentInteractName = interactNameProperty.GetValue(inheritanceGiver) as string ?? "";
                            if (currentInteractName.Contains("*"))
                            {
                                string cleanInteractName = currentInteractName.Replace("*", "").Trim();
                                interactNameProperty.SetValue(inheritanceGiver, cleanInteractName);
                            }
                        }

                        var markerActiveProperty = inheritanceGiver.GetType().GetProperty("MarkerActive",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (markerActiveProperty != null)
                        {
                            bool markerActive = (bool)markerActiveProperty.GetValue(inheritanceGiver);
                            if (!markerActive)
                                markerActiveProperty.SetValue(inheritanceGiver, true);
                        }

                        var interactablesProperty = multiInteraction.GetType().GetProperty("Interactables",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (interactablesProperty != null)
                        {
                            var interactablesCollection = interactablesProperty.GetValue(multiInteraction);
                            if (interactablesCollection != null)
                            {
                                var collectionType = interactablesCollection.GetType();
                                var containsMethod = collectionType.GetMethod("Contains", new[] { typeof(object) });
                                if (containsMethod != null)
                                {
                                    bool contains = (bool)containsMethod.Invoke(interactablesCollection, new object[] { inheritanceGiver });
                                    if (!contains)
                                    {
                                        AddToMultiInteractionForObject(multiInteraction as Component, inheritanceGiver);
#if DEBUG
                                        UnityEngine.Debug.Log($"[GunMaster] MultiInteractionMenu.SetupAndShow Prefix: {gameObject.name}의 ExperienceInheritanceGiver를 Interactables에 추가");
#endif
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] MultiInteractionMenu.SetupAndShow Prefix 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
        
        
        /// <summary>
        /// MultiInteractionMenuButton.Setup Postfix 패치
        /// 버튼 텍스트에서 * 제거
        /// </summary>
        private static void MultiInteractionMenuButtonSetupPostfix(object __instance, object interactableBase)
        {
            try
            {
                // 버튼의 텍스트 컴포넌트 찾기
                // MonoBehaviour인 경우 GetComponent 사용
                if (__instance is MonoBehaviour mb)
                {
                    var textComponent = mb.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                    if (textComponent != null)
                    {
                        string currentText = textComponent.text ?? "";
                        if (currentText.Contains("*"))
                        {
                            string cleanText = currentText.Replace("*", "").Trim();
                            textComponent.text = cleanText;
#if DEBUG
                            UnityEngine.Debug.Log($"[GunMaster] MultiInteractionMenuButton.Setup Postfix: 버튼 텍스트에서 * 제거: '{currentText}' -> '{cleanText}'");
#endif
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] MultiInteractionMenuButtonSetupPostfix 오류: {ex.Message}");
            }
        }

    }
}
