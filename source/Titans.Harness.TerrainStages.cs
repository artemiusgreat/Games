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
    if (this._tJumpStage == FlyStage.FullBurn)
    {
      this.ApplyPlayerInput(FlyInputStep, true, false, false, false, false); // W held: drive + jet push
    }
    else
    {
      this._player.SetDrive(0f, 0f);
    }

    this._enemy.SetDrive(this._enemy.LegsYaw, 0f);
    if (this._tJumpStage >= FlyStage.FullBurn && this._tJumpStage <= FlyStage.Descend)
    {
      float hgtNow = this._player.RootPos.Y - this._tJumpGround;
      if (hgtNow > this._tJumpApex)
      {
        this._tJumpApex = hgtNow;
      }
    }
    if (this._tJumpStage == FlyStage.PartialBurn)
    {
      float hgtNow = this._player.RootPos.Y - this._tJumpGround;
      if (hgtNow > this._tApex2)
      {
        this._tApex2 = hgtNow;
      }
    }
    if (this._tPhaseT > TFlyPhaseTimeoutSeconds)
    { this.TFail($"FLYTEST timeout in stage {(int)this._tJumpStage} (charge {this._player.JumpCharge:F2}, h {this._player.JumpHeight:F1})"); return; }
    switch (this._tJumpStage)
    {
      case FlyStage.Settle: // settle; the unfitted Hector must not lift even with thrust commanded
        this._enemy.SetThrust(true);
        if (this._tPhaseT > TFlySettleSeconds)
        {
          if (this._enemy.JumpHeight > TFlyUnfittedLiftMax) { this.TFail("Hector lifted without jets"); return; }
          this._enemy.SetThrust(false);
          this._tJumpGround = this._player.RootPos.Y;
          this._tFlyStart = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
          this._player.SetThrust(true);
          this._tJumpStage = FlyStage.FullBurn;
        }
        return;
      case FlyStage.FullBurn: // full burn, W held - climb past enemy height while the jets push forward
        if (!this._tParked && this._player.JumpHeight > TFlyParkHeight)
        {
          this._tJumpXZ = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
          this._enemy.Teleport(new Vector3(this._tJumpXZ.X, Main.HeightAt(this._tJumpXZ.X, this._tJumpXZ.Y), this._tJumpXZ.Y), 0f);
          this._tJumpMarkT = (float)this._tPhaseT; this._tParked = true;
        }
        if (this._tParked && this._tPhaseT > this._tJumpMarkT + TFlyParkDelaySeconds && this._enemy.RootPos.X > TFlyParkMinX)
        {
          var nowXZ = new Vector2(this._player.RootPos.X, this._player.RootPos.Z);
          // forward flight moves the rider; the flyover check is LATERAL push only
          if (Mathf.Abs(nowXZ.X - this._tJumpXZ.X) > TFlyLateralTolerance) { this.TFail("flyover pushed the flying rider sideways"); return; }
          this._enemy.Teleport(new Vector3(TFlyParkPos, Main.HeightAt(TFlyParkPos, TFlyParkPos), TFlyParkPos), 0f);
        }
        if (this._player.JumpCharge <= 0f)
        {
          this._tBurnDist = new Vector2(this._player.RootPos.X - this._tFlyStart.X, this._player.RootPos.Z - this._tFlyStart.Y).Length();
          this._tBurnSpeed = this._player.Speed;
          this._player.SetThrust(false);
          this._tJumpStage = FlyStage.Descend;
        }
        return;
      case FlyStage.Descend: // tanks empty: gravity takes it back down
        if (this._player.JumpHeight <= 0f && this._tPhaseT > TFlyDescendSeconds)
        {
          Dbg.Print($"FLYTEST burn apex={this._tJumpApex:F1} burnDist={this._tBurnDist:F1} burnEndSpeed={this._tBurnSpeed:F1}");
          if (this._tJumpApex < TFlyMinApex) { this.TFail($"full-burn apex {this._tJumpApex:F1} < 14 - cannot clear an enemy"); return; }
          // The push is judged on SPEED at burn end:
          // walk alone caps at 4.2; jets+W must read
          // ~7.2 (the accel ramp eats the distance
          // signal: 9.1u with push vs ~7.1 without).
          if (this._tBurnSpeed < TFlyMinBurnSpeed)
          { this.TFail($"burn-end speed {this._tBurnSpeed:F1} < 6.5 - thrusters did not push the rider forward"); return; }
          if (this._tBurnDist < TFlyMinBurnDistance) { this.TFail($"burn travel {this._tBurnDist:F1} < 8.5"); return; }
          this._tJumpStage = FlyStage.PartialRecharge;
        }
        return;
      case FlyStage.PartialRecharge: // partial recharge -> a shorter, lower flight
        if (this._player.JumpCharge >= TFlyPartialCharge) { this._player.SetThrust(true); this._tJumpStage = FlyStage.PartialBurn; }
        return;
      case FlyStage.PartialBurn: // partial burn spent -> descend and land
        if (this._tApex2 > TFlyPartialSeenMin && this._player.JumpHeight <= 0f)
        {
          this._player.SetThrust(false);
          Dbg.Print($"FLYTEST partial apex={this._tApex2:F1} (full {this._tJumpApex:F1})");
          if (this._tApex2 < TFlyPartialMinApex) { this.TFail($"partial-charge flight too low ({this._tApex2:F1})"); return; }
          if (this._tApex2 > this._tJumpApex - TFlyPartialMargin)
          { this.TFail($"partial flight ({this._tApex2:F1}) not lower than full ({this._tJumpApex:F1})"); return; }
          this._tJumpStage = FlyStage.FullRecharge;
        }
        return;
      case FlyStage.FullRecharge: // full recharge on the ground completes the contract
        if (this._player.JumpCharge >= TFlyFullCharge)
        {
          Dbg.Print("FLYTEST PASS hold-to-fly: full burn clears enemy height with forward push and no flyover shove, "
            + "empty tanks descend, partial charge flies lower, ground recharge refills");
          Dbg.Print("TERRAINTEST DONE");
          this.GetTree().Quit(0);
          this._tPhase = TerrainPhase.CapturesPending;
        }
        return;
    }
  }

  private void TerrainRun()
  {
                         // Speed is judged on the steady-state segment (after the
                         // 4.2 u/s^2 acceleration ramp), not the whole window.
    this._player.SetDrive(0f, this._playerSpec.MaxSpeed * RunFactor);
    this._enemy.SetDrive(this._enemy.LegsYaw, 0f);
    // Steady segment starts once the rider is actually at
    // run speed (spec Accel varies 2.4-4.2 across the roster;
    // a fixed 2.0s mark measured the acceleration ramp of the
    // slow-Accel riders and failed them on speed alone).
    if (this._tRunMark < 0f && (this._player.Speed >= TRunReadyFraction * this._playerSpec.MaxSpeed * RunFactor
      || this._tPhaseT > TRunMarkTimeoutSeconds)) { this._tRunFrom = this._player.RootPos; this._tRunMark = (float)this._tPhaseT; }
    if (this._tRunMark >= 0f) // stance audit: how far apart do the feet get at run speed?
    {
      var j = this._player.DebugLegJoints();
      var fwdR = new Vector3(Mathf.Sin(this._player.LegsYaw), 0f, Mathf.Cos(this._player.LegsYaw));
      var rgtR = new Vector3(fwdR.Z, 0f, -fwdR.X);
      var rel = j[1].Item4 - j[0].Item4;
      this._tRunMaxSplit = Mathf.Max(this._tRunMaxSplit, Mathf.Abs(rel.Dot(fwdR)));
      this._tRunMaxLat = Mathf.Max(this._tRunMaxLat, Mathf.Abs(rel.Dot(rgtR)));
    }
    if (this._tRunMark >= 0f && this._tPhaseT - this._tRunMark > TRunSegmentSeconds)
    {
      var d = new Vector2(this._player.RootPos.X - this._tRunFrom.X, this._player.RootPos.Z - this._tRunFrom.Z).Length();
      float avg = d / ((float)this._tPhaseT - this._tRunMark);
      Dbg.Print($"RUNTEST steadySpeed={avg:F2} (cmd {this._playerSpec.MaxSpeed * RunFactor:F1}) segDist={d:F1} maxSlide={this._player.MaxSlide:F4}"
        + $" maxPlantedDiff={this._player.MaxPlantedDiff():F3} maxAnkleSplit={this._tRunMaxSplit:F2} maxAnkleLat={this._tRunMaxLat:F2}");
      if (this._tRunMaxSplit > TRunMaxSplit) { this.TFail($"run ankle split {this._tRunMaxSplit:F2} > 10 (legs spread)"); return; }
      if (avg < TRunMinSpeed) { this.TFail($"run steady speed {avg:F2} < 11.4"); return; }
      if (this._player.MaxPlantedDiff() > TPlantedDiffMax) { this.TFail($"run planted diff {this._player.MaxPlantedDiff():F3} > 0.08"); return; }
      Dbg.Print("RUNTEST PASS run-mode speed reached, gait contact holds");
      // FLY setup: flat spawn, jets fitted, tanks full.
      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, TSpawnZ), TSpawnZ), 0f);
      this._player.JumpJets = true;
      this._player.JumpCharge = 1f;
      this._playerYaw = 0f;
      this._tJumpApex = 0f; this._tApex2 = 0f; this._tJumpTried = false; this._tJumpStage = FlyStage.Settle; this._tParked = false;
      this._tPhase = TerrainPhase.Fly; this._tPhaseT = 0;
    }
  }

}