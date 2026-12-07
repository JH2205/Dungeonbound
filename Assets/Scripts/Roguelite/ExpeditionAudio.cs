using System;
using UnityEngine;

namespace FPSGame
{
    // 짧은 효과음은 처음 필요할 때 만든 뒤 다시 쓴다.
    static class ExpeditionAudio
    {
        public static AudioClip CreateArrivalCue() => Create("Enemy arrival", .33f, time =>
        {
            float attack = Mathf.Min(1, time * 46);
            float tail = Mathf.Pow(Mathf.Max(0, 1 - time / .33f), 2);
            float low = Mathf.Sin(2 * Mathf.PI * (181 * time + 170 * time * time));
            float chime = Mathf.Sin(2 * Mathf.PI * 565 * time) + .35f * Mathf.Sin(2 * Mathf.PI * 819 * time);
            return attack * tail * (.38f * low + .18f * chime);
        });

        public static AudioClip CreateVictoryCue() => Create("Portal opens", 1.25f, time =>
        {
            float Note(float start, float frequency)
            {
                float t = time - start;
                if (t <= 0) return 0;
                float envelope = Mathf.Clamp01(t * 24) * Mathf.Exp(-3.8f * t);
                return envelope * (Mathf.Sin(2 * Mathf.PI * frequency * t) + .23f * Mathf.Sin(4 * Mathf.PI * frequency * t));
            }
            return (.19f * Note(0, 196) + .15f * Note(.13f, 293.66f) + .12f * Note(.28f, 392))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.97f, 1.25f, time)));
        });

        public static AudioClip CreateBossFallCue() => Create("Boss falls", 1.18f, time =>
        {
            float descent = .23f * Mathf.Sin(2 * Mathf.PI * (88 * time - 23 * time * time))
                * Mathf.Clamp01(time * 15) * Mathf.Exp(-3.2f * time);
            float impactTime = Mathf.Max(0, time - .65f);
            float impact = Mathf.Clamp01(impactTime * 86) * Mathf.Exp(-10 * impactTime)
                * (.55f * Mathf.Sin(2 * Mathf.PI * 65 * impactTime) + .17f * Mathf.Sin(2 * Mathf.PI * 193 * impactTime));
            return descent + impact;
        });

        static AudioClip Create(string title, float duration, Func<float, float> sample)
        {
            const int rate = 22050;
            var data = new float[Mathf.CeilToInt(duration * rate)];
            for (int i = 0; i < data.Length; i++) data[i] = sample(i / (float)rate);
            var clip = AudioClip.Create(title, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
