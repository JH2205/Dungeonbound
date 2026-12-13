using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public class ReturnPortalVisual : MonoBehaviour
    {
        static readonly int GlowTint = Shader.PropertyToID("_GlowTint");
        static readonly int OpenAmount = Shader.PropertyToID("_OpenAmount");
        MeshRenderer surface;
        Light castLight;
        MaterialPropertyBlock properties;
        public bool IsReady { get; private set; }
        public float Opening { get; private set; }

        public void Configure(MeshRenderer renderer, Light light)
        {
            surface = renderer;
            castLight = light;
            properties = new MaterialPropertyBlock();
            properties.SetVector(GlowTint, new Vector4(1.50f, .76f, 1.19f, 1));
            Apply(0);
        }

        public void Open(AudioClip cue)
        {
            if (isActiveAndEnabled) return;
            gameObject.SetActive(true);
            var audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = .65f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.minDistance = 5;
            audioSource.maxDistance = 48;
            audioSource.dopplerLevel = 0;
            audioSource.PlayOneShot(cue, .68f * RogueOptions.Effects);
            StartCoroutine(Ignite());
        }

        IEnumerator Ignite()
        {
            const float duration = .95f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                Apply(Mathf.SmoothStep(0, 1, elapsed / duration));
                yield return null;
            }
            Apply(1);
            IsReady = true;
            DungeonAudio.Current?.StartLoop(transform, DungeonSound.PortalHum, .28f, 26);
        }

        void Apply(float amount)
        {
            Opening = amount;
            properties.SetFloat(OpenAmount, amount);
            surface.SetPropertyBlock(properties);
            castLight.intensity = amount * 5;
        }

        void OnDisable() { IsReady = false; }
    }
}
