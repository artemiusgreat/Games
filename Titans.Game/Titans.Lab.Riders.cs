using Godot;
using System;
using System.Collections.Generic;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// Titans module: RiderLab glue: construction from specs, selection, loadout application.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void ShowWorld()
  {
    foreach (var n in this.LabHidden)
    {
      if (IsInstanceValid(n))
      {
        n.Visible = true;
      }
    }

    this.LabHidden.Clear();
    // Every stand comes down, not just the tracked one:
    // the lab's view and the game world stay separated
    // (owner, 2026-11-15) even if a rebuild ever stacks
    // a second stand again.
    foreach (var child in this.GetChildren())
    {
      if (child is Node3D sn && sn.Name == "LabStand")
      {
        sn.QueueFree();
      }
    }

    this.LabStand = null;
  }

  // ---- rider construction from specs (round 22) ----
  // Everything model-bound comes from the RiderSpec, so the lab
  // can field either chassis on either side.
  private RiderWalker BuildRider(RiderSpec spec, string nodeName, Vector3 pos, float yaw)
  {
    // Step 3 (phase 2a): every rider is built under its
    // RiderNode shell (the owner's tree: Rider root, Model
    // child). The shell sits at identity, so every global
    // transform the game reads from the walker is unchanged.
    var host = new RiderNode { Name = nodeName };
    this.AddChild(host);
    var w = new RiderWalker { Name = "Model" };
    host.AddChild(w);
    w.Host = host;
    w.Init(new RiderWalker.Config
    {
      Label = nodeName.ToUpperInvariant(),
      ModelPath = spec.ModelPath,
      TargetHeight = spec.Height,
      StepTime = spec.StepTime,
      StepThreshold = spec.StepThreshold,
      StepLift = spec.StepLift,
      Accel = spec.Accel,
      CollisionRadius = spec.Radius,
      FlipKneePole = spec.FlipKneePole,
      SagittalKneePole = spec.SagittalKneePole
    }, pos, yaw);
    w.FootClamp = ClampFootTarget;
    host.InitShell(w);
    return w;
  }

  private void RefreshHitCaps()
  {
    this.Hit.Riders.RemoveAll(m => m.Id == Roles.Player || m.Id == Roles.Enemy || m.Id == Roles.Foe
            || (m.Id != null && m.Id.StartsWith(Roles.AllyPrefix, StringComparison.Ordinal)));
    this.Hit.Riders.Add(new HitModel.RiderCap
    {
      Id = Roles.Player,
      Root = () => this.Player.RootPos,
      Radius = this.PlayerSpec.Radius,
      Height = this.PlayerSpec.Height,
      Alive = () => !this.PlayerDead
    });
    this.Hit.Riders.Add(new HitModel.RiderCap
    {
      Id = Roles.Enemy,
      Root = () => this.Enemy.RootPos,
      Radius = this.EnemySpec.Radius,
      Height = this.EnemySpec.Height,
      Alive = () => !this.EnemyDead
    });
    if (this.Foe0?.Walker != null)
    {
      this.Hit.Riders.Add(new HitModel.RiderCap
      {
        Id = Roles.Foe,
        Root = () => this.Foe0.Walker.RootPos,
        Radius = this.Foe0.Spec.Radius,
        Height = this.Foe0.Spec.Height,
        Alive = () => !this.Foe0.Dead
      });
    }

    foreach (var a in this.Allies)
    {
      this.Hit.Riders.Add(new HitModel.RiderCap
      {
        Id = a.Role,
        Root = () => a.Walker.RootPos,
        Radius = a.Spec.Radius,
        Height = a.Spec.Height,
        Alive = () => !a.Dead
      });
    }
  }

  // The foe (free-for-all): the partner chassis - the first
  // entry on the roster's partner-priority list that the
  // enemy slot does not already hold. No chassis names in
  // engine code; the list is roster data.
  private static RiderSpec FfaPartner(RiderSpec enemy)
  {
    foreach (var s in RiderSpecs.FfaPartnerPriority)
    {
      if (s.Id != enemy.Id)
      {
        return s;
      }
    }

    foreach (var s in RiderSpecs.AvailableRiders)
    {
      if (s.Id != enemy.Id)
      {
        return s;
      }
    }

    return enemy;
  }

  private void BuildFoe()
  {
    var spec = this.FoeMember?.Spec ?? FfaPartner(this.EnemySpec);
    this.Foe0 = new Foe { Spec = spec, Loadout = this.FoeMember?.Loadout ?? LoadoutState.DefaultFor(spec) };
    var pad = Main.SpawnPads[2];
    this.Foe0.Walker = this.BuildRider(spec, "Enemy2", PadPos(pad), SpawnYaw(pad));
    this.Foe0.Yaw = SpawnYaw(pad);
    this.Foe0.Parts = new RiderParts(this.Foe0.Walker, spec.Id);
    this.Foe0.Parts.OnBreak = (id, c) => this.OnPartBroken(this.Foe0.Parts, id, c);
    this.Foe0.Walker.RefreshMaterials();
    this.Foe0.Hp = spec.MaxHp;
    this.Foe0.Shield = spec.ShieldCapacity;
    this.Foe0.PrevRoot = this.Foe0.Walker.RootPos;
    var eb = SlotOf(spec, WeaponSlotType.Ballistic);
    this.Foe0.BallisticSlot = eb;
    this.Foe0.DefBallistic = eb == null ? null : this.Foe0.Loadout.FirstDef(eb.Value);
    Dbg.Print($"FFA foe built: {spec.Id} at pad 2, ballistic={this.Foe0.DefBallistic?.Id}");
  }

  private void RebuildFoe()
  {
    var want = this.FoeMember?.Spec ?? FfaPartner(this.EnemySpec);
    if (this.Foe0 != null && this.Foe0.Spec.Id == want.Id)
    {
      return;
    }

    var pos = this.Foe0?.Walker.RootPos ?? PadPos(Main.SpawnPads[2]);
    float yaw = this.Foe0?.Walker.LegsYaw ?? SpawnYaw(Main.SpawnPads[2]);
    this.Foe0?.Walker.FreeRider();
    var spec = want;
    this.Foe0 = new Foe { Spec = spec, Loadout = this.FoeMember?.Loadout ?? LoadoutState.DefaultFor(spec) };
    this.Foe0.Walker = this.BuildRider(spec, "Enemy2", pos, yaw);
    this.Foe0.Yaw = yaw;
    this.Foe0.Parts = new RiderParts(this.Foe0.Walker, spec.Id);
    this.Foe0.Parts.OnBreak = (id, c) => this.OnPartBroken(this.Foe0.Parts, id, c);
    this.Foe0.Walker.RefreshMaterials();
    this.Foe0.Hp = spec.MaxHp;
    this.Foe0.Shield = spec.ShieldCapacity;
    this.Foe0.PrevRoot = this.Foe0.Walker.RootPos;
    var eb = SlotOf(spec, WeaponSlotType.Ballistic);
    this.Foe0.BallisticSlot = eb;
    this.Foe0.DefBallistic = eb == null ? null : this.Foe0.Loadout.FirstDef(eb.Value);
    if (this.LabOpen && this.LabStand != null)
    {
      this.Foe0.Walker.Visible = false;
      this.LabHidden.Add(this.Foe0.Walker);
    }

    this.RefreshHitCaps();
  }

  private void RebuildRider(bool playerSide)
  {
    if (playerSide)
    {
      var pos = this.Player.RootPos; float yaw = this.Player.LegsYaw;
      this.Player.FreeRider();
      this.Player = this.BuildRider(this.PlayerSpec, "Player", pos, yaw);
      this.PartsPlayer = new RiderParts(this.Player, this.PlayerSpec.Id);
      this.PartsPlayer.OnBreak = (id, c) => this.OnPartBroken(this.PartsPlayer, id, c);
      this.Player.RefreshMaterials();
      this.HpPlayer = this.PlayerSpec.MaxHp; this.PlayerDead = false;
      this.ShieldPlayer = this.PlayerSpec.ShieldCapacity;
      this.PrevPlayerRoot = this.Player.RootPos;
    }
    else
    {
      var pos = this.Enemy.RootPos; float yaw = this.Enemy.LegsYaw;
      this.Enemy.FreeRider();
      this.Enemy = this.BuildRider(this.EnemySpec, "Enemy", pos, yaw);
      this.PartsEnemy = new RiderParts(this.Enemy, this.EnemySpec.Id);
      this.PartsEnemy.OnBreak = (id, c) => this.OnPartBroken(this.PartsEnemy, id, c);
      this.Enemy.RefreshMaterials();
      this.HpEnemy = this.EnemySpec.MaxHp; this.EnemyDead = false;
      this.ShieldEnemy = this.EnemySpec.ShieldCapacity;
    }
    // A rider rebuilt by the lab slider while the lab is
    // open is a fresh node - the stand's hide snapshot
    // predates it, so it would stand visible in the
    // showroom (owner's report: team members visible in
    // the lab). Hide the non-player side and register it
    // for ShowWorld's restore.
    if (this.LabOpen && !playerSide && this.LabStand != null)
    {
      this.Enemy.Visible = false;
      this.LabHidden.Add(this.Enemy);
    }

    this.RefreshHitCaps();
    this.ApplyLoadout();
  }

  // Lab rider selection (round 22): swap either side's chassis.
  // The loadout resets to the new chassis's default fit; the lab
  // UI is recreated against the new spec.
  public void SetRiderSelection(RiderId playerSpecId, RiderId enemySpecId)
  {
    bool pChanged = playerSpecId != this.PlayerSpec.Id;
    bool eChanged = enemySpecId != this.EnemySpec.Id;
    if (!pChanged && !eChanged)
    {
      return;
    }

    if (pChanged)
    {
      this.PlayerSpec = RiderSpecs.ById(playerSpecId);
      this.Loadout = LoadoutState.DefaultFor(this.PlayerSpec);
      this.RebuildRider(true);
      // In the Story team lab the change belongs to the
      // edited roster slot (the fresh default loadout
      // replaces the member's, as it replaces the lone
      // player's today).
      if (WorldConfig.IsMission && TeamRoster.Story.Count > 0)
      {
        var m = TeamRoster.Story[TeamRoster.StorySlot];
        m.Spec = this.PlayerSpec;
        m.Loadout = this.Loadout;
      }
      else if (this.BracketActive && TeamRoster.Tourney.Count > 0)
      {
        // Tournament: the lab prepares team 1's first
        // rider - a chassis change re-points its slot.
        var m = TeamRoster.Tourney[0][0];
        m.Spec = this.PlayerSpec;
        m.Loadout = this.Loadout;
      }
    }
    if (eChanged)
    {
      this.EnemySpec = RiderSpecs.ById(enemySpecId);
      this.EnemyLoadout = LoadoutState.DefaultFor(this.EnemySpec);
      this.RebuildRider(false);
      if (this.Foe0 != null)
      {
        this.RebuildFoe(); // the FFA partner re-picks from the priority data
      }
    }
    Dbg.Print($"LAB selection player={this.PlayerSpec.Id} enemy={this.EnemySpec.Id}");
    if (this.Lab != null)
    {
      Callable.From(() => { if (this.LabOpen) { this.OpenLab(); } }).CallDeferred();
    }
  }

  // ---- Story roster growth (deploy-test path) ----
  // The mission team itself is formed on the flow's team
  // screen (owner, 2026-11-15); this stays as the roster
  // operation the deploy test drives to prove lab-era
  // roster changes still take the field at deploy.
  private static void AddStoryMember()
  {
    if (TeamRoster.Story.Count >= StoryRosterMaxMembers)
    {
      return;
    }

    var last = TeamRoster.Story[TeamRoster.Story.Count - 1].Spec;
    int idx = 0;
    for (int i = 0; i < RiderSpecs.AvailableRiders.Length; i++)
    {
      if (RiderSpecs.AvailableRiders[i].Id == last.Id)
      {
        idx = i;
      }
    }

    var spec = RiderSpecs.AvailableRiders[(idx + 1) % RiderSpecs.AvailableRiders.Length];
    TeamRoster.Story.Add(TeamRoster.Make(spec));
  }

  private static PartId? SlotOf(RiderSpec spec, WeaponSlotType type, int n = 0)
  {
    foreach (var s in spec.Slots)
    {
      if (s.Type == type && n-- == 0)
      {
        return s.Id;
      }
    }

    return null;
  }

  private void ApplyLoadout()
  {
    // Jump jets (owner): effective only when the chassis can
    // mount them AND the loadout has them mounted. The
    // thruster class (owner, 2026-12-12) keys power and
    // recharge: the player's from the loadout, the
    // enemy's its factory class.
    this.Player.JumpJets = this.PlayerSpec.JumpCapable && this.Loadout.JumpJets;
    this.Player.SetThrusterClass(this.Loadout.ThrusterClassFor(this.PlayerSpec));
    this.Enemy.JumpJets = this.EnemySpec.JumpCapable;
    this.Enemy.SetThrusterClass(this.EnemySpec.ThrusterClass);
    // Firing groups (multi-fit): every weapon fitted in a slot
    // of the matching type, in spec slot order. The single
    // Def* fields stay as each group's representative (the
    // slowest-cooldown weapon) for HUD bars and labels.
    this.GunsEnergy.Clear(); this.GunsBallistic.Clear(); this.PodGunsL.Clear(); this.PodGunsR.Clear();
    this.Groups.Clear();
    int missileIdx = 0;
    foreach (var slot in this.PlayerSpec.Slots)
    {
      var path = FirePath.PodR;
      if (slot.Type == WeaponSlotType.Energy) { path = FirePath.Energy; }
      else if (slot.Type == WeaponSlotType.Ballistic) { path = FirePath.Cannon; }
      else if (missileIdx++ == 0) { path = FirePath.PodL; } // missile slots in order: left pod, right pod
      var bucket = this.PodGunsR;
      if (path == FirePath.Energy) { bucket = this.GunsEnergy; }
      else if (path == FirePath.Cannon) { bucket = this.GunsBallistic; }
      else if (path == FirePath.PodL) { bucket = this.PodGunsL; }
      var fitted = this.Loadout.WeaponsIn(slot.Id);
      for (int fi = 0; fi < fitted.Count; fi++)
      {
        var def = WeaponCatalog.ById(fitted[fi]);
        if (def == null)
        {
          continue;
        }

        int cls = this.Loadout.ClassAt(slot.Id, fi, this.PlayerSpec);
        bucket.Add((slot.Id, def, cls));
        // The player's lab-assigned firing group for this
        // exact fitted weapon (owner).
        int num = this.Loadout.GroupAt(slot.Id, fi);
        var grp = this.Groups.Find(g => g.Num == num);
        if (grp == null) { grp = new WpnGroup { Num = num }; this.Groups.Add(grp); }
        var gun = new WpnGun(slot.Id, def, path, cls);
        if (this.Player?.Host != null && this.Player.Host.TryGetMount(slot.Id, out var mount))
        {
          gun.Mount = mount;
        }

        grp.Guns.Add(gun);
      }
    }
    this.Groups.Sort((x, y) => x.Num.CompareTo(y.Num));
    if (this.WeaponSel >= this.Groups.Count)
    {
      this.WeaponSel = 0;
    }

    this.DefEnergy = Slowest(this.GunsEnergy);
    this.DefBallistic = Slowest(this.GunsBallistic);
    this.DefPodL = Slowest(this.PodGunsL);
    this.DefPodR = Slowest(this.PodGunsR);
    var eb = SlotOf(this.EnemySpec, WeaponSlotType.Ballistic);
    this.EnemyBallisticSlot = eb;
    this.DefEnemyBallistic = eb == null ? null : this.EnemyLoadout.FirstDef(eb.Value);
    this.EnemyWeapon = this.DefEnemyBallistic == null ? null
      : new WeaponComponent(this.DefEnemyBallistic, this.EnemyLoadout.ClassAt(eb.Value, 0, this.EnemySpec));
    Dbg.Print($"LAB loadout energy={this.DefEnergy?.Id} ballistic={this.DefBallistic?.Id} podL={this.DefPodL?.Id} podR={this.DefPodR?.Id}"
      + $" total={this.Loadout.TotalWeaponWeight:F0}t");
  }

  private static WeaponDef Slowest(List<(PartId Slot, WeaponDef Def, int Class)> guns)
  {
    WeaponDef best = null;
    foreach (var g in guns)
    {
      if (best == null || g.Def.Cooldown > best.Cooldown)
      {
        best = g.Def;
      }
    }

    return best;
  }



}
