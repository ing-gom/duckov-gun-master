using System.Reflection;
using UnityEngine;

namespace GunMaster.Extensions
{
    /// <summary>
    /// 리플렉션 확장 메서드
    /// ModSetting의 ReflectionExtension을 참조하여 구현
    /// </summary>
    public static class ReflectionExtension
    {
        /// <summary>
        /// 인스턴스의 필드를 가져옵니다
        /// </summary>
        public static T? GetInstanceField<T>(this object instance, string fieldName,
            BindingFlags bindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            where T : class
        {
            if (instance == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ReflectionExtension: instance가 null입니다. 필드명: {fieldName}");
#endif
                return null;
            }

            FieldInfo? fieldInfo = instance.GetType().GetField(fieldName, bindingFlags);
            if (fieldInfo == null)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] ReflectionExtension: 필드를 찾을 수 없습니다. 타입: {instance.GetType().Name}, 필드명: {fieldName}");
#endif
                return null;
            }

            return fieldInfo.GetValue(instance) as T;
        }
    }
}
