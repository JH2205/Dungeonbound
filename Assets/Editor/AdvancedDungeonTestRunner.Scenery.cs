using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestSceneryRooms()
    {
        Game.ReturnToHub();
        Game.SeedOverride = 202;
        Game.BeginExpedition();
        yield return WaitGenerated();
        Check(Game.IsPlaying && Game.generator.NavigationVerified, "The two themed rooms bake with the rest of the live level");

        var assets = new[] { "CaveBoulder", "CavePlant", "CaveMushroom", "CaveShelf", "CryptUrn", "CryptUrnSquare" };
        Check(assets.All(name =>
        {
            var model = Resources.Load<GameObject>("DungeonScenery/" + name);
            return model != null && model.GetComponentsInChildren<MeshFilter>().Any(filter =>
                filter.sharedMesh != null && filter.sharedMesh.vertexCount > 3)
                && model.GetComponentsInChildren<MeshRenderer>().All(renderer => renderer.sharedMaterial != null);
        }), "Every imported scenery model has usable meshes and materials in the play scene");

        var graph = Game.generator.Layout.nodes.Select(node => node.neighbors).ToArray();
        yield return Enter(0); Freeze(); Kill();
        var rooms = Game.rooms.Where(room => room.template == RoomTemplate.FungalCave || room.template == RoomTemplate.FloodedCrypt)
            .Select(room => new { Room = room, Route = DungeonLayout.Route(graph, 0, room.roomIndex) })
            .OrderBy(entry => entry.Route.Length).ToArray();
        foreach (var entry in rooms)
        {
            var room = entry.Room;
            var type = room.template;
            foreach (int next in entry.Route.Skip(1))
            {
                yield return Enter(next);
                if (next != room.roomIndex) Kill();
            }
            Check(Game.ActiveRoomIndex == room.roomIndex && room.Residents.Length > 0,
                type + " starts a real encounter through the ordinary room entrance");
            Vector3 center = room.transform.position;
            if (type == RoomTemplate.FungalCave)
            {
                Check(room.transform.Find("CaveBoulder") != null && room.transform.Find("CaveMushroom") != null,
                    "The cave places imported solid rock cover and mushrooms");
                var east = new NavMeshPath();
                var west = new NavMeshPath();
                Check(NavMesh.CalculatePath(center + new Vector3(9, .05f, -10), center + new Vector3(9, .05f, 10), NavMesh.AllAreas, east)
                    && east.status == NavMeshPathStatus.PathComplete
                    && NavMesh.CalculatePath(center + new Vector3(-9, .05f, -10), center + new Vector3(-9, .05f, 10), NavMesh.AllAreas, west)
                    && west.status == NavMeshPathStatus.PathComplete, "Both sides of the cave provide navigable flanking routes");
                Move(center + new Vector3(0, .06f, -12));
                yield return new WaitForSecondsRealtime(.16f);
                Capture("fungal-cave");
            }
            else
            {
                var altar = room.transform.Find("Elevated Crypt Altar");
                Check(room.transform.Find("Shallow Basin") != null && room.transform.Find("CryptUrn") != null
                    && room.Residents.Any(enemy => enemy.role == EnemyRole.Sniper && enemy.transform.position.y > 1.4f),
                    "The flooded crypt has water, imported pottery and a sniper on its elevated altar");
                Move(center + new Vector3(0, .06f, -13));
                yield return new WaitForSecondsRealtime(.15f);
                Capture("flooded-crypt");
                Move(new Vector3(altar.position.x, center.y + .06f, center.z - 4.4f));
                yield return new WaitForSecondsRealtime(.15f);
                Keys(Key.W); yield return new WaitForSecondsRealtime(2.25f); Keys();
                Check(Game.player.transform.position.y > center.y + 1.4f, "The player reaches the crypt altar along the actual ramp");
                Capture("flooded-crypt-altar");
            }
            Kill(); yield return null;
            Check(room.Cleared && room.gates.All(gate => !gate.activeSelf), type + " opens ordinary exits after combat");
        }
        Game.ReturnToHub();
    }
}
