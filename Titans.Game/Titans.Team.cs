using Godot;
using Titans.Core;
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
  private bool _missionWon;     // the outcome _missionDone carries (set on the win branch only)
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
}
