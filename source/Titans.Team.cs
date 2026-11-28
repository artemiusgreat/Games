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
  // One NPC teammate. Mirrors the Foe record's shape - the
  // shared AI/gunnery/damage code dispatches on walker
  // identity, and allies join those dispatches through the
  // AllyOf* helpers below.
  private sealed class Ally
  {
    public RiderWalker Walker;
    public RiderParts Parts;
    public RiderSpec Spec;
    public LoadoutState Loadout;
    public float Hp;
    public bool Dead;
    public string Role;   // Roles.AllyPrefix + roster slot
    public int Slot;      // roster index within its team
    public int Team;      // Story: 0 (the player's team). Tournament: the bracket team index
    public WeaponDef DefBallistic;
    public PartId? BallisticSlot;
    public float Cd;
    public float Yaw = Mathf.Pi;
    public float OrbitDir = 1f;
    public float OrbitTimer;
    public float ThinkT;
    public RiderWalker TargetW;
    public Vector3 PrevRoot;
    public Vector3 Vel;
    public float DroopT;
    public Vector3 SpawnPosition;
    public float SpawnHeading;
    // Ascent guard duty (owner, 2026-11-20): a hostile
    // record (Team 1) that patrols its own site and engages
    // only inside the guard ranges - not a roster member.
    public bool Guard;
    public Vector3 GuardHome;
    public bool Engaged;
    public bool Alerted; // hit by the player: engages at any distance (owner, 2026-11-25)
    public Vector3 Patrol;
    public float PatrolT;
  }

  // Muster-ring staging (owner): teammates and guards ring
  // their pad/home at this radius, stepped by this angle.
  private const float MusterRingRadius = 13f;
  private const float MusterRingStep = 2.1f;
  private const float GuardRingStep = 2.4f; // the guards' own ring step (wider than the muster ring's)
  private const float BracketRingRadius = 12f, BracketRingOffset = 0.8f; // bracket NPC ring around the team anchor
  private const float FourthTeamAngleDeg = 60f; // a fourth team's anchor sits rotated this far off pad 0

  private readonly List<Ally> _allies = new();
  private int _leaderSlot = -1; // roster slot the player drives
  private bool _missionDone;    // complete or failed, announced once
  private bool _pendingLeaderPass; // the driven rider died; command passes next frame

  // Tournament bracket state (Stage D3): the two AI seats
  // carry team indices (the classic arena fields them as
  // teams 1 and 2 - the free-for-all; in missions both
  // defenders are team 1, one guard side). When a bracket is
  // active the seats HOST bracket members: the enemy seat is
  // team 1's first rider, the foe seat the next opposing
  // rider in (team, slot) order; every other member becomes
  // an Ally record with its Team set.
  private int _enemyTeam = 1, _foeTeam = 2;
  private bool _bracketActive;
  private bool _bracketDecided; // last-team-standing announced
  private TeamMember _seatEnemyMember, _foeMember;
  private int _foeMemberTeam = 2;

  // Tournament (Stage D3c): the arena is decided when
  // exactly one team still fields a living rider -
  // announced in the feed once; the fight itself plays on
  // (Esc / R leave or reset it, as always).
  private void CheckBracketEnd()
  {
    if (WorldConfig.IsMission || !this._bracketActive || this._bracketDecided)
    {
      return;
    }

    var living = new System.Collections.Generic.HashSet<int>();
    if (!this._playerDead)
    {
      living.Add(0);
    }

    if (!this._enemyDead)
    {
      living.Add(this._enemyTeam);
    }

    if (this._foe != null && !this._foe.Dead)
    {
      living.Add(this._foeTeam);
    }

    foreach (var a in this._allies)
    {
      if (!a.Dead)
      {
        living.Add(a.Team);
      }
    }

    if (living.Count != 1)
    {
      return;
    }

    this._bracketDecided = true;
  }

  // Which team a walker fights for: the driven rider is
  // team 0 in both modes.
  private int TeamOf(RiderWalker w)
  {
    if (w == this._player) { return 0; }
    if (w == this._enemy) { return this._enemyTeam; }
    if (this._foe != null && w == this._foe.Walker) { return this._foeTeam; }
    return this.AllyOf(w)?.Team ?? -1;
  }

  // One opposing rider for targeting purposes (the Tab
  // cycle, the HUD's active-enemy bar, the allies' target
  // pool): the enemy seat, the foe seat when built, then -
  // in Tournament - every hostile NPC record. In missions
  // this is exactly the two defender seats it has always
  // been. The list is a shared scratch buffer: consume it
  // immediately, never hold it across calls.
  private struct TargetInfo
  {
    public RiderSpec Spec; public RiderWalker W; public float Hp; public bool Dead;
  }

  private readonly System.Collections.Generic.List<TargetInfo> _targetsScratch = new();

  // The active-target pick, shared by the HUD readout,
  // the target frame and the allies' AttackTarget order.
  // A live pick stands (the owner's Tab choice included);
  // an empty or dead pick is replaced by the NEAREST
  // living foe (owner, 2026-11-23: list order made the
  // mission's far anchor rider the standing target, so
  // TARGET RANGE read ~1.49 km from spawn to summit
  // whatever stood in front of him, and every kill
  // snapped it back there).
  private int PickTargetIdx(System.Collections.Generic.List<TargetInfo> foes)
  {
    if (this._targetIdx >= 0 && this._targetIdx < foes.Count && !foes[this._targetIdx].Dead)
    {
      return this._targetIdx;
    }

    int best = -1; float bestD = float.MaxValue;
    for (int i = 0; i < foes.Count; i++)
    {
      if (foes[i].Dead || foes[i].W == null)
      {
        continue;
      }

      float d = new Vector2(foes[i].W.RootPos.X - this._player.RootPos.X,
                                  foes[i].W.RootPos.Z - this._player.RootPos.Z).LengthSquared();
      if (d < bestD) { bestD = d; best = i; }
    }
    this._targetIdx = best >= 0 ? best : 0;
    return this._targetIdx;
  }

  private System.Collections.Generic.List<TargetInfo> OpposingTargets()
  {
    var list = this._targetsScratch;
    list.Clear();
    list.Add(new TargetInfo { Spec = this._enemySpec, W = this._enemy, Hp = this._hpEnemy, Dead = this._enemyDead });
    if (this._foe != null)
    {
      list.Add(new TargetInfo { Spec = this._foe.Spec, W = this._foe.Walker, Hp = this._foe.Hp, Dead = this._foe.Dead });
    }
    // Hostile NPC records: the tournament bracket's riders,
    // and in missions the Ascent's guard groups (the only
    // Team-1 records a mission fields).
    foreach (var a in this._allies)
    {
      if (a.Team == 0)
      {
        continue;
      }

      list.Add(new TargetInfo { Spec = a.Spec, W = a.Walker, Hp = a.Hp, Dead = a.Dead });
    }
    return list;
  }

  // The harness modes stage their own calibrated fields; the
  // team exists only in the live game.
  private bool AnyHarness => this._test || this._weaponsTest || this._breakTest || this._terrainTest
      || this._photoTest || this._missionTest || this._ffaTest || this._lrmProbe || this._viewShot || this._pointTest
      || this._brakeTest || this._longshotTest || this._rangeTest || this._grassShot
      || this._boomShot || this._lagCheck || this._flipbookTest || this._gaitShot || this._leaveShot;

  private static string RoleForSlot(int slot) => Roles.AllyPrefix + slot;

  private Ally AllyOf(RiderWalker w) => this._allies.Find(a => a.Walker == w);
  private Ally AllyOfParts(RiderParts p) => this._allies.Find(a => a.Parts == p);
  private Ally AllyByRole(string role) =>
      role != null && role.StartsWith(Roles.AllyPrefix, System.StringComparison.Ordinal) ? this._allies.Find(a => a.Role == role) : null;
  private Ally AllyBySlot(int slot) => this._allies.Find(a => a.Slot == slot);

  // The whole player team, leader first: the driven rider
  // plus every NPC teammate record (dead or alive).
  private IEnumerable<(RiderWalker W, RiderSpec Spec, float Hp, bool Dead, int Slot)> TeamMembers()
  {
    yield return (this._player, this._playerSpec, this._hpPlayer, this._playerDead, this._leaderSlot);
    foreach (var a in this._allies.Where(a => a.Team == 0).OrderBy(a => a.Slot))
    {
      yield return (a.Walker, a.Spec, a.Hp, a.Dead, a.Slot);
    }
  }

  private bool TeamAlive => !this._playerDead || this._allies.Any(a => !a.Dead && a.Team == 0);

  // The living team rider nearest a point - the defenders'
  // engagement reference (a solo team resolves to the player,
  // the pre-teams behaviour exactly).
  private RiderWalker NearestTeamWalker(Vector3 from)
  {
    RiderWalker best = null;
    float bd = float.MaxValue;
    if (!this._playerDead)
    {
      best = this._player;
      bd = from.DistanceSquaredTo(this._player.RootPos);
    }
    foreach (var a in this._allies)
    {
      // TEAM FILTER (owner reports, 2026-11-23): this
      // scan once took every record in _allies - but the
      // Ascent work put the defenders themselves in that
      // list, so a guard's "nearest team rider" resolved
      // to ITSELF at distance 0. The guard then targeted
      // itself: torso on a zero-vector bearing, legs
      // driving a constant heading (which reads as
      // walking backward), and it never engaged anyone -
      // not the player, not the team member shooting it.
      // Only Team 0 (the player's own side) counts here.
      if (a.Dead || a.Team != 0)
      {
        continue;
      }

      float d = from.DistanceSquaredTo(a.Walker.RootPos);
      if (d < bd) { bd = d; best = a.Walker; }
    }
    return best;
  }

  // Parts registry by combat role - the hit model's resolver
  // delegates read through here, so a leader swap only has to
  // move state between the player fields and one Ally record;
  // the roles follow the seats automatically.
  private RiderParts PartsForRole(string id)
  {
    if (id == Roles.Player)
    {
      return this._partsPlayer;
    }

    if (id == Roles.Foe && this._foe != null)
    {
      return this._foe.Parts;
    }

    var a = this.AllyByRole(id);
    if (a != null)
    {
      return a.Parts;
    }

    return this._partsEnemy;
  }

  private RiderWalker WalkerForRole(string id)
  {
    if (id == Roles.Player)
    {
      return this._player;
    }

    if (id == Roles.Foe && this._foe != null)
    {
      return this._foe.Walker;
    }

    var a = this.AllyByRole(id);
    return a != null ? a.Walker : this._enemy;
  }

  // One NPC record, fully built: walker, parts registry,
  // pool, and the lab loadout's ballistic weapon for the
  // shared AI gunnery - the same rule the foe fights by.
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
      a.Walker.QueueFree();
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
      a.Cd = 0f;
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
