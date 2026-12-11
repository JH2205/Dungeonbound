using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class AdvancedDungeonTestRunner
{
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
                Check(hud.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Any(label => label.text.StartsWith("탐험 시작방")),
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
        boss.Health.TakeDamage(100000);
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
