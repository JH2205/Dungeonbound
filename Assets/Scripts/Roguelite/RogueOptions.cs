using UnityEngine;

namespace FPSGame
{
    public static class RogueOptions
    {
        public static float Music { get; private set; } = Read("music", 1, 0, 1);
        public static float Effects { get; private set; } = Read("effects", 1, 0, 1);
        public static float Sensitivity { get; private set; } = Read("sensitivity", 1, .25f, 2);
        public static float Motion { get; private set; } = Read("motion", 1, 0, 1);

        public static void SetMusic(float value) => Music = Set("music", value, 0, 1);
        public static void SetEffects(float value) => Effects = Set("effects", value, 0, 1);
        public static void SetSensitivity(float value) => Sensitivity = Set("sensitivity", value, .25f, 2);
        public static void SetMotion(float value) => Motion = Set("motion", value, 0, 1);
        public static void Save() => PlayerPrefs.Save();

        static float Read(string key, float fallback, float min, float max) => Mathf.Clamp(PlayerPrefs.GetFloat("Dungeonbound." + key, fallback), min, max);
        static float Set(string key, float value, float min, float max)
        {
            value = Mathf.Clamp(value, min, max);
            PlayerPrefs.SetFloat("Dungeonbound." + key, value);
            return value;
        }
    }
}
