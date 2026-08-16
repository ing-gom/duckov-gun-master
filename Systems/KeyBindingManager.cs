using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Duckov.Modding;
using GunMaster.UI;
using UnityEngine;

namespace GunMaster.Systems {
    public class KeyBindingManager {
        private readonly Dictionary<KeyCode,List<KeyBindingUI>> allKeyCodes = new Dictionary<KeyCode, List<KeyBindingUI>>();
        private readonly Dictionary<string, ModKeyBinding> modKeyBindingDic = new Dictionary<string, ModKeyBinding>();
        public bool IsRebinding { get; private set; }

        public void StartBinding() {
            IsRebinding = true;
        }

        public void StopBinding() {
            IsRebinding = false;
        }

        public void AddKeyCode(KeyCode newKeyCode,KeyBindingUI keyBindingUI) {
            // KeyCode.None은 추가하지 않음
            if (newKeyCode == KeyCode.None)
            {
                return;
            }
            
            if (allKeyCodes.TryGetValue(newKeyCode,out var uis)) {
                uis.Add(keyBindingUI);
                foreach (KeyBindingUI bindingUI in uis) {
                    bindingUI.UpdateDisplay();
                }
            } else {
                allKeyCodes.Add(newKeyCode,new List<KeyBindingUI>{keyBindingUI});
                keyBindingUI.UpdateDisplay();
            }
        }

        public void RemoveKeyCode(KeyCode keyCode, KeyBindingUI keyBindingUI) {
            if (allKeyCodes.TryGetValue(keyCode, out var uis)) {
                uis.Remove(keyBindingUI);
                foreach (KeyBindingUI bindingUI in uis) {
                    bindingUI.UpdateDisplay();
                }
            } else {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] KeyBindingManager: keycode 제거 실패, 찾을 수 없음: {keyCode}");
#endif
            }
        }

        private string GetModId(ModInfo modInfo) {
            try {
                var nameProp = modInfo.GetType().GetProperty("name");
                if (nameProp != null) {
                    return nameProp.GetValue(modInfo) as string ?? string.Empty;
                }
            } catch {
                // 리플렉션 실패 시 빈 문자열 반환
            }
            return string.Empty;
        }

        public void AddModKeyBinding(ModInfo modInfo, string key, KeyBindingUI keyBindingUI) {
            string modId = GetModId(modInfo);
            if (modKeyBindingDic.TryGetValue(modId,out var modKeyBinding)) {
                modKeyBinding.AddKeyBindingUI(key, keyBindingUI);
            } else {
                ModKeyBinding keyBinding = new ModKeyBinding(modInfo);
                keyBinding.AddKeyBindingUI(key, keyBindingUI);
                modKeyBindingDic.Add(modId,keyBinding);
            }
        }

        public void RemoveModKeyBinding(ModInfo modInfo, string key) {
            string modId = GetModId(modInfo);
            if (!modKeyBindingDic.TryGetValue(modId, out var modKeyBinding)) return;
            KeyBindingUI keyBindingUI=modKeyBinding.GetKeyBindingUI(key);
            if(keyBindingUI==null)return;
            RemoveKeyCode(keyBindingUI.CurrentKey,keyBindingUI);
            modKeyBinding.RemoveKeyBindingUI(key);
            if (!modKeyBinding.HasKeyBindingUI()) {
                modKeyBindingDic.Remove(modId);
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] KeyBindingManager: 키 바인딩이 없어서 제거됨");
#endif
            }
        }
        public void RemoveModKeyBinding(ModInfo modInfo) {
            string modId = GetModId(modInfo);
            if (!modKeyBindingDic.Remove(modId, out var modKeyBinding)) return;
            List<KeyBindingUI> keyBindingUIs=modKeyBinding.GetKeyBindingUIs();
            foreach (KeyBindingUI keyBindingUI in keyBindingUIs) {
                RemoveKeyCode(keyBindingUI.CurrentKey,keyBindingUI);
            }
            modKeyBinding.Clear();
        }

        public Color GetButtonColor(KeyCode keyCode) {
            if (allKeyCodes.TryGetValue(keyCode,out var uis)) {
                if (uis.Count==1) return Color.clear;
                if (uis.Count==2) return Color.yellow;
            } else {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] KeyBindingManager: keyCode가 딕셔너리에 없음, 색상 가져오기 실패: {keyCode}");
#endif
            }
            return Color.red;
        }
    }

    public class ModKeyBinding {
        private ModInfo modInfo;
        private readonly Dictionary<string, KeyBindingUI> keyBindingUiDic = new Dictionary<string, KeyBindingUI>();

        public ModKeyBinding(ModInfo modInfo) {
            this.modInfo = modInfo;
        }

        public void AddKeyBindingUI(string key, KeyBindingUI keyBindingUI) {
            if (keyBindingUiDic.TryGetValue(key,out _)) {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] KeyBindingManager: 키 바인딩 추가 실패, 이미 추가된 키: {key}");
#endif
            } else {
                keyBindingUiDic.Add(key,keyBindingUI);
            }
        }
        public void RemoveKeyBindingUI(string key) {
            if (!keyBindingUiDic.Remove(key)) {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] KeyBindingManager: 키 바인딩 제거 실패, 키가 존재하지 않음: {key}");
#endif
            }
        }

        public bool HasKeyBindingUI() => keyBindingUiDic.Values.Count > 0;

        public KeyBindingUI GetKeyBindingUI(string key) {
            keyBindingUiDic.TryGetValue(key, out var keyBindingUI);
            return keyBindingUI;
        }

        public List<KeyBindingUI> GetKeyBindingUIs() {
            return keyBindingUiDic.Values.ToList();
        }

        public void Clear() {
            keyBindingUiDic.Clear();
        }
    }
}