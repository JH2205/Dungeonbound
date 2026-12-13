using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestRegionalEncounters()
    {
        var cases = new[]
        {
            (2, DungeonRegion.Ruins, RoomTemplate.WideHall, "CryptUrnSquare", "Skeleton_", "Skeleton_"),
            (4, DungeonRegion.Desert, RoomTemplate.DesertBasin, "Canvas Camp Awning", "Barbarian - Desert", "Rogue_Hooded - Desert"),
            (7, DungeonRegion.Jungle, RoomTemplate.JungleBridge, "Overgrown Shrine Pillar", "Rogue_Hooded - Jungle", "Mage - Jungle"),
            (9, DungeonRegion.Ash, RoomTemplate.AshBastion, "Canyon Brazier", "Knight - Ash", "Rogue_Hooded - Ash")
        };
        foreach (var (depth, region, template, landmark, firstRig, secondRig) in cases)
        {
            Game.DepthOverride = depth;
            Game.SeedOverride = 101;
            Game.BeginExpedition();
            yield return WaitGenerated();
            Check(Game.IsPlaying && Game.generator.NavigationVerified, $"{region} generates navigable combat rooms");
            var room = Game.rooms.First(candidate => candidate.template == template);
            Check(room.GetComponentsInChildren<Transform>().Any(item => item.name == landmark),
                $"{region} has its own environmental landmark");
            Check(room.Residents.Length == 0, $"{region} waits to create enemies until the player enters");
            var graph = Game.generator.Layout.nodes.Select(node => node.neighbors).ToArray();
            foreach (int step in DungeonLayout.Route(graph, 0, room.roomIndex))
            {
                yield return Enter(step);
                if (step != room.roomIndex) yield return ClearTestRoom(Game.rooms[step]);
            }

            bool HasRig(EnemyAI enemy, string prefix) => enemy.GetComponentsInChildren<Transform>()
                .Any(part => part.name.StartsWith(prefix, System.StringComparison.Ordinal));
            var first = room.Residents.FirstOrDefault(enemy => HasRig(enemy, firstRig));
            Check(first != null && room.Residents.Any(enemy => HasRig(enemy, secondRig))
                && room.Residents.All(enemy => enemy.Region == region),
                $"{region} instantiates the expected enemy rigs and combat profile");
            if (region != DungeonRegion.Ruins)
            {
                Check(first.GetComponentInChildren<Animation>()?.isPlaying == true,
                    $"{region} plays the imported aiming and movement rig");
                var mesh = new Mesh();
                float foot = float.PositiveInfinity;
                foreach (var skin in first.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(mesh);
                    foreach (var vertex in mesh.vertices)
                        foot = Mathf.Min(foot, skin.transform.TransformPoint(vertex).y);
                }
                Object.Destroy(mesh);
                Check(Physics.Raycast(first.Anchor + Vector3.up * .45f, Vector3.down, out var ground, .95f, 1, QueryTriggerInteraction.Ignore)
                    && Mathf.Abs(foot - ground.point.y) < .14f,
                    $"{region} places the imported rig's feet on the ground");
            }
            if (region == DungeonRegion.Desert)
                Check(room.Residents.Where(enemy => enemy.role == EnemyRole.Skirmisher).All(enemy => enemy.sightRange == 42),
                    "Desert skirmishers see across the wider basin");
            if (region == DungeonRegion.Jungle)
                Check(room.Residents.Any(enemy => enemy.role == EnemyRole.Sniper && enemy.Anchor.y > 3)
                    && room.Residents.Any(enemy => enemy.role == EnemyRole.Flanker && enemy.Anchor.y < 1),
                    "The canopy combines an elevated lookout and a ground ambush");
            if (region == DungeonRegion.Ash)
                Check(room.Residents.Any(enemy => enemy.AttackStyle == EnemyAttackStyle.Gunner && enemy.BurstSize == 5)
                    && room.Residents.Any(enemy => enemy.role == EnemyRole.Shield && enemy.transform.Find("Iron Shield") != null),
                    "The ash battery pairs a five-shot gunner with a shield guard");

            Vector3 inward = Vector3.ProjectOnPlane(room.transform.position - first.transform.position, Vector3.up).normalized;
            Vector3 cameraPoint = first.transform.position + inward * 4.5f + Vector3.Cross(Vector3.up, inward) * 1.5f;
            if (NavMesh.SamplePosition(cameraPoint, out var floor, 2, NavMesh.AllAreas))
            {
                var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(first.transform.position - floor.position, Vector3.up));
                Move(floor.position + Vector3.up * .06f, facing.eulerAngles.y);
                yield return new WaitForSeconds(.55f);
                yield return null;
                var camera = Game.player.playerCamera;
                camera.rotation = Quaternion.LookRotation(first.transform.position + Vector3.up * 1.1f - camera.position);
                Capture("roster-" + region.ToString().ToLowerInvariant(), 1280, 720);
            }
            Game.ReturnToHub();
        }
    }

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
                    Check(objects.Count(item => item.name == "Canopy Bypass Cover") == 2,
                        "The canopy has staggered cover on its separate ground approach");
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
                    Check(objects.Count(item => item.name == "Basin Relay Cover") == 2 && hall.WaveHints?.Length == 3,
                        "The desert basin has separate cover and cues for all three waves");
                    Check(hall.roomSize.x * hall.roomSize.y > 5000 && hall.WaveCount == 3
                        && Game.rooms.Count(room => room.WaveCount > 1) == 1
                        && Game.rooms.Single(room => room.template == RoomTemplate.DesertRidge).WaveCount == 1,
                        "The desert reserves its wave encounter for the open basin");
                }
                if (region == DungeonRegion.Desert)
                    Check(renderers.Any(renderer => renderer.enabled && renderer.name == "Desert Rock Chunk"),
                        "The desert combines repeated sandstone meshes");
                if (region == DungeonRegion.Ash)
                {
                    var bastions = Game.rooms.Where(room => room.template == RoomTemplate.AshBastion);
                    Check(bastions.All(room => room.GetComponentsInChildren<Transform>().Count(part => part.name == "Regional Walkable Ramp") == 2
                        && room.GetComponentsInChildren<Transform>().Any(part => part.name == "Battery Side Cover")),
                        "Each battery has a sheltered second ramp to its firing platform");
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

    IEnumerator TestQuarryRockCollisions()
    {
        var rockMesh = Resources.Load<GameObject>("DungeonScenery/RegionSandstone").GetComponentInChildren<MeshFilter>().sharedMesh;
        foreach (var (depth, seed) in new[] { (9, 101), (9, 8), (10, 150), (10, 6) })
        {
            Game.DepthOverride = depth;
            Game.SeedOverride = seed;
            Game.BeginExpedition();
            yield return WaitGenerated();
            Check(Game.IsPlaying && Game.generator.NavigationVerified, $"Quarry depth {depth}, seed {seed} retains its doorways and NavMesh");
            var rocks = Game.generator.World.GetComponentsInChildren<Transform>().Where(t => t.name == "RegionSandstone").ToArray();
            Check(rocks.Length > 24 && rocks.All(rock => rock.GetComponentsInChildren<MeshCollider>().Any(c => c.enabled && c.sharedMesh == rockMesh))
                && rocks.Any(rock => rock.GetComponentsInChildren<MeshRenderer>().Any(r => r.isPartOfStaticBatch)),
                "Interior rocks, corner rocks and boundary rock segments have the original collision mesh and retain rendering batches");
            var smallRocks = Game.generator.World.GetComponentsInChildren<Transform>().Where(t => t.name == "CaveBoulder").ToArray();
            Check(smallRocks.Length > 0 && smallRocks.All(rock => rock.GetComponentInChildren<MeshCollider>() != null),
                "The quarry's small brazier-side rocks have collision as well");
            if (depth == 9 && seed == 101)
            {
                var pass = Game.rooms.First(room => room.template == RoomTemplate.AshPass);
                var stone = rocks.Where(rock => rock.parent == pass.transform).OrderBy(rock => (rock.position - pass.transform.position).sqrMagnitude).First();
                var collider = stone.GetComponentInChildren<MeshCollider>();
                Vector3 direction = Vector3.ProjectOnPlane(stone.position - pass.transform.position, Vector3.up).normalized;
                var ray = new Ray(pass.transform.position + Vector3.up * .72f, direction);
                Check(collider.Raycast(ray, out var face, 14), "The playable quarry passage has a collidable rock face at player height");
                Vector3 start = face.point - direction * 2.6f;
                start.y = pass.transform.position.y + .06f;
                foreach (var movement in new[] { Key.LeftShift, Key.C })
                {
                    Move(start, Quaternion.LookRotation(direction).eulerAngles.y);
                    yield return new WaitForSeconds(.12f);
                    Keys(Key.W, movement);
                    var player = Game.player;
                    var body = player.GetComponent<Rigidbody>();
                    float furthest = 0;
                    bool crossedRockFace = false, movementStarted = false;
                    float limit = Time.time + .68f;
                    while (Time.time < limit)
                    {
                        furthest = Mathf.Max(furthest, Vector3.Dot(body.position - start, direction));
                        movementStarted |= movement == Key.C ? player.IsDodging : player.IsSprinting;
                        Vector3 view = player.playerCamera.position;
                        float viewTravel = Vector3.Dot(view - start, direction) + 1;
                        crossedRockFace |= collider.Raycast(new Ray(view - direction * viewTravel, direction), out _, viewTravel - .025f);
                        yield return null;
                    }
                    Keys();
                    Check(movementStarted && furthest > .8f && furthest < 2.6f && !crossedRockFace,
                        $"{movement} reaches the quarry rock without the player or camera crossing its visible surface ({furthest:F2} m)");
                }
            }
            Game.ReturnToHub();
            yield return null;
        }
    }

    IEnumerator TestDesertLayout()
    {
        var rosters = new[]
        {
            (4, new[] { 6, 7, 7 }, 6),
            (5, new[] { 7, 7, 8 }, 6),
            (6, new[] { 7, 8, 9 }, 7)
        };
        bool branchBeforeRaid = false, branchAfterRaid = false;
        foreach (var (depth, waves, ridgeCount) in rosters)
        {
            foreach (int seed in new[] { 6, 8, 101, 150 })
            {
                Game.DepthOverride = depth;
                Game.SeedOverride = seed;
                Game.BeginExpedition();
                yield return WaitGenerated();
                Check(Game.IsPlaying && Game.generator.NavigationVerified, $"Desert depth {depth}, seed {seed} has reachable entrances and spawns");
                var basin = Game.rooms.Single(room => room.template == RoomTemplate.DesertBasin);
                var ridge = Game.rooms.Single(room => room.template == RoomTemplate.DesertRidge);
                var reward = Game.rooms.Single(room => room.rewardRoom);
                var layout = Game.generator.Layout;
                var links = layout.nodes.Select(node => node.neighbors).ToArray();
                var mainRoute = DungeonLayout.Route(links, 0, layout.ExitIndex);
                var detour = DungeonLayout.Route(links, 0, reward.roomIndex);
                var directions = mainRoute.Zip(mainRoute.Skip(1), (from, to) => layout.nodes[to].cell - layout.nodes[from].cell);
                var regular = Game.rooms.Where(room => room != basin && !room.rewardRoom && room.tacticalSpawns.Length > 0).ToArray();
                var basinCounts = basin.tacticalSpawns.GroupBy(spawn => spawn.wave).OrderBy(group => group.Key).Select(group => group.Count());
                Check(basin.WaveCount == 3 && Game.rooms.Count(room => room.WaveCount > 1) == 1 && basinCounts.SequenceEqual(waves)
                    && ridge.WaveCount == 1 && ridge.tacticalSpawns.Length == ridgeCount && ridge.tacticalSpawns.All(spawn => spawn.wave == 0),
                    $"Desert depth {depth}, seed {seed} reserves the only wave encounter for the basin");
                Check(basin.roomSize.x * basin.roomSize.y > 5000 && regular.Length == 5 && regular.All(room =>
                        Mathf.Max(room.roomSize.x, room.roomSize.y) <= 44 && room.WaveCount == 1)
                    && mainRoute.Contains(basin.roomIndex) && mainRoute.Contains(Game.rooms.Single(room => room.template == RoomTemplate.WideHall).roomIndex),
                    "Regular-sized combat rooms make up the route around the single large raid room");
                Check(!mainRoute.Contains(ridge.roomIndex) && !mainRoute.Contains(reward.roomIndex) && detour.Contains(ridge.roomIndex)
                    && layout.CellSpacing == DungeonLayout.CellSize && directions.Distinct().Count() > 1,
                    "The main route turns through regular corridors and the lookout and oasis form an optional branch");
                branchBeforeRaid |= !detour.Contains(basin.roomIndex);
                branchAfterRaid |= detour.Contains(basin.roomIndex);
                Check(!basin.Started && !ridge.Started && basin.Residents.Length == 0 && ridge.Residents.Length == 0,
                    "The denser encounters leave unvisited desert rooms without live enemies");
                Game.ReturnToHub();
                yield return null;
            }
        }
        Check(branchBeforeRaid && branchAfterRaid, "Different seeds attach the optional oasis branch before or after the basin");
    }

    IEnumerator TestDesertWaveProgression()
    {
        Game.DepthOverride = 6;
        Game.SeedOverride = 101;
        Game.BeginExpedition();
        yield return WaitGenerated();
        Check(Game.IsPlaying, "The live depth-six desert generates");
        var basin = Game.rooms.Single(room => room.template == RoomTemplate.DesertBasin);
        var ridge = Game.rooms.Single(room => room.template == RoomTemplate.DesertRidge);
        var treasury = Game.rooms.Single(room => room.rewardRoom);
        var graph = Game.generator.Layout.nodes.Select(node => node.neighbors).ToArray();
        foreach (int step in DungeonLayout.Route(graph, 0, basin.roomIndex).SkipLast(1))
        {
            var room = Game.rooms[step];
            yield return ClearTestRoom(room);
            Check(room.WaveCount == 1 && room.WaveNumber == 1 && room.Cleared, "A regular approach room clears after one fight");
        }
        yield return Enter(basin.roomIndex);
        Check(basin.WaveCount == 3 && basin.WaveNumber == 1 && basin.Residents.Length == 7 && ridge.Residents.Length == 0,
            "The seven opening guards are live and later waves and the ridge are still unspawned");
        var terrain = Game.generator.Layout.nodes[basin.roomIndex].terrainForward;
        var view = Quaternion.LookRotation(new Vector3(terrain.x, 0, terrain.y));
        Check(BothFlanksOccupied(basin, view) && basin.FirstAttackAllowedAt > Time.time,
            "The opening guards cover both sides of the basin and respect the entry grace period");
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
        Check(basin.Residents.Length == 8 && basin.Residents.All(enemy =>
            Vector3.ProjectOnPlane(enemy.transform.position - occupied, Vector3.up).magnitude > 8),
            "The second group uses safe spawn positions even when the player stands at a planned arrival");
        Check(Game.RunGold - gold == 7 * ExpeditionBalance.KillGold(Game.Depth, false),
            "The room completion reward has not been paid during the waves");
        foreach (var enemy in basin.Residents) enemy.TakeDamage(10000);
        yield return WaitForSpawns(basin);
        Freeze();
        Check(basin.WaveNumber == 3 && basin.Residents.Length == 9 && BothFlanksOccupied(basin, view),
            "Nine final-wave enemies occupy both flanks before the basin opens");
        yield return ClearTestRoom(basin);
        Check(basin.Cleared && basin.WaveNumber == 3 && basin.gates.All(gate => !gate.activeSelf),
            "The final wave opens the exits without a button");
        int antechamber = Game.rooms.Length - 2;
        foreach (int step in DungeonLayout.Route(graph, basin.roomIndex, antechamber).Skip(1))
        {
            yield return Enter(step);
            yield return ClearTestRoom(Game.rooms[step]);
        }
        Check(Game.generator.Boss.CanEnter && !ridge.Started && !treasury.Started,
            "The main route opens the boss entrance without visiting the optional lookout or oasis");
        yield return Enter(ridge.roomIndex);
        Check(ridge.WaveNumber == 1 && ridge.Residents.Length == 7 && BothFlanksOccupied(ridge, view)
            && ridge.Residents.Any(enemy => enemy.role == EnemyRole.Sniper && enemy.transform.position.y > 2),
            "The compact lookout has seven guards across both flanks and the higher platform in one encounter");
        yield return ClearTestRoom(ridge);
        Check(ridge.Cleared && !ridge.Spawning && ridge.WaveNumber == 1, "Clearing the ridge finishes the encounter without reinforcements");
        yield return Enter(treasury.roomIndex);
        Check(treasury.Started && treasury.Cleared && RogueInteractable.All.Single(item => item.kind == InteractionKind.Treasure).CanUse,
            "The oasis chest is available on the lookout branch");
        Game.ReturnToHub();
    }

    static bool BothFlanksOccupied(DungeonRoom room, Quaternion facing)
    {
        Vector3 right = facing * Vector3.right;
        float distance = (Mathf.Abs(right.x) > .5f ? room.roomSize.x : room.roomSize.y) * .2f;
        return room.Residents.Any(enemy => Vector3.Dot(enemy.Anchor - room.transform.position, right) < -distance)
            && room.Residents.Any(enemy => Vector3.Dot(enemy.Anchor - room.transform.position, right) > distance);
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
        yield return WaitForRaidAction(encounter.Actor, "화염 분사");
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
        yield return WaitForRaidAction(encounter.Actor, "휩쓰는 화염");
        Check(encounter.Actor.PhaseTwo && encounter.Actor.CurrentPattern == BossPattern.RexFlameBreath,
            "The second phase adds the sweeping fire breath");
        Game.ReturnToHub();
    }
}
