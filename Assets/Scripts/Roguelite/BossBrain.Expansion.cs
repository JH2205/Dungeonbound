using System;
using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public partial class BossBrain
    {
        const string RogueIdle = "Idle";
        const string RogueRun = "Running_A";
        const string FishIdle = "Swimming_Normal";
        const string GhostIdle = "Flying_Idle";
        const string RexIdle = "TRex_Idle";
        internal static readonly Color Crimson = new Color(1f, .25f, .27f);
        internal static readonly Color Ivory = new Color(.93f, .93f, 1f);
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int GltfBaseMap = Shader.PropertyToID("baseColorTexture");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int ColorProperty = Shader.PropertyToID("_Color");
        static readonly int GltfBaseColor = Shader.PropertyToID("baseColorFactor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        bool whiteTwin;
        float customArmor = 1;
        Animation expansionAnimation;
        Transform expansionVisual, chestLid, crossbow, twinKnife, mouth;
        GameObject[] ghostDecoys;
        Light lure;
        Renderer[] ghostRenderers;
        MaterialPropertyBlock expansionProperties;
        internal float ExpansionArmor => customArmor;

        internal static BossBrain SpawnExpansion(BossEncounter encounter, bool white)
        {
            var root = new GameObject(white ? "Ivory Twin" : encounter.kind == BossKind.Twins ? "Crimson Twin" : encounter.BossName);
            root.transform.SetParent(encounter.transform, false);
            root.AddComponent<BossHealth>();
            var brain = root.AddComponent<BossBrain>();
            brain.whiteTwin = white;
            brain.expansionProperties = new MaterialPropertyBlock();
            var visual = new GameObject("Boss Model").transform;
            visual.SetParent(root.transform, false);
            brain.expansionVisual = visual;
            switch (encounter.kind)
            {
                case BossKind.Mimic:
                    brain.BuildMimic();
                    break;
                case BossKind.Anglerfish:
                    brain.BuildImportedBoss("Anglerfish", 4.6f, .60f, FishIdle);
                    brain.AddExpansionBody(new Vector3(0, 4.05f, .8f), 1.6f, 5.7f, 2);
                    brain.lure = brain.AddExpansionLight(visual, new Vector3(0, 5.8f, 2.8f), encounter.AccentColor, 13);
                    brain.lure.intensity = .8f;
                    break;
                case BossKind.Twins:
                    brain.BuildImportedBoss("Rogue_Hooded", 3.35f, .02f, RogueIdle);
                    brain.BuildTwin();
                    brain.AddExpansionBody(Vector3.up * (TwinHeight * .5f), TwinRadius, TwinHeight);
                    break;
                case BossKind.Ghost:
                    brain.BuildImportedBoss("CryptGhost", 4.8f, .33f, GhostIdle, "Head", "Torso");
                    brain.AddExpansionBody(Vector3.up * 2.46f, 1.3f, 4.9f);
                    brain.BuildGhostDecoys(encounter);
                    break;
                case BossKind.Tyrannosaur:
                    brain.BuildImportedBoss("Tyrannosaur", 10.8f, .04f, RexIdle, "Head", "Torso");
                    brain.TintFossil();
                    brain.mouth = brain.FindModelPart("Head");
                    brain.BuildRexHitboxes();
                    break;
            }
            root.transform.SetPositionAndRotation(encounter.stageSpawn.position, encounter.facing * Quaternion.Euler(0, 180, 0));
            return brain;
        }

        void BuildImportedBoss(string resource, float height, float floor, string idle, string head = null, string torso = null)
        {
            var model = Instantiate(Resources.Load<GameObject>("BossVisuals/" + resource), expansionVisual);
            expansionAnimation = model.GetComponentInChildren<Animation>();
            if (head != null)
            {
                Vector3 forward = FindModelPart(head).position - FindModelPart(torso).position;
                forward.y = 0;
                if (forward.sqrMagnitude > .001f)
                    model.transform.localRotation = Quaternion.FromToRotation(forward, Vector3.forward);
            }
            if (resource == "Rogue_Hooded")
                foreach (string prop in new[] { "Knife_Offhand", "1H_Crossbow", "2H_Crossbow", "Knife", "Throwable" })
                    FindModelPart(prop).gameObject.SetActive(false);

            // 포즈가 적용된 상태에서 실제 메시 크기를 구한다.
            SetExpansionClip(idle, true);
            expansionAnimation.Sample();
            var bounds = PosedBounds(model);
            model.transform.localScale *= height / Mathf.Max(.01f, bounds.size.y);
            bounds = PosedBounds(model);
            model.transform.position += new Vector3(-bounds.center.x, floor - bounds.min.y, -bounds.center.z)
                + expansionVisual.position;
        }

        static Bounds PosedBounds(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            var sample = new Mesh();
            var bounds = new Bounds();
            bool found = false;
            foreach (var renderer in renderers)
            {
                if (renderer is SkinnedMeshRenderer skin)
                {
                    skin.BakeMesh(sample);
                    foreach (Vector3 vertex in sample.vertices)
                    {
                        Vector3 point = skin.transform.TransformPoint(vertex);
                        if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                        else bounds.Encapsulate(point);
                    }
                }
                else if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            Destroy(sample);
            return bounds;
        }

        Transform FindModelPart(string name) =>
            Array.Find(expansionVisual.GetComponentsInChildren<Transform>(true), t => t.name.Equals(name, StringComparison.OrdinalIgnoreCase));

        void AddExpansionBody(Vector3 center, float radius, float height, int direction = 1)
        {
            var collider = gameObject.AddComponent<CapsuleCollider>();
            collider.center = center; collider.radius = radius; collider.height = height; collider.direction = direction;
        }

        void BuildRexHitboxes()
        {
            var body = FindModelPart("Body");
            var back = FindModelPart("Back");
            var hips = FindModelPart("Hips");
            var torso = FindModelPart("Torso");
            var shoulders = FindModelPart("Shoulders");
            var neck = FindModelPart("Neck");
            // 가슴과 골반이 각자 움직이는 위치를 따라가게 나눠 감싼다.
            AddRexHitbox("Rex Main Torso", body, back, shoulders, .80f, 2.3f);
            AddRexHitbox("Rex Belly", torso, hips, torso, -.55f, 1.85f);
            AddRexHitbox("Rex Chest", shoulders, shoulders, neck, .30f, 1.75f);
            AddRexHitbox("Rex Tail Base", back, back, FindModelPart("Tail2"), 0, 1.35f);
            foreach (string side in new[] { ".L", ".R" })
            {
                var thigh = FindModelPart("BackUpLeg" + side);
                AddRexHitbox("Rex Thigh" + side, thigh, thigh, FindModelPart("BackLowLeg" + side), 0, 1.14f);
            }
            AddFlightHitbox(mouth, 1.95f);
        }

        static void AddRexHitbox(string label, Transform anchor, Transform from, Transform to, float lift, float radius)
        {
            var piece = new GameObject(label).transform;
            piece.SetParent(anchor, false);
            Vector3 axis = to.position - from.position;
            piece.SetPositionAndRotation((from.position + to.position) * .5f + Vector3.up * lift,
                Quaternion.FromToRotation(Vector3.forward, axis.normalized));
            var capsule = piece.gameObject.AddComponent<CapsuleCollider>();
            float scale = Mathf.Abs(piece.lossyScale.x);
            capsule.direction = 2;
            capsule.radius = radius / scale;
            capsule.height = (axis.magnitude + 2 * radius) / scale;
        }

        Light AddExpansionLight(Transform parent, Vector3 point, Color color, float range)
        {
            var light = new GameObject("Boss Glow").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = point;
            light.color = color; light.range = range; light.intensity = 3.3f;
            return light;
        }

        void SetExpansionClip(string fragment, bool loop, float speed = 1)
        {
            if (expansionAnimation == null || string.IsNullOrEmpty(fragment)) return;
            AnimationState clip = expansionAnimation[fragment];
            if (clip == null)
                foreach (AnimationState candidate in expansionAnimation)
                    if (candidate.name.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0) { clip = candidate; break; }
            if (clip == null) return;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            clip.speed = speed;
            if (!expansionAnimation.IsPlaying(clip.name)) expansionAnimation.CrossFade(clip.name, .13f);
        }

        internal void PresentExpansion(float progress)
        {
            float travel = Mathf.SmoothStep(0, 1, progress);
            Vector3 start = Encounter.stageSpawn.position;
            Vector3 end = Encounter.fightStart.position;
            switch (Encounter.kind)
            {
                case BossKind.Twins:
                    // 좁은 등장문은 서로 다른 시간에 지나간다.
                    float exit = whiteTwin ? Mathf.InverseLerp(.20f, .61f, travel) : Mathf.InverseLerp(0, .33f, travel);
                    float split = whiteTwin ? Mathf.InverseLerp(.61f, 1, travel) : Mathf.InverseLerp(.33f, .83f, travel);
                    Vector3 doorway = Encounter.Local(new Vector3(0, .04f, 34));
                    transform.position = Vector3.Lerp(Vector3.Lerp(start, doorway, exit),
                        end + Encounter.facing * new Vector3(whiteTwin ? 5.3f : -5.3f, 0, 0), split);
                    SetExpansionClip(travel < .96f ? RogueRun : RogueIdle, true);
                    break;
                case BossKind.Anglerfish:
                    PresentAnglerEntrance(start, end, travel);
                    break;
                case BossKind.Ghost:
                    transform.position = Vector3.Lerp(start, end, travel) + Vector3.up * Mathf.Sin(travel * Mathf.PI) * .68f;
                    SetExpansionClip(GhostIdle, true);
                    break;
                case BossKind.Mimic:
                    PresentMimicWalk(start, end, travel);
                    break;
            }
        }

        internal void PresentRexBreach(float travel, bool rushing)
        {
            transform.position = Vector3.Lerp(Encounter.stageSpawn.position, Encounter.fightStart.position, travel);
            SetExpansionClip(rushing ? "TRex_Run" : RexIdle, true, rushing ? 1.08f : 1);
        }

        internal void PlayExpansionDeath()
        {
            if (!Encounter.UsesExpansionActor) return;
            if (Encounter.kind == BossKind.Mimic)
                SetChestOpening(1);
            if (ghostDecoys != null) ShowGhostDecoys(false);
            if (ghostRenderers != null)
                foreach (var renderer in ghostRenderers) renderer.enabled = true;
            SetExpansionClip(Encounter.kind == BossKind.Twins ? "Death_A" : "Death", false);
        }

        void BuildMimic()
        {
            var model = Instantiate(Resources.Load<GameObject>("BossVisuals/VaultMimic"), expansionVisual);
            Bounds bounds = ModelBounds(model);
            model.transform.localScale *= 5.25f / bounds.size.y;
            bounds = ModelBounds(model);
            model.transform.position += expansionVisual.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            chestLid = FindModelPart("Mimic Lid");
            leftMimicLeg = new MimicWalkLeg(transform, FindModelPart("Mimic Left Hip"),
                FindModelPart("Mimic Left Knee"), FindModelPart("Mimic Left Ankle"));
            rightMimicLeg = new MimicWalkLeg(transform, FindModelPart("Mimic Right Hip"),
                FindModelPart("Mimic Right Knee"), FindModelPart("Mimic Right Ankle"));
            SetChestOpening(.13f);
            AddExpansionBody(new Vector3(0, 2.58f, -.15f), 1.04f, 4.85f);
            AddExpansionBody(new Vector3(0, 3.64f, -.38f), .88f, 2.45f, 0);
        }

        internal static GameObject ExpansionDetail(Transform parent, string name, PrimitiveType shape, Vector3 position,
            Vector3 scale, Color color, Material material)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position; item.transform.localScale = scale;
            item.GetComponent<Collider>().enabled = false;
            var renderer = item.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            var values = new MaterialPropertyBlock();
            values.SetColor(BaseColor, color); values.SetColor(ColorProperty, color);
            values.SetColor(Emission, color * .28f);
            renderer.SetPropertyBlock(values);
            return item;
        }

        void SetChestOpening(float opening)
        {
            if (chestLid != null) chestLid.localRotation = Quaternion.Euler(Mathf.Lerp(26, -27, opening), 0, 0);
        }

        void BuildTwin()
        {
            crossbow = FindModelPart("1H_Crossbow");
            twinKnife = FindModelPart("Knife");
            SetTwinWeapon(whiteTwin);
            Texture skin = Resources.Load<Texture2D>("BossVisuals/Rogue" + (whiteTwin ? "Ivory" : "Crimson"));
            foreach (var renderer in expansionVisual.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.name.StartsWith("Rogue_", StringComparison.Ordinal)) continue;
                renderer.GetPropertyBlock(expansionProperties);
                if (skin != null)
                {
                    expansionProperties.SetTexture(BaseMap, skin); expansionProperties.SetTexture(MainTex, skin);
                    expansionProperties.SetTexture(GltfBaseMap, skin);
                }
                else
                {
                    Color color = whiteTwin ? Ivory : Crimson;
                    SetImportedColor(expansionProperties, color);
                }
                renderer.SetPropertyBlock(expansionProperties);
            }
        }

        void SetTwinWeapon(bool ranged)
        {
            if (crossbow != null) crossbow.gameObject.SetActive(ranged);
            if (twinKnife != null) twinKnife.gameObject.SetActive(!ranged);
        }

        void BuildGhostDecoys(BossEncounter encounter)
        {
            ghostRenderers = expansionVisual.GetComponentsInChildren<Renderer>();
            ghostDecoys = new GameObject[2];
            for (int i = 0; i < ghostDecoys.Length; i++)
            {
                var decoy = Instantiate(expansionVisual.gameObject, encounter.transform);
                decoy.name = "Crypt Reflection";
                ghostDecoys[i] = decoy;
                var anim = decoy.GetComponentInChildren<Animation>();
                if (anim != null)
                {
                    // 원본 에셋의 기본 클립은 Death. 분신이 다시 켜질 때 자동으로 재생되지 않게 한다.
                    anim.playAutomatically = false;
                    anim.Stop();
                    anim.clip = null;
                    foreach (AnimationState state in anim)
                    {
                        if (!state.name.Contains(GhostIdle)) continue;
                        state.wrapMode = WrapMode.Loop;
                        anim.clip = state.clip;
                        break;
                    }
                }
                TintGhost(decoy.GetComponentsInChildren<Renderer>(), new Color(.52f, .59f, .77f));
                decoy.SetActive(false);
            }
            TintGhost(ghostRenderers, new Color(.95f, .89f, 1));
            ExpansionDetail(expansionVisual, "True Ghost Soul", PrimitiveType.Sphere, new Vector3(0, 1.43f, 1.04f),
                new Vector3(.49f, .56f, .48f), new Color(.50f, 1, .72f), encounter.generator.palette.portal);
            AddExpansionLight(expansionVisual, new Vector3(0, 2f, 2.5f), new Color(.49f, .76f, .83f), 7).intensity = 1.7f;
            ghostRenderers = expansionVisual.GetComponentsInChildren<Renderer>();
        }

        void TintGhost(Renderer[] renderers, Color tint)
        {
            foreach (var renderer in renderers)
            {
                renderer.GetPropertyBlock(expansionProperties);
                SetImportedColor(expansionProperties, tint);
                renderer.SetPropertyBlock(expansionProperties);
            }
        }

        void TintFossil()
        {
            foreach (var renderer in expansionVisual.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Color color;
                    switch (materials[i].name)
                    {
                        case "Green": color = new Color(.60f, .42f, .36f); break;
                        case "LightGreen": color = new Color(.80f, .60f, .43f); break;
                        case "LightYellow": color = new Color(.96f, .85f, .63f); break;
                        default: continue;
                    }
                    if (RexFrenzy)
                    {
                        color = materials[i].name == "LightYellow" ? new Color(1, .88f, .62f)
                            : materials[i].name == "LightGreen" ? new Color(1, .52f, .28f) : new Color(.68f, .22f, .15f);
                    }
                    renderer.GetPropertyBlock(expansionProperties, i);
                    SetImportedColor(expansionProperties, color);
                    renderer.SetPropertyBlock(expansionProperties, i);
                }
            }
        }

        static void SetImportedColor(MaterialPropertyBlock properties, Color color)
        {
            properties.SetColor(BaseColor, color);
            properties.SetColor(ColorProperty, color);
            properties.SetColor(GltfBaseColor, color);
        }

        void ShowGhostDecoys(bool show)
        {
            foreach (var decoy in ghostDecoys)
            {
                decoy.SetActive(show);
                if (!show) continue;
                var anim = decoy.GetComponentInChildren<Animation>();
                if (anim == null || anim.clip == null) continue;
                anim.Play();
                anim.Sample();
            }
        }
    }
}
