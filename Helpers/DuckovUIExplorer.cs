using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace GunMaster.Helpers
{
    /// <summary>
    /// Duckov.UI 네임스페이스의 구성요소를 탐색하는 유틸리티
    /// </summary>
    public static class DuckovUIExplorer
    {
        /// <summary>
        /// Duckov.UI 네임스페이스의 모든 타입을 탐색하고 로그로 출력
        /// </summary>
        public static void ExploreDuckovUI()
        {
            try
            {
                UnityEngine.Debug.Log("=== Duckov.UI 네임스페이스 탐색 시작 ===");
                
                // 모든 로드된 어셈블리에서 Duckov.UI 타입 찾기
                var duckovUITypes = new List<Type>();
                
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        var types = assembly.GetTypes()
                            .Where(t => t.Namespace != null && t.Namespace.StartsWith("Duckov.UI"))
                            .ToList();
                        
                        if (types.Any())
                        {
                            duckovUITypes.AddRange(types);
                            UnityEngine.Debug.Log($"어셈블리 '{assembly.GetName().Name}'에서 {types.Count}개의 Duckov.UI 타입 발견");
                        }
                    }
                    catch (ReflectionTypeLoadException ex)
                    {
                        // 일부 타입을 로드할 수 없는 경우 무시
                        UnityEngine.Debug.LogWarning($"어셈블리 '{assembly.GetName().Name}' 로드 중 일부 타입 로드 실패: {ex.Message}");
                    }
                    catch (Exception ex)
                    {
                        // 기타 오류는 무시
                        UnityEngine.Debug.LogWarning($"어셈블리 '{assembly.GetName().Name}' 탐색 중 오류: {ex.Message}");
                    }
                }
                
                if (!duckovUITypes.Any())
                {
                    UnityEngine.Debug.LogWarning("Duckov.UI 네임스페이스의 타입을 찾을 수 없습니다.");
                    return;
                }
                
                // 타입을 네임스페이스별로 그룹화
                var groupedTypes = duckovUITypes
                    .GroupBy(t => t.Namespace ?? "Unknown")
                    .OrderBy(g => g.Key);
                
                foreach (var group in groupedTypes)
                {
                    UnityEngine.Debug.Log($"\n--- 네임스페이스: {group.Key} ---");
                    
                    foreach (var type in group.OrderBy(t => t.Name))
                    {
                        LogTypeInfo(type);
                    }
                }
                
                UnityEngine.Debug.Log("\n=== Duckov.UI 네임스페이스 탐색 완료 ===");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"Duckov.UI 탐색 중 오류 발생: {ex.Message}\n{ex.StackTrace}");
            }
        }
        
        /// <summary>
        /// 특정 타입의 정보를 로그로 출력
        /// </summary>
        private static void LogTypeInfo(Type type)
        {
            try
            {
                string typeKind = GetTypeKind(type);
                string accessibility = GetAccessibility(type);
                
                UnityEngine.Debug.Log($"  [{accessibility}] {typeKind}: {type.Name}");
                
                // 멤버 정보 출력
                var members = type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
                    .Where(m => !m.Name.StartsWith("<")) // 컴파일러 생성 멤버 제외
                    .OrderBy(m => m.MemberType)
                    .ThenBy(m => m.Name)
                    .ToList();
                
                if (members.Any())
                {
                    // 속성
                    var properties = members.OfType<PropertyInfo>().ToList();
                    if (properties.Any())
                    {
                        UnityEngine.Debug.Log($"    Properties ({properties.Count}):");
                        foreach (var prop in properties)
                        {
                            string propAccess = GetMemberAccessibility(prop);
                            UnityEngine.Debug.Log($"      {propAccess} {prop.PropertyType.Name} {prop.Name} {{ get; {(prop.CanWrite ? "set; " : "")}}}");
                        }
                    }
                    
                    // 필드
                    var fields = members.OfType<FieldInfo>().ToList();
                    if (fields.Any())
                    {
                        UnityEngine.Debug.Log($"    Fields ({fields.Count}):");
                        foreach (var field in fields)
                        {
                            string fieldAccess = GetMemberAccessibility(field);
                            string staticModifier = field.IsStatic ? "static " : "";
                            UnityEngine.Debug.Log($"      {fieldAccess} {staticModifier}{field.FieldType.Name} {field.Name}");
                        }
                    }
                    
                    // 메서드
                    var methods = members.OfType<MethodInfo>()
                        .Where(m => !m.IsSpecialName) // 속성/이벤트 접근자 제외
                        .ToList();
                    if (methods.Any())
                    {
                        UnityEngine.Debug.Log($"    Methods ({methods.Count}):");
                        foreach (var method in methods.Take(20)) // 최대 20개만 출력
                        {
                            string methodAccess = GetMemberAccessibility(method);
                            string staticModifier = method.IsStatic ? "static " : "";
                            string parameters = string.Join(", ", method.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"));
                            UnityEngine.Debug.Log($"      {methodAccess} {staticModifier}{method.ReturnType.Name} {method.Name}({parameters})");
                        }
                        if (methods.Count > 20)
                        {
                            UnityEngine.Debug.Log($"      ... 외 {methods.Count - 20}개 메서드 생략");
                        }
                    }
                    
                    // 이벤트
                    var events = members.OfType<EventInfo>().ToList();
                    if (events.Any())
                    {
                        UnityEngine.Debug.Log($"    Events ({events.Count}):");
                        foreach (var evt in events)
                        {
                            string eventAccess = GetMemberAccessibility(evt);
                            UnityEngine.Debug.Log($"      {eventAccess} event {evt.EventHandlerType.Name} {evt.Name}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"타입 '{type.Name}' 정보 출력 중 오류: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 타입 종류 반환
        /// </summary>
        private static string GetTypeKind(Type type)
        {
            if (type.IsClass)
            {
                if (type.IsSubclassOf(typeof(MonoBehaviour)))
                    return "MonoBehaviour";
                if (type.IsSubclassOf(typeof(Component)))
                    return "Component";
                if (type.IsSubclassOf(typeof(ScriptableObject)))
                    return "ScriptableObject";
                return "Class";
            }
            if (type.IsInterface)
                return "Interface";
            if (type.IsEnum)
                return "Enum";
            if (type.IsValueType && !type.IsPrimitive)
                return "Struct";
            return "Type";
        }
        
        /// <summary>
        /// 타입 접근성 반환
        /// </summary>
        private static string GetAccessibility(Type type)
        {
            if (type.IsPublic)
                return "public";
            if (type.IsNestedPublic)
                return "public nested";
            if (type.IsNestedFamily)
                return "protected";
            if (type.IsNestedPrivate)
                return "private nested";
            return "internal";
        }
        
        /// <summary>
        /// 멤버 접근성 반환
        /// </summary>
        private static string GetMemberAccessibility(MemberInfo member)
        {
            if (member is MethodInfo method)
            {
                if (method.IsPublic)
                    return "public";
                if (method.IsFamily)
                    return "protected";
                if (method.IsPrivate)
                    return "private";
                return "internal";
            }
            if (member is PropertyInfo prop)
            {
                var getter = prop.GetGetMethod(true);
                var setter = prop.GetSetMethod(true);
                
                bool isPublic = (getter?.IsPublic ?? false) || (setter?.IsPublic ?? false);
                bool isPrivate = (getter?.IsPrivate ?? false) && (setter?.IsPrivate ?? false);
                bool isProtected = (getter?.IsFamily ?? false) || (setter?.IsFamily ?? false);
                
                if (isPublic)
                    return "public";
                if (isProtected)
                    return "protected";
                if (isPrivate)
                    return "private";
                return "internal";
            }
            if (member is FieldInfo field)
            {
                if (field.IsPublic)
                    return "public";
                if (field.IsFamily)
                    return "protected";
                if (field.IsPrivate)
                    return "private";
                return "internal";
            }
            if (member is EventInfo evt)
            {
                var addMethod = evt.GetAddMethod(true);
                if (addMethod?.IsPublic ?? false)
                    return "public";
                if (addMethod?.IsFamily ?? false)
                    return "protected";
                if (addMethod?.IsPrivate ?? false)
                    return "private";
                return "internal";
            }
            return "";
        }
        
        /// <summary>
        /// 특정 타입 이름으로 타입 찾기
        /// </summary>
        public static Type? FindType(string typeName)
        {
            // 정확한 타입 이름은 캐시된 조회를 먼저 사용
            var cachedType = TypeCache.Find(typeName);
            if (cachedType != null)
                return cachedType;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {

                    // 부분 이름으로도 검색
                    var types = assembly.GetTypes()
                        .Where(t => t.Name == typeName || t.FullName == typeName)
                        .FirstOrDefault();
                    
                    if (types != null)
                        return types;
                }
                catch
                {
                    // 무시
                }
            }
            return null;
        }
        
        /// <summary>
        /// 특정 타입의 상세 정보를 문자열로 반환
        /// </summary>
        public static string GetTypeDetails(string typeName)
        {
            var type = FindType(typeName);
            if (type == null)
                return $"타입 '{typeName}'을 찾을 수 없습니다.";
            
            var details = new System.Text.StringBuilder();
            details.AppendLine($"타입: {type.FullName}");
            details.AppendLine($"어셈블리: {type.Assembly.GetName().Name}");
            details.AppendLine($"네임스페이스: {type.Namespace ?? "없음"}");
            details.AppendLine($"종류: {GetTypeKind(type)}");
            details.AppendLine($"접근성: {GetAccessibility(type)}");
            
            // 상속 정보
            if (type.BaseType != null)
            {
                details.AppendLine($"기본 클래스: {type.BaseType.FullName}");
            }
            
            // 인터페이스
            var interfaces = type.GetInterfaces();
            if (interfaces.Any())
            {
                details.AppendLine($"구현 인터페이스: {string.Join(", ", interfaces.Select(i => i.Name))}");
            }
            
            return details.ToString();
        }
    }
}
