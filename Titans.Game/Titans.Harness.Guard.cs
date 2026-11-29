using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateGuardProbe(float dt)
  {
    // The harness dispatch replaces the live sim block, so
    // step the guard AI here (no harness ever needed it
    // before this probe existed).
    this.UpdateGuardAI(dt);
    this._gpT += dt;
    if (this._gpPhase == GuardPhase.Stage && this._gpT > GpStageSeconds)
    {
      foreach (var a in this._allies)
      {
        if (a.Guard && !a.Dead && this._gpGuard == null)
        {
          this._gpGuard = a;
        }

        if (!a.Guard && a.Team == 0 && !a.Dead && this._gpMate == null)
        {
          this._gpMate = a;
        }
      }
      if (this._gpGuard == null) { Dbg.Print("GUARDPROBE no guard staged"); this.GetTree().Quit(1); return; }
      this._hpPlayer = InvulnerableHp;
      var spot = this._gpGuard.GuardHome + new Vector3(GpPlayerSpotOffsetX, 0f, 0f);
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this._player.Teleport(spot, -Mathf.Pi / 2f);
      this._gpShots0 = this._allyShots;
      Dbg.Print($"GUARDPROBE guard={this._gpGuard.Role} home={this._gpGuard.GuardHome} mate={(this._gpMate != null ? this._gpMate.Role : "none")}");
      this._gpPhase = GuardPhase.PlayerTarget; this._gpT = 0f;
    }
    else if (this._gpPhase == GuardPhase.PlayerTarget && this._gpT > GpObserveSeconds)
    {
      var nearW = this.NearestTeamWalker(this._gpGuard.Walker.RootPos);
      Dbg.Print($"GUARDPROBE t4 target={(this._gpGuard.TargetW != null ? this.TagOf(this._gpGuard.TargetW) : "none")} "
        + $"engaged={this._gpGuard.Engaged} guardShots={this._allyShots - this._gpShots0} playerPos={this._player.RootPos} "
        + $"guardPos={this._gpGuard.Walker.RootPos} dist={this._gpGuard.Walker.RootPos.DistanceTo(this._player.RootPos):F0} "
        + $"nearTeam={(nearW != null ? this.TagOf(nearW) : "null")} tickReady={this.TickReady(this._gpGuard.Walker)} isMission={WorldConfig.IsMission}");
      if (this._gpMate != null)
      {
        var spot = this._gpGuard.GuardHome + new Vector3(GpMateSpotOffsetX, 0f, 0f);
        spot.Y = Main.HeightAt(spot.X, spot.Z);
        this._gpMate.Walker.Teleport(spot, Mathf.Pi / 2f);
      }
      this._gpPhase = GuardPhase.MateTarget; this._gpT = 0f;
    }
    else if (this._gpPhase == GuardPhase.MateTarget && this._gpT > GpObserveSeconds)
    {
      Dbg.Print($"GUARDPROBE t8 target={(this._gpGuard.TargetW != null ? this.TagOf(this._gpGuard.TargetW) : "none")} engaged={this._gpGuard.Engaged}"
        + $" guardShots={this._allyShots - this._gpShots0}");
      // Detection phases (owner, 2026-11-25): a SECOND
      // guard, never engaged - stage the player close
      // but behind terrain and expect NO engagement;
      // then land a player hit on it and expect the
      // alert to engage it sight unseen.
      foreach (var a in this._allies)
      {
        if (a.Guard && !a.Dead && a != this._gpGuard && this._gpGuard2 == null)
        {
          this._gpGuard2 = a;
        }
      }

      if (this._gpGuard2 == null) { Dbg.Print("GUARDPROBE no second guard"); this.GetTree().Quit(1); return; }
      var home2 = this._gpGuard2.GuardHome;
      var gChest = this._gpGuard2.Walker.RootPos + Vector3.Up * GpChestHeight;
      Vector3 spot = Vector3.Zero; bool found = false;
      foreach (float r in GpSpotRadii)
      {
        for (int k = 0; k < GpSpotRingSteps && !found; k++)
        {
          float ang = k * Mathf.Tau / GpSpotRingSteps;
          var cand = home2 + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
          cand.Y = Main.HeightAt(cand.X, cand.Z);
          var pChest = cand + Vector3.Up * GpChestHeight;
          bool blocked = false;
          int steps = Mathf.Max(2, (int)(gChest.DistanceTo(pChest) / GpLosStepSize));
          for (int i = 1; i < steps; i++)
          {
            var p = gChest.Lerp(pChest, (float)i / steps);
            if (Main.HeightAt(p.X, p.Z) > p.Y - GpLosClearance) { blocked = true; break; }
          }
          if (blocked) { spot = cand; found = true; }
        }
        if (found)
        {
          break;
        }
      }
      if (!found) { Dbg.Print("GUARDPROBE no blocked spot found near guard2"); this.GetTree().Quit(1); return; }
      this._gpGuard2.Engaged = false; this._gpGuard2.Alerted = false;
      this._player.Teleport(spot, 0f);
      Dbg.Print($"GUARDPROBE los-stage guard2={this._gpGuard2.Role} spot={spot} dist={this._gpGuard2.Walker.RootPos.DistanceTo(spot):F0}"
        + $" losClear={HasLineOfSight(this._gpGuard2.Walker, this._player)}");
      this._gpPhase = GuardPhase.BlockedStage; this._gpT = 0f;
    }
    else if (this._gpPhase == GuardPhase.BlockedStage && this._gpT > GpBlockedSeconds)
    {
      this.GuardBlockedStage();
    }
    else if (this._gpPhase == GuardPhase.AlertCheck && this._gpT > GpAlertSeconds)
    {
      Dbg.Print($"GUARDPROBE los-alerted engaged={this._gpGuard2.Engaged} "
        + $"target={(this._gpGuard2.TargetW != null ? this.TagOf(this._gpGuard2.TargetW) : "none")} (expect True/player)");
      Dbg.Print("GUARDPROBE DONE");
      this.GetTree().Quit(0);
    }
  }

  private void GuardBlockedStage()
  {
    Dbg.Print($"GUARDPROBE los-blocked engaged={this._gpGuard2.Engaged} "
      + $"target={(this._gpGuard2.TargetW != null ? this.TagOf(this._gpGuard2.TargetW) : "none")} (expect False/none)");
    var hit = new HitModel.Result
    {
      Hit = true,
      T = 1f,
      Point = this._gpGuard2.Walker.RootPos + Vector3.Up * GpChestHeight,
      Target = this._gpGuard2.Role,
      Zone = HitZone.Torso,
      ZoneFrac = GpAlertZoneFrac,
      Part = PartId.None
    };
    this.ApplyDamage(this._gpGuard2.Walker, GpAlertDamage, hit, Roles.Player, "cannon");
    Dbg.Print($"GUARDPROBE alert-applied alerted={this._gpGuard2.Alerted} (expect True)");
    this._gpPhase = GuardPhase.AlertCheck; this._gpT = 0f;
  }

  private void UpdateDebrisProbe(float dt)
  {
    this._dbT += dt;
    if (this._dbPhase == DebrisPhase.FindSlope && this._dbT > DbStageSeconds)
    {
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id); this.ApplyLoadout();
      this._camMode = CamMode.Chase;
      // Find the steepest ground on the map (the pad
      // fan only found flattened site ground, ~12 deg -
      // the slope conform never engaged there).
      Vector3 best = PadWorld(0); float bestSlope = 0f;
      for (float gx = -DbScanBound; gx <= DbScanBound; gx += DbScanStep)
      {
        for (float gz = -DbScanBound; gz <= DbScanBound; gz += DbScanStep)
        {
          float sl = Mathf.Abs(Main.HeightAt(gx + DbSlopeProbeOffset, gz) - Main.HeightAt(gx - DbSlopeProbeOffset, gz))
                   + Mathf.Abs(Main.HeightAt(gx, gz + DbSlopeProbeOffset) - Main.HeightAt(gx, gz - DbSlopeProbeOffset));
          if (sl > bestSlope) { bestSlope = sl; best = new Vector3(gx, Main.HeightAt(gx, gz), gz); }
        }
      }

      this._player.Teleport(best, 0f);
      this._hpPlayer = InvulnerableHp; this._hpEnemy = InvulnerableHp;
      Dbg.Print($"DEBRISPROBE staged at {best} slopeMetric={bestSlope:F1}");
      this._dbPhase = DebrisPhase.BreakParts; this._dbT = 0f;
    }
    else if (this._dbPhase == DebrisPhase.BreakParts && this._dbT > DbBreakSeconds)
    {
      this._partsPlayer.DamagePart(PartId.ArmL, DbBreakDamage);
      if (this._partsPlayer.Has(PartId.Gun))
      {
        this._partsPlayer.DamagePart(PartId.Gun, DbBreakDamage);
      }

      this._partsPlayer.DamagePart(PartId.LegL, DbBreakDamage);
      this._partsPlayer.DumpDebris(DumpTagAtBreak);
      this._dbPhase = DebrisPhase.WalkAway; this._dbT = 0f;
    }
    else if (this._dbPhase == DebrisPhase.WalkAway)
    {
      this._player.SetDrive(0f, DbWalkDriveSpeed); // walk away from the wreck site
      if (this._dbT > DbWalkSeconds)
      {
        this._player.SetDrive(0f, 0f);
        this._partsPlayer.DumpDebris(DumpTagAfterWalk);
        this.QueueCapture(ProofDir + "debris_probe.png", CaptureTags.Debris, CamMode.Chase);
        this._dbPhase = DebrisPhase.Finish; this._dbT = 0f;
      }
    }
    else if (this._dbPhase == DebrisPhase.Finish && this._dbT > DbFinishSeconds)
    {
      Dbg.Print("DEBRISPROBE DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdatePpcProbe(float dt)
  {
    this._ppcT += dt;
    this._player.SetDrive(this._playerYaw, 0f);
    if (this._ppcPhase == PpcPhase.StageRack && this._ppcT > PpcStageSeconds)
    {
      this._camMode = CamMode.Chase;
      // Stage a rider whose rack HAS a PPC (the mission
      // default player's longest energy reach is the Large
      // Laser's 750 - staging his lane proved nothing).
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id); this.ApplyLoadout();
      float rackMax = 0f; foreach (var g in this._gunsEnergy)
      {
        rackMax = Mathf.Max(rackMax, g.Def.Range);
      }

      Dbg.Print($"PPCCPROBE rack: energyMax={rackMax:F0} (PPC fitted: {rackMax >= PpcRequiredRange})");
      if (rackMax < PpcRequiredRange) { Dbg.Err("PPCCPROBE FAIL: staged rack has no PPC"); this.GetTree().Quit(1); return; }
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this._player.Teleport(home, 0f);
      this._hpPlayer = InvulnerableHp; this._hpEnemy = InvulnerableHp;
      this._ppcPhase = PpcPhase.FindLane; this._ppcT = 0f; this._ppcTry = 0;
    }
    else if (this._ppcPhase == PpcPhase.FindLane)
    {
      float ang = this._ppcTry * Mathf.DegToRad(PpcLaneStepDegrees);
      var dirE = new Vector3(0f, 0f, -1f).Rotated(Vector3.Up, ang);
      var spot = this._player.RootPos + dirE * PpcLaneDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this._enemy.Teleport(spot, RiderWalker.YawOf(-dirE));
      this.AimAxisAt(this._enemy.RootPos + Vector3.Up * PpcAimHeight);
      var cast = this._hit.Ray(this._cam.GlobalPosition, this.AimDirWorld(), PpcRequiredRange, Roles.Player);
      if (!cast.Hit || cast.Target != Roles.Enemy)
      {
        if (++this._ppcTry > PpcMaxTries) { Dbg.Err("PPCCPROBE FAIL: no clear 910u lane found for staging"); this.GetTree().Quit(1); }
        this._ppcT = 0f;
        return;
      }
      this._ppcCastT = cast.T;
      this._ppcHp0 = this._hpEnemy;
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"PPCCPROBE fired: laneTry={this._ppcTry} castT={cast.T:F1} playerToEnemy={this._player.RootPos.DistanceTo(this._enemy.RootPos):F1}"
        + $" enemyHp={this._ppcHp0:F0}");
      this._ppcPhase = PpcPhase.CheckDamage; this._ppcT = 0f;
    }
    else if (this._ppcPhase == PpcPhase.CheckDamage && this._ppcT > PpcCheckSeconds)
    {
      if (this._hpEnemy < this._ppcHp0 - PpcHpTolerance)
      {
        Dbg.Print($"PPCCPROBE PASS: PPC damaged the enemy at castT={this._ppcCastT:F1} (hp {this._ppcHp0:F0} -> {this._hpEnemy:F0})");
      }
      else
      {
        Dbg.Err($"PPCCPROBE FAIL: no damage at castT={this._ppcCastT:F1} (hp {this._ppcHp0:F0} -> {this._hpEnemy:F0})");
      }

      this.GetTree().Quit(this._hpEnemy < this._ppcHp0 - PpcHpTolerance ? 0 : 1);
    }
  }

}
