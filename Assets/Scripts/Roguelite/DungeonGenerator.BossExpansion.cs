using UnityEngine;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        void DressExpansionArena(Transform frame, Light fill)
        {
            switch (Boss.kind)
            {
                case BossKind.Anglerfish:
                    fill.color = new Color(.52f, .83f, 1f);
                    Boss.floodSurface = Marker("Rising Water", frame.position, frame);
                    Boss.floodSurface.localRotation = Quaternion.identity;
                    FoundryBlock(Boss.floodSurface, "Floodwater", new Vector3(0, .028f, 0),
                        new Vector3(77, .035f, 76), new Color(.085f, .28f, .33f), 0, false);
                    FoundryBlock(frame, "Sluice Water", new Vector3(0, .029f, 44.1f),
                        new Vector3(9.7f, .035f, 12.2f), new Color(.085f, .28f, .33f), 0, false);
                    for (int x = -3; x <= 3; x++)
                        for (int z = -3; z <= 3; z++)
                            FoundryBlock(Boss.floodSurface, "Water Ripple", new Vector3(x * 10f + z % 2 * 2.1f, .052f, z * 9.6f + x % 3 * 2.2f),
                                new Vector3(2.9f + Mathf.Abs(x - z) * .3f, .008f, .045f),
                                new Color(.19f, .38f, .40f), (x % 3) * 3f, false);
                    foreach (int side in new[] { -1, 1 })
                        foreach (int z in new[] { -20, 5, 25 }) Island(frame, side * 17, z);
                    break;
                case BossKind.Mimic:
                    fill.color = new Color(1f, .81f, .58f);
                    for (int side = -1; side <= 1; side += 2)
                        foreach (int z in new[] { -24, 12, 24 })
                            Prop(palette.chest, frame.TransformPoint(new Vector3(side * 30, 0, z)),
                                new Vector3(2.3f, 1.32f, 1.7f), frame.eulerAngles.y - side * 64, frame);
                    break;
                case BossKind.Twins:
                    foreach (int side in new[] { -1, 1 })
                    {
                        Color color = side == -1 ? BossBrain.Crimson : BossBrain.Ivory;
                        AccentLight(frame, new Vector3(side * 13, 5.8f, 27), 30, 5.8f, color);
                        FoundryBlock(frame, "Twin Emblem", new Vector3(side * 14, .035f, 18),
                            new Vector3(12.5f, .03f, .32f), color, 35 * side, false);
                    }
                    break;
                case BossKind.Ghost:
                    fill.color = new Color(.65f, .63f, .94f);
                    foreach (int side in new[] { -1, 1 })
                        foreach (int z in new[] { -25, -13, 15, 25 })
                        {
                            BuildTomb(frame, frame.rotation * new Vector3(side * 32, 0, z),
                                frame.eulerAngles.y + 90 * side, .85f, false);
                            AccentLight(frame, new Vector3(side * 32, 2f, z), 13, 1.5f, Boss.AccentColor);
                        }
                    break;
            }
        }

        void Island(Transform frame, float x, float z)
        {
            Color color = new Color(.43f, .63f, .64f);
            FoundryBlock(frame, "Flood Refuge", new Vector3(x, .46f, z), new Vector3(6.8f, .92f, 5.8f), color);
            for (int side = -1; side <= 1; side += 2)
            {
                var ramp = FoundryBlock(frame, "Refuge Ramp", new Vector3(x, .36f, z + side * 4.82f),
                    new Vector3(5.1f, .29f, 4.2f), color);
                ramp.transform.localRotation = Quaternion.Euler(side * 12f, 0, 0);
            }
            AccentLight(frame, new Vector3(x, 1.7f, z), 8, 1.5f, new Color(.39f, .90f, .84f));
        }

        void DressFossilArena(Transform frame)
        {
            var bone = new Color(.92f, .76f, .56f);
            Material material = SceneryMaterial(palette.stone, bone);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int rib = 0; rib < 5; rib++)
                {
                    float z = 24 + rib * 3.0f;
                    var lower = Cube("Fossil Rib", frame.TransformPoint(new Vector3(side * 36.5f, 2.6f, z)),
                        new Vector3(.59f, 5.8f, .82f), material, frame, false);
                    lower.transform.localRotation = Quaternion.Euler(0, side * 8, side * -24);
                    var upper = Cube("Fossil Rib Curve", frame.TransformPoint(new Vector3(side * 34.2f, 5.2f, z)),
                        new Vector3(.54f, 3.45f, .76f), material, frame, false);
                    upper.transform.localRotation = Quaternion.Euler(0, side * 12, side * -59);
                    QueueMapChunk(frame, lower.GetComponent<MeshRenderer>(), "Fossil Rib Chunk", MasonryChunkSize);
                    QueueMapChunk(frame, upper.GetComponent<MeshRenderer>(), "Fossil Rib Chunk", MasonryChunkSize);
                }
                AccentLight(frame, new Vector3(side * 31, 6, 28), 33, 4.6f, new Color(1f, .71f, .42f));
                AccentLight(frame, new Vector3(side * 27, 5, -21), 28, 3.2f, new Color(.92f, .64f, .42f));
            }
            FoundryRing(frame, 17, .55f, bone);
            FoundryRing(frame, 39, .39f, bone * .7f);
        }
    }
}
