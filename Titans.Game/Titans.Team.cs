using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Titans.Core;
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
    public float Shield;
    public float LastHitT;
    public bool Dead;
    public string Role;   // Roles.AllyPrefix + roster slot
    public int Slot;      // roster index within its team
    public int Team;      // Story: 0 (the player's team). Tournament: the bracket team index
    public WeaponDef DefBallistic;
    public PartId? BallisticSlot;
    // The gunnery cooldown clock (step 3, phase 4e): a
    // Core WeaponComponent for the picked ballistic,
    // synced by EnsureBallistic. Null until the first pick.
    public WeaponComponent Weapon;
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
    public DetourState Detour; // committed building detour (Titans.AiDetour.cs)
    // Phase 3b (owner, 2026-12-09): the guard's camp
    // affiliation - the house whose outpost it guards.
    // House.None is a rogue camp (no standing, no rep
    // loss). Objective is the mission's camp to take
    // (the Citadel on Babylon): always hostile.
    public House House;
    public bool Objective;
  }

  // Muster-ring staging (owner): teammates and guards ring
  // their pad/home at this radius, stepped by this angle.
  private const float MusterRingRadius = 13f;
  private const float MusterRingStep = 2.1f;
  private const float GuardRingStep = 2.4f; // the guards' own ring step (wider than the muster ring's)
  private const float BracketRingRadius = 12f, BracketRingOffset = 0.8f; // bracket NPC ring around the team anchor
  private const float FourthTeamAngleDeg = 60f; // a fourth team's anchor sits rotated this far off pad 0

  private readonly List<Ally> Allies = new();
  private int LeaderSlot = -1; // roster slot the player drives
  private bool MissionDone;    // complete or failed, announced once
  private bool MissionWon;     // the outcome MissionDone carries (set on the win branch only)
  private bool PendingLeaderPass; // the driven rider died; command passes next frame

  // Tournament bracket state (Stage D3): the two AI seats
  // carry team indices (the classic arena fields them as
  // teams 1 and 2 - the free-for-all; in missions both
  // defenders are team 1, one guard side). When a bracket is
  // active the seats HOST bracket members: the enemy seat is
  // team 1's first rider, the foe seat the next opposing
  // rider in (team, slot) order; every other member becomes
  // an Ally record with its Team set.
  private int EnemyTeam = 1, FoeTeam = 2;
  private bool BracketActive;
  private bool BracketDecided; // last-team-standing announced
  private TeamMember SeatEnemyMember, FoeMember;
  private int FoeMemberTeam = 2;

  // Tournament (Stage D3c): the arena is decided when
  // exactly one team still fields a living rider -
  // announced in the feed once; the fight itself plays on
  // (Esc / R leave or reset it, as always).
  private void CheckBracketEnd()
  {
    if (WorldConfig.IsMission || !this.BracketActive || this.BracketDecided)
    {
      return;
    }

    var living = new HashSet<int>();
    if (!this.PlayerDead)
    {
      living.Add(0);
    }

    if (!this.EnemyDead)
    {
      living.Add(this.EnemyTeam);
    }

    if (this.Foe0 != null && !this.Foe0.Dead)
    {
      living.Add(this.FoeTeam);
    }

    foreach (var a in this.Allies)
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

    this.BracketDecided = true;
  }

  // Which team a walker fights for: the driven rider is
  // team 0 in both modes.
  private int TeamOf(RiderWalker w)
  {
    if (w == this.Player) { return 0; }
    if (w == this.Enemy) { return this.EnemyTeam; }
    if (this.Foe0 != null && w == this.Foe0.Walker) { return this.FoeTeam; }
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
    public RiderSpec Spec; public RiderWalker W; public RiderParts Parts;
    public float Hp; public float Shield; public bool Dead;
  }

  private readonly List<TargetInfo> TargetsScratch = new();

  // The active-target pick, shared by the HUD readout,
  // the target frame and the allies' AttackTarget order.
  // A live pick stands (the owner's Tab choice included);
  // an empty or dead pick is replaced by the NEAREST
  // living foe (owner, 2026-11-23: list order made the
  // mission's far anchor rider the standing target, so
  // TARGET RANGE read ~1.49 km from spawn to summit
  // whatever stood in front of him, and every kill
  // snapped it back there).
  private int PickTargetIdx(List<TargetInfo> foes)
  {
    if (this.TargetIdx >= 0 && this.TargetIdx < foes.Count && !foes[this.TargetIdx].Dead)
    {
      return this.TargetIdx;
    }

    int best = -1; float bestD = float.MaxValue;
    for (int i = 0; i < foes.Count; i++)
    {
      if (foes[i].Dead || foes[i].W == null)
      {
        continue;
      }

      float d = new Vector2(foes[i].W.RootPos.X - this.Player.RootPos.X,
                                  foes[i].W.RootPos.Z - this.Player.RootPos.Z).LengthSquared();
      if (d < bestD) { bestD = d; best = i; }
    }
    this.TargetIdx = best >= 0 ? best : 0;
    return this.TargetIdx;
  }

  private List<TargetInfo> OpposingTargets()
  {
    var list = this.TargetsScratch;
    list.Clear();
    list.Add(new TargetInfo
    {
      Spec = this.EnemySpec,
      W = this.Enemy,
      Parts = this.PartsEnemy,
      Hp = this.HpEnemy,
      Shield = this.ShieldEnemy,
      Dead = this.EnemyDead
    });
    if (this.Foe0 != null)
    {
      list.Add(new TargetInfo
      {
        Spec = this.Foe0.Spec,
        W = this.Foe0.Walker,
        Parts = this.Foe0.Parts,
        Hp = this.Foe0.Hp,
        Shield = this.Foe0.Shield,
        Dead = this.Foe0.Dead
      });
    }
    // Hostile NPC records: the tournament bracket's riders,
    // and in missions the Ascent's guard groups (the only
    // Team-1 records a mission fields).
    foreach (var a in this.Allies)
    {
      if (a.Team == 0)
      {
        continue;
      }

      list.Add(new TargetInfo { Spec = a.Spec, W = a.Walker, Parts = a.Parts, Hp = a.Hp, Shield = a.Shield, Dead = a.Dead });
    }
    return list;
  }

  // The harness modes stage their own calibrated fields; the
  // team exists only in the live game.
  private bool AnyHarness => this.Test || this.WeaponsTest || this.BreakTest || this.TerrainTest
      || this.PhotoTest || this.MissionTest || this.FfaTest || this.LrmProbe || this.ViewShot || this.PointTest
      || this.BrakeTest || this.LongshotTest || this.RangeTest || this.GrassShot
      || this.BoomShot || this.LagCheck || this.FlipbookTest || this.GaitShot || this.DeathShot || this.LeaveShot;

  private static string RoleForSlot(int slot) => Roles.AllyPrefix + slot;

  private Ally AllyOf(RiderWalker w) => this.Allies.Find(a => a.Walker == w);
  private Ally AllyOfParts(RiderParts p) => this.Allies.Find(a => a.Parts == p);
  private Ally AllyByRole(string role) =>
      role != null && role.StartsWith(Roles.AllyPrefix, StringComparison.Ordinal) ? this.Allies.Find(a => a.Role == role) : null;
  private Ally AllyBySlot(int slot) => this.Allies.Find(a => a.Slot == slot);

  // The whole player team, leader first: the driven rider
  // plus every NPC teammate record (dead or alive).
  private IEnumerable<(RiderWalker W, RiderSpec Spec, float Hp, float Shield, bool Dead, int Slot)> TeamMembers()
  {
    yield return (this.Player, this.PlayerSpec, this.HpPlayer, this.ShieldPlayer, this.PlayerDead, this.LeaderSlot);
    foreach (var a in this.Allies.Where(a => a.Team == 0).OrderBy(a => a.Slot))
    {
      yield return (a.Walker, a.Spec, a.Hp, a.Shield, a.Dead, a.Slot);
    }
  }

  private bool TeamAlive => !this.PlayerDead || this.Allies.Any(a => !a.Dead && a.Team == 0);

  // The living team rider nearest a point - the defenders'
  // engagement reference (a solo team resolves to the player,
  // the pre-teams behaviour exactly).
  private RiderWalker NearestTeamWalker(Vector3 from)
  {
    RiderWalker best = null;
    float bd = float.MaxValue;
    if (!this.PlayerDead)
    {
      best = this.Player;
      bd = from.DistanceSquaredTo(this.Player.RootPos);
    }
    foreach (var a in this.Allies)
    {
      // TEAM FILTER (owner reports, 2026-11-23): this
      // scan once took every record in Allies - but the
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
      return this.PartsPlayer;
    }

    if (id == Roles.Foe && this.Foe0 != null)
    {
      return this.Foe0.Parts;
    }

    var a = this.AllyByRole(id);
    if (a != null)
    {
      return a.Parts;
    }

    return this.PartsEnemy;
  }

  private RiderWalker WalkerForRole(string id)
  {
    if (id == Roles.Player)
    {
      return this.Player;
    }

    if (id == Roles.Foe && this.Foe0 != null)
    {
      return this.Foe0.Walker;
    }

    var a = this.AllyByRole(id);
    return a != null ? a.Walker : this.Enemy;
  }

  // One NPC record, fully built: walker, parts registry,
  // pool, and the lab loadout's ballistic weapon for the
  // shared AI gunnery - the same rule the foe fights by.
}
