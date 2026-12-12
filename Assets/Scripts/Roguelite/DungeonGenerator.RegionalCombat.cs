using System.Collections.Generic;
using UnityEngine;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        readonly Dictionary<string, GameObject> regionalModels = new();
        readonly Dictionary<string, (float scale, Vector3 offset)> regionalModelPoses = new();

        string RegionalEnemyModel(EnemyRole role) => Region switch
        {
            DungeonRegion.Desert => role is EnemyRole.Sniper or EnemyRole.Skirmisher ? "Rogue_Hooded" : "Barbarian",
            DungeonRegion.Jungle => role is EnemyRole.Rifleman or EnemyRole.Sniper ? "Mage" : "Rogue_Hooded",
            DungeonRegion.Ash => role is EnemyRole.Skirmisher or EnemyRole.Flanker ? "Rogue_Hooded" : "Knight",
            _ => null
        };

        GameObject LoadRegionalModel(string model)
        {
            if (!regionalModels.TryGetValue(model, out var source))
            {
                string path = model == "Rogue_Hooded" ? "BossVisuals/" : "RegionalEnemies/";
                regionalModels.Add(model, source = Resources.Load<GameObject>(path + model));
            }
            return source;
        }

        void PreloadRegionalEnemies()
        {
            if (Region == DungeonRegion.Ruins) return;
            foreach (EnemyRole role in System.Enum.GetValues(typeof(EnemyRole)))
                LoadRegionalModel(RegionalEnemyModel(role));
        }

        internal void DressRegionalEnemy(EnemyAI enemy, EnemyRole role)
        {
            string model = RegionalEnemyModel(role);
            if (model == null || !enemy.TryGetComponent(out DungeonEnemyVisual visual) || visual.animator == null) return;
            var source = LoadRegionalModel(model);
            if (source == null) return;

            var rig = Instantiate(source, enemy.transform);
            rig.name = model + " - " + Region;
            Transform grip = null;
            foreach (var part in rig.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == "handslot.r") grip = part;
                // 모델의 기본 무기를 숨기고 적 프리팹에 연결된 총을 사용한다.
                if (model == "Rogue_Hooded" && part.name is "Knife_Offhand" or "1H_Crossbow" or "2H_Crossbow" or "Knife" or "Throwable")
                    part.gameObject.SetActive(false);
            }
            var renderers = rig.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0 || !visual.UseRegionalAnimation(rig.GetComponentInChildren<Animation>()))
            {
                rig.SetActive(false);
                Destroy(rig);
                return;
            }

            if (!regionalModelPoses.TryGetValue(model, out var pose))
            {
                // 같은 모델은 서 있는 포즈의 치수를 한 번만 구한다.
                var bounds = RegionalPoseBounds(rig.transform, renderers);
                float scale = 2.04f / Mathf.Max(.01f, bounds.size.y);
                Vector3 feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                pose = (scale, -feet * scale);
                regionalModelPoses.Add(model, pose);
            }
            rig.transform.localScale *= pose.scale;
            rig.transform.localPosition = pose.offset;

            var tint = Region switch
            {
                DungeonRegion.Desert => new Color(1f, .84f, .62f),
                DungeonRegion.Jungle => new Color(.63f, .91f, .66f),
                _ => new Color(.83f, .58f, .55f)
            };
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = SceneryMaterial(materials[i], tint, gltfColor: true);
                renderer.sharedMaterials = materials;
            }

            Transform previousRig = visual.animator.transform;
            while (previousRig.parent != enemy.transform) previousRig = previousRig.parent;
            previousRig.gameObject.SetActive(false);
            visual.animator = null;

            var holder = enemy.enemyWeapon.weaponHolder;
            if (grip != null && holder != null)
            {
                Vector3 rest = grip.position + enemy.transform.forward * .04f - enemy.transform.up * .04f;
                enemy.enemyWeapon.SetRestPosition(holder.parent.InverseTransformPoint(rest));
            }
        }

        static Bounds RegionalPoseBounds(Transform rig, Renderer[] renderers)
        {
            var bounds = new Bounds();
            var mesh = new Mesh();
            var vertices = new List<Vector3>();
            bool hasPoint = false;
            void Include(Vector3 point)
            {
                if (hasPoint) bounds.Encapsulate(point);
                else { bounds = new Bounds(point, Vector3.zero); hasPoint = true; }
            }
            foreach (var renderer in renderers)
            {
                Matrix4x4 toRig = rig.worldToLocalMatrix * renderer.localToWorldMatrix;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    skin.BakeMesh(mesh);
                    mesh.GetVertices(vertices);
                    foreach (var point in vertices) Include(toRig.MultiplyPoint3x4(point));
                }
                else
                {
                    var local = renderer.localBounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i & 1) == 0 ? local.min.x : local.max.x,
                            (i & 2) == 0 ? local.min.y : local.max.y, (i & 4) == 0 ? local.min.z : local.max.z);
                        Include(toRig.MultiplyPoint3x4(corner));
                    }
                }
            }
            ReleaseRenderingAsset(mesh);
            return bounds;
        }

        internal Material RegionalShieldMaterial()
        {
            return Region switch
            {
                DungeonRegion.Desert => SceneryMaterial(palette.iron, new Color(.66f, .43f, .24f)),
                DungeonRegion.Jungle => SceneryMaterial(palette.iron, new Color(.32f, .49f, .26f)),
                DungeonRegion.Ash => SceneryMaterial(palette.iron, new Color(.52f, .24f, .20f)),
                _ => palette.iron
            };
        }

        void DressRegionalLandmarks(DungeonRoom room)
        {
            if (room.tacticalSpawns.Length == 0 || room.template is RoomTemplate.FungalCave or RoomTemplate.FloodedCrypt) return;
            var root = Marker("Regional Landmarks", room.transform.position, room.transform);
            float side = ((Layout.seed ^ room.roomIndex) & 1) == 0 ? 1 : -1;
            Vector3 corner = new Vector3(side * (room.roomSize.x * .5f - 4.6f), 0, room.roomSize.y * .5f - 5.3f);
            Vector3 flank = Vector3.right * side;
            // 장식은 방 모서리의 배경에 두고 문 앞과 교전 경로를 비운다.
            switch (Region)
            {
                case DungeonRegion.Ruins:
                    Scenery("CryptUrnSquare", null, corner, new Vector3(1.35f, 1.95f, 1.35f), 35, root);
                    Scenery("CryptUrn", null, corner - flank * 1.5f, new Vector3(.86f, 1.2f, .86f), -15, root);
                    Prop(palette.column, root.position + corner + Vector3.forward * 1.8f, new Vector3(.9f, 2.8f, .9f), 0, root);
                    break;
                case DungeonRegion.Desert:
                    if (room.template is RoomTemplate.DesertBasin or RoomTemplate.DesertRidge)
                        BuildSandstoneCamp(root, corner, flank);
                    else Scenery("CryptUrn", null, corner, new Vector3(1.35f, 1.7f, 1.35f), 25, root);
                    break;
                case DungeonRegion.Jungle:
                    var column = Prop(palette.column, root.position + corner, new Vector3(1.35f, 3.6f, 1.35f), 8 * side, root);
                    column.name = "Overgrown Shrine Pillar";
                    Scenery("CavePlant", null, corner - flank * .8f, new Vector3(3.5f, 1.95f, 2.6f), 36 * side, root);
                    Scenery("CaveShelf", null, corner - flank * .63f + Vector3.up * 1.15f,
                        new Vector3(.95f, .35f, 1.08f), -90 * side, root);
                    break;
                case DungeonRegion.Ash:
                    BuildAshBrazier(root, corner, flank);
                    break;
            }
        }

        void BuildSandstoneCamp(Transform root, Vector3 corner, Vector3 flank)
        {
            Vector3 center = root.position + corner;
            var timber = SceneryMaterial(palette.stone, new Color(.42f, .27f, .16f));
            var canvas = SceneryMaterial(palette.stone, new Color(.98f, .57f, .29f), smoothness: .05f);
            for (int side = -1; side <= 1; side += 2)
            {
                Cube("Canvas Camp Post", center + Vector3.right * (side * 1.45f) + Vector3.up * 1.24f,
                    new Vector3(.17f, 2.48f, .20f), timber, root, false);
                var roof = Cube("Canvas Camp Awning", center + Vector3.forward * (side * .65f) + Vector3.up * 2.51f,
                    new Vector3(3.75f, .1f, 1.35f), canvas, root, false);
                roof.transform.localRotation = Quaternion.Euler(side * 15, 0, 0);
            }
            Scenery("CryptUrn", null, corner - flank * .73f, new Vector3(1.15f, 1.35f, 1.1f), -25, root);
            Prop(palette.barrel, center + flank * .76f, new Vector3(.94f, .98f, .94f), 0, root);
        }

        void BuildAshBrazier(Transform root, Vector3 corner, Vector3 flank)
        {
            var container = Scenery("CryptUrnSquare", palette.barrel, corner, new Vector3(1.28f, 1.22f, 1.23f), 22, root);
            container.name = "Canyon Brazier";
            var coal = SceneryMaterial(palette.seal, new Color(.96f, .25f, .06f));
            for (int i = -1; i <= 1; i++)
            {
                var fragment = Cube("Brazier Coals", root.position + corner + new Vector3(i * .24f, 1.23f, i * .09f),
                    new Vector3(.27f, .14f, .31f), coal, root, false);
                fragment.transform.localRotation = Quaternion.Euler(14 * i, 21 + 17 * i, 10);
            }
            AddSceneryMeshColliders(Scenery("CaveBoulder", null, corner + flank * 1.65f, new Vector3(1.5f, .75f, 1.1f), 22, root));
        }
    }
}
