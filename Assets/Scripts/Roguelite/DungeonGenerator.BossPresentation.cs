using UnityEngine;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        void BuildAntechamberSupply(DungeonRoom room, Vector2Int forward)
        {
            var rotation = Quaternion.LookRotation(new Vector3(forward.x, 0, forward.y));
            Vector3 position = room.transform.position + rotation * new Vector3(-6.6f, 0, .9f);
            var crate = Prop(palette.box, position, new Vector3(1.02f, .64f, .81f), rotation.eulerAngles.y, room.transform);
            crate.name = "Antechamber Supplies";
            var trigger = crate.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = Vector3.up * .42f;
            trigger.size = new Vector3(1.22f, .84f, 1.04f);

            var supply = crate.AddComponent<PickupItem>();
            supply.type = PickupItem.PickupType.BossSupply;
            supply.lifetime = 0;
            supply.rotationSpeed = 0;
            supply.bobbingAmount = 0;

            var frame = crate.transform;
            Detail(frame, "Supply Mark Horizontal", new Vector3(0, .656f, 0), new Vector3(.47f, .032f, .105f), palette.portal);
            Detail(frame, "Supply Mark Vertical", new Vector3(0, .657f, 0), new Vector3(.105f, .032f, .47f), palette.portal);
            var label = Sign("보급", position + Vector3.up * 1.14f, frame);
            label.transform.rotation = rotation;
            label.fontSize = 3.3f;
            label.color = new Color(.59f, .92f, 1f);
        }

        GameObject BuildBossGate(string name, Vector3 position, Quaternion rotation, float width, Transform parent)
        {
            var gate = new GameObject(name);
            gate.transform.SetParent(parent);
            gate.transform.SetPositionAndRotation(position, rotation);
            var frame = gate.transform;
            Detail(frame, "Gate Slab", new Vector3(0, 3, 0), new Vector3(width, 6, .56f), palette.iron, true);
            foreach (float z in new[] { -.32f, .32f })
            {
                foreach (int side in new[] { -1, 1 })
                {
                    Detail(frame, "Gate Upright Rib", new Vector3(side * (width / 2 - .38f), 3, z), new Vector3(.29f, 5.8f, .12f), palette.stone);
                    Detail(frame, "Gate Vertical Seal", new Vector3(side * width * .27f, 3, z), new Vector3(.095f, 4.65f, .12f), palette.portal);
                }
                foreach (float y in new[] { .34f, 5.64f })
                    Detail(frame, "Gate Horizontal Rib", new Vector3(0, y, z), new Vector3(width - .3f, .28f, .13f), palette.stone);
                Detail(frame, "Gate Medallion", new Vector3(0, 3.0f, z + Mathf.Sign(z) * .03f), new Vector3(1.33f, 1.33f, .13f), palette.stone)
                    .transform.Rotate(0, 0, 45, Space.Self);
                Detail(frame, "Gate Seal", new Vector3(0, 3, z + Mathf.Sign(z) * .11f), new Vector3(.81f, .81f, .09f), palette.portal)
                    .transform.Rotate(0, 0, 45, Space.Self);
            }
            gate.SetActive(false);
            return gate;
        }

        Light[] DressBossGate(Vector3 position, Quaternion rotation, float width, Transform parent, bool stage)
        {
            var frame = new GameObject(stage ? "Boss Stage Frame" : "Arena Threshold Frame").transform;
            frame.SetParent(parent);
            frame.SetPositionAndRotation(position, rotation);
            float z = stage ? -.74f : .74f;
            var lights = new Light[2];
            for (int i = 0; i < lights.Length; i++)
            {
                float x = (i == 0 ? -1 : 1) * (width / 2 + .88f);
                Prop(palette.column, frame.TransformPoint(new Vector3(x, 0, z)), new Vector3(1.55f, 6.3f, 1.24f), rotation.eulerAngles.y, frame);
                Detail(frame, "Seal Sconce", new Vector3(x, 4.58f, z * 1.77f), new Vector3(.40f, 1.65f, .22f), palette.portal);
                lights[i] = AccentLight(frame, new Vector3(x * .92f, 3.7f, z * 3.6f), 13, stage ? 1.15f : 3.4f, new Color(.32f, .75f, .95f));
            }
            Detail(frame, "Carved Lintel", new Vector3(0, 6.40f, z), new Vector3(width + 3.1f, .70f, 1.29f), palette.stone);
            Detail(frame, "Lintel Trim", new Vector3(0, 6.68f, z * 1.82f), new Vector3(width + 2.1f, .12f, .10f), palette.portal);
            return lights;
        }

        void BuildBossPedestal(Vector3 position, Quaternion rotation, Transform parent)
        {
            var pedestal = new GameObject("Boss Entry Pedestal").transform;
            pedestal.SetParent(parent);
            pedestal.SetPositionAndRotation(position + Vector3.up, rotation);
            Detail(pedestal, "Seal Base", new Vector3(0, -.85f, 0), new Vector3(2.8f, .3f, 1.95f), palette.iron, true);
            Detail(pedestal, "Seal Pedestal", new Vector3(0, -.33f, 0), new Vector3(1.48f, .76f, 1.12f), palette.stone, true);
            Detail(pedestal, "Seal Pedestal Plate", new Vector3(0, .09f, 0), new Vector3(1.85f, .16f, 1.43f), palette.iron);
            Detail(pedestal, "Luminous Inlay", new Vector3(0, .12f, -.73f), new Vector3(1.45f, .072f, .09f), palette.portal);
            Boss.sealCrest = Detail(pedestal, "Floating Seal Crystal", new Vector3(0, .91f, 0), new Vector3(.56f, .56f, .56f), palette.portal).transform;
            Boss.plinthLight = AccentLight(pedestal, new Vector3(0, 1.12f, -1.1f), 10, 3.3f, new Color(.35f, .78f, .98f));
            Boss.pedestal = pedestal;
            var use = pedestal.gameObject.AddComponent<RogueInteractable>();
            use.kind = InteractionKind.BossGate;
            use.boss = Boss;
            use.prompt = "봉인을 열고 보스에게 도전";
            use.focusOffset = Vector3.up * .60f;
            for (int side = -1; side <= 1; side += 2)
            {
                var column = Prop(palette.column, position + rotation * new Vector3(side * 3.2f, 0, .12f),
                    new Vector3(.9f, 2.35f, .85f), rotation.eulerAngles.y, parent);
                Torch(column.transform.position + rotation * new Vector3(0, 1.6f, -.46f), rotation * Vector3.back, column.transform);
            }
            Sign("봉인 장치", position + rotation * new Vector3(0, 3.55f, .12f), pedestal);
            pedestal.GetChild(pedestal.childCount - 1).rotation = rotation;
        }

        void DressBossApproach(Vector3 from, Vector3 to, Vector3 direction, Transform parent)
        {
            var frame = new GameObject("Boss Approach Guide Lights").transform;
            frame.SetParent(parent);
            frame.SetPositionAndRotation(from, Quaternion.LookRotation(direction));
            float length = Vector3.Distance(from, to);
            for (int i = 0; i < 3; i++)
            {
                float z = length * (.19f + i * .28f);
                foreach (int side in new[] { -1, 1 })
                    Detail(frame, "Processional Floor Marker", new Vector3(side * 2.74f, .017f, z), new Vector3(.12f, .025f, 2.8f), palette.portal);
            }
            AccentLight(frame, new Vector3(0, 3.6f, length * .55f), 12, 2.6f, new Color(.29f, .65f, .91f));
        }

        GameObject Detail(Transform frame, string title, Vector3 location, Vector3 size, Material material, bool solid = false)
        {
            var detail = Cube(title, frame.TransformPoint(location), size, material, frame, solid);
            detail.transform.rotation = frame.rotation;
            return detail;
        }

        static Light AccentLight(Transform parent, Vector3 location, float range, float intensity, Color color)
        {
            var lamp = new GameObject("Ruin Accent Light").AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = location;
            lamp.type = LightType.Point;
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.color = color;
            lamp.shadows = LightShadows.None;
            return lamp;
        }
    }
}
