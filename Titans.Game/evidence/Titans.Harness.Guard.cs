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
    this.GpT += dt;
    if (this.GpPhase == GuardPhase.Stage && this.GpT > GpStageSeconds)
    {
      foreach (var a in this.Allies)
      {
        if (a.Guard && !a.Dead && this.GpGuard == null)
        {
          this.GpGuard = a;
        }

        if (!a.Guard && a.Team == 0 && !a.Dead && this.GpMate == null)
        {
          this.GpMate = a;
        }
      }
      if (this.GpGuard == null) { Dbg.Print("GUARDPROBE no guard staged"); this.GetTree().Quit(1); return; }
      this.HpPlayer = InvulnerableHp;
      var spot = this.GpGuard.GuardHome + new Vector3(GpPlayerSpotOffsetX, 0f, 0f);
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this.Player.Teleport(spot, -Mathf.Pi / 2f);
      this.GpShots0 = this.AllyShots;
      Dbg.Print($"GUARDPROBE guard={this.GpGuard.Role} home={this.GpGuard.GuardHome} mate={(this.GpMate != null ? this.GpMate.Role : "none")}");
      this.GpPhase = GuardPhase.PlayerTarget; this.GpT = 0f;
    }
    else if (this.GpPhase == GuardPhase.PlayerTarget && this.GpT > GpObserveSeconds)
    {
      var nearW = this.NearestTeamWalker(this.GpGuard.Walker.RootPos);
      Dbg.Print($"GUARDPROBE t4 target={(this.GpGuard.TargetW != null ? this.TagOf(this.GpGuard.TargetW) : "none")} "
        + $"engaged={this.GpGuard.Engaged} guardShots={this.AllyShots - this.GpShots0} playerPos={this.Player.RootPos} "
        + $"guardPos={this.GpGuard.Walker.RootPos} dist={this.GpGuard.Walker.RootPos.DistanceTo(this.Player.RootPos):F0} "
        + $"nearTeam={(nearW != null ? this.TagOf(nearW) : "null")} tickReady={this.TickReady(this.GpGuard.Walker)} isMission={WorldConfig.IsMission}");
      if (this.GpMate != null)
      {
        var spot = this.GpGuard.GuardHome + new Vector3(GpMateSpotOffsetX, 0f, 0f);
        spot.Y = Main.HeightAt(spot.X, spot.Z);
        this.GpMate.Walker.Teleport(spot, Mathf.Pi / 2f);
      }
      this.GpPhase = GuardPhase.MateTarget; this.GpT = 0f;
    }
    else if (this.GpPhase == GuardPhase.MateTarget && this.GpT > GpObserveSeconds)
    {
      Dbg.Print($"GUARDPROBE t8 target={(this.GpGuard.TargetW != null ? this.TagOf(this.GpGuard.TargetW) : "none")} engaged={this.GpGuard.Engaged}"
        + $" guardShots={this.AllyShots - this.GpShots0}");
      // Detection phases (owner, 2026-11-25): a SECOND
      // guard, never engaged - stage the player close
      // but behind terrain and expect NO engagement;
      // then land a player hit on it and expect the
      // alert to engage it sight unseen.
      foreach (var a in this.Allies)
      {
        if (a.Guard && !a.Dead && a != this.GpGuard && this.GpGuard2 == null)
        {
          this.GpGuard2 = a;
        }
      }

      if (this.GpGuard2 == null) { Dbg.Print("GUARDPROBE no second guard"); this.GetTree().Quit(1); return; }
      var home2 = this.GpGuard2.GuardHome;
      var gChest = this.GpGuard2.Walker.RootPos + Vector3.Up * GpChestHeight;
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
      this.GpGuard2.Engaged = false; this.GpGuard2.Alerted = false;
      this.Player.Teleport(spot, 0f);
      Dbg.Print($"GUARDPROBE los-stage guard2={this.GpGuard2.Role} spot={spot} dist={this.GpGuard2.Walker.RootPos.DistanceTo(spot):F0}"
        + $" losClear={HasLineOfSight(this.GpGuard2.Walker, this.Player)}");
      this.GpPhase = GuardPhase.BlockedStage; this.GpT = 0f;
    }
    else if (this.GpPhase == GuardPhase.BlockedStage && this.GpT > GpBlockedSeconds)
    {
      this.GuardBlockedStage();
    }
    else if (this.GpPhase == GuardPhase.AlertCheck && this.GpT > GpAlertSeconds)
    {
      Dbg.Print($"GUARDPROBE los-alerted engaged={this.GpGuard2.Engaged} "
        + $"target={(this.GpGuard2.TargetW != null ? this.TagOf(this.GpGuard2.TargetW) : "none")} (expect True/player)");
      Dbg.Print("GUARDPROBE DONE");
      this.GetTree().Quit(0);
    }
  }

  private void GuardBlockedStage()
  {
    Dbg.Print($"GUARDPROBE los-blocked engaged={this.GpGuard2.Engaged} "
      + $"target={(this.GpGuard2.TargetW != null ? this.TagOf(this.GpGuard2.TargetW) : "none")} (expect False/none)");
    var hit = new HitModel.Result
    {
      Hit = true,
      T = 1f,
      Point = this.GpGuard2.Walker.RootPos + Vector3.Up * GpChestHeight,
      Target = this.GpGuard2.Role,
      Zone = HitZone.Torso,
      ZoneFrac = GpAlertZoneFrac,
      Part = PartId.None
    };
    this.ApplyDamage(this.GpGuard2.Walker, GpAlertDamage, hit, Roles.Player, "cannon");
    Dbg.Print($"GUARDPROBE alert-applied alerted={this.GpGuard2.Alerted} (expect True)");
    this.GpPhase = GuardPhase.AlertCheck; this.GpT = 0f;
  }

  private void UpdateDebrisProbe(float dt)
  {
    this.DbT += dt;
    if (this.DbPhase == DebrisPhase.FindSlope && this.DbT > DbStageSeconds)
    {
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id); this.ApplyLoadout();
      this.CamMode = CamMode.Chase;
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

      this.Player.Teleport(best, 0f);
      this.HpPlayer = InvulnerableHp; this.HpEnemy = InvulnerableHp;
      Dbg.Print($"DEBRISPROBE staged at {best} slopeMetric={bestSlope:F1}");
      this.DbPhase = DebrisPhase.BreakParts; this.DbT = 0f;
    }
    else if (this.DbPhase == DebrisPhase.BreakParts && this.DbT > DbBreakSeconds)
    {
      this.PartsPlayer.DamagePart(PartId.ArmL, DbBreakDamage);
      if (this.PartsPlayer.Has(PartId.Gun))
      {
        this.PartsPlayer.DamagePart(PartId.Gun, DbBreakDamage);
      }

      this.PartsPlayer.DamagePart(PartId.LegL, DbBreakDamage);
      this.PartsPlayer.DumpDebris(DumpTagAtBreak);
      this.DbPhase = DebrisPhase.WalkAway; this.DbT = 0f;
    }
    else if (this.DbPhase == DebrisPhase.WalkAway)
    {
      this.Player.SetDrive(0f, DbWalkDriveSpeed); // walk away from the wreck site
      if (this.DbT > DbWalkSeconds)
      {
        this.Player.SetDrive(0f, 0f);
        this.PartsPlayer.DumpDebris(DumpTagAfterWalk);
        this.QueueCapture(ProofDir + "debris_probe.png", CaptureTags.Debris, CamMode.Chase);
        this.DbPhase = DebrisPhase.Finish; this.DbT = 0f;
      }
    }
    else if (this.DbPhase == DebrisPhase.Finish && this.DbT > DbFinishSeconds)
    {
      Dbg.Print("DEBRISPROBE DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdatePpcProbe(float dt)
  {
    this.PpcT += dt;
    this.Player.SetDrive(this.PlayerYaw, 0f);
    if (this.CurrentPpcPhase == PpcPhase.StageRack && this.PpcT > PpcStageSeconds)
    {
      this.CamMode = CamMode.Chase;
      // Stage a rider whose rack HAS a PPC (the mission
      // default player's longest energy reach is the Large
      // Laser's 750 - staging his lane proved nothing).
      this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id, RiderSpecs.AvailableRiders[0].Id); this.ApplyLoadout();
      float rackMax = 0f; foreach (var g in this.GunsEnergy)
      {
        rackMax = Mathf.Max(rackMax, g.Def.Range);
      }

      Dbg.Print($"PPCCPROBE rack: energyMax={rackMax:F0} (PPC fitted: {rackMax >= PpcRequiredRange})");
      if (rackMax < PpcRequiredRange) { Dbg.Err("PPCCPROBE FAIL: staged rack has no PPC"); this.GetTree().Quit(1); return; }
      var home = PadWorld(0); home.Y = Main.HeightAt(home.X, home.Z);
      this.Player.Teleport(home, 0f);
      this.HpPlayer = InvulnerableHp; this.HpEnemy = InvulnerableHp;
      this.CurrentPpcPhase = PpcPhase.FindLane; this.PpcT = 0f; this.PpcTry = 0;
    }
    else if (this.CurrentPpcPhase == PpcPhase.FindLane)
    {
      float ang = this.PpcTry * Mathf.DegToRad(PpcLaneStepDegrees);
      var dirE = new Vector3(0f, 0f, -1f).Rotated(Vector3.Up, ang);
      var spot = this.Player.RootPos + dirE * PpcLaneDistance;
      spot.Y = Main.HeightAt(spot.X, spot.Z);
      this.Enemy.Teleport(spot, RiderWalker.YawOf(-dirE));
      this.AimAxisAt(this.Enemy.RootPos + Vector3.Up * PpcAimHeight);
      var cast = this.Hit.Ray(this.Cam.GlobalPosition, this.AimDirWorld(), PpcRequiredRange, Roles.Player);
      if (!cast.Hit || cast.Target != Roles.Enemy)
      {
        if (++this.PpcTry > PpcMaxTries) { Dbg.Err("PPCCPROBE FAIL: no clear 910u lane found for staging"); this.GetTree().Quit(1); }
        this.PpcT = 0f;
        return;
      }
      this.PpcCastT = cast.T;
      this.PpcHp0 = this.HpEnemy + this.ShieldEnemy; // combined pool (2026-12-07)
      this.FireLaser(this.TorsoAimPoint());
      Dbg.Print($"PPCCPROBE fired: laneTry={this.PpcTry} castT={cast.T:F1} playerToEnemy={this.Player.RootPos.DistanceTo(this.Enemy.RootPos):F1}"
        + $" enemyHp={this.PpcHp0:F0}");
      this.CurrentPpcPhase = PpcPhase.CheckDamage; this.PpcT = 0f;
    }
    else if (this.CurrentPpcPhase == PpcPhase.CheckDamage && this.PpcT > PpcCheckSeconds)
    {
      if (this.HpEnemy + this.ShieldEnemy < this.PpcHp0 - PpcHpTolerance)
      {
        Dbg.Print($"PPCCPROBE PASS: PPC damaged the enemy at castT={this.PpcCastT:F1} (hp {this.PpcHp0:F0} -> {this.HpEnemy + this.ShieldEnemy:F0})");
      }
      else
      {
        Dbg.Err($"PPCCPROBE FAIL: no damage at castT={this.PpcCastT:F1} (hp {this.PpcHp0:F0} -> {this.HpEnemy + this.ShieldEnemy:F0})");
      }

      this.GetTree().Quit(this.HpEnemy + this.ShieldEnemy < this.PpcHp0 - PpcHpTolerance ? 0 : 1);
    }
  }

}
