using Godot;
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
    foreach (var n in this._labHidden)
    {
      if (IsInstanceValid(n))
      {
        n.Visible = true;
      }
    }

    this._labHidden.Clear();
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

    this._labStand = null;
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
    host.InitShell(w);
    return w;
  }

  private void RefreshHitCaps()
  {
    this._hit.Riders.RemoveAll(m => m.Id == Roles.Player || m.Id == Roles.Enemy || m.Id == Roles.Foe
            || (m.Id != null && m.Id.StartsWith(Roles.AllyPrefix, System.StringComparison.Ordinal)));
    this._hit.Riders.Add(new HitModel.RiderCap
    {
      Id = Roles.Player,
      Root = () => this._player.RootPos,
      Radius = this._playerSpec.Radius,
      Height = this._playerSpec.Height
    });
    this._hit.Riders.Add(new HitModel.RiderCap
    {
      Id = Roles.Enemy,
      Root = () => this._enemy.RootPos,
      Radius = this._enemySpec.Radius,
      Height = this._enemySpec.Height
    });
    if (this._foe?.Walker != null)
    {
      this._hit.Riders.Add(new HitModel.RiderCap
      {
        Id = Roles.Foe,
        Root = () => this._foe.Walker.RootPos,
        Radius = this._foe.Spec.Radius,
        Height = this._foe.Spec.Height
      });
    }

    foreach (var a in this._allies)
    {
      this._hit.Riders.Add(new HitModel.RiderCap { Id = a.Role, Root = () => a.Walker.RootPos, Radius = a.Spec.Radius, Height = a.Spec.Height });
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
    var spec = this._foeMember?.Spec ?? FfaPartner(this._enemySpec);
    this._foe = new Foe { Spec = spec, Loadout = this._foeMember?.Loadout ?? LoadoutState.DefaultFor(spec) };
    var pad = Main.SpawnPads[2];
    this._foe.Walker = this.BuildRider(spec, "Enemy2", PadPos(pad), SpawnYaw(pad));
    this._foe.Yaw = SpawnYaw(pad);
    this._foe.Parts = new RiderParts(this._foe.Walker, spec.Id);
    this._foe.Parts.OnBreak = (id, c) => this.OnPartBroken(this._foe.Parts, id, c);
    this._foe.Walker.RefreshMaterials();
    this._foe.Hp = spec.MaxHp;
    this._foe.PrevRoot = this._foe.Walker.RootPos;
    var eb = SlotOf(spec, WeaponSlotType.Ballistic);
    this._foe.BallisticSlot = eb;
    this._foe.DefBallistic = eb == null ? null : this._foe.Loadout.FirstDef(eb.Value);
    Dbg.Print($"FFA foe built: {spec.Id} at pad 2, ballistic={this._foe.DefBallistic?.Id}");
  }

  private void RebuildFoe()
  {
    var want = this._foeMember?.Spec ?? FfaPartner(this._enemySpec);
    if (this._foe != null && this._foe.Spec.Id == want.Id)
    {
      return;
    }

    var pos = this._foe?.Walker.RootPos ?? PadPos(Main.SpawnPads[2]);
    float yaw = this._foe?.Walker.LegsYaw ?? SpawnYaw(Main.SpawnPads[2]);
    this._foe?.Walker.FreeRider();
    var spec = want;
    this._foe = new Foe { Spec = spec, Loadout = this._foeMember?.Loadout ?? LoadoutState.DefaultFor(spec) };
    this._foe.Walker = this.BuildRider(spec, "Enemy2", pos, yaw);
    this._foe.Yaw = yaw;
    this._foe.Parts = new RiderParts(this._foe.Walker, spec.Id);
    this._foe.Parts.OnBreak = (id, c) => this.OnPartBroken(this._foe.Parts, id, c);
    this._foe.Walker.RefreshMaterials();
    this._foe.Hp = spec.MaxHp;
    this._foe.PrevRoot = this._foe.Walker.RootPos;
    var eb = SlotOf(spec, WeaponSlotType.Ballistic);
    this._foe.BallisticSlot = eb;
    this._foe.DefBallistic = eb == null ? null : this._foe.Loadout.FirstDef(eb.Value);
    if (this._labOpen && this._labStand != null)
    {
      this._foe.Walker.Visible = false;
      this._labHidden.Add(this._foe.Walker);
    }

    this.RefreshHitCaps();
  }

  private void RebuildRider(bool playerSide)
  {
    if (playerSide)
    {
      var pos = this._player.RootPos; float yaw = this._player.LegsYaw;
      this._player.FreeRider();
      this._player = this.BuildRider(this._playerSpec, "Player", pos, yaw);
      this._partsPlayer = new RiderParts(this._player, this._playerSpec.Id);
      this._partsPlayer.OnBreak = (id, c) => this.OnPartBroken(this._partsPlayer, id, c);
      this._player.RefreshMaterials();
      this._hpPlayer = this._playerSpec.MaxHp; this._playerDead = false;
      this._prevPlayerRoot = this._player.RootPos;
    }
    else
    {
      var pos = this._enemy.RootPos; float yaw = this._enemy.LegsYaw;
      this._enemy.FreeRider();
      this._enemy = this.BuildRider(this._enemySpec, "Enemy", pos, yaw);
      this._partsEnemy = new RiderParts(this._enemy, this._enemySpec.Id);
      this._partsEnemy.OnBreak = (id, c) => this.OnPartBroken(this._partsEnemy, id, c);
      this._enemy.RefreshMaterials();
      this._hpEnemy = this._enemySpec.MaxHp; this._enemyDead = false;
    }
    // A rider rebuilt by the lab slider while the lab is
    // open is a fresh node - the stand's hide snapshot
    // predates it, so it would stand visible in the
    // showroom (owner's report: team members visible in
    // the lab). Hide the non-player side and register it
    // for ShowWorld's restore.
    if (this._labOpen && !playerSide && this._labStand != null)
    {
      this._enemy.Visible = false;
      this._labHidden.Add(this._enemy);
    }

    this.RefreshHitCaps();
    this.ApplyLoadout();
  }

  // Lab rider selection (round 22): swap either side's chassis.
  // The loadout resets to the new chassis's default fit; the lab
  // UI is recreated against the new spec.
  public void SetRiderSelection(RiderId playerSpecId, RiderId enemySpecId)
  {
    bool pChanged = playerSpecId != this._playerSpec.Id;
    bool eChanged = enemySpecId != this._enemySpec.Id;
    if (!pChanged && !eChanged)
    {
      return;
    }

    if (pChanged)
    {
      this._playerSpec = RiderSpecs.ById(playerSpecId);
      this._loadout = LoadoutState.DefaultFor(this._playerSpec);
      this.RebuildRider(true);
      // In the Story team lab the change belongs to the
      // edited roster slot (the fresh default loadout
      // replaces the member's, as it replaces the lone
      // player's today).
      if (WorldConfig.IsMission && TeamRoster.Story.Count > 0)
      {
        var m = TeamRoster.Story[TeamRoster.StorySlot];
        m.Spec = this._playerSpec;
        m.Loadout = this._loadout;
      }
      else if (this._bracketActive && TeamRoster.Tourney.Count > 0)
      {
        // Tournament: the lab prepares team 1's first
        // rider - a chassis change re-points its slot.
        var m = TeamRoster.Tourney[0][0];
        m.Spec = this._playerSpec;
        m.Loadout = this._loadout;
      }
    }
    if (eChanged)
    {
      this._enemySpec = RiderSpecs.ById(enemySpecId);
      this._enemyLoadout = LoadoutState.DefaultFor(this._enemySpec);
      this.RebuildRider(false);
      if (this._foe != null)
      {
        this.RebuildFoe(); // the FFA partner re-picks from the priority data
      }
    }
    Dbg.Print($"LAB selection player={this._playerSpec.Id} enemy={this._enemySpec.Id}");
    if (this._lab != null)
    {
      Callable.From(() => { if (this._labOpen) { this.OpenLab(); } }).CallDeferred();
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
    // mount them AND the loadout has them fitted.
    this._player.JumpJets = this._playerSpec.JumpCapable && this._loadout.JumpJets;
    this._enemy.JumpJets = this._enemySpec.JumpCapable;
    // Firing groups (multi-fit): every weapon fitted in a slot
    // of the matching type, in spec slot order. The single
    // _def* fields stay as each group's representative (the
    // slowest-cooldown weapon) for HUD bars and labels.
    this._gunsEnergy.Clear(); this._gunsBallistic.Clear(); this._podGunsL.Clear(); this._podGunsR.Clear();
    this._groups.Clear();
    int missileIdx = 0;
    foreach (var slot in this._playerSpec.Slots)
    {
      var path = FirePath.PodR;
      if (slot.Type == WeaponSlotType.Energy) { path = FirePath.Energy; }
      else if (slot.Type == WeaponSlotType.Ballistic) { path = FirePath.Cannon; }
      else if (missileIdx++ == 0) { path = FirePath.PodL; } // missile slots in order: left pod, right pod
      var bucket = this._podGunsR;
      if (path == FirePath.Energy) { bucket = this._gunsEnergy; }
      else if (path == FirePath.Cannon) { bucket = this._gunsBallistic; }
      else if (path == FirePath.PodL) { bucket = this._podGunsL; }
      var fitted = this._loadout.WeaponsIn(slot.Id);
      for (int fi = 0; fi < fitted.Count; fi++)
      {
        var def = WeaponCatalog.ById(fitted[fi]);
        if (def == null)
        {
          continue;
        }

        bucket.Add((slot.Id, def));
        // The player's lab-assigned firing group for this
        // exact fitted weapon (owner).
        int num = this._loadout.GroupAt(slot.Id, fi);
        var grp = this._groups.Find(g => g.Num == num);
        if (grp == null) { grp = new WpnGroup { Num = num }; this._groups.Add(grp); }
        var gun = new WpnGun(slot.Id, def, path);
        if (this._player?.Host != null && this._player.Host.TryGetMount(slot.Id, out var mount))
        {
          gun.Mount = mount;
        }

        grp.Guns.Add(gun);
      }
    }
    this._groups.Sort((x, y) => x.Num.CompareTo(y.Num));
    if (this._weaponSel >= this._groups.Count)
    {
      this._weaponSel = 0;
    }

    this._defEnergy = Slowest(this._gunsEnergy);
    this._defBallistic = Slowest(this._gunsBallistic);
    this._defPodL = Slowest(this._podGunsL);
    this._defPodR = Slowest(this._podGunsR);
    var eb = SlotOf(this._enemySpec, WeaponSlotType.Ballistic);
    this._enemyBallisticSlot = eb;
    this._defEnemyBallistic = eb == null ? null : this._enemyLoadout.FirstDef(eb.Value);
    this._enemyWeapon = this._defEnemyBallistic == null ? null : new WeaponComponent(this._defEnemyBallistic);
    Dbg.Print($"LAB loadout energy={this._defEnergy?.Id} ballistic={this._defBallistic?.Id} podL={this._defPodL?.Id} podR={this._defPodR?.Id}"
      + $" total={this._loadout.TotalWeaponWeight:F0}t");
  }

  private static WeaponDef Slowest(System.Collections.Generic.List<(PartId Slot, WeaponDef Def)> guns)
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
