using UnityEngine;
using UnityEngine.UI;

namespace DepotUI
{
    internal static class DepotVolume
    {
        const string PrefKey = "DepotUI.MasterVolume";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void ApplySavedVolume()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey, AudioListener.volume));
        }

        internal static void Refresh(Slider slider, Text label)
        {
            float value = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey, AudioListener.volume));
            slider.SetValueWithoutNotify(value);
            Apply(value, label);
        }

        internal static void Change(float value, Text label)
        {
            Apply(value, label);
            PlayerPrefs.SetFloat(PrefKey, value);
            PlayerPrefs.Save();
        }

        static void Apply(float value, Text label)
        {
            AudioListener.volume = value;
            label.text = Mathf.RoundToInt(value * 100f) + "%";
        }
    }
}

