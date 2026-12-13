using UnityEngine;
using UnityEngine.Rendering;

namespace FPSGame
{
    // 먼저 바닥 표식과 빛기둥이 생기고, 적이 나타난 뒤 빛이 사라진다.
    public class EnemyArrivalEffect : MonoBehaviour
    {
        public const float AppearanceDelay = .40f;
        const float Duration = .86f;
        static readonly int Reveal = Shader.PropertyToID("_Reveal");
        static readonly int Shape = Shader.PropertyToID("_Shape");
        static readonly int Tint = Shader.PropertyToID("_Tint");
        readonly MeshRenderer[] surfaces = new MeshRenderer[3];
        MaterialPropertyBlock properties;
        AudioSource audioSource;
        bool started;
        float startsAt;

        public static EnemyArrivalEffect Play(Vector3 position, Transform parent, Material material, AudioClip cue, EnemyRole role, float startsAt)
        {
            if (material == null) return null;
            var root = new GameObject("Enemy Arrival");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            var effect = root.AddComponent<EnemyArrivalEffect>();
            effect.startsAt = startsAt;
            effect.properties = new MaterialPropertyBlock();
            effect.properties.SetColor(Tint, role switch
            {
                EnemyRole.Shield => new Color(1, .44f, .19f),
                EnemyRole.Sniper => new Color(1, .71f, .34f),
                EnemyRole.Flanker => new Color(.84f, .39f, 1),
                EnemyRole.Skirmisher => new Color(.35f, 1, .88f),
                _ => new Color(.49f, .72f, 1)
            });
            effect.surfaces[0] = effect.Quad("Arrival Rune", material, new Vector3(0, .075f, 0), Quaternion.Euler(90, 0, 0), new Vector2(3.2f, 3.2f));
            effect.surfaces[1] = effect.Quad("Arrival Beam", material, new Vector3(0, 1.6f, 0), Quaternion.Euler(0, 45, 0), new Vector2(2.9f, 3.2f));
            effect.surfaces[2] = effect.Quad("Arrival Beam Side", material, new Vector3(0, 1.6f, 0), Quaternion.Euler(0, 135, 0), new Vector2(2.9f, 3.2f));
            if (cue != null)
            {
                var sound = root.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.clip = cue;
                sound.spatialBlend = 1;
                sound.rolloffMode = AudioRolloffMode.Linear;
                sound.minDistance = 3;
                sound.maxDistance = 36;
                sound.dopplerLevel = 0;
                sound.volume = .33f * RogueOptions.Effects;
                sound.pitch = role == EnemyRole.Sniper ? 1.31f : role == EnemyRole.Flanker ? .81f : role == EnemyRole.Skirmisher ? 1.13f : 1;
                effect.audioSource = sound;
            }
            effect.Update();
            return effect;
        }

        MeshRenderer Quad(string label, Material material, Vector3 center, Quaternion rotation, Vector2 size)
        {
            var plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plane.name = label;
            plane.layer = 2;
            plane.transform.SetParent(transform, false);
            plane.transform.SetLocalPositionAndRotation(center, rotation);
            plane.transform.localScale = new Vector3(size.x, size.y, 1);
            var collider = plane.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = plane.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.receiveShadows = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        void Update()
        {
            float age = Time.time - startsAt;
            if (age >= Duration)
            {
                Destroy(gameObject);
                return;
            }
            if (!started && age >= 0)
            {
                started = true;
                if (audioSource != null) audioSource.Play();
            }
            float progress = Mathf.Clamp01(age / Duration);
            properties.SetFloat(Reveal, progress);
            for (int i = 0; i < surfaces.Length; i++)
            {
                surfaces[i].enabled = age >= 0;
                properties.SetFloat(Shape, i == 0 ? 0 : 1);
                surfaces[i].SetPropertyBlock(properties);
            }
        }
    }
}
