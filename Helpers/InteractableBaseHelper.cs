using UnityEngine;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace GunMaster.Helpers
{
    /// <summary>
    /// InteractableBase 관련 헬퍼 클래스
    /// otherInterablesInGroup에 안전하게 접근하고 항목을 추가하는 기능 제공
    /// </summary>
    public static class InteractableBaseHelper
    {
        private static System.Type? _interactableBaseType;
        private static FieldInfo? _interactableGroupField;
        private static FieldInfo? _otherInterablesInGroupField;
        
        /// <summary>
        /// InteractableBase 타입과 필드 정보를 초기화
        /// </summary>
        private static void Initialize()
        {
            if (_interactableBaseType != null)
                return;
            
            // InteractableBase 타입 찾기 (TypeCache: 이름당 1회만 어셈블리 탐색)
            _interactableBaseType = TypeCache.Find("InteractableBase");

            if (_interactableBaseType == null)
            {
                Debug.LogError("[GunMaster] InteractableBaseHelper: InteractableBase 타입을 찾을 수 없습니다.");
                return;
            }
            
            // 필드 정보 캐싱
            _interactableGroupField = _interactableBaseType.GetField("interactableGroup",
                BindingFlags.Instance | BindingFlags.Public);
            
            _otherInterablesInGroupField = _interactableBaseType.GetField("otherInterablesInGroup",
                BindingFlags.Instance | BindingFlags.NonPublic);
            
            if (_interactableGroupField == null)
            {
                Debug.LogError("[GunMaster] InteractableBaseHelper: interactableGroup 필드를 찾을 수 없습니다.");
            }
            
            if (_otherInterablesInGroupField == null)
            {
                Debug.LogError("[GunMaster] InteractableBaseHelper: otherInterablesInGroup 필드를 찾을 수 없습니다.");
            }
        }
        
        /// <summary>
        /// otherInterablesInGroup에 InteractableBase를 추가
        /// </summary>
        /// <param name="target">대상 InteractableBase (예: InteractableLootbox)</param>
        /// <param name="itemToAdd">추가할 InteractableBase (예: PlayerProficiencyGiver)</param>
        /// <returns>성공 여부</returns>
        public static bool AddToInteractableGroup(object target, object itemToAdd)
        {
            try
            {
                Initialize();
                
                if (_interactableBaseType == null || _interactableGroupField == null || _otherInterablesInGroupField == null)
                {
                    Debug.LogError("[GunMaster] InteractableBaseHelper: 초기화 실패");
                    return false;
                }
                
                if (target == null || itemToAdd == null)
                {
                    Debug.LogError("[GunMaster] InteractableBaseHelper: target 또는 itemToAdd가 null입니다.");
                    return false;
                }
                
                // target이 InteractableBase 타입인지 확인
                if (!_interactableBaseType.IsAssignableFrom(target.GetType()))
                {
                    Debug.LogError($"[GunMaster] InteractableBaseHelper: target이 InteractableBase 타입이 아닙니다. 타입: {target.GetType().Name}");
                    return false;
                }
                
                // itemToAdd가 InteractableBase 타입인지 확인
                if (!_interactableBaseType.IsAssignableFrom(itemToAdd.GetType()))
                {
                    Debug.LogError($"[GunMaster] InteractableBaseHelper: itemToAdd가 InteractableBase 타입이 아닙니다. 타입: {itemToAdd.GetType().Name}");
                    return false;
                }
                
                // interactableGroup을 true로 설정
                _interactableGroupField.SetValue(target, true);
                
                // otherInterablesInGroup 리스트 가져오기
                var otherInterablesList = _otherInterablesInGroupField.GetValue(target);
                
                if (otherInterablesList == null)
                {
                    Debug.LogError("[GunMaster] InteractableBaseHelper: otherInterablesInGroup 리스트가 null입니다.");
                    return false;
                }
                
                var listType = otherInterablesList.GetType();
                
                // Contains 메서드로 이미 포함되어 있는지 확인
                var containsMethod = listType.GetMethod("Contains", new[] { _interactableBaseType });
                if (containsMethod != null)
                {
                    bool contains = (bool)containsMethod.Invoke(otherInterablesList, new object[] { itemToAdd });
                    if (contains)
                    {
#if DEBUG
                        Debug.Log($"[GunMaster] InteractableBaseHelper: {itemToAdd.GetType().Name}가 이미 otherInterablesInGroup에 포함되어 있습니다.");
#endif
                        return true; // 이미 포함되어 있으면 성공으로 간주
                    }
                }
                
                // Add 메서드로 추가
                var addMethod = listType.GetMethod("Add", new[] { _interactableBaseType });
                if (addMethod == null)
                {
                    Debug.LogError("[GunMaster] InteractableBaseHelper: Add 메서드를 찾을 수 없습니다.");
                    return false;
                }
                
                addMethod.Invoke(otherInterablesList, new object[] { itemToAdd });
                
#if DEBUG
                Debug.Log($"[GunMaster] InteractableBaseHelper: {itemToAdd.GetType().Name}를 {target.GetType().Name}의 otherInterablesInGroup에 추가 완료");
#endif
                
                // InteractableBase.Awake()에서 하는 작업을 수동으로 수행
                // 1. MarkerActive = false
                // 2. transform.position = target.transform.position
                // 3. transform.rotation = target.transform.rotation
                // 4. interactMarkerOffset = target.interactMarkerOffset
                
                var markerActiveProperty = itemToAdd.GetType().GetProperty("MarkerActive",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (markerActiveProperty != null)
                {
                    markerActiveProperty.SetValue(itemToAdd, false);
                }
                
                // 위치와 회전 동기화
                var targetTransform = (target as MonoBehaviour)?.transform;
                var itemTransform = (itemToAdd as MonoBehaviour)?.transform;
                
                if (targetTransform != null && itemTransform != null)
                {
                    itemTransform.position = targetTransform.position;
                    itemTransform.rotation = targetTransform.rotation;
                }
                
                // interactMarkerOffset 동기화
                var interactMarkerOffsetField = _interactableBaseType.GetField("interactMarkerOffset",
                    BindingFlags.Instance | BindingFlags.Public);
                if (interactMarkerOffsetField != null)
                {
                    var offset = interactMarkerOffsetField.GetValue(target);
                    interactMarkerOffsetField.SetValue(itemToAdd, offset);
                }
                
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GunMaster] InteractableBaseHelper.AddToInteractableGroup 오류: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }
        
        /// <summary>
        /// otherInterablesInGroup의 현재 상태를 로깅
        /// </summary>
        /// <param name="target">대상 InteractableBase</param>
        public static void LogInteractableGroupStatus(object target)
        {
            try
            {
                Initialize();
                
                if (_interactableBaseType == null || _interactableGroupField == null || _otherInterablesInGroupField == null)
                    return;
                
                if (target == null || !_interactableBaseType.IsAssignableFrom(target.GetType()))
                    return;
                
                bool isGroup = (bool)_interactableGroupField.GetValue(target);
                var otherInterablesList = _otherInterablesInGroupField.GetValue(target);
                
                if (otherInterablesList == null)
                {
                    Debug.Log($"[GunMaster] InteractableBaseHelper: {target.GetType().Name}의 otherInterablesInGroup이 null입니다.");
                    return;
                }
                
                var listType = otherInterablesList.GetType();
                var countProperty = listType.GetProperty("Count");
                int count = (int)countProperty.GetValue(otherInterablesList);
                
                Debug.Log($"[GunMaster] InteractableBaseHelper: {target.GetType().Name}의 otherInterablesInGroup 상태:");
                Debug.Log($"[GunMaster]   - interactableGroup: {isGroup}");
                Debug.Log($"[GunMaster]   - otherInterablesInGroup.Count: {count}");
                
                // 각 항목 상세 정보
                var enumeratorMethod = listType.GetMethod("GetEnumerator");
                if (enumeratorMethod != null)
                {
                    var enumerator = enumeratorMethod.Invoke(otherInterablesList, null);
                    var moveNextMethod = enumerator.GetType().GetMethod("MoveNext");
                    var currentProperty = enumerator.GetType().GetProperty("Current");
                    
                    int index = 0;
                    while ((bool)moveNextMethod.Invoke(enumerator, null))
                    {
                        var item = currentProperty.GetValue(enumerator);
                        if (item != null)
                        {
                            var itemType = item.GetType();
                            var itemGameObjectProperty = itemType.GetProperty("gameObject");
                            GameObject itemGameObject = null;
                            if (itemGameObjectProperty != null)
                            {
                                itemGameObject = itemGameObjectProperty.GetValue(item) as GameObject;
                            }
                            
                            var itemInteractNameProperty = itemType.GetProperty("InteractName",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                            string itemInteractName = "N/A";
                            if (itemInteractNameProperty != null)
                            {
                                itemInteractName = itemInteractNameProperty.GetValue(item) as string ?? "N/A";
                            }
                            
                            var itemMarkerActiveProperty = itemType.GetProperty("MarkerActive",
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                            bool itemMarkerActive = false;
                            if (itemMarkerActiveProperty != null)
                            {
                                itemMarkerActive = (bool)itemMarkerActiveProperty.GetValue(item);
                            }
                            
                            Debug.Log($"[GunMaster]   - [{index}] {itemType.Name} (GameObject: {itemGameObject?.name ?? "N/A"}), InteractName: '{itemInteractName}', MarkerActive: {itemMarkerActive}");
                        }
                        index++;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GunMaster] InteractableBaseHelper.LogInteractableGroupStatus 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
}
