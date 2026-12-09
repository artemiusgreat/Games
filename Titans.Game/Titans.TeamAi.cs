using Godot;
using System.Collections.Generic;
using Titans.Core;

namespace Titans;

// Titans module: the NPC teammates' brain and the leader's
// orders (owner, teams stage step 5). Allies run the SAME
// range game and cannon gunnery as the AI foes - no second AI
// framework; the team order only decides WHAT they engage and
// where they stand when there is nothing to engage:
//
//   SHIFT+1 Follow me          - the default state: hold
//                                formation on the leader, run
//                                to the station when needed,
//                                engage only what closes within
//                                260u of the ally itself
//   SHIFT+2 Attack my target   - run to the leader's
//                                Tab-selected enemy and focus
//                                it, nothing else; when it is
//                                destroyed, back to SHIFT+1
//   SHIFT+3 Attack closest     - triggered by a foe closing
//     enemy                      within SHIFT+1's range of an
//                                ally; the team fights until
//                                that range is clear, then
//                                back to SHIFT+1
//   SHIFT+4 Stop               - continuous: no movement, no
//                                fire, no range trigger, never
//                                falls back
//   SHIFT+5 Protect my         - guard the active companion:
//     companion                  engage what closes within
//                                SHIFT+1's range OF THE
//                                COMPANION; stands until the
//                                companion is killed, then
//                                back to SHIFT+1
//
// With no enemy in reach, allies fall back to a loose
// formation behind the leader and march at full chassis speed
// to keep up on the big map (PaceFor, the defenders' rule).
// Movement under an explicit order is RUN, not walk (owner,
// 2026-12-06): travelling to a station or advancing on the
// ordered target goes at the run gait; only the tactical
// range game itself (orbit / retreat) keeps its paces.
// The standing order before any key is pressed is SHIFT+1's
// (owner's ruling, 2026-11-14 evening - supersedes the same
// day's Attack-my-target default: the default is Follow me).
public partial class Titans
{
  private enum TeamOrder { Follow, AttackTarget, AttackNearby, ProtectCompanion, Hold }

  // The orders' engagement reach (owner, teams stage;
  // unified 2026-12-06): ONE trigger range - Follow
  // engages what closes within it of the ally itself,
  // Attack closest is triggered by it, and Protect
  // measures it from the companion.
  private const float FollowEngageRange = 150f; // tightened by the owner (2026-12-07): the team reacts only to what is close to the leader

  // Follow formation (FormationPoint / MoveToward): the
  // echelon's lateral spread and depth behind the leader,
  // and the approach stop distance.
  private const float FormationSideOffset = 17f;
  private const float FormationBackOffset = 20f;
  private const float FormationBackOffsetRear = 31f; // the third follower rides deeper
  private const float FormationStopDist = 7f;

  private TeamOrder CurrentTeamOrder = TeamOrder.Follow;
  private int AllyShots; // harness counter (the team test reads it)

  private void SetTeamOrder(TeamOrder o, bool voiced = true)
  {
    if (o != TeamOrder.AttackTarget) { this.OrderedTargetW = null; }
    if (o != TeamOrder.AttackNearby) { this.AttackNearbyHot = false; }
    if (o != TeamOrder.ProtectCompanion) { this.BoundCompanion = null; }
    this.CurrentTeamOrder = o;
    Dbg.Print($"TEAM order={o}");
    // The voice clip is for the player's own orders only
    // (owner, 2026-12-07): an automatic fallback to Follow
    // me is silent - the feed line likewise only ever
    // names orders the player actually gave (Player.cs).
    if (voiced)
    {
      this.AnnounceOrder(o);
    }
  }

  // The active companion (owner, 2026-11-23): CTRL+TAB
  // cycles the player's chosen teammate, and SHIFT+5's
  // protect order anchors on him. Defaults to the first
  // living teammate; village guards never count - they
  // hold their posts, not the player's wing.
  private Ally Companion;

  // The specific rider the AttackTarget order is bound to
  // (see the order resolution in UpdateAlliesAI).
  private RiderWalker OrderedTargetW;

  // AttackClosest's latch: the order has been triggered
  // and stands until its range is clear.
  private bool AttackNearbyHot;

  // The companion the Protect order is anchored on.
  private Ally BoundCompanion;

  private List<Ally> CompanionList()
  {
    var list = new List<Ally>();
    foreach (var a in this.Allies)
    {
      if (a.Team == 0 && !a.Guard && a.Walker != null)
      {
        list.Add(a);
      }
    }

    return list;
  }

  private Ally ActiveCompanion()
  {
    var list = this.CompanionList();
    if (this.Companion != null && !this.Companion.Dead && list.Contains(this.Companion))
    {
      return this.Companion;
    }

    foreach (var a in list)
    {
      if (!a.Dead) { this.Companion = a; return a; }
    }

    return null;
  }

  private void CycleCompanion()
  {
    var living = this.CompanionList().FindAll(a => !a.Dead);
    if (living.Count == 0)
    {
      return;
    }

    var cur = this.ActiveCompanion();
    int i = cur == null ? -1 : living.IndexOf(cur);
    this.Companion = living[(i + 1) % living.Count];
    this.AddFeed("COMPANION: " + this.Companion.Spec.Name.ToUpperInvariant());
  }

  // The companion an order anchors on: the Protect
  // order's bound companion while he stands, else the
  // active companion of the moment.
  private Ally OrderCompanion()
  {
    return this.BoundCompanion != null && !this.BoundCompanion.Dead
      ? this.BoundCompanion : this.ActiveCompanion();
  }

  // Where the protect order anchors: the bound companion,
  // or the player himself when no companion is standing.
  private Vector3 ProtectAnchor()
  {
    var c = this.OrderCompanion();
    return c != null ? c.Walker.RootPos : this.Player.RootPos;
  }

  // The leader's Tab-selected enemy (the HUD's one active
  // target), or null when it is down.
  private RiderWalker ActiveTargetWalker()
  {
    var list = this.OpposingTargets();
    if (list.Count == 0)
    {
      return null;
    }

    var t = list[this.PickTargetIdx(list)];
    return t.Dead ? null : t.W;
  }

  // A walker's death as the targeting lists see it (the
  // duel seat, the FFA seat, the guard/bracket records).
  // A walker no longer listed counts as dead: a removed
  // target ends the order bound to it.
  private bool WalkerDead(RiderWalker w)
  {
    foreach (var t in this.OpposingTargets())
    {
      if (t.W == w)
      {
        return t.Dead;
      }
    }

    return true;
  }

  // The AttackClosest trigger zone (owner, 2026-12-07):
  // a living foe inside Follow's engage range of the
  // LEADER. Every order's engagement range is measured
  // from the player's rider, so a leader standing far
  // from the fight has a quiet zone - his team disengages
  // and comes to him instead of fighting on where it is.
  private bool AnyFoeInOrderRange() =>
    this.Player != null && this.NearestEnemyWalker(this.Player.RootPos, FollowEngageRange) != null;

  private RiderWalker NearestEnemyWalker(Vector3 from, float maxDist)
  {
    RiderWalker best = null;
    float bd = maxDist * maxDist;
    foreach (var t in this.OpposingTargets())
    {
      if (t.Dead || t.W == null)
      {
        continue;
      }

      // Phase 3b (owner, 2026-12-09): a guard that is not
      // hostile - a rogue camp, or a house camp the player
      // stands well with - is not an enemy, so the team
      // must not open fire on it on its own. An explicit
      // AttackTarget order can still bind to it; that path
      // does not use this picker.
      if (this.AllyOf(t.W) is { } ga && ga.Guard && !Titans.IsGuardHostile(ga))
      {
        continue;
      }

      float d = from.DistanceSquaredTo(t.W.RootPos);
      if (d < bd) { bd = d; best = t.W; }
    }
    return best;
  }

  // The nearest hostile guard currently engaging the
  // player (owner, 2026-12-09): an attack on the leader
  // is answered even beyond Follow's engage range. A
  // guard only holds a target while hostile and gated,
  // so this is exactly "an attacker". Null when no guard
  // is engaging the player.
  private RiderWalker AttackerOfPlayer()
  {
    if (this.Player == null)
    {
      return null;
    }

    RiderWalker best = null;
    float bd = float.MaxValue;
    foreach (var a in this.Allies)
    {
      if (!a.Guard || a.Dead || a.Team == 0 || !Titans.IsGuardHostile(a) || a.TargetW != this.Player)
      {
        continue;
      }

      float d = this.Player.RootPos.DistanceSquaredTo(a.Walker.RootPos);
      if (d < bd) { bd = d; best = a.Walker; }
    }
    return best;
  }

  // The ally's station when it is not engaging: a loose
  // echelon behind the leader, spread by team position.
  // Widened 2026-11-18 (owner): more minimum distance
  // between all riders of the team under Follow me -
  // leader to follower ~26-31u, follower to follower
  // ~34u (was ~17-22u / 22u).
  private Vector3 FormationPoint(Ally a)
  {
    var f = new Vector3(-Mathf.Sin(this.PlayerYaw), 0f, -Mathf.Cos(this.PlayerYaw)); // leader forward
    var r = new Vector3(-f.Z, 0f, f.X);                                       // leader right
    int idx = this.Allies.IndexOf(a);
    float side = 0f;
    if (idx == 0) { side = -FormationSideOffset; }
    else if (idx == 1) { side = FormationSideOffset; }
    float back = idx == 2 ? FormationBackOffsetRear : FormationBackOffset;
    return this.Player.RootPos + r * side - f * back;
  }

  // Walk to a point and stop there - the patrol steering
  // idiom (turn-clamped heading, torso on the walk bearing).
  private void MoveToward(Ally a, Vector3 point, float dt)
  {
    var w = a.Walker;
    var to = new Vector3(point.X - w.RootPos.X, 0f, point.Z - w.RootPos.Z);
    float dist = to.Length();
    if (dist < FormationStopDist)
    {
      Titans.ApplyDriveCommand(w, a.Parts, a.Spec, RiderCommand.Neutral, dt,
          NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: false);
      return;
    }
    float yawTo = RiderWalker.YawOf(to.Normalized());
    // Movement under an explicit order is RUN (owner,
    // 2026-12-06; supersedes the 2026-12-05 rule that the
    // team runs only when the player runs): a teammate
    // travelling to its station runs, never walks. Full
    // walk throttle with the run flag set - the shared
    // drive applies RunFactor, the leader's own x3.
    bool run = true;
    float pace = a.Spec.MaxSpeed;
    // Hold the universal separation (owner, 2026-11-15):
    // never steer into another rider's space, the leader's
    // above all - the formation stop radius alone let a
    // follower end its approach inside the leader's
    // separation and grind against the collision pass.
    // When the way to the station is blocked, sidestep
    // around the rider at the boundary instead of halting
    // nose-first: the station may lie straight past him.
    const float SidestepAngle = 1.35f; // yaw offset tried on each side when the way ahead is blocked
    // The sidestep used to SNAP the legs yaw to the offset
    // in one tick; on the command path (step 3, phase 4d)
    // the offset names the desired yaw and the shared
    // steering clamp arcs the legs onto it - the avoidance
    // is the same, the turn is the standard NPC turn.
    float desiredYaw = yawTo;
    float turnedYaw = a.Yaw + DriveMath.TurnStep(
        DriveMath.TurnAxisToward(yawTo, a.Yaw, NpcTurnRate, dt), NpcTurnRate, 1f, dt);
    if (this.RiderAhead(w, turnedYaw))
    {
      if (!this.RiderAhead(w, turnedYaw + SidestepAngle)) { desiredYaw = yawTo + SidestepAngle; }
      else if (!this.RiderAhead(w, turnedYaw - SidestepAngle)) { desiredYaw = yawTo - SidestepAngle; }
      else
      {
        pace = 0f;
      }
    }
    var cmd = Titans.AiDriveCommand(desiredYaw, a.Yaw, pace, a.Spec.MaxSpeed, yawTo, dt, run);
    a.Yaw = Titans.ApplyDriveCommand(w, a.Parts, a.Spec, cmd, dt,
        NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: true);
  }

  // The bounded orders' bookkeeping (owner, 2026-12-06):
  // AttackTarget binds to a specific rider, AttackClosest
  // latches on its trigger range, Protect anchors on a
  // specific companion - and each falls back to Follow
  // me on its own when its bound object is gone. Called
  // once per frame from UpdateAlliesAI, ahead of the
  // ally loop; every branch is idempotent.
  private void ResolveBoundedOrders()
  {
    // Attack my target is a bounded order (owner,
    // 2026-12-06): the team focuses the leader's active
    // target and nothing else, and when that rider is
    // destroyed the order falls back to Follow me on
    // its own - the team never flows onto the next foe
    // by itself. The HUD pick auto-advances on a kill,
    // so the binding is to the specific rider: a
    // different live pick while the bound rider stands
    // means the leader tabbed to a new target - rebind;
    // a dead bound rider ends the order.
    if (this.CurrentTeamOrder == TeamOrder.AttackTarget)
    {
      var at = this.ActiveTargetWalker();
      if (this.OrderedTargetW != null && this.WalkerDead(this.OrderedTargetW))
      {
        this.SetTeamOrder(TeamOrder.Follow, voiced: false);
      }
      else if (at != null && at != this.OrderedTargetW)
      {
        this.OrderedTargetW = at;
      }
    }

    if (this.CurrentTeamOrder == TeamOrder.AttackNearby)
    {
      // Attack closest enemy is a bounded order too
      // (owner, 2026-12-06): Follow's own range is the
      // trigger - a foe inside it of the LEADER latches
      // the order hot, the team fights until the range
      // is clear, then the order falls back to Follow
      // me on its own.
      if (this.AnyFoeInOrderRange())
      {
        this.AttackNearbyHot = true;
      }
      else if (this.AttackNearbyHot)
      {
        this.AttackNearbyHot = false;
        this.SetTeamOrder(TeamOrder.Follow, voiced: false);
      }
    }

    if (this.CurrentTeamOrder == TeamOrder.ProtectCompanion)
    {
      // Protect my companion is a bounded order (owner,
      // 2026-12-06): it stands until the companion it
      // anchors on is killed - then it falls back to
      // Follow me. A CTRL+TAB change re-anchors it; no
      // companion at all ends it at once.
      var ac = this.ActiveCompanion();
      if (this.BoundCompanion != null && this.BoundCompanion.Dead)
      {
        this.SetTeamOrder(TeamOrder.Follow, voiced: false);
      }
      else if (ac != null && ac != this.BoundCompanion)
      {
        this.BoundCompanion = ac;
      }
      else if (ac == null)
      {
        this.SetTeamOrder(TeamOrder.Follow, voiced: false);
      }
    }
  }

  private void UpdateAlliesAI(float dt)
  {
    if (this.Allies.Count == 0)
    {
      return;
    }

    // The bounded orders' bookkeeping is a property of
    // the order, not of any one ally's tick: it runs once
    // per frame, ahead of the loop, so a fallback lands
    // even when every ally is dead, dormant or leaderless.
    this.ResolveBoundedOrders();
    float dtFrame = dt;
    foreach (var a in this.Allies)
    {
      // Ascent dormancy: a distant rider ticks at 5 Hz
      // with its accumulated step, or not at all.
      if (!this.TickReady(a.Walker))
      {
        continue;
      }

      dt = this.TickDt(a.Walker, dtFrame);
      if (a.Dead) { a.Walker.SetDrive(a.Yaw, 0f); a.TargetW = null; continue; }
      // Ascent guards run their own duty brain below,
      // never the leader's orders.
      if (a.Guard)
      {
        continue;
      }
      // Tournament hostile records run the bracket brain
      // (Stage D3c), not the leader's orders.
      if (!WorldConfig.IsMission && a.Team != 0)
      {
        continue;
      }
      // No living leader to take orders from (the command
      // pass is pending or the team is wiped): hold still.
      if (this.PlayerDead) { a.Walker.SetDrive(a.Yaw, 0f); continue; }
      if (this.CurrentTeamOrder == TeamOrder.Hold)
      {
        a.Walker.SetDrive(a.Yaw, 0f);
        a.TargetW = null;
        continue;
      }
      // Defend the leader (owner, 2026-12-09): when a
      // hostile guard is engaging the player, the team
      // answers it even beyond Follow's engage range -
      // except on Follow me, where the player is
      // regrouping and the order overrides: the team comes
      // back instead of chasing a distant attacker. An
      // explicit AttackTarget order is the player's own
      // choice and is never overridden.
      RiderWalker tgt = this.CurrentTeamOrder switch
      {
        TeamOrder.AttackTarget => this.OrderedTargetW,
        TeamOrder.Follow => this.NearestEnemyWalker(this.Player.RootPos, FollowEngageRange),
        TeamOrder.ProtectCompanion => this.AttackerOfPlayer() ?? this.NearestEnemyWalker(this.ProtectAnchor(), FollowEngageRange),
        _ => this.AttackerOfPlayer() ?? this.NearestEnemyWalker(this.Player.RootPos, FollowEngageRange)
      };
      if (tgt != null)
      {
        a.TargetW = tgt;
        float pace = PaceFor(a.Spec, a.Walker.RootPos.DistanceTo(tgt.RootPos));
        UpdateFoeMovement(a.Walker, a.Parts, a.Spec, pace,
                    ref a.Yaw, ref a.OrbitDir, ref a.OrbitTimer, tgt, dt, runAdvance: true);
        if ((a.Weapon == null || a.Weapon.Ready) && EnsureBallistic(a))
        {
          this.UpdateFoeGunnery(a.Walker, a.Parts, a.DefBallistic, a.BallisticSlot,
                        a.Role, this.TagOf(tgt), tgt, this.VelOf(tgt),
                        a.Weapon?.Class ?? a.Spec.Class, () => { a.Weapon?.StartCooldown(); this.AllyShots++; });
        }
      }
      else
      {
        a.TargetW = null;
        // Under the protect order the formation itself
        // re-anchors on the companion, not the leader.
        var fp = this.FormationPoint(a);
        if (this.CurrentTeamOrder == TeamOrder.ProtectCompanion)
        {
          var c = this.OrderCompanion();
          if (c != null)
          {
            fp = c.Walker.RootPos + (fp - this.Player.RootPos);
          }
        }
        this.MoveToward(a, fp, dt);
      }
    }
  }
}
