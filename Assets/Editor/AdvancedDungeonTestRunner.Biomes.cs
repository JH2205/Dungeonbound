using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.AI;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestDungeonBiomes()
    {
        var hubBatch = Game.hubGeometry.GetComponentsInChildren<MeshRenderer>()
            .Where(renderer => renderer.enabled && renderer.isPartOfStaticBatch).ToArray();
        Check(hubBatch.Length > 32, "The hub uses static batching for its repeated floor and wall geometry");
        var regions = new[]
        {
            (2, DungeonRegion.Ruins, RoomTemplate.WideHall, "Ceiling", "", ""),
            (4, DungeonRegion.Desert, RoomTemplate.DesertBasin, "Sand Court Floor", "Rock Boundary Collider", "desert-basin"),
            (7, DungeonRegion.Jungle, RoomTemplate.JungleBridge, "RegionCanopy", "Canopy Crossing", "jungle-crossing"),
            (9, DungeonRegion.Ash, RoomTemplate.AshPass, "Ash Court Floor", "Rock Boundary Collider", "ash-pass")
        };
        foreach (var (depth, region, template, first, second, capture) in regions)
        {
            foreach (int seed in new[] { 6, 8, 101, 150, 202, 813 })
            {
                Game.DepthOverride = depth;
                Game.SeedOverride = seed;
                Game.BeginExpedition();
                yield return WaitGenerated();
                Check(Game.IsPlaying && Game.generator.Region == region && Game.generator.NavigationVerified,
                    $"Depth {depth} and seed {seed} generate {region} with valid entrances and NavMesh");
                var renderers = Game.generator.World.GetComponentsInChildren<MeshRenderer>();
                var wallRenderer = renderers.FirstOrDefault(renderer => renderer.enabled
                    && (region == DungeonRegion.Jungle ? renderer.name == "Jungle Wall Chunk" : renderer.isPartOfStaticBatch));
                Check(wallRenderer != null, $"{region} combines repeated masonry");
                var wallMesh = wallRenderer.GetComponent<MeshFilter>().sharedMesh;
                var hall = Game.rooms.First(room => room.template == template);
                var node = Game.generator.Layout.nodes[hall.roomIndex];
                var direction = new Vector3(node.terrainForward.x, 0, node.terrainForward.y);
                var rotation = Quaternion.LookRotation(direction);
                var objects = hall.GetComponentsInChildren<Transform>(true);
                Check(objects.Any(item => item.name == first) &&
                    (second.Length == 0 || objects.Any(item => item.name == second)),
                    $"{region} loads its expected scenery or ground geometry");
                Check(RenderSettings.fog == (region != DungeonRegion.Ruins) &&
                    (region == DungeonRegion.Ruins || !objects.Any(item => item.name == "Ceiling")),
                    $"{region} uses the right sky exposure and lighting");
                if (region == DungeonRegion.Jungle)
                {
                    Vector3 deck = objects.First(item => item.name == "Canopy Crossing").position + Vector3.up * .27f;
                    var path = new NavMeshPath();
                    Check(NavMesh.SamplePosition(deck, out var top, .35f, NavMesh.AllAreas) &&
                        NavMesh.SamplePosition(hall.transform.position, out var start, .5f, NavMesh.AllAreas) &&
                        NavMesh.CalculatePath(start.position, top.position, NavMesh.AllAreas, path) &&
                        path.status == NavMeshPathStatus.PathComplete,
                        "The overhead jungle crossing is reachable by its ramps");
                    var graph = Game.generator.Layout.nodes.Select(n => n.neighbors).ToArray();
                    int fork = Game.rooms.Single(room => room.template == RoomTemplate.JungleFork).roomIndex;
                    int merge = Game.rooms.Single(room => room.template == RoomTemplate.JungleShrine).roomIndex;
                    var branches = graph[fork].Where(index => index != 0).ToArray();
                    Check(branches.Length == 2 && branches.All(branch =>
                    {
                        var other = branches.Single(i => i != branch);
                        int[][] routeWithoutOther = graph.Select((links, i) => i == other
                            ? System.Array.Empty<int>() : links.Where(link => link != other).ToArray()).ToArray();
                        return DungeonLayout.Route(routeWithoutOther, fork, merge).Contains(branch);
                    }), "Each jungle route can independently reach the shrine");
                }
                if (region == DungeonRegion.Desert)
                {
                    Check(hall.roomSize.x * hall.roomSize.y > 5000 && hall.WaveCount == 3
                        && Game.rooms.Single(room => room.template == RoomTemplate.DesertRidge).WaveCount == 2,
                        "The desert contains a three-wave basin and a two-wave ridge");
                }
                if (region == DungeonRegion.Desert)
                    Check(renderers.Any(renderer => renderer.enabled && renderer.name == "Desert Rock Chunk"),
                        "The desert combines repeated sandstone meshes");
                if (region == DungeonRegion.Ash)
                {
                    Check(objects.Where(item => item.name == "RegionSandstone")
                        .SelectMany(item => item.GetComponentsInChildren<MeshRenderer>())
                        .Any(renderer => renderer.enabled && renderer.isPartOfStaticBatch),
                        "The ash pass batches its basalt while keeping individual renderer bounds");
                    Check(Mathf.Min(hall.roomSize.x, hall.roomSize.y) < 30 &&
                        Game.rooms.Count(room => room.template == RoomTemplate.AshBastion) == 2,
                        "The ash route alternates narrow passes with defensive positions");
                }
                Check(!Game.rooms.SelectMany(room => room.GetComponentsInChildren<RogueInteractable>()).Any(item => item.name.Contains("Alarm")),
                    "No regional layout generates an alarm console");
                if (capture.Length != 0 && seed == 101)
                {
                    float distance = region == DungeonRegion.Desert ? 27 : 17;
                    Move(hall.transform.position + rotation * new Vector3(-3, .07f, -distance), rotation.eulerAngles.y);
                    yield return null;
                    Capture(capture);
                }
                Game.ReturnToHub();
                Check(!RenderSettings.fog, "Regional fog is cleared on returning to the hub");
                yield return null;
                Check(wallRenderer == null && (region != DungeonRegion.Jungle || wallMesh == null)
                    && hubBatch.All(renderer => renderer != null && renderer.enabled && renderer.isPartOfStaticBatch),
                    "Returning to the hub releases dungeon geometry and keeps the original hub batch");
            }
        }
    }

    IEnumerator TestFoundryRendering()
    {
        foreach (var (depth, boss, chunkName) in new[]
        {
            (9, BossKind.Colossus, "Foundry Furnace Chunk"), (10, BossKind.Tyrannosaur, "Fossil Rib Chunk")
        })
        {
            Game.DepthOverride = depth;
            Game.SeedOverride = 101;
            Game.BeginExpedition();
            yield return WaitGenerated();
            var arena = Game.generator.Boss;
            Check(Game.IsPlaying && arena != null && arena.kind == boss && Game.generator.NavigationVerified,
                $"{boss} generates a navigable arena");
            Check(arena.GetComponentsInChildren<MeshRenderer>().Any(renderer => renderer.enabled && renderer.name == chunkName),
                $"{boss} combines the arena's static architecture");
            var pillar = arena.GetComponentInChildren<FoundryPillar>();
            var intact = pillar.transform.Find("Intact Pillar").gameObject;
            var rubble = pillar.transform.Find("Pillar Rubble").gameObject;
            Check(intact.GetComponentsInChildren<MeshRenderer>().All(renderer => renderer.enabled)
                && intact.activeInHierarchy && !rubble.activeInHierarchy,
                "Destructible cover retains its individual renderers before collapse");
            pillar.SendMessage("Collapse", Game.Sound);
            Check(pillar.Collapsed && !intact.activeInHierarchy && rubble.activeInHierarchy
                && rubble.GetComponentsInChildren<MeshRenderer>().All(renderer => renderer.enabled),
                "Destructible cover still switches to visible rubble");
            Game.ReturnToHub();
        }
    }

    IEnumerator TestDesertWaveProgression()
    {
        Game.DepthOverride = 6;
        Game.SeedOverride = 101;
        Game.BeginExpedition();
        yield return WaitGenerated();
        Check(Game.IsPlaying, "The live depth-six desert generates");
        yield return ClearTestRoom(Game.rooms[0]);
        var basin = Game.rooms.Single(room => room.template == RoomTemplate.DesertBasin);
        yield return Enter(basin.roomIndex);
        Check(basin.WaveCount == 3 && basin.WaveNumber == 1 && basin.Residents.Length == 3,
            "Only the first three enemies are instantiated at the start of the basin encounter");
        var terrain = Game.generator.Layout.nodes[basin.roomIndex].terrainForward;
        var view = Quaternion.LookRotation(new Vector3(terrain.x, 0, terrain.y));
        Move(basin.transform.position + view * new Vector3(-4, .06f, -23), view.eulerAngles.y);
        yield return null;
        Capture("desert-wave");

        var openings = basin.tacticalSpawns.Where(spawn => spawn.wave == 1).ToArray();
        Vector3 occupied = openings[0].transform.position + Vector3.up * .06f;
        Move(occupied);
        int gold = Game.RunGold;
        foreach (var enemy in basin.Residents) enemy.TakeDamage(10000);
        Check(basin.WaveNumber == 2 && basin.Spawning && !basin.Cleared && basin.gates.All(gate => gate.activeSelf),
            "The first clear schedules the next wave and keeps the exits closed");
        yield return new WaitForSeconds(.75f);
        Check(basin.Residents.Length == 0, "The next group is not created during the breather");
        yield return WaitForSpawns(basin);
        Freeze();
        Check(basin.Residents.Length == 3 && basin.Residents.All(enemy =>
            Vector3.ProjectOnPlane(enemy.transform.position - occupied, Vector3.up).magnitude > 8),
            "The second group uses safe spawn positions even when the player stands at a planned arrival");
        Check(Game.RunGold - gold == 3 * ExpeditionBalance.KillGold(Game.Depth, false),
            "The room completion reward has not been paid during the waves");
        yield return ClearTestRoom(basin);
        Check(basin.Cleared && basin.WaveNumber == 3 && basin.gates.All(gate => !gate.activeSelf),
            "The final wave opens the exits without a button");
        var treasury = Game.rooms.Single(room => room.rewardRoom);
        yield return Enter(treasury.roomIndex);
        Check(treasury.Started && treasury.Cleared, "The oasis becomes accessible after the basin clear");
        var ridge = Game.rooms.Single(room => room.template == RoomTemplate.DesertRidge);
        yield return Enter(ridge.roomIndex);
        Check(ridge.Residents.Any(enemy => enemy.role == EnemyRole.Sniper && enemy.transform.position.y > 2),
            "The second battlefield starts with a real elevated sniper");
        yield return ClearTestRoom(ridge);
        yield return Enter(Game.rooms.Length - 2);
        Check(Game.generator.Boss.CanEnter, "Clearing the desert route unlocks the boss entrance");
        Game.ReturnToHub();
    }

    IEnumerator TestAdditionalBossPatterns()
    {
        var expected = new[]
        {
            (1, BossPattern.MimicTreasureBurst, 2),
            (2, BossPattern.BreakerFissures, 3),
            (3, BossPattern.FlankSuppressors, 1),
            (4, BossPattern.MarchingBarrage, 2),
            (5, BossPattern.AnglerBackwash, 2),
            (6, BossPattern.TwinScissorCut, 1),
            (7, BossPattern.GhostEncirclement, 2),
            (9, BossPattern.FoundryFissures, 2)
        };
        foreach (var (depth, pattern, zoneCount) in expected)
        {
            Game.DepthOverride = depth;
            yield return PrepareBossArena(101);
            var encounter = Game.generator.Boss;
            encounter.BeginIntro(); encounter.CompleteIntro();
            Game.player.maxHealth = Game.player.currentHealth = 1600;
            yield return WaitForRaidPattern(encounter.Actor, pattern, encounter.Pool, zoneCount);
            if (depth == 6)
                yield return WaitForRaidPattern(encounter.SecondaryActor, BossPattern.TwinBoltTrap, encounter.Pool, 3);
            Game.ReturnToHub();
        }
        yield return TestTargetedWyvernLanding();
        yield return TestFossilFireBreath();
    }

    IEnumerator TestJungleBranchProgression()
    {
        foreach (RoomTemplate choice in new[] { RoomTemplate.JungleBridge, RoomTemplate.JungleGrove })
        {
            Game.DepthOverride = choice == RoomTemplate.JungleBridge ? 7 : 8;
            Game.SeedOverride = 101;
            Game.BeginExpedition();
            yield return WaitGenerated();
            Check(Game.IsPlaying, "The jungle has a playable fork");
            yield return ClearTestRoom(Game.rooms[0]);
            var fork = Game.rooms.Single(room => room.template == RoomTemplate.JungleFork);
            yield return Enter(fork.roomIndex);
            yield return ClearTestRoom(fork);
            var branch = fork.connections.Select(index => Game.rooms[index]).Single(room => room.template == choice);
            var rival = fork.connections.Select(index => Game.rooms[index]).Single(room => room != branch && room != Game.rooms[0]);
            yield return Enter(branch.roomIndex);
            yield return ClearTestRoom(branch);
            var followup = branch.connections.Select(index => Game.rooms[index]).Single(room => room.template == choice);
            yield return Enter(followup.roomIndex);
            yield return ClearTestRoom(followup);
            var shrine = Game.rooms.Single(room => room.template == RoomTemplate.JungleShrine);
            yield return Enter(shrine.roomIndex);
            Check(shrine.Started && !rival.Started && rival.Residents.Length == 0,
                $"The {choice} route reaches the shrine while the other lane remains untouched");
            yield return ClearTestRoom(shrine);
            yield return Enter(Game.rooms.Length - 2);
            Check(Game.generator.Boss.CanEnter, $"The {choice} lane leads to the boss antechamber");
            Game.ReturnToHub();
        }
    }

    IEnumerator TestAshRouteProgression()
    {
        Game.DepthOverride = 10;
        yield return PrepareBossArena(101);
        var arena = Game.generator.Boss;
        Check(arena.kind == BossKind.Tyrannosaur && arena.CanEnter &&
            Game.rooms.Where(room => room.template is RoomTemplate.AshPass or RoomTemplate.AshBastion).All(room => room.Cleared),
            "The ash passes and batteries lead to the original final boss at depth ten");
        Game.ReturnToHub();
    }

    IEnumerator TestTargetedWyvernLanding()
    {
        Game.DepthOverride = 8;
        yield return PrepareBossArena(101);
        var encounter = Game.generator.Boss;
        encounter.BeginIntro(); encounter.CompleteIntro();
        Game.player.maxHealth = Game.player.currentHealth = 1600;
        float rotation = encounter.facing.eulerAngles.y;
        Vector3 target = encounter.Local(new Vector3(3.5f, .07f, -12));
        Move(target, rotation);
        yield return WaitForRaidAction(encounter.Actor, "비룡 내려찍기 예고");
        var circle = encounter.Pool.GetComponentsInChildren<LineRenderer>()
            .First(renderer => renderer.enabled && renderer.positionCount == 64);
        Vector3 marked = (circle.GetPosition(0) + circle.GetPosition(32)) * .5f;
        Check(Vector3.ProjectOnPlane(target - marked, Vector3.up).magnitude < .35f,
            "The wyvern landing marker is centered on the sampled player position");
        Vector3 dodge = encounter.Local(new Vector3(-4.5f, .07f, -12));
        Game.player.ResetForExpedition(dodge, rotation, false);
        float health = Game.player.currentHealth;
        yield return new WaitForSeconds(1.52f);
        Check(Vector3.ProjectOnPlane(target - encounter.Actor.transform.position, Vector3.up).magnitude < .35f
            && encounter.Actor.CounterOpen && Mathf.Approximately(Game.player.currentHealth, health),
            "The wyvern hits the fixed mark, leaves the dodging player unharmed and becomes vulnerable");
        yield return WaitForRaidPattern(encounter.Actor, BossPattern.WyvernFireBreath, encounter.Pool, 1);
        Game.ReturnToHub();
    }

    IEnumerator TestFossilFireBreath()
    {
        Game.DepthOverride = 10;
        yield return PrepareBossArena(101);
        var encounter = Game.generator.Boss;
        encounter.BeginIntro(); encounter.CompleteIntro();
        Game.player.maxHealth = Game.player.currentHealth = 1600;
        Move(encounter.Local(new Vector3(0, .07f, -19)), encounter.facing.eulerAngles.y);
        yield return WaitForRaidAction(encounter.Actor, "화석 야수 화염 브레스");
        float health = Game.player.currentHealth;
        yield return new WaitForSeconds(1.42f);
        var flame = encounter.Actor.GetComponentInChildren<ParticleSystem>();
        Check(flame != null && flame.isEmitting && flame.particleCount > 10 && Game.player.currentHealth < health,
            "Fossil Beast breath emits particles from the head and damages a player within the cone");
        Vector3 flank = Game.player.transform.position + encounter.facing * Vector3.right * 8;
        Game.player.ResetForExpedition(flank, encounter.facing.eulerAngles.y, false);
        yield return new WaitForSeconds(.41f);
        Game.player.playerCamera.rotation = Quaternion.LookRotation(flame.transform.position - Game.player.playerCamera.position);
        Capture("fossil-fire-breath");
        encounter.Health.TakeDamage(encounter.Health.Maximum * .67f);
        yield return WaitForRaidAction(encounter.Actor, "화석 야수 휩쓰는 화염");
        Check(encounter.Actor.PhaseTwo && encounter.Actor.CurrentPattern == BossPattern.RexFlameBreath,
            "The second phase adds the sweeping fire breath");
        Game.ReturnToHub();
    }
}
