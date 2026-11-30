using Godot;
using System.Collections.Generic;
using System.Linq;
using Titans.Definitions;

namespace Titans;

// Titans module: the Story team in the duel (owner, teams
// stage, step 4-5). The roster formed in the lab (TeamRoster.
// Story) takes the field in missions: the leader is the rider
// the player drives (the plain _player state, exactly as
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
    a.PrevRoot = a.Walker.RootPos;
    var eb = SlotOf(spec, WeaponSlotType.Ballistic);
    a.BallisticSlot = eb;
    a.DefBallistic = eb == null ? null : a.Loadout.FirstDef(eb.Value);
    return a;
  }

  // Build the NPC teammates from the roster: everyone except
  // the slot the player drives. They muster around the home
  // pad in a loose ring, facing the map centre like the
  // leader.
  private void BuildAllies()
  {
    // Guard records are not roster members: a deploy
    // rebuild of the player's team keeps them (they were
    // never the roster's to drop).
    this._allies.RemoveAll(a => !a.Guard);
    if (!WorldConfig.IsMission || this.AnyHarness)
    {
      return;
    }

    TeamRoster.EnsureStory();
    this._leaderSlot = TeamRoster.StorySlot;
    var pad = Main.SpawnPads[0];
    int k = 0;
    for (int slot = 0; slot < TeamRoster.Story.Count; slot++)
    {
      if (slot == this._leaderSlot)
      {
        continue;
      }

      var member = TeamRoster.Story[slot];
      float ang = (k + 1) * MusterRingStep;
      var pos = PadPos(pad) + new Vector3(Mathf.Sin(ang) * MusterRingRadius, 0f, Mathf.Cos(ang) * MusterRingRadius);
      pos.Y = Main.HeightAt(pos.X, pos.Z);
      var a = this.MakeAlly(member, RoleForSlot(slot), slot, 0, pos, SpawnYaw(pad), $"Ally{slot}");
      this._allies.Add(a);
      k++;
      Dbg.Print($"TEAM ally built: slot {slot} {a.Spec.Id} role={a.Role} ballistic={a.DefBallistic?.Id}");
    }
    if (this._allies.Count > 0)
    {
      Dbg.Print($"TEAM {this._allies.Count + 1} riders take the field; leader slot {this._leaderSlot}");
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
    var team = this._allies.FindAll(a => !a.Guard);
    bool same = this._leaderSlot == TeamRoster.StorySlot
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

    this.BuildAllies();
    this.RefreshHitCaps();
  }

  // The Ascent's defenders (owner, 2026-11-20): one guard
  // group per village plus the summit's eight, each an NPC
  // record on team 1 with its own patrol ground (maps/Babylon.cs).
  // Specs rotate through the roster deterministically so
  // every site fields a different mix. The mission is won
  // only when the seats AND every guard are down
  // (CheckMissionEnd counts them).
  // The Babylon map's muster (called through
  // BabylonMap.MusterGuards; the harness gate sits at the
  // call site in Titans.cs).
  internal void MusterBabylonGuards()
  {
    int n = 0;
    void Muster(Vector2 centre, int count, int seed)
    {
      var home = new Vector3(centre.X, Main.HeightAt(centre.X, centre.Y), centre.Y);
      for (int k = 0; k < count; k++)
      {
        var spec = RiderSpecs.AvailableRiders[(seed + k * 5 + 1) % RiderSpecs.AvailableRiders.Length];
        float ang = k * GuardRingStep + seed;
        var pos = home + new Vector3(Mathf.Sin(ang) * MusterRingRadius, 0f, Mathf.Cos(ang) * MusterRingRadius);
        pos.Y = Main.HeightAt(pos.X, pos.Z);
        float yaw = Mathf.Atan2(centre.X - pos.X, centre.Y - pos.Z);
        var a = this.MakeAlly(TeamRoster.Make(spec), $"{Roles.AllyPrefix}G{n}", 100 + n, 1, pos, yaw, $"Guard{n}");
        a.Guard = true;
        a.GuardHome = home;
        this._allies.Add(a);
        n++;
      }
    }
    for (int s = 0; s < Babylon.Sites.Length; s++)
    {
      Muster(Babylon.Sites[s].C, Babylon.Sites[s].Guards, s * 3);
    }

    Muster(Babylon.SummitApron, Babylon.SummitGuards, 40);
    Dbg.Print($"BABYLON guards built: {n} defenders across {Babylon.Sites.Length} villages and the summit");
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
  private void BuildBracketNPCs()
  {
    if (!this._bracketActive)
    {
      return;
    }

    var perTeam = new System.Collections.Generic.Dictionary<int, int>();
    for (int t = 0; t < TeamRoster.Tourney.Count; t++)
    {
      for (int s = 0; s < TeamRoster.Tourney[t].Count; s++)
      {
        if (t == 0 && s == 0)
        {
          continue; // the driven seat
        }

        var member = TeamRoster.Tourney[t][s];
        if (member == this._seatEnemyMember || member == this._foeMember)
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
        var a = this.MakeAlly(member, $"{Roles.AllyPrefix}{t * 10 + s}", s, t, pos, yaw, $"Npc{t}_{s}");
        this._allies.Add(a);
        Dbg.Print($"BRACKET npc built: team {t + 1} slot {s} {a.Spec.Id} role={a.Role} ballistic={a.DefBallistic?.Id}");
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
    if (slot == this._leaderSlot)
    {
      return false;
    }

    var ally = this.AllyBySlot(slot);
    if (ally == null || ally.Dead)
    {
      return false;
    }
    // Pack the current driven rider into the freed seat.
    var eb = SlotOf(this._playerSpec, WeaponSlotType.Ballistic);
    var old = new Ally
    {
      Walker = this._player,
      Parts = this._partsPlayer,
      Spec = this._playerSpec,
      Loadout = this._loadout,
      Hp = this._hpPlayer,
      Dead = this._playerDead,
      Role = ally.Role,
      Slot = this._leaderSlot,
      Yaw = this._playerYaw,
      PrevRoot = this._player.RootPos,
      Vel = this._playerVel,
      DroopT = this._playerDroopT,
      SpawnPosition = PadPos(Main.SpawnPads[0]),
      SpawnHeading = SpawnYaw(Main.SpawnPads[0]),
      BallisticSlot = eb,
      DefBallistic = eb == null ? null : this._loadout.FirstDef(eb.Value)
    };
    // The packed rider's parts were bound to the _partsPlayer
    // FIELD in their OnBreak closure (the lab rebuild idiom);
    // rebind them to the record so a break on the NPC seat
    // reports on the right rider.
    old.Parts.OnBreak = (id, c) => this.OnPartBroken(old.Parts, id, c);
    // Promote the chosen teammate into the player fields.
    this._player = ally.Walker; this._partsPlayer = ally.Parts; this._playerSpec = ally.Spec;
    this._loadout = ally.Loadout; this._hpPlayer = ally.Hp; this._playerDead = false;
    this._playerDroopT = ally.DroopT;
    this._playerYaw = ally.Yaw;
    this._torsoWorldYaw = this._playerYaw + this._player.TorsoTwist;
    this._prevPlayerRoot = this._player.RootPos; this._playerVel = ally.Vel;
    this._leaderSlot = slot;
    this._allies.Remove(ally);
    this._allies.Add(old);
    this._allies.Sort((x, y) => x.Slot.CompareTo(y.Slot));
    this._weaponSel = 0;
    this.RefreshHitCaps();
    this.ApplyLoadout();
    Dbg.Print($"TEAM leader now slot {slot} ({this._playerSpec.Id})");
    return true;
  }

  // The driven rider died with teammates standing: command
  // passes to the first living teammate in slot order. Runs
  // at the top of a frame, never inside damage resolution.
  private void PassCommandIfNeeded()
  {
    if (!this._pendingLeaderPass)
    {
      return;
    }

    this._pendingLeaderPass = false;
    var next = this._allies.Where(a => !a.Dead).OrderBy(a => a.Slot).FirstOrDefault();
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
    foreach (var a in this._allies)
    {
      a.Hp = a.Spec.MaxHp;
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
