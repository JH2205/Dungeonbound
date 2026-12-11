using System;
using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public partial class BossBrain
    {
        ParticleSystem bossFlames;
        Material flameMaterial;
        Texture2D flameTexture;

        IEnumerator RexFlames(int attack, bool enraged)
        {
            CurrentPattern = BossPattern.RexFlameBreath;
            Vector3 start = Ground(transform.position);
            Vector3 axis = AttackAxis(start);
            yield return TurnRex(axis, .46f);
            Warn(enraged ? "화석 야수 휩쓰는 화염" : "화석 야수 화염 브레스");
            float sweep = enraged ? 26 : 0;
            Pool.Sector(start, axis, .15f, 29, 15 + sweep, 1.12f, 0, attack);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossFuse, start, .90f, 82, .68f, 69);
            yield return new WaitForSeconds(1.12f);
            SetExpansionClip("TRex_Attack", false, .66f);
            yield return BreatheFire(() => mouth.position + transform.forward * .75f,
                axis, sweep, 29, enraged ? 1.68f : 1.24f, attack);
        }

        IEnumerator BreatheFire(Func<Vector3> mouthPosition, Vector3 axis, float sweep, float range, float duration, int attack)
        {
            PrepareFlames();
            Pool.SetDamageBudget(attack, 24);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, mouthPosition(), .72f, 78, .75f, 70);
            float nextTick = .08f;
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float yaw = Mathf.Lerp(-sweep, sweep, time / duration);
                Vector3 direction = Quaternion.AngleAxis(yaw, Vector3.up) * axis;
                transform.rotation = Quaternion.LookRotation(direction);
                Vector3 origin = mouthPosition();
                var center = Ground(transform.position);
                var airflow = center + direction * range * .80f + Vector3.up * 1.15f - origin;
                bossFlames.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(airflow));
                if (!bossFlames.isEmitting) bossFlames.Play();
                if (time >= nextTick)
                {
                    nextTick += .17f;
                    Vector3 target = Player.AimPoint;
                    Vector3 delta = Ground(target) - center;
                    if (delta.sqrMagnitude <= range * range && target.y - center.y < 3.4f &&
                        Vector3.Angle(direction, delta) <= 15 && Pool.HasClearLine(origin, target))
                        Pool.Hurt(7, attack);
                }
                yield return null;
            }
            bossFlames.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        void StopFlames()
        {
            if (bossFlames != null) bossFlames.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void PrepareFlames()
        {
            if (bossFlames != null) return;
            var emitter = new GameObject("Boss Flame Breath");
            emitter.SetActive(false);
            emitter.transform.SetParent(transform, false);
            bossFlames = emitter.AddComponent<ParticleSystem>();
            var main = bossFlames.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(23, 43);
            main.startSize = new ParticleSystem.MinMaxCurve(.55f, 1.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, .67f, .12f), new Color(1, .29f, .06f));
            main.maxParticles = 100;
            var size = bossFlames.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1.8f, AnimationCurve.Linear(0, .38f, 1, 1));
            var color = bossFlames.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(new Color(1, .95f, .59f), 0), new GradientColorKey(new Color(1, .36f, .13f), 1) },
                new[] { new GradientAlphaKey(.95f, 0), new GradientAlphaKey(.65f, .5f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            var shape = bossFlames.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = .40f;
            shape.angle = 13.5f;
            var emission = bossFlames.emission;
            emission.rateOverTime = 145;
            flameTexture = new Texture2D(24, 24, TextureFormat.RGBA32, false);
            flameTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[24 * 24];
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                {
                    var offset = new Vector2(x - 11.5f, y - 11.5f) / 11.5f;
                    float alpha = Mathf.SmoothStep(0, 1, 1 - offset.magnitude);
                    pixels[y * 24 + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            flameTexture.SetPixels32(pixels);
            flameTexture.Apply(false, true);
            flameMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = flameTexture };
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = flameMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .04f;
            renderer.lengthScale = 1.55f;
            emitter.SetActive(true);
        }
    }
}
