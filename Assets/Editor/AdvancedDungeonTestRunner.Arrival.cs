using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestRampTraversalAndSigns()
    {
        foreach (var (depth, template, rampName) in new[]
        {
            (1, RoomTemplate.Gallery, "Walkable Ramp"),
            (4, RoomTemplate.DesertRidge, "Regional Walkable Ramp"),
            (7, RoomTemplate.JungleBridge, "Regional Walkable Ramp"),
            (9, RoomTemplate.AshBastion, "Regional Walkable Ramp")
        })
        {
            Game.DepthOverride = depth;
            Game.SeedOverride = 101;
            Game.BeginExpedition();
            yield return WaitGenerated();
            Check(Game.IsPlaying && Game.generator.NavigationVerified, $"Depth {depth} generates its traversable ramps");
            var room = Game.rooms.First(candidate => candidate.template == template);
            var ramps = room.transform.GetComponentsInChildren<Transform>().Where(part => part.name == rampName).ToArray();
            foreach (var ramp in ramps) yield return WalkRamp(ramp, template.ToString());
            if (depth == 4)
            {
                var signs = Game.rooms[Game.generator.RouteFork].GetComponentsInChildren<TMPro.TextMeshPro>()
                    .Where(sign => sign.name is "Resupply Route Sign" or "Treasure Route Sign").ToArray();
                Check(signs.Length == 2 && signs.All(sign => sign.fontSharedMaterial.GetFloat("_CullMode") == (float)UnityEngine.Rendering.CullMode.Back
                    && sign.transform.parent.Find("Route Sign Backplate") != null && sign.transform.localPosition.z < -.065f)
                    && signs[0].fontSharedMaterial == signs[1].fontSharedMaterial,
                    "Fork signs use a physical backplate and share a front-only text material");
                var sign = signs[0].transform;
                Vector3 front = sign.position - sign.forward * 4.1f - sign.right * .75f;
                Move(new Vector3(front.x, .06f, front.z), Quaternion.LookRotation(sign.position - front).eulerAngles.y);
                foreach (var enemy in AllEnemies) enemy.enabled = false;
                yield return new WaitForFixedUpdate();
                Capture("route-sign-front", 1215, 680);
                Vector3 back = sign.position + sign.forward * 5 - sign.right * 4.75f;
                float yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(sign.position - back, Vector3.up)).eulerAngles.y;
                Move(new Vector3(back.x, .06f, back.z), yaw);
                yield return new WaitForFixedUpdate();
                Capture("route-sign-back", 1215, 680);
            }
            Game.ReturnToHub();
        }
    }

    IEnumerator WalkRamp(Transform ramp, string roomName)
    {
        var player = Game.player;
        var body = player.GetComponent<Rigidbody>();
        var capsule = player.GetComponent<CapsuleCollider>();
        Vector3 center = ramp.position + ramp.up * (ramp.localScale.y * .5f);
        Vector3 low = center - ramp.forward * (ramp.localScale.z * .5f);
        Vector3 top = center + ramp.forward * (ramp.localScale.z * .5f);
        Vector3 direction = Vector3.ProjectOnPlane(top - low, Vector3.up).normalized;
        float run = Vector3.Dot(top - low, direction);

        foreach (bool uphill in new[] { true, false })
        {
            Vector3 from = uphill ? low - direction * .9f : top + direction * 1.05f;
            Vector3 travel = uphill ? direction : -direction;
            Move(from + Vector3.up * .06f, Quaternion.LookRotation(travel).eulerAngles.y);
            yield return new WaitForSecondsRealtime(.16f);
            foreach (var enemy in AllEnemies) enemy.enabled = false;
            Keys(Key.W, Key.LeftShift);
            float timeout = Time.time + 3;
            float greatestGap = 0, edgeRise = 0;
            float along = Vector3.Dot(body.position - low, direction);
            while (Time.time < timeout && (uphill ? along < run + .85f : along > -.75f))
            {
                yield return new WaitForFixedUpdate();
                along = Vector3.Dot(body.position - low, direction);
                float expected = Mathf.Lerp(low.y, top.y, Mathf.Clamp01(along / run));
                if (along >= 0 && along <= run + .85f)
                    greatestGap = Mathf.Max(greatestGap, capsule.bounds.min.y - expected);
                if (uphill && along > run + .25f) edgeRise = Mathf.Max(edgeRise, body.linearVelocity.y);
            }
            Keys();
            bool crossed = uphill ? along >= run + .85f : along <= -.75f;
            Check(crossed && greatestGap < .19f && edgeRise < .7f,
                $"{roomName} {(uphill ? "uphill" : "downhill")} stays attached to the ramp (gap {greatestGap:F3} m, edge rise {edgeRise:F3} m/s, travel {along:F2}/{run:F2})");
        }
    }

    IEnumerator TestExpeditionArrivalRooms()
    {
        foreach (var (depth, previousRooms) in new[] { (1, 8), (4, 6), (7, 10), (10, 8) })
        {
            Game.SeedOverride = 101;
            Game.DepthOverride = depth;
            Game.BeginExpedition();
            while (Game.Generating && Game.dungeonSpawn == null) yield return null;
            if (Game.Generating)
            {
                Game.EnterRoom(0);
                Check(!Game.CanShoot && !Game.rooms[0].Started && AllEnemies.Length == 0,
                    "While the arrival view is loading, an entry request cannot start combat");

                var camera = Game.player.playerCamera.GetComponent<Camera>();
                var previous = camera.targetTexture;
                var frame = RenderTexture.GetTemporary(320, 180, 24);
                camera.targetTexture = frame;
                camera.Render();
                camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(frame);
            }
            yield return WaitGenerated();
            yield return null;
            var arrival = CheckSafeArrival();
            Check(Game.rooms.Length == previousRooms + 1 &&
                Game.rooms.Count(room => room.template == RoomTemplate.Arrival) == 1
                && Game.rooms.Count(room => room.rewardRoom) == 1,
                $"Depth {depth} keeps its existing {previousRooms} rooms and adds one safe room");
            if (depth == 4)
            {
                var hud = GameObject.Find("Roguelite HUD");
                Check(hud.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Any(label => label.text.StartsWith("진입실")),
                    "The first visible gameplay HUD shows the start-room exit instruction");
                Capture("expedition-start-room");
            }

            float health = Game.player.currentHealth;
            yield return new WaitForSeconds(1.35f);
            Check(AllEnemies.Length == 0 && Game.player.currentHealth == health && !Game.rooms[0].Started
                && !Object.FindObjectsByType<EnemyArrivalEffect>(FindObjectsSortMode.None).Any(),
                $"Depth {depth} stays quiet even after waiting past the usual attack delay");

            var first = Game.rooms[0];
            Vector3 direction = (first.transform.position - arrival.transform.position).normalized;
            var doorway = first.entrances.Single(door => Vector3.Dot(door.forward, direction) > .9f);
            Move(doorway.position - direction * 4.55f + Vector3.up * .06f, doorway.eulerAngles.y);
            yield return new WaitForSecondsRealtime(.16f);
            Check(!first.Started && first.AliveCount == 0 && Game.ActiveRoomIndex == arrival.roomIndex,
                "Waiting just outside the first doorway leaves the encounter inactive");
            Keys(Key.W, Key.LeftShift);
            float limit = Time.realtimeSinceStartup + 3;
            while (!first.Started && Time.realtimeSinceStartup < limit) yield return null;
            Keys();
            Check(first.Started && Game.ActiveRoomIndex == first.roomIndex && first.Spawning && first.Residents.Length == 0,
                "Crossing the threshold starts the original first encounter and shows its arrival cues");
            yield return WaitForSpawns(first);
            Check(first.Residents.Length == first.tacticalSpawns.Count(marker => marker.minimumDepth <= depth)
                  && first.Residents.All(enemy => enemy.ShotsFired == 0) && Game.player.currentHealth == health,
                "The entry guards retain their original count and aiming delay");
            Game.ReturnToHub();
        }
    }

    DungeonRoom CheckSafeArrival()
    {
        var layout = Game.generator.Layout;
        var arrival = Game.rooms[layout.ArrivalIndex];
        Check(Game.IsPlaying && Game.generator.NavigationVerified && !Game.Generating && !Game.OverlayOpen &&
            Game.ActiveRoomIndex == arrival.roomIndex && arrival.Started && arrival.Cleared &&
            arrival.tacticalSpawns.Length == 0 && arrival.Residents.Length == 0 && arrival.connections.SequenceEqual(new[] { 0 }) &&
            Game.rooms[0].connections.Contains(arrival.roomIndex) &&
            arrival.DistanceFrom(Game.player.transform.position) < .01f,
            "The rendered entrance opens in a connected, non-combat arrival room");
        return arrival;
    }

    IEnumerator TestContinuedArrivalRoom()
    {
        Game.DepthOverride = 1;
        yield return PrepareBossArena(101);
        var boss = Game.generator.Boss;
        boss.BeginIntro();
        boss.CompleteIntro();
        FinishBossForValidation(boss.Health);
        float limit = Time.realtimeSinceStartup + 8;
        while (!Game.CanChooseExit && Time.realtimeSinceStartup < limit) yield return null;
        Check(Game.CanChooseExit, "Defeating the boss opens the normal next-depth portal");
        var weapon = Game.weapons.GetCurrentWeapon();
        weapon.currentClip = 3;
        weapon.currentReserve = 17;
        Game.player.currentHealth = 67;
        int carried = Game.RunGold;
        Game.ContinueExpedition();
        yield return WaitGenerated();
        CheckSafeArrival();
        Check(Game.Depth == 2 && Game.RunGold == carried && Game.player.currentHealth == 67
            && weapon.currentClip == 3 && weapon.currentReserve == 17 && !Game.rooms[0].Started && AllEnemies.Length == 0,
            "Continuing through a boss portal starts safely while retaining health, ammo and run gold");
        Game.ReturnToHub();
    }
}
