using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestGunfirePool()
    {
        Game.DepthOverride = 7;
        Game.SeedOverride = 101;
        Game.BeginExpedition();
        yield return WaitGenerated();
        Check(Game.IsPlaying && Game.generator.NavigationVerified, "Jungle geometry builds the same connected navigation");
        var world = Game.generator.World;
        var masonry = world.GetComponentsInChildren<MeshRenderer>();
        Check(masonry.Any(renderer => renderer.name == "Jungle Floor Chunk" && renderer.enabled)
            && masonry.Any(renderer => renderer.name == "Jungle Wall Chunk" && renderer.enabled)
            && masonry.Any(renderer => !renderer.enabled && renderer.sharedMaterial != null && renderer.sharedMaterial.name == "Jungle Masonry Atlas"),
            "Fixed jungle floor and walls render through local chunks using shared colored material");
        yield return Enter(0);
        Freeze();
        var gun = Game.weapons.GetCurrentWeapon();
        var walletBefore = Game.Progress.gold;
        var camera = Game.player.playerCamera;
        var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.name = "Gunfire test wall";
        target.transform.SetPositionAndRotation(camera.position + camera.forward * 3.5f, camera.rotation);
        target.transform.localScale = new Vector3(2.8f, 3, .45f);
        Physics.SyncTransforms();

        Check(gun.Fire(), "The pistol fires a normal hitscan round");
        var pool = GameObject.Find("Gunfire Pool");
        var tracer = pool.GetComponentsInChildren<ShotTracer>().Single();
        var spark = pool.GetComponentsInChildren<ParticleSystem>().Single(effect => effect.name == "ProceduralSpark");
        var line = tracer.GetComponent<LineRenderer>();
        Check(Vector3.Distance(line.GetPosition(1), target.transform.position) < 1,
            "The same nearest wall ends the visible shot line");
        yield return new WaitForSeconds(.62f);
        Check(!tracer.gameObject.activeInHierarchy && !spark.gameObject.activeInHierarchy && spark.particleCount == 0,
            "Expired tracers and hit particles return to the pool and clear their previous effect state");
        Check(gun.Fire()
            && pool.GetComponentsInChildren<ShotTracer>().Single() == tracer
            && pool.GetComponentsInChildren<ParticleSystem>().Single(effect => effect.name == "ProceduralSpark") == spark,
            "The second hitscan shot reuses both the line and the impact instance");
        target.SetActive(false);
        UnityEngine.Object.Destroy(target);

        var enemy = Game.rooms[0].Residents.First(resident => resident.enemyWeapon.useProjectiles);
        var cannon = enemy.enemyWeapon;
        var muzzle = cannon.muzzlePoint;
        Vector3 aim = Game.player.AimPoint;
        Vector3 origin = aim + camera.forward * 3.5f;
        Quaternion direction = Quaternion.LookRotation(aim - origin);
        cannon.damage = 7;
        cannon.spreadAngle = 0;
        Game.player.maxHealth = Game.player.currentHealth = 1000;
        muzzle.SetPositionAndRotation(origin, direction);
        Physics.SyncTransforms();
        Check(cannon.Fire(), "An ordinary enemy launches an actual projectile");
        var bullet = pool.GetComponentsInChildren<Projectile>().Single();
        yield return new WaitForSeconds(.7f);
        Check(!bullet.gameObject.activeInHierarchy && Mathf.Approximately(Game.player.currentHealth, 993),
            "One enemy projectile deals exactly one hit and is returned");

        cannon.damage = 11;
        float until = Time.time + 1.5f;
        bool fired;
        do
        {
            muzzle.SetPositionAndRotation(origin, direction);
            fired = cannon.Fire();
            if (!fired) yield return null;
        } while (!fired && Time.time < until);
        Check(fired && pool.GetComponentsInChildren<Projectile>().Single() == bullet,
            "The next enemy shot leases the same projectile again");
        yield return new WaitForSeconds(.7f);
        Check(!bullet.gameObject.activeInHierarchy && Mathf.Approximately(Game.player.currentHealth, 982),
            "Reissued projectiles reset damage and hit state before dealing the next hit");

        var distant = aim + camera.forward * 2 + Vector3.up * 2;
        muzzle.SetPositionAndRotation(distant, Quaternion.LookRotation(Vector3.up, Vector3.forward));
        until = Time.time + 1.5f;
        do
        {
            fired = cannon.Fire();
            if (!fired) yield return null;
        } while (!fired && Time.time < until);
        Check(fired && bullet.gameObject.activeInHierarchy, "A live bullet is present immediately before returning");
        Game.ReturnToHub();
        Check(!bullet.gameObject.activeInHierarchy && !tracer.gameObject.activeInHierarchy
            && !spark.gameObject.activeInHierarchy && Game.Progress.gold == walletBefore,
            "Returning to the hub immediately parks active effects and does not change the saved wallet");
    }
}
