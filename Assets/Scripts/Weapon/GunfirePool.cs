using System.Collections.Generic;
using UnityEngine;

namespace FPSGame
{
    // 한 씬에서 일반 탄환과 짧게 보이는 사격 효과를 함께 재사용한다.
    internal sealed class GunfirePool : MonoBehaviour
    {
        sealed class Impact
        {
            public GameObject model;
            public ParticleSystem[] particles;
            public ParticleSystemRenderer tintRenderer;
            public int key;
            public float duration;
            public float endsAt;
        }

        static GunfirePool current;
        readonly Stack<Projectile> freeBullets = new Stack<Projectile>();
        readonly List<Projectile> flying = new List<Projectile>();
        readonly Dictionary<int, Stack<ShotTracer>> freeTracers = new Dictionary<int, Stack<ShotTracer>>();
        readonly List<ShotTracer> tracers = new List<ShotTracer>();
        readonly Dictionary<int, Stack<Impact>> freeImpacts = new Dictionary<int, Stack<Impact>>();
        readonly List<Impact> impacts = new List<Impact>();
        Material yellow, red, lineMaterial;
        Transform storage;

        internal static GunfirePool Current
        {
            get
            {
                if (current == null) current = new GameObject("Gunfire Pool").AddComponent<GunfirePool>();
                return current;
            }
        }

        void Awake()
        {
            var shader = Shader.Find("Sprites/Default");
            yellow = new Material(shader) { color = Color.yellow };
            red = new Material(shader) { color = Color.red };
            lineMaterial = new Material(shader);
            storage = new GameObject("Inactive Gunfire").transform;
            storage.SetParent(transform, false);
            storage.gameObject.SetActive(false);
        }

        internal void Launch(Vector3 start, Vector3 direction, WeaponController weapon, Transform shooter, float damage, float weakPoint)
        {
            Projectile bullet = null;
            while (freeBullets.Count > 0 && bullet == null) bullet = freeBullets.Pop();
            if (bullet == null)
            {
                var model = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                model.name = "BulletProjectile";
                model.SetActive(false);
                model.transform.SetParent(storage, false);
                model.transform.localScale = Vector3.one * .2f;
                model.GetComponent<SphereCollider>().isTrigger = true;
                var body = model.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var trail = model.AddComponent<TrailRenderer>();
                trail.time = .15f;
                trail.startWidth = .15f;
                trail.endWidth = .01f;
                bullet = model.AddComponent<Projectile>();
                bullet.Configure(body, model.GetComponent<SphereCollider>(), model.GetComponent<MeshRenderer>(), trail);
            }
            flying.Add(bullet);
            bullet.transform.SetParent(transform, false);
            bullet.Launch(this, start, direction, weapon, shooter, damage, weakPoint, weapon.isPlayerWeapon ? yellow : red);
        }

        internal void Return(Projectile bullet)
        {
            if (!flying.Remove(bullet)) return;
            bullet.Park();
            bullet.transform.SetParent(storage, false);
            freeBullets.Push(bullet);
        }

        internal void Trace(LineRenderer prefab, Transform muzzle, Vector3 start, Vector3 end, bool player)
        {
            int key = prefab != null ? prefab.GetInstanceID() : 0;
            var available = Bucket(freeTracers, key);
            ShotTracer tracer = null;
            while (available.Count > 0 && tracer == null) tracer = available.Pop();
            if (tracer == null)
            {
                var line = prefab != null ? Instantiate(prefab, storage) : CreateLine();
                line.gameObject.SetActive(false);
                if (!line.TryGetComponent(out tracer)) tracer = line.gameObject.AddComponent<ShotTracer>();
                tracer.Configure(line, key);
            }
            tracer.transform.SetParent(transform, false);
            tracer.Begin(muzzle, start, end, prefab == null, player);
            tracers.Add(tracer);
        }

        LineRenderer CreateLine()
        {
            var line = new GameObject("ProceduralTracer").AddComponent<LineRenderer>();
            line.transform.SetParent(storage, false);
            line.startWidth = .05f;
            line.endWidth = .01f;
            line.sharedMaterial = lineMaterial;
            return line;
        }

        internal void Spark(GameObject prefab, Vector3 point, Vector3 normal, bool player)
        {
            int key = prefab != null ? prefab.GetInstanceID() : 0;
            var available = Bucket(freeImpacts, key);
            Impact effect = null;
            while (available.Count > 0 && (effect == null || effect.model == null)) effect = available.Pop();
            if (effect == null || effect.model == null)
                effect = prefab == null ? CreateSpark() : CreateImpact(prefab, key);
            if (effect.tintRenderer != null) effect.tintRenderer.sharedMaterial = player ? yellow : red;
            effect.model.transform.SetPositionAndRotation(point, normal.sqrMagnitude > .001f ? Quaternion.LookRotation(normal) : Quaternion.identity);
            effect.model.transform.SetParent(transform, true);
            effect.model.SetActive(true);
            foreach (var particle in effect.particles) particle.Play(false);
            effect.endsAt = Time.time + effect.duration;
            impacts.Add(effect);
        }

        Impact CreateSpark()
        {
            var model = new GameObject("ProceduralSpark");
            model.SetActive(false);
            model.transform.SetParent(storage, false);
            var particle = model.AddComponent<ParticleSystem>();
            var main = particle.main;
            main.playOnAwake = false;
            main.startSize = .06f;
            main.startSpeed = 4;
            main.startLifetime = .30f;
            main.gravityModifier = 2.5f;
            main.duration = .25f;
            main.loop = false;
            var emission = particle.emission;
            emission.rateOverTime = 0;
            emission.burstCount = 1;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, 12));
            var shape = particle.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35;
            shape.radius = .01f;
            return new Impact
            {
                model = model, particles = new[] { particle },
                tintRenderer = model.GetComponent<ParticleSystemRenderer>(), duration = .56f
            };
        }

        Impact CreateImpact(GameObject prefab, int key)
        {
            var model = Instantiate(prefab, storage);
            model.SetActive(false);
            var particles = model.GetComponentsInChildren<ParticleSystem>(true);
            float duration = .35f;
            foreach (var particle in particles)
            {
                var main = particle.main;
                main.stopAction = ParticleSystemStopAction.None;
                main.playOnAwake = false;
                duration = Mathf.Max(duration, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
            }
            return new Impact { model = model, particles = particles, key = key, duration = duration };
        }

        void LateUpdate()
        {
            for (int i = tracers.Count - 1; i >= 0; i--)
                if (tracers[i] == null || Time.time >= tracers[i].EndsAt) ReturnTracer(i);
            for (int i = impacts.Count - 1; i >= 0; i--)
                if (impacts[i].model == null || Time.time >= impacts[i].endsAt) ReturnImpact(i);
        }

        void ReturnTracer(int index)
        {
            var tracer = tracers[index];
            tracers.RemoveAt(index);
            if (tracer == null) return;
            tracer.Park();
            tracer.transform.SetParent(storage, false);
            Bucket(freeTracers, tracer.Key).Push(tracer);
        }

        void ReturnImpact(int index)
        {
            var effect = impacts[index];
            impacts.RemoveAt(index);
            if (effect.model == null) return;
            foreach (var particle in effect.particles) particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            effect.model.SetActive(false);
            effect.model.transform.SetParent(storage, false);
            Bucket(freeImpacts, effect.key).Push(effect);
        }

        static Stack<T> Bucket<T>(Dictionary<int, Stack<T>> pools, int key)
        {
            if (!pools.TryGetValue(key, out var stack)) pools.Add(key, stack = new Stack<T>());
            return stack;
        }

        internal static void ClearActive()
        {
            if (current == null) return;
            for (int i = current.flying.Count - 1; i >= 0; i--)
            {
                var bullet = current.flying[i];
                if (bullet == null) current.flying.RemoveAt(i);
                else current.Return(bullet);
            }
            while (current.tracers.Count > 0) current.ReturnTracer(current.tracers.Count - 1);
            while (current.impacts.Count > 0) current.ReturnImpact(current.impacts.Count - 1);
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            Destroy(yellow);
            Destroy(red);
            Destroy(lineMaterial);
        }
    }
}
