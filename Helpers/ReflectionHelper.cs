using System;
using System.Linq.Expressions;
using System.Reflection;
using UnityEngine;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 리플렉션 헬퍼 클래스
    /// 필드 접근을 위한 델리게이트 생성
    /// </summary>
    public static class ReflectionHelper
    {
        /// <summary>
        /// 필드 Getter 델리게이트 생성
        /// </summary>
        public static Func<T, TResult> CreateFieldGetter<T, TResult>(string fieldName)
        {
            try
            {
                var field = typeof(T).GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field == null)
                {
                    UnityEngine.Debug.LogError($"[GunMaster] ReflectionHelper: 필드 '{fieldName}'를 찾을 수 없습니다 (타입: {typeof(T).Name})");
                    return null;
                }

                var param = Expression.Parameter(typeof(T), "obj");
                var fieldAccess = Expression.Field(param, field);
                var lambda = Expression.Lambda<Func<T, TResult>>(fieldAccess, param);
                return lambda.Compile();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ReflectionHelper.CreateFieldGetter 오류: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 필드 Setter 델리게이트 생성
        /// </summary>
        public static Action<T, TResult> CreateFieldSetter<T, TResult>(string fieldName)
        {
            try
            {
                var field = typeof(T).GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field == null)
                {
                    UnityEngine.Debug.LogError($"[GunMaster] ReflectionHelper: 필드 '{fieldName}'를 찾을 수 없습니다 (타입: {typeof(T).Name})");
                    return null;
                }

                var param = Expression.Parameter(typeof(T), "obj");
                var valueParam = Expression.Parameter(typeof(TResult), "value");
                var fieldAccess = Expression.Field(param, field);
                var assign = Expression.Assign(fieldAccess, valueParam);
                var lambda = Expression.Lambda<Action<T, TResult>>(assign, param, valueParam);
                return lambda.Compile();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] ReflectionHelper.CreateFieldSetter 오류: {ex.Message}");
                return null;
            }
        }
    }
}

