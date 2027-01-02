using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Titans.Definitions;

namespace Titans;

// Titans module: the Story team in the duel (owner, teams
// stage, step 4-5). The roster formed in the lab (TeamRoster.
// Story) takes the field in missions: the leader is the rider
// the player drives (the plain Player state, exactly as
// before teams existed); every other member is an NPC teammate
// - an Ally record below, driven by the shared foe brain under
// the current team order (Titans.TeamAi.cs).
//
// Solo missions (a one-rider roster) build no allies and play
// exactly as missions always have; every harness mode is
// excluded, so the scripted suites keep their calibrated
// two/three-rider fields.
public partial class Titans
{

  private Ally MakeAlly(TeamMember member, string role, int slot, int team,
      Vector3 pos, float yaw, string nodeName)
  {
    var spec = member.Spec;
    var a = new Ally
    {
      Spec = spec,
      Loadout = member.Loadout,
      Role = role,
      Slot = slot,
      Team = team,
      Yaw = yaw,
      SpawnPosition = pos,
      SpawnHeading = yaw
    };
    a.Walker = this.BuildRider(spec, nodeName, pos, yaw);
    a.Parts = new RiderParts(a.Walker, spec.Id);
    a.Parts.OnBreak = (id, c) => this.OnPartBroken(a.Parts, id, c);
    a.Walker.RefreshMaterials();
    a.Hp = spec.MaxHp;
    a.Shield = spec.ShieldCapacity;
    a.LastHitT = this.CombatClock;
    a.PrevRoot = a.Walker.RootPos;
    var eb = SlotOf(spec, WeaponSlotType.Ballistic);
    a.BallisticSlot = eb;
    a.DefBallistic = eb == null ? null : a.Loadout.FirstDef(eb.Value);
    return a;
  }

  // Build the NPC teammates from the roster: everyone except
  // the slot the player drives. They muster around the home
  // pad in a loose ring, facing the map centre like the
  // leader. nextFrame yields between riders during the
  // staged world build (owner, 2026-12-11: the loading
  // ripple must keep moving); the deploy rebuild passes
  // null and runs straight through, as before.
  private async Task BuildAllies(Func<Task> nextFrame)
  {
    // Guard records are not roster members: a deploy
    // rebuild of the player's team keeps them (they were
    // never the roster's to drop).
    this.Allies.RemoveAll(a => !a.Guard);
    if (!WorldConfig.IsMission || this.AnyHarness)
    {
      return;
    }

    TeamRoster.EnsureStory();
    this.LeaderSlot = TeamRoster.StorySlot;
    var pad = Main.SpawnPads[0];
    int k = 0;
    for (int slot = 0; slot < TeamRoster.Story.Count; slot++)
    {
      if (slot == this.LeaderSlot)
      {
        continue;
      }

      var member = TeamRoster.Story[slot];
      float ang = (k + 1) * MusterRingStep;
      var pos = PadPos(pad) + new Vector3(Mathf.Sin(ang) * MusterRingRadius, 0f, Mathf.Cos(ang) * MusterRingRadius);
      pos.Y = Main.HeightAt(pos.X, pos.Z);
      if (nextFrame != null)
      {
        await this.AwaitPreload(member.Spec.ModelPath);
      }

      var a = this.MakeAlly(member, RoleForSlot(slot), slot, 0, pos, SpawnYaw(pad), $"Ally{slot}");
      this.Allies.Add(a);
      k++;
      Dbg.Print($"TEAM ally built: slot {slot} {a.Spec.Id} role={a.Role} ballistic={a.DefBallistic?.Id}");
      if (nextFrame != null)
      {
        await nextFrame();
      }
    }
    if (this.Allies.Count > 0)
    {
      Dbg.Print($"TEAM {this.Allies.Count + 1} riders take the field; leader slot {this.LeaderSlot}");
    }
  }

  // The lab edits the roster AFTER _Ready built the team -
  // members added there never took the field and the player
  // deployed alone (owner's bug report, 2026-11-14). At
  // DEPLOY the NPC team is rebuilt from the roster as it now
  // stands, unless it already matches exactly (same leader
  // slot, same members by spec and loadout reference - the
  // lab mutates a member's loadout in place, so loadout
  // edits alone never force a rebuild).
  private void RebuildAlliesForDeploy()
  {
    if (!WorldConfig.IsMission || this.AnyHarness)
    {
      return;
    }

    TeamRoster.EnsureStory();
    var team = this.Allies.FindAll(a => !a.Guard);
    bool same = this.LeaderSlot == TeamRoster.StorySlot
        && team.Count == TeamRoster.Story.Count - 1;
    if (same)
    {
      int ai = 0;
      for (int slot = 0; slot < TeamRoster.Story.Count && same; slot++)
      {
        if (slot == TeamRoster.StorySlot)
        {
          continue;
        }

        var m = TeamRoster.Story[slot];
        var a = team[ai++];
        if (a.Spec != m.Spec || a.Loadout != m.Loadout)
        {
          same = false;
        }
      }
    }
    if (same)
    {
      return;
    }

    Dbg.Print($"TEAM deploy rebuild: roster changed in the lab ({team.Count} records -> {TeamRoster.Story.Count - 1})");
    foreach (var a in team)
    {
      a.Walker.FreeRider();
    }

    _ = this.BuildAllies(null); // deploy: no staged yield, builds straight through
    this.RefreshHitCaps();
  }

  // Babylon's defenders (owner, 2026-12-05): one guard
  // group per authored camp - the Citadel and the three
  // outposts, nowhere else - each an NPC record on team 1
  // with its own patrol ground (maps/Babylon.cs). Phase 3b
  // (owner, 2026-12-09): a camp's guards are its own
  // house's riders - Outpost C fields Dragons, Outpost B
  // fields Harpies, the Citadel fields Shadows. A rogue
  // camp (House.None) takes anyone, so it musters from the
  // whole roster - but its guards carry House.None, so
  // destroying one costs no standing with any house. The
  // mission is won only when every HOSTILE guard is down
  // (CheckMissionEnd counts them): a welcoming camp's
  // guards patrol and never block completion.
  // The Babylon map's muster (called through
  // BabylonMap.MusterGuards; the harness gate sits at the
  // call site in Titans.cs). One guard per staged chunk
  // (owner, 2026-12-11): eleven rider builds back to back
  // froze the loading ripple for the whole muster.
  internal async Task MusterBabylonGuards(Func<Task> nextFrame)
  {
    int n = 0;
    async Task Muster(Babylon.Site site, int seed)
    {
      var home = new Vector3(site.C.X, Main.HeightAt(site.C.X, site.C.Y), site.C.Y);
      var pool = site.House == House.None ? RiderSpecs.AvailableRiders : RiderSpecs.OfHouse(site.House);
      for (int k = 0; k < site.Guards; k++)
      {
        var spec = pool[(seed + k) % pool.Length];
        // Evenly spread posts around the area (owner,
        // 2027-01-02): equal angle steps, facing outward.
        float ang = seed + k * Mathf.Tau / Mathf.Max(1, site.Guards);
        var pos = home + new Vector3(Mathf.Sin(ang) * site.R, 0f, Mathf.Cos(ang) * site.R);
        pos.Y = Main.HeightAt(pos.X, pos.Z);
        float yaw = Mathf.Atan2(pos.X - site.C.X, pos.Z - site.C.Y);
        await this.AwaitPreload(spec.ModelPath);
        var a = this.MakeAlly(TeamRoster.Make(spec), $"{Roles.AllyPrefix}G{n}", 100 + n, 1, pos, yaw, $"Guard{n}");
        a.Guard = true;
        a.GuardHome = home;
        a.GuardPost = pos;
        a.GuardPostYaw = yaw;
        a.GuardScanPhase = ang;
        a.House = site.House;
        a.Objective = site.Objective;
        this.Allies.Add(a);
        n++;
        await nextFrame();
      }
    }
    for (int s = 0; s < Babylon.Camps.Length; s++)
    {
      // The ring stands on the camp's ground radius: clear
      // of the building, on its pad ground.
      await Muster(Babylon.Camps[s], s * 3);
    }

    Dbg.Print($"BABYLON guards built: {n} defenders across {Babylon.Camps.Length} camps");
  }

  // A team's muster point in the arena: its pad for the
  // first three teams; a fourth team takes the ring point
  // rotated 60 degrees off pad 0, between pads 0 and 1.
  private static Vector3 TeamAnchor(int team)
  {
    if (team < Main.SpawnPads.Length)
    {
      return PadPos(Main.SpawnPads[team]);
    }

    var p = Main.SpawnPads[0];
    float a = Mathf.DegToRad(FourthTeamAngleDeg);
    var rot = new Vector2(p.X * Mathf.Cos(a) - p.Y * Mathf.Sin(a),
                          p.X * Mathf.Sin(a) + p.Y * Mathf.Cos(a));
    return new Vector3(rot.X, Main.HeightAt(rot.X, rot.Y), rot.Y);
  }

  private static float AnchorYaw(Vector3 anchor) => Mathf.Atan2(anchor.X, anchor.Z);

  // Tournament (Stage D3): every bracket member the two AI
  // seats do not host becomes an NPC record on its team's
  // muster ring. Friendly records (team 0) take the leader's
  // orders; hostile records run the bracket brain (D3c).
  private async Task BuildBracketNPCs(Func<Task> nextFrame)
  {
    if (!this.BracketActive)
    {
      return;
    }

    var perTeam = new Dictionary<int, int>();
    for (int t = 0; t < TeamRoster.Tourney.Count; t++)
    {
      for (int s = 0; s < TeamRoster.Tourney[t].Count; s++)
      {
        if (t == 0 && s == 0)
        {
          continue; // the driven seat
        }

        var member = TeamRoster.Tourney[t][s];
        if (member == this.SeatEnemyMember || member == this.FoeMember)
        {
          continue; // seat-hosted
        }

        int k = perTeam.TryGetValue(t, out var c) ? c : 0;
        perTeam[t] = k + 1;
        var anchor = TeamAnchor(t);
        float ang = k * MusterRingStep + BracketRingOffset;
        var pos = anchor + new Vector3(Mathf.Sin(ang) * BracketRingRadius, 0f, Mathf.Cos(ang) * BracketRingRadius);
        pos.Y = Main.HeightAt(pos.X, pos.Z);
        float yaw = AnchorYaw(anchor);
        await this.AwaitPreload(member.Spec.ModelPath);
        var a = this.MakeAlly(member, $"{Roles.AllyPrefix}{t * 10 + s}", s, t, pos, yaw, $"Npc{t}_{s}");
        this.Allies.Add(a);
        Dbg.Print($"BRACKET npc built: team {t + 1} slot {s} {a.Spec.Id} role={a.Role} ballistic={a.DefBallistic?.Id}");
        await nextFrame();
      }
    }
  }

  // Take command of a teammate (owner, teams stage step 4):
  // the player drives the chosen rider; the previously driven
  // rider becomes an NPC in the freed seat. State moves
  // between the player fields and the Ally record - walkers
  // and parts objects never move, so every closure and
  // registry keyed on them (part-break handlers, hit
  // resolvers) stays correct; the roles follow the seats.
  private bool SetLeader(int slot)
  {
    if (slot == this.LeaderSlot)
    {
      return false;
    }

    var ally = this.AllyBySlot(slot);
    if (ally == null || ally.Dead)
    {
      return false;
    }
    // Pack the current driven rider into the freed seat.
    var eb = SlotOf(this.PlayerSpec, WeaponSlotType.Ballistic);
    var old = new Ally
    {
      Walker = this.Player,
      Parts = this.PartsPlayer,
      Spec = this.PlayerSpec,
      Loadout = this.Loadout,
      Hp = this.HpPlayer,
      Shield = this.ShieldPlayer,
      LastHitT = this.LastHitPlayerT,
      Dead = this.PlayerDead,
      Role = ally.Role,
      Slot = this.LeaderSlot,
      Yaw = this.PlayerYaw,
      PrevRoot = this.Player.RootPos,
      Vel = this.PlayerVel,
      DroopT = this.PlayerDroopT,
      SpawnPosition = PadPos(Main.SpawnPads[0]),
      SpawnHeading = SpawnYaw(Main.SpawnPads[0]),
      BallisticSlot = eb,
      DefBallistic = eb == null ? null : this.Loadout.FirstDef(eb.Value)
    };
    // The packed rider's parts were bound to the PartsPlayer
    // FIELD in their OnBreak closure (the lab rebuild idiom);
    // rebind them to the record so a break on the NPC seat
    // reports on the right rider.
    old.Parts.OnBreak = (id, c) => this.OnPartBroken(old.Parts, id, c);
    // Promote the chosen teammate into the player fields.
    this.Player = ally.Walker; this.PartsPlayer = ally.Parts; this.PlayerSpec = ally.Spec;
    this.Loadout = ally.Loadout; this.HpPlayer = ally.Hp; this.PlayerDead = false;
    this.ShieldPlayer = ally.Shield; this.LastHitPlayerT = ally.LastHitT;
    this.PlayerDroopT = ally.DroopT;
    this.PlayerYaw = ally.Yaw;
    this.TorsoWorldYaw = this.PlayerYaw + this.Player.TorsoTwist;
    this.PrevPlayerRoot = this.Player.RootPos; this.PlayerVel = ally.Vel;
    this.LeaderSlot = slot;
    this.Allies.Remove(ally);
    this.Allies.Add(old);
    this.Allies.Sort((x, y) => x.Slot.CompareTo(y.Slot));
    this.WeaponSel = 0;
    this.RefreshHitCaps();
    this.ApplyLoadout();
    Dbg.Print($"TEAM leader now slot {slot} ({this.PlayerSpec.Id})");
    return true;
  }

  // The driven rider died with teammates standing: command
  // passes to the first living teammate in slot order. Runs
  // at the top of a frame, never inside damage resolution.
  private void PassCommandIfNeeded()
  {
    if (!this.PendingLeaderPass)
    {
      return;
    }

    this.PendingLeaderPass = false;
    var next = this.Allies.Where(a => !a.Dead).OrderBy(a => a.Slot).FirstOrDefault();
    if (next == null)
    {
      return;
    }

    this.SetLeader(next.Slot);
  }

  // R reset: teammates restored with everyone else - full
  // pools, parts restored, back on their muster points.
  private void ResetAllies(bool live)
  {
    foreach (var a in this.Allies)
    {
      a.Hp = a.Spec.MaxHp;
      a.Shield = a.Spec.ShieldCapacity;
      a.LastHitT = this.CombatClock;
      a.Dead = false;
      a.Alerted = false;
      a.Weapon?.Reset();
      a.DroopT = 0f;
      a.TargetW = null;
      a.Parts.RestoreAll();
      this.SyncLegConsequences(a.Walker, a.Parts);
      a.Walker.Halted = false;
      a.Walker.Droop = 0f;
      a.Walker.SetDarkened(false);
      if (live)
      {
        a.Walker.Teleport(a.SpawnPosition, a.SpawnHeading);
        a.Yaw = a.SpawnHeading;
        a.Walker.TorsoTwist = 0f;
        a.PrevRoot = a.Walker.RootPos;
        a.Vel = Vector3.Zero;
      }
    }
  }

}
