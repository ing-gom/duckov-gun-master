using System;
using System.Reflection;
using Duckov.Modding;
using Duckov.Options;
using UnityEngine;

namespace GunMaster.Settings
{
    /// <summary>
    /// 키 바인딩 설정을 담는 클래스
    /// </summary>
    public class KeyBindingConfig
    {
        public string Key { get; set; }
        public string Description { get; set; }
        public KeyCode DefaultKeyCode { get; set; }
        public KeyCode KeyCode { get; set; }
        public ModInfo ModInfo { get; set; }
        public event Action<KeyCode> OnValueChange;

        public KeyBindingConfig(string key, string description, KeyCode defaultKeyCode, ModInfo modInfo)
        {
            Key = key;
            Description = description;
            DefaultKeyCode = defaultKeyCode;
            KeyCode = defaultKeyCode; // 초기값은 기본값으로 설정
            ModInfo = modInfo;
        }

        public void SetValue(KeyCode keyCode)
        {
            if (KeyCode == keyCode) return;
            KeyCode = keyCode;
            OnValueChange?.Invoke(keyCode);
            // 저장
            string modId = GetModId(ModInfo);
            if (string.IsNullOrEmpty(modId))
                modId = "GunMaster";
            OptionsManager.Save($"{modId}_{Key}", (int)keyCode);
        }

        public void LoadValue()
        {
            string modId = GetModId(ModInfo);
            if (string.IsNullOrEmpty(modId))
                modId = "GunMaster";
            KeyCode = (KeyCode)OptionsManager.Load($"{modId}_{Key}", (int)DefaultKeyCode);
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] KeyBindingConfig.LoadValue: {Key} = {KeyCode} (기본값: {DefaultKeyCode}, 저장된 값: {OptionsManager.Load($"{modId}_{Key}", (int)DefaultKeyCode)})");
#endif
        }

        private string GetModId(ModInfo modInfo)
        {
            try
            {
                var nameProp = modInfo.GetType().GetProperty("name");
                if (nameProp != null)
                {
                    return nameProp.GetValue(modInfo) as string ?? string.Empty;
                }
            }
            catch
            {
            }
            return string.Empty;
        }
    }
}
