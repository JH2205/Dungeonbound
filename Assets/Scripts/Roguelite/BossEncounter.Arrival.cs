using UnityEngine;

namespace FPSGame
{
    public partial class BossEncounter
    {
        const float ColossusWakesAt = 2.08f;
        const float ColossusStandsAt = 4.12f;
        const float RexBreachTime = 2.22f;
        const float RexBreachTravel = .13f;
        const float RexRunEnd = 3.70f;

        bool arrivalHit;
        Transform[] barricadePieces;
        Vector3[] barricadeStart;
        Quaternion[] barricadeRotation;
        ParticleSystem arrivalDust;
        Material arrivalDustMaterial;
        Texture2D arrivalDustTexture;

        float ArrivalImpactTime => kind == BossKind.Colossus ? ColossusWakesAt : RexBreachTime;

        void AnimateArrival(float time)
        {
            float age = time - ArrivalImpactTime;
            if (!arrivalHit && age >= 0)
            {
                arrivalHit = true;
                if (kind == BossKind.Colossus)
                    ArrivalImpact(fightStart.position + Vector3.up * .32f + facing * Vector3.back * 2, DungeonSound.BossPhase, .77f, true);
                else
                {
                    PrepareBarricadeBreak();
                    ArrivalImpact(stageGate.transform.position + Vector3.up * 1.5f, DungeonSound.BossBlast, .61f, false);
                }
            }

            float light = Mathf.Lerp(1.15f, 4.8f, Mathf.InverseLerp(StageLift, 3.35f, time));
            if (age >= 0) light += 3.8f * (1 - Mathf.Clamp01(age / .32f));
            foreach (var revealLight in revealLights) revealLight.intensity = light;
            if (Actor == null) return;

            if (kind == BossKind.Colossus)
            {
                float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.55f, ColossusStandsAt, time));
                float headLift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ColossusWakesAt, 2.75f, time));
                Actor.PresentColossusAwakening(rise, headLift, age >= 0);
                return;
            }

            float approach = Mathf.InverseLerp(1.42f, RexBreachTime, time);
            float run = Mathf.InverseLerp(RexBreachTime, RexRunEnd, time);
            float travel = age < 0 ? RexBreachTravel * approach * approach
                : Mathf.Lerp(RexBreachTravel, 1, 1 - (1 - run) * (1 - run));
            Actor.PresentRexBreach(travel, time >= 1.42f && time < RexRunEnd);
            if (arrivalHit) AnimateBarricadeBreak(age);
        }

        void FrameArrival(float time, float reveal)
        {
            float age = time - ArrivalImpactTime;
            float shake = age < 0 ? 0 : 1 - Mathf.Clamp01(age / .54f);
            Vector3 jolt = new Vector3(Mathf.Sin(age * 41) * .32f, -Mathf.Cos(age * 33) * .48f, 0) * shake;
            if (kind == BossKind.Colossus)
            {
                float stand = Mathf.InverseLerp(2.55f, ColossusStandsAt, time);
                Vector3 view = Vector3.Lerp(new Vector3(-16, 6.6f, -28), new Vector3(-9, 4.6f, -22), reveal);
                View(Local(view + jolt * .2f), Local(Vector3.up * Mathf.Lerp(4.6f, 7, stand)), 61);
                return;
            }

            Vector3 rexView = Vector3.Lerp(new Vector3(-13.6f, 7.2f, 10.5f), new Vector3(-10.5f, 5.5f, .6f), reveal);
            Vector3 barrierFocus = stageGate.transform.position + Vector3.up * 5.7f;
            Vector3 bossFocus = (Actor != null ? Actor.transform.position : fightStart.position) + Vector3.up * 6.4f;
            float track = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(RexBreachTime, RexBreachTime + .72f, time));
            View(Local(rexView + jolt), Vector3.Lerp(barrierFocus, bossFocus, track), Mathf.Lerp(66, 56, reveal));
        }

        void PrepareBarricadeBreak()
        {
            Transform barrier = stageGate.transform;
            barricadePieces = new Transform[barrier.childCount];
            barricadeStart = new Vector3[barrier.childCount];
            barricadeRotation = new Quaternion[barrier.childCount];
            for (int i = 0; i < barricadePieces.Length; i++)
            {
                Transform piece = barrier.GetChild(i);
                barricadePieces[i] = piece;
                barricadeStart[i] = piece.localPosition;
                barricadeRotation[i] = piece.localRotation;
            }
        }

        void AnimateBarricadeBreak(float age)
        {
            for (int i = 0; i < barricadePieces.Length; i++)
            {
                Vector3 start = barricadeStart[i];
                float sign = Mathf.Sign(start.x);
                float lift = 2.2f + i % 4 * .8f;
                float fallTime = (lift + Mathf.Sqrt(lift * lift + 25 * (start.y - .6f))) / 12.5f;
                float travel = Mathf.Min(age, fallTime);
                barricadePieces[i].localPosition = start + new Vector3(sign * (3.7f + i % 3) * travel,
                    lift * travel - 6.25f * travel * travel, -(5.5f + i % 4) * travel);
                barricadePieces[i].localRotation = barricadeRotation[i] * Quaternion.Euler(travel * (86 + 15 * (i % 4)),
                    sign * travel * 84, sign * travel * 122);
            }
        }

        void ArrivalImpact(Vector3 center, DungeonSound sound, float pitch, bool groundImpact)
        {
            gateAudio.pitch = pitch;
            var clip = Game.Sound.Clip(sound);
            if (clip != null) gateAudio.PlayOneShot(clip, .90f * RogueOptions.Effects);

            var dust = new GameObject("Boss Arrival Dust");
            dust.SetActive(false);
            dust.transform.SetParent(transform, false);
            dust.transform.position = center;
            arrivalDust = dust.AddComponent<ParticleSystem>();
            var main = arrivalDust.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 44;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.70f, 1.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 3.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = groundImpact ? new Color(.50f, .42f, .35f, .72f) : new Color(.67f, .52f, .37f, .68f);
            var emission = arrivalDust.emission;
            emission.enabled = false;
            var size = arrivalDust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1.7f, AnimationCurve.Linear(0, .42f, 1, 1));
            var color = arrivalDust.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.85f, 0), new GradientAlphaKey(.54f, .42f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            ConfigureArrivalDustMaterial(dust.GetComponent<ParticleSystemRenderer>());
            dust.SetActive(true);
            arrivalDust.Play();

            for (int i = 0; i < main.maxParticles; i++)
            {
                float angle = i * 2.399963f;
                Vector3 outwards = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 offset = outwards * (.6f + (i % 7) * .29f);
                Vector3 forward = facing * Vector3.back;
                var particle = new ParticleSystem.EmitParams
                {
                    position = center + offset,
                    velocity = outwards * (2.8f + i % 6) + Vector3.up * (1.15f + i % 4 * .41f)
                        + (groundImpact ? Vector3.zero : forward * 4)
                };
                arrivalDust.Emit(particle, 1);
            }
        }

        void ConfigureArrivalDustMaterial(ParticleSystemRenderer renderer)
        {
            const int width = 24;
            arrivalDustTexture = new Texture2D(width, width, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * width];
            for (int y = 0; y < width; y++)
                for (int x = 0; x < width; x++)
                {
                    var local = (new Vector2(x, y) - Vector2.one * 11.5f) / 11.5f;
                    float strength = Mathf.SmoothStep(0, 1, 1 - local.magnitude);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(strength * 255));
                }
            arrivalDustTexture.SetPixels32(pixels);
            arrivalDustTexture.Apply(false, true);
            arrivalDustMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = arrivalDustTexture };
            renderer.sharedMaterial = arrivalDustMaterial;
        }

        void ClearArrivalDust()
        {
            if (arrivalDust != null)
            {
                arrivalDust.gameObject.SetActive(false);
                Destroy(arrivalDust.gameObject);
            }
            if (arrivalDustMaterial != null) Destroy(arrivalDustMaterial);
            if (arrivalDustTexture != null) Destroy(arrivalDustTexture);
            arrivalDust = null;
            arrivalDustMaterial = null;
            arrivalDustTexture = null;
        }
    }
}
