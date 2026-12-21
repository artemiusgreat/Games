using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void TerrainFly()
  {
    if (this.TJumpStage == FlyStage.FullBurn)
    {
      this.ApplyPlayerInput(FlyInputStep, true, false, false, false, false); // W held: drive + jet push
    }
    else
    {
      this.Player.SetDrive(0f, 0f);
    }

    this.Enemy.SetDrive(this.Enemy.LegsYaw, 0f);
    if (this.TJumpStage >= FlyStage.FullBurn && this.TJumpStage <= FlyStage.Descend)
    {
      float hgtNow = this.Player.RootPos.Y - this.TJumpGround;
      if (hgtNow > this.TJumpApex)
      {
        this.TJumpApex = hgtNow;
      }
    }
    if (this.TJumpStage == FlyStage.PartialBurn)
    {
      float hgtNow = this.Player.RootPos.Y - this.TJumpGround;
      if (hgtNow > this.TApex2)
      {
        this.TApex2 = hgtNow;
      }
    }
    if (this.TPhaseT > TFlyPhaseTimeoutSeconds)
    { this.TFail($"FLYTEST timeout in stage {(int)this.TJumpStage} (charge {this.Player.JumpCharge:F2}, h {this.Player.JumpHeight:F1})"); return; }
    switch (this.TJumpStage)
    {
      case FlyStage.Settle: // settle; the unfitted Demeter must not lift even with thrust commanded
        this.Enemy.SetThrust(true);
        if (this.TPhaseT > TFlySettleSeconds)
        {
          if (this.Enemy.JumpHeight > TFlyUnfittedLiftMax) { this.TFail("Demeter lifted without jets"); return; }
          this.Enemy.SetThrust(false);
          this.TJumpGround = this.Player.RootPos.Y;
          this.TFlyStart = new Vector2(this.Player.RootPos.X, this.Player.RootPos.Z);
          this.Player.SetThrust(true);
          this.TJumpStage = FlyStage.FullBurn;
        }
        return;
      case FlyStage.FullBurn: // full burn, W held - climb past enemy height while the jets push forward
        if (!this.TParked && this.Player.JumpHeight > TFlyParkHeight)
        {
          this.TJumpXZ = new Vector2(this.Player.RootPos.X, this.Player.RootPos.Z);
          this.Enemy.Teleport(new Vector3(this.TJumpXZ.X, Main.HeightAt(this.TJumpXZ.X, this.TJumpXZ.Y), this.TJumpXZ.Y), 0f);
          this.TJumpMarkT = (float)this.TPhaseT; this.TParked = true;
        }
        if (this.TParked && this.TPhaseT > this.TJumpMarkT + TFlyParkDelaySeconds && this.Enemy.RootPos.X > TFlyParkMinX)
        {
          var nowXZ = new Vector2(this.Player.RootPos.X, this.Player.RootPos.Z);
          // forward flight moves the rider; the flyover check is LATERAL push only
          if (Mathf.Abs(nowXZ.X - this.TJumpXZ.X) > TFlyLateralTolerance) { this.TFail("flyover pushed the flying rider sideways"); return; }
          this.Enemy.Teleport(new Vector3(TFlyParkPos, Main.HeightAt(TFlyParkPos, TFlyParkPos), TFlyParkPos), 0f);
        }
        if (this.Player.JumpCharge <= 0f)
        {
          this.TBurnDist = new Vector2(this.Player.RootPos.X - this.TFlyStart.X, this.Player.RootPos.Z - this.TFlyStart.Y).Length();
          this.TBurnSpeed = this.Player.Speed;
          this.Player.SetThrust(false);
          this.TJumpStage = FlyStage.Descend;
        }
        return;
      case FlyStage.Descend: // tanks empty: gravity takes it back down
        if (this.Player.JumpHeight <= 0f && this.TPhaseT > TFlyDescendSeconds)
        {
          Dbg.Print($"FLYTEST burn apex={this.TJumpApex:F1} burnDist={this.TBurnDist:F1} burnEndSpeed={this.TBurnSpeed:F1}");
          if (this.TJumpApex < TFlyMinApex) { this.TFail($"full-burn apex {this.TJumpApex:F1} < 14 - cannot clear an enemy"); return; }
          // The push is judged on SPEED at burn end:
          // walk alone caps at 4.2; jets+W must read
          // ~7.2 (the accel ramp eats the distance
          // signal: 9.1u with push vs ~7.1 without).
          if (this.TBurnSpeed < TFlyMinBurnSpeed)
          { this.TFail($"burn-end speed {this.TBurnSpeed:F1} < 6.5 - thrusters did not push the rider forward"); return; }
          if (this.TBurnDist < TFlyMinBurnDistance) { this.TFail($"burn travel {this.TBurnDist:F1} < 8.5"); return; }
          this.TJumpStage = FlyStage.PartialRecharge;
        }
        return;
      case FlyStage.PartialRecharge: // partial recharge -> a shorter, lower flight
        if (this.Player.JumpCharge >= TFlyPartialCharge) { this.Player.SetThrust(true); this.TJumpStage = FlyStage.PartialBurn; }
        return;
      case FlyStage.PartialBurn: // partial burn spent -> descend and land
        if (this.TApex2 > TFlyPartialSeenMin && this.Player.JumpHeight <= 0f)
        {
          this.Player.SetThrust(false);
          Dbg.Print($"FLYTEST partial apex={this.TApex2:F1} (full {this.TJumpApex:F1})");
          if (this.TApex2 < TFlyPartialMinApex) { this.TFail($"partial-charge flight too low ({this.TApex2:F1})"); return; }
          if (this.TApex2 > this.TJumpApex - TFlyPartialMargin)
          { this.TFail($"partial flight ({this.TApex2:F1}) not lower than full ({this.TJumpApex:F1})"); return; }
          this.TJumpStage = FlyStage.FullRecharge;
        }
        return;
      case FlyStage.FullRecharge: // full recharge on the ground completes the contract
        if (this.Player.JumpCharge >= TFlyFullCharge)
        {
          Dbg.Print("FLYTEST PASS hold-to-fly: full burn clears enemy height with forward push and no flyover shove, "
            + "empty tanks descend, partial charge flies lower, ground recharge refills");
          Dbg.Print("TERRAINTEST DONE");
          this.GetTree().Quit(0);
          this.TPhase = TerrainPhase.CapturesPending;
        }
        return;
    }
  }

  private void TerrainRun()
  {
    // Speed is judged on the steady-state segment (after the
    // 4.2 u/s^2 acceleration ramp), not the whole window.
    this.Player.SetDrive(0f, this.PlayerSpec.MaxSpeed * RunFactor);
    this.Enemy.SetDrive(this.Enemy.LegsYaw, 0f);
    // Steady segment starts once the rider is actually at
    // run speed (spec Accel varies 2.4-4.2 across the roster;
    // a fixed 2.0s mark measured the acceleration ramp of the
    // slow-Accel riders and failed them on speed alone).
    if (this.TRunMark < 0f && (this.Player.Speed >= TRunReadyFraction * this.PlayerSpec.MaxSpeed * RunFactor
      || this.TPhaseT > TRunMarkTimeoutSeconds)) { this.TRunFrom = this.Player.RootPos; this.TRunMark = (float)this.TPhaseT; }
    if (this.TRunMark >= 0f) // stance audit: how far apart do the feet get at run speed?
    {
      var j = this.Player.DebugLegJoints();
      var fwdR = new Vector3(Mathf.Sin(this.Player.LegsYaw), 0f, Mathf.Cos(this.Player.LegsYaw));
      var rgtR = new Vector3(fwdR.Z, 0f, -fwdR.X);
      var rel = j[1].Item4 - j[0].Item4;
      this.SplitMaxSeen = Mathf.Max(this.SplitMaxSeen, Mathf.Abs(rel.Dot(fwdR)));
      this.LatMaxSeen = Mathf.Max(this.LatMaxSeen, Mathf.Abs(rel.Dot(rgtR)));
    }
    if (this.TRunMark >= 0f && this.TPhaseT - this.TRunMark > TRunSegmentSeconds)
    {
      var d = new Vector2(this.Player.RootPos.X - this.TRunFrom.X, this.Player.RootPos.Z - this.TRunFrom.Z).Length();
      float avg = d / ((float)this.TPhaseT - this.TRunMark);
      Dbg.Print($"RUNTEST steadySpeed={avg:F2} (cmd {this.PlayerSpec.MaxSpeed * RunFactor:F1}) segDist={d:F1} maxSlide={this.Player.MaxSlide:F4}"
        + $" maxPlantedDiff={this.Player.MaxPlantedDiff():F3} maxAnkleSplit={this.SplitMaxSeen:F2} maxAnkleLat={this.LatMaxSeen:F2}");
      if (this.SplitMaxSeen > TRunMaxSplit) { this.TFail($"run ankle split {this.SplitMaxSeen:F2} > 10 (legs spread)"); return; }
      if (avg < TRunMinSpeed) { this.TFail($"run steady speed {avg:F2} < 11.4"); return; }
      if (this.Player.MaxPlantedDiff() > TPlantedDiffMax) { this.TFail($"run planted diff {this.Player.MaxPlantedDiff():F3} > 0.08"); return; }
      Dbg.Print("RUNTEST PASS run-mode speed reached, gait contact holds");
      // FLY setup: flat spawn, jets fitted, tanks full.
      this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, TSpawnZ), TSpawnZ), 0f);
      this.Player.JumpJets = true;
      this.Player.JumpCharge = 1f;
      this.PlayerYaw = 0f;
      this.TJumpApex = 0f; this.TApex2 = 0f; this.TJumpTried = false; this.TJumpStage = FlyStage.Settle; this.TParked = false;
      this.TPhase = TerrainPhase.Fly; this.TPhaseT = 0;
    }
  }

}
