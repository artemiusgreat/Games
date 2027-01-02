using Godot;
using System.Collections.Generic;
using Titans.Core;
using Titans.Definitions;

namespace Titans;

// Titans module: the OTHER brains - Ascent guard duty and
// the tournament bracket. Split from Titans.TeamAi.cs
// (2026-12-06): the leader's orders outgrew that file's
// line cap; these riders take no orders from the leader.
public partial class Titans
{
  // Ascent guard duty (owner, 2026-11-20): the defenders'
  // own rule, per site - patrol the home disc, engage the
  // nearest team rider inside AggroRange, break off past
  // LeashRange (GuardGate is the seats' latch). This is what
  // makes the valley non-linear: a village the player never
  // approaches never leaves its patrol, and one he slips
  // past lets him go at the leash line.
  // Phase 3b (owner, 2026-12-09): a guard's hostility
  // follows its camp's standing with the player. A rogue
  // camp (House.None) never turns hostile; a house camp
  // turns hostile only when the standing with that house
  // is negative; the mission objective is always hostile
  // (the contract is to take it); and a guard the player
  // has HIT is hostile (alerted) whatever its camp -
  // shooting a friendly outpost's guard makes it fight.
  private static bool IsGuardHostile(Ally a)
  {
    if (a.Alerted)
    {
      return true;
    }

    if (a.Objective)
    {
      return true;
    }

    if (a.House == House.None)
    {
      return false;
    }

    return !Reputation.IsWelcome(a.House);
  }

  private void UpdateGuardAI(float dt)
  {
    if (!WorldConfig.IsMission)
    {
      return;
    }

    float dtFrame = dt;
    foreach (var a in this.Allies)
    {
      if (!a.Guard)
      {
        continue;
      }

      if (!this.TickReady(a.Walker))
      {
        continue;
      }

      dt = this.TickDt(a.Walker, dtFrame);
      if (a.Dead) { a.Walker.SetDrive(a.Yaw, 0f); a.TargetW = null; continue; }
      if (!Titans.IsGuardHostile(a) || !this.GuardGate(a.Walker, ref a.Engaged, a.Alerted))
      {
        a.TargetW = null;
        this.GuardIdleAtPost(a, dt);
        continue;
      }
      var tgt = this.NearestTeamWalker(a.Walker.RootPos) ?? this.Player;
      if (tgt != a.TargetW)
      {
        Dbg.Print($"GUARD {a.Role} target -> {this.TagOf(tgt)}");
      }

      a.TargetW = tgt;
      float pace = PaceFor(a.Spec, a.Walker.RootPos.DistanceTo(tgt.RootPos));
      UpdateFoeMovement(a.Walker, a.Parts, a.Spec, pace,
                ref a.Yaw, ref a.OrbitDir, ref a.OrbitTimer, ref a.Detour, tgt, dt);
      if ((a.Weapon == null || a.Weapon.Ready) && EnsureBallistic(a))
      {
        this.UpdateFoeGunnery(a.Walker, a.Parts, a.DefBallistic, a.BallisticSlot,
                    a.Role, this.TagOf(tgt), tgt, this.VelOf(tgt),
                    a.Weapon?.Class ?? a.Spec.Class, () => { a.Weapon?.StartCooldown(); this.AllyShots++; });
      }
    }
  }

  private const float GuardPostArriveDist = 2.5f;
  private const float GuardScanAmplitude = 0.65f;
  private const float GuardScanRate = 0.35f;

  // Idle guard (owner, 2027-01-02): stay still at the
  // evenly spread post, only the torso rotating to
  // check the surroundings. A guard displaced by
  // combat walks back to its post first. Hostile
  // combat behaviour is unchanged.
  private void GuardIdleAtPost(Ally a, float dt)
  {
    var to = a.GuardPost - a.Walker.RootPos;
    to.Y = 0f;
    if (to.Length() > GuardPostArriveDist)
    {
      a.Walker.TorsoTwist = 0f;
      float yawTo = RiderWalker.YawOf(to.Normalized());
      float desiredYaw = yawTo;
      if (Titans.TryDetourYaw(a.Walker, a.Spec, a.GuardPost, ref a.Detour, dt, out float detourYaw))
      {
        desiredYaw = detourYaw;
      }
      var cmd = Titans.AiDriveCommand(desiredYaw, a.Yaw,
        Mathf.Min(a.Spec.MaxSpeed, EnemyMaxSpeed), a.Spec.MaxSpeed, yawTo, dt);
      a.Yaw = Titans.ApplyDriveCommand(a.Walker, a.Parts, a.Spec, cmd, dt,
        NpcTurnRate, legScaledTurn: false, torsoHeadLag: true, applyTorso: true);
      return;
    }
    a.Yaw = a.GuardPostYaw;
    a.Walker.SetDrive(a.GuardPostYaw, 0f);
    a.Walker.TorsoTwist = Mathf.Sin(this.CombatClock * GuardScanRate + a.GuardScanPhase) * GuardScanAmplitude;
  }

  private int BracketShots;

  // Tournament hostile NPCs (Stage D3c): the seats' own
  // game with no leader to follow - PickTarget chooses the
  // nearest rider of another team (a teammate is never
  // picked), the shared range game closes on it, and the
  // shared cannon gunnery fires the record's ballistic
  // weapon, exactly as a seat fights.
  private void UpdateBracketAI(float dt)
  {
    if (WorldConfig.IsMission)
    {
      return;
    }

    foreach (var a in this.Allies)
    {
      if (a.Team == 0 || a.Walker == null)
      {
        continue;
      }

      if (a.Dead) { a.Walker.SetDrive(a.Yaw, 0f); a.TargetW = null; continue; }
      var (tgt, _, _) = this.PickTarget(a.Walker, a.TargetW, ref a.ThinkT, dt);
      a.TargetW = tgt;
      if (tgt == null) { a.Walker.SetDrive(a.Yaw, 0f); continue; }
      float pace = PaceFor(a.Spec, a.Walker.RootPos.DistanceTo(tgt.RootPos));
      UpdateFoeMovement(a.Walker, a.Parts, a.Spec, pace,
                ref a.Yaw, ref a.OrbitDir, ref a.OrbitTimer, ref a.Detour, tgt, dt);
      if ((a.Weapon == null || a.Weapon.Ready) && EnsureBallistic(a))
      {
        this.UpdateFoeGunnery(a.Walker, a.Parts, a.DefBallistic, a.BallisticSlot,
                    a.Role, this.TagOf(tgt), tgt, this.VelOf(tgt),
                    a.Weapon?.Class ?? a.Spec.Class, () => { a.Weapon?.StartCooldown(); this.BracketShots++; });
      }
    }
  }
}
