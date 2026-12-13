using System.Collections;
using System.Linq;
using System.Reflection;
using FPSGame;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.AI;
using UnityEngine.UI;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestEnemyAttackCadence()
    {
        Game.DepthOverride = 4;
        Game.SeedOverride = 101;
        Game.BeginExpedition();
        yield return WaitGenerated();
        var arena = Game.rooms.First(candidate => candidate.template == RoomTemplate.DesertBasin);
        var links = Game.generator.Layout.nodes.Select(node => node.neighbors).ToArray();
        foreach (int step in DungeonLayout.Route(links, 0, arena.roomIndex))
        {
            yield return Enter(step);
            if (step != arena.roomIndex) yield return ClearTestRoom(Game.rooms[step]);
        }

        var gunner = arena.Residents.Single(enemy => enemy.AttackStyle == EnemyAttackStyle.Gunner);
        var grenadier = arena.Residents.Single(enemy => enemy.AttackStyle == EnemyAttackStyle.Grenadier);
        var regular = arena.Residents.First(enemy => enemy.AttackStyle == EnemyAttackStyle.Standard && enemy.role == EnemyRole.Rifleman);
        Vector3 center = arena.transform.position + Vector3.up * .06f;
        Game.player.maxHealth = 350;
        Move(center);
        StageEnemy(gunner, center + new Vector3(0, 0, -10), center);
        StageEnemy(grenadier, center + new Vector3(9, 0, 0), center);
        StageEnemy(regular, center + new Vector3(-9, 0, 0), center);

        int rounds = gunner.ShotsFired;
        float firstShot = -1, fifthShot = -1, lastShot = -1;
        bool signalled = false, resolved = false, sharedSpecial = false;
        float deadline = Time.time + 14;
        while (Time.time < deadline && (!resolved || fifthShot < 0 || Time.time < fifthShot + 1))
        {
            if (gunner.ShotsFired > rounds)
            {
                if (firstShot < 0) firstShot = Time.time;
                lastShot = Time.time;
                rounds = gunner.ShotsFired;
                if (rounds == 5) fifthShot = Time.time;
                sharedSpecial |= grenadier.IsTelegraphing;
            }
            if (grenadier.IsTelegraphing)
            {
                sharedSpecial |= arena.ActiveAttackCount != 1;
                if (!signalled)
                {
                    var marker = grenadier.transform.Find("Grenadier Blast Warning")?.GetComponent<LineRenderer>();
                    Check(marker != null && marker.enabled && marker.loop, "The grenadier draws a ground warning before damage");
                    signalled = true;
                }
            }
            else if (signalled) resolved = true;
            yield return null;
        }
        Check(resolved && Game.player.currentHealth < Game.player.maxHealth, "A live grenadier warns and resolves its blast while the other soldiers fight");
        Check(!sharedSpecial, "The grenadier's warning and blast never overlap another attack in the same room");
        Check(firstShot >= 0 && fifthShot > firstShot && fifthShot - firstShot is >= .55f and < 1.3f && lastShot <= fifthShot,
            "A real machine gun burst fires five quick rounds and then pauses");
        Game.ReturnToHub();
    }

    void StageEnemy(EnemyAI enemy, Vector3 position, Vector3 target)
    {
        Check(NavMesh.SamplePosition(position, out var ground, 2, NavMesh.AllAreas), "The enemy attack probe has a clear NavMesh position");
        var agent = enemy.GetComponent<NavMeshAgent>();
        agent.Warp(ground.position);
        enemy.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(target - ground.position, Vector3.up));
        enemy.enabled = true;
        Physics.SyncTransforms();
        enemy.ReceiveAlert(target);
    }

    IEnumerator TestShieldEncounter()
    {
        Game.DepthOverride = 3;
        Game.SeedOverride = 101;
        Game.BeginExpedition();
        yield return WaitGenerated();
        var room = Game.rooms.First(candidate => candidate.template == RoomTemplate.WideHall);
        var links = Game.generator.Layout.nodes.Select(node => node.neighbors).ToArray();
        yield return ClearTestRoom(Game.rooms[0]);
        foreach (int next in DungeonLayout.Route(links, 0, room.roomIndex).Skip(1))
        {
            yield return Enter(next);
            if (next != room.roomIndex) yield return ClearTestRoom(Game.rooms[next]);
        }
        var guard = room.Residents.Single(enemy => enemy.role == EnemyRole.Shield);
        var plate = guard.transform.Find("Iron Shield").GetComponent<Collider>();
        yield return CheckShieldMovement(room, guard, plate);
        Check(guard.BlocksShot(plate, guard.transform.position + guard.transform.forward * 7)
            && !guard.BlocksShot(plate, guard.transform.position + guard.transform.right * 7)
            && !guard.BlocksShot(plate, guard.transform.position - guard.transform.forward * 7),
            "The shield blocks the front and leaves the flank and rear exposed");
        Game.ReturnToHub();
    }

    IEnumerator CheckShieldMovement(DungeonRoom room, EnemyAI guard, Collider plate)
    {
        var agent = guard.GetComponent<NavMeshAgent>();
        Vector3 center = room.transform.position;
        Check(agent.Warp(center + new Vector3(0, .03f, -7)), "The live shield guard can advance along the wide room's open floor");
        guard.transform.rotation = Quaternion.identity;
        Move(center + new Vector3(0, .06f, 10));
        guard.enabled = true;
        guard.ReceiveAlert(Game.player.transform.position);
        yield return new WaitForSecondsRealtime(.38f);

        var headMeshes = guard.GetComponentsInChildren<SkinnedMeshRenderer>()
            .Where(mesh => mesh.name.EndsWith("_Head") || mesh.name.EndsWith("_Jaw") || mesh.name.EndsWith("_Helmet")).ToArray();
        Check(headMeshes.Any(mesh => mesh.name.EndsWith("_Head")), "The guard has its animated head mesh");
        var viewport = Game.player.playerCamera;
        var shield = (BoxCollider)plate;
        Vector3 shieldHalf = Vector3.Scale(shield.size * .5f, plate.transform.localScale);
        float shieldTop = plate.transform.localPosition.y + shieldHalf.y;
        float shieldBack = plate.transform.localPosition.z - shieldHalf.z;
        var pose = new Mesh();
        var vertices = new System.Collections.Generic.List<Vector3>();
        float clearance = float.PositiveInfinity;
        bool walked = false;
        for (float end = Time.realtimeSinceStartup + .65f; Time.realtimeSinceStartup < end; )
        {
            foreach (var head in headMeshes)
            {
                head.BakeMesh(pose);
                pose.GetVertices(vertices);
                Vector3 first = guard.transform.InverseTransformPoint(head.transform.TransformPoint(vertices[0]));
                var headBounds = new Bounds(first, Vector3.zero);
                foreach (var vertex in vertices)
                    headBounds.Encapsulate(guard.transform.InverseTransformPoint(head.transform.TransformPoint(vertex)));
                float gap = Mathf.Max(headBounds.min.y - shieldTop, shieldBack - headBounds.max.z);
                clearance = Mathf.Min(clearance, gap);
            }
            walked |= agent.velocity.sqrMagnitude > 1;
            yield return null;
        }
        UnityEngine.Object.Destroy(pose);
        var viewPosition = viewport.position;
        var viewRotation = viewport.rotation;
        viewport.position = guard.transform.position + new Vector3(2.7f, 1.46f, 3.8f);
        viewport.rotation = Quaternion.LookRotation(guard.transform.position + Vector3.up * 1.06f - viewport.position);
        Capture("shield-guard-walk");
        viewport.SetPositionAndRotation(viewPosition, viewRotation);
        Check(walked && clearance > .015f, "The animated skull does not intersect the shield while walking (minimum clearance " + clearance + ")");

        Vector3 facing = guard.transform.forward;
        Move(guard.transform.position + Vector3.right * 6.5f + Vector3.up * .06f);
        yield return new WaitForSecondsRealtime(.34f);
        Check(Vector3.Angle(facing, guard.transform.forward) < 22
            && !guard.BlocksShot(plate, Game.player.transform.position), "A quick sidestep gets around the shield before the guard can turn");
        yield return new WaitForSecondsRealtime(2.85f);
        Vector3 toPlayer = Vector3.ProjectOnPlane(Game.player.transform.position - guard.transform.position, Vector3.up);
        Check(Vector3.Angle(guard.transform.forward, toPlayer) < 31, "The guard eventually turns toward the flanking player");
        guard.enabled = false;
        if (agent.isOnNavMesh) agent.isStopped = true;
    }

    IEnumerator TestAmmoAndStartingPistol()
    {
        var manager = Game.weapons;
        var pistol = manager.weapons[0];
        Check(manager.GetCurrentWeapon() == pistol && pistol.gameObject.activeInHierarchy
            && manager.weapons.Skip(1).All(weapon => !weapon.gameObject.activeInHierarchy)
            && manager.weaponNameText.text == "권총",
            "The hub opens with only the pistol equipped and identified on the HUD");
        var pistolModel = pistol.transform.Find("AssetGun");
        Vector3 axis = pistol.transform.InverseTransformDirection(pistol.muzzlePoint.forward);
        Vector3 barrelTip = RogueWeaponAssets.TipAlong(pistolModel.gameObject, pistol.transform, axis);
        Check(Vector3.Distance(pistol.transform.TransformPoint(barrelTip), pistol.muzzlePoint.position) < .005f,
            "The pistol muzzle stays at the end of the visible barrel");
        Check(Vector3.Angle(manager.playerCamera.transform.forward, pistol.muzzlePoint.forward) < 2,
            "The held pistol aims along the camera instead of turning to the side");
        Capture("weapon-start-pistol");

        int[] spareMagazines = { 4, 5, 3, 3 };
        Check(manager.weapons.Select(weapon => weapon.maxReserveAmmo)
            .SequenceEqual(manager.weapons.Select((weapon, index) => weapon.magazineSize * spareMagazines[index])),
            "Each weapon starts with its expected number of full spare magazines");
        Game.AddGold(3000);
        Game.ui.ShowUpgrades();
        Game.ui.ActionButtons[2].onClick.Invoke();
        Game.CloseOverlay();
        Check(ProgressionSave.Load().ammoLevel == 1, "The ammo upgrade purchased through the shop persists");
        Check(pistol.magazineSize == 32 && pistol.maxReserveAmmo == 128
            && pistol.currentClip == 32 && pistol.currentReserve == 128
            && manager.ammoText.text == "32 / 128",
            "The shop upgrade immediately loads a 32-round magazine and four full spare magazines");
        Capture("weapon-upgraded-pistol");

        pistol.currentClip -= 2;
        manager.ReloadActiveWeapon();
        Check(pistol.IsReloading(), "The upgraded pistol reloads");
        float deadline = Time.realtimeSinceStartup + 4;
        while (pistol.IsReloading() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(pistol.currentClip == 32 && pistol.currentReserve == 126 && manager.ammoText.text == "32 / 126",
            "Reloading the upgraded pistol transfers only the rounds needed from the reserve");

        Check(Game.BuyWeapon(2), "The machine gun can be equipped after the upgrade");
        var automatic = manager.weapons[2];
        int standardMagazine = automatic.magazineSize, standardReserve = automatic.maxReserveAmmo;
        int extendedMagazine = Mathf.RoundToInt(standardMagazine * 1.30f);
        Check(Game.EquipModification(2, WeaponModification.LargeMagazine)
            && automatic.currentClip == extendedMagazine
            && automatic.currentReserve == extendedMagazine * 3,
            "The expanded magazine keeps three full spare magazines");
        Check(Game.EquipModification(2, WeaponModification.Standard)
            && automatic.currentClip == standardMagazine && automatic.currentReserve == standardReserve,
            "Removing the expanded magazine restores both capacities");
        manager.EquipImmediately(0);
        Game.ReturnToHub();
        Check(pistol.currentClip == 32 && pistol.currentReserve == 128,
            "Returning to the hub refills both upgraded pistol capacities");
    }

    IEnumerator TestCombatProgression()
    {
        Game.ReturnToHub();
        Game.AddGold(2200);
        Game.BuyWeapon(1); Game.BuyWeapon(2); Game.BuyWeapon(3);
        Game.weapons.EquipImmediately(0);
        var localAudio = Game.Sound.transform.Find("Player and menu audio").GetComponent<AudioSource>();
        localAudio.Stop();
        bool switchSound = false;
        Keys(Key.Digit2); yield return null; Keys();
        for (float end = Time.realtimeSinceStartup + .45f; Time.realtimeSinceStartup < end; )
        {
            switchSound |= localAudio.isPlaying;
            yield return null;
        }
        Check(Game.weapons.GetCurrentWeapon() == Game.weapons.weapons[1] && !switchSound,
            "The number key switches the weapon without playing a local equip sound");
        Game.BuyWeapon(2);
        Check(!localAudio.isPlaying, "Equipping an already owned weapon from the shop is also silent");
        Game.ui.ShowShop();
        var tab = Resources.FindObjectsOfTypeAll<Button>().Single(button => button.gameObject.name == "Weapon Modification Tab"
            && button.gameObject.activeInHierarchy);
        tab.onClick.Invoke();
        Check(Game.ui.OpenPanel == "modWeapon", "The weapon shop opens the unified workbench");
        GameObject.Find("Workbench Weapon 2").GetComponent<Button>().onClick.Invoke();
        int capacity = Game.weapons.weapons[2].magazineSize;
        int gold = Game.Progress.gold;
        Game.ui.ActionButtons[0].onClick.Invoke();
        Check(Game.Progress.gold == gold - WeaponModifications.Price(WeaponModification.LargeMagazine)
            && Game.weapons.weapons[2].magazineSize == Mathf.RoundToInt(capacity * 1.30f),
            "Buying the large magazine through the shop changes actual capacity and charges the listed price");
        Game.ui.ActionButtons[1].onClick.Invoke();
        int after = Game.Progress.gold;
        Game.ui.ActionButtons[0].onClick.Invoke();
        Check(Game.Progress.gold == after && ProgressionSave.Load().equippedModifications[2] == (int)WeaponModification.LargeMagazine
            && Game.OwnsModification(2, WeaponModification.QuickMagazine),
            "Purchased modifications can be swapped freely and the selected slot persists");
        Capture("weapon-modification-shop");
        Game.ui.ActionButtons[2].onClick.Invoke();
        Check(Game.weapons.weapons[2].magazineSize == capacity && Game.Progress.gold == after,
            "Standard equipment restores the original magazine at no cost");
        Game.CloseOverlay();

        Game.DepthOverride = 6; Game.SeedOverride = 202;
        Game.BeginExpedition(); yield return WaitGenerated();
        Check(Game.IsPlaying && Game.generator.NavigationVerified, "The depth-six stage bakes and validates its routes");
        var elite = Game.rooms.Single(room => room.EliteReward);
        var graph = Game.generator.Layout.nodes.Select(node => node.neighbors).ToArray();
        yield return Enter(0); Freeze(); Kill();
        foreach (int next in DungeonLayout.Route(graph, 0, elite.roomIndex).Skip(1))
        {
            yield return Enter(next);
            var room = Game.rooms[next];
            if (room == elite) break;
            yield return ClearTestRoom(room);
        }
        var chest = elite.GetComponentInChildren<RogueInteractable>();
        Check(!chest.CanUse && elite.Residents.Any(enemy => enemy.role == EnemyRole.Shield),
            "The optional elite branch keeps its chest locked until the guard encounter is cleared");
        Kill(); yield return null;
        Check(elite.Cleared && chest.CanUse, "Clearing the elite branch unlocks its chest");

        foreach (var kind in new[] { BossKind.Enforcer, BossKind.Marksman, BossKind.Bombardier })
        {
            yield return PrepareBoss(kind, 773);
            var arena = Game.generator.Boss;
            arena.BeginIntro(); arena.CompleteIntro();
            var actor = arena.Actor;
            actor.StopFight();
            bool artillery = kind == BossKind.Bombardier;
            if (!artillery)
            {
                actor.agent.Warp(arena.Local(new Vector3(18, .03f, 18)));
                Move(arena.Local(new Vector3(31, .07f, 18)));
                actor.transform.rotation = Quaternion.LookRotation(arena.facing * Vector3.right);
            }
            else
            {
                Move(arena.Local(new Vector3(0, .06f, -14)));
                StartCoroutine(EvadeMortars(arena));
            }
            yield return null;
            var pattern = kind == BossKind.Enforcer ? BossPattern.Charge : kind == BossKind.Marksman ? BossPattern.Snipe : BossPattern.Mortars;
            yield return BossRoutine(actor, "Attack", pattern);
            var recovery = BossRoutine(actor, "Recover");
            Check(recovery.MoveNext() && actor.CounterOpen, kind + " opens its counter window after the player responds to the attack");
            float before = arena.Health.Current;
            arena.Health.TakeDamage(20);
            Check(Mathf.Abs(before - arena.Health.Current - 27) < .02f, kind + " takes 35 percent extra damage during the counter window");
            yield return null;
            Capture("counter-" + kind.ToString().ToLowerInvariant());
            yield return recovery.Current;
            Check(!recovery.MoveNext() && !actor.CounterOpen, kind + " closes the counter window automatically");
            Game.ReturnToHub();
        }
    }

    IEnumerator EvadeMortars(BossEncounter arena)
    {
        yield return new WaitForSeconds(.82f);
        Move(arena.Local(new Vector3(10, .06f, -14)));
    }

    static IEnumerator BossRoutine(BossBrain actor, string name, params object[] arguments) =>
        (IEnumerator)typeof(BossBrain).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(actor, arguments);
}
