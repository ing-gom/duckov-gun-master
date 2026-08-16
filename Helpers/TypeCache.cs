using System;
using System.Collections.Generic;

namespace GunMaster.Helpers
{
    /// <summary>
    /// 게임 타입 이름 → Type 조회 캐시.
    ///
    /// 게임 타입은 모드에서 직접 참조하지 못하는 경우가 많아 이름으로 찾아야 하는데,
    /// AppDomain.CurrentDomain.GetAssemblies() 전체 순회는 InteractableBase.Awake 같은
    /// 고빈도 경로에서 호출되면 로딩 히칭의 원인이 된다.
    /// 타입은 런타임 중 바뀌지 않으므로 이름당 한 번만 찾고 결과(실패 포함)를 캐시한다.
    /// </summary>
    public static class TypeCache
    {
        private static readonly Dictionary<string, Type?> s_cache = new Dictionary<string, Type?>();

        /// <summary>
        /// 로드된 어셈블리에서 타입 이름으로 Type을 찾는다 (결과 캐시됨).
        /// 찾지 못하면 null을 반환하며, 실패 결과도 캐시하여 재탐색하지 않는다.
        /// </summary>
        public static Type? Find(string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
                return null;

            if (s_cache.TryGetValue(typeName, out var cached))
                return cached;

            Type? found = null;
            try
            {
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        found = assembly.GetType(typeName);
                        if (found != null)
                            break;
                    }
                    catch
                    {
                        // 어셈블리 접근 실패 시 다음 어셈블리로
                    }
                }
            }
            catch
            {
                found = null;
            }

            s_cache[typeName] = found;
            return found;
        }

        /// <summary>
        /// 캐시 초기화 (모드 비활성화/재활성화 시 사용).
        /// </summary>
        public static void Clear()
        {
            s_cache.Clear();
        }
    }
}
