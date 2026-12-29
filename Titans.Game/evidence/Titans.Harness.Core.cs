using Godot;
using System;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private int StandCount()
  {
    int n = 0;
    foreach (var ch in this.GetChildren())
    {
      if (ch.Name == "LabStand")
      {
        n++;
      }
    }

    return n;
  }

  private void UpdateSplatDump()
  {
    var simg = PhotoEnv.SplatImage();
    EnsureSaveDir(ProofDir + "splat.png");
    simg.SavePng(ProofDir + "splat.png");
    Dbg.Print($"SPLATDUMP saved {simg.GetWidth()}x{simg.GetHeight()}");
    this.GetTree().Quit(0);
  }

  private void UpdateStandTest()
  {
    this.StandTestFrames++;
    switch (this.CurrentStandTestStage)
    {
      case StandTestStage.FirstSwap:
        if (this.StandTestFrames > StandFirstSwapFrame)
        {
          this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id,
          RiderSpecs.AvailableRiders[0].Id); this.CurrentStandTestStage = StandTestStage.SecondSwap;
        }
        break;
      case StandTestStage.SecondSwap:
        if (this.StandTestFrames > StandSecondSwapFrame)
        {
          this.SetRiderSelection(RiderSpecs.AvailableRiders[0].Id,
          RiderSpecs.AvailableRiders[1].Id); this.CurrentStandTestStage = StandTestStage.Deploy;
        }
        break;
      case StandTestStage.Deploy:
        if (this.StandTestFrames > StandDeployFrame)
        {
          int n = this.StandCount();
          Dbg.Print($"STANDTEST in-lab stands={n} (expect 1)");
          if (n != 1) { Dbg.Err("STANDTEST FAIL: stands stacked in the lab"); this.GetTree().Quit(1); return; }
          this.Lab.OnStart?.Invoke();
          this.CurrentStandTestStage = StandTestStage.AfterDeploy;
        }
        break;
      case StandTestStage.AfterDeploy:
        if (this.StandTestFrames > StandWorldBackFrame)
        {
          int n = this.StandCount();
          bool worldBack = this.Enemy != null && this.Enemy.Visible;
          Dbg.Print($"STANDTEST after-deploy stands={n} (expect 0), enemy visible={worldBack}");
          if (n != 0 || !worldBack) { Dbg.Err("STANDTEST FAIL: stand leaked into the game world"); this.GetTree().Quit(1); return; }
          Dbg.Print("STANDTEST PASS one stand per lab session, none survives the deploy");
          this.GetTree().Quit(0);
        }
        break;
    }
  }

  private static float FlatDist(Vector3 a, Vector3 b) =>
      new Vector2(a.X - b.X, a.Z - b.Z).Length();

  // A fabricated torso hit for kill staging: the bracket
  // and team suites put riders down through the REAL
  // damage path (ApplyDamage, with its death handling,
  // debris and HUD fallout) without firing a weapon, so
  // they need a HitModel.Result from nowhere. The point
  // sits at the chest anchor - the same fraction of the
  // walker's height the LRM lock tracks.
  // Combined pool (shield + hull) - the quantity hit checks
  // read since shields landed (2026-12-07): a hit that only
  // dents the shield still landed.
  private float EnemyPoolNow => this.HpEnemy + this.ShieldEnemy;
  private static float PoolOf(Ally a) => a.Hp + a.Shield;

  private static HitModel.Result DummyHit(RiderWalker w, string role) => new()
  {
    Hit = true,
    Target = role,
    Zone = HitZone.Torso,
    Point = w.RootPos + Vector3.Up * (w.Height * LockTrackHeightFraction)
  };

  private void TeamFail(string why)
  {
    Dbg.Err($"TEAMTEST FAIL: {why}");
    this.GetTree().Quit(1);
  }

  private void DeployFail(string why)
  {
    Dbg.Err($"DEPLOYTEST FAIL: {why}");
    this.GetTree().Quit(1);
  }

  private static bool AnyPartDamaged(RiderParts parts)
  {
    foreach (var id in new[]
    {
      PartId.Head, PartId.Torso, PartId.ArmL, PartId.ArmR, PartId.Gun,
      PartId.GunL, PartId.GunR, PartId.PodL, PartId.PodR, PartId.LegL, PartId.LegR
    })
    {
      if (parts.Has(id) && parts.HpOf(id) < parts.GetPart(id).MaxHp - PartDamageTolerance)
      {
        return true;
      }
    }

    return false;
  }

  private (int Idx, float Range, string Name) ActiveTargetReadout()
  {
    var foes = this.OpposingTargets();
    if (this.TargetIdx < 0 || this.TargetIdx >= foes.Count)
    {
      return (-1, -1f, "?");
    }

    var t = foes[this.TargetIdx];
    float r = t.W != null
        ? new Vector2(t.W.RootPos.X - this.Player.RootPos.X, t.W.RootPos.Z - this.Player.RootPos.Z).Length()
        : -1f;
    return (this.TargetIdx, r, t.Spec != null ? t.Spec.Name : "?");
  }

  private void KillTarget(int idx)
  {
    var foes = this.OpposingTargets();
    var t = foes[idx];
    if (idx == 0) { this.HpEnemy = 0f; this.EnemyDead = true; return; }
    if (this.Foe0 != null && t.W == this.Foe0.Walker) { this.Foe0.Hp = 0f; this.Foe0.Dead = true; return; }
    foreach (var a in this.Allies)
    {
      if (a.Walker == t.W) { a.Hp = 0f; a.Dead = true; return; }
    }
  }

  private bool FeedHas(string frag)
  {
    foreach (var e in this.Feed)
    {
      if (e.Text.Contains(frag))
      {
        return true;
      }
    }

    return false;
  }

  private void UpdateFeedProbe(float dt)
  {
    this.FpT += dt;
    if (this.FpPhase == FeedPhase.ResetOrder && this.FpT > FpResetSeconds)
    {
      this.ResetDuel();
      SendKey(Key.Key2, shift: true);
      this.FpPhase = FeedPhase.CheckReset; this.FpT = 0;
    }
    else if (this.FpPhase == FeedPhase.CheckReset && this.FpT > FpCheckSeconds)
    {
      Dbg.Print($"FEEDPROBE after reset: order={this.CurrentTeamOrder} feedAttack={this.FeedHas("ATTACK MY TARGET")} labelVisible={(this.FeedLabel != null
        && this.FeedLabel.Visible)} labelText=[{(this.FeedLabel != null ? this.FeedLabel.Text : "null")}]");
      if (this.CurrentTeamOrder != TeamOrder.AttackTarget || !this.FeedHas("ATTACK MY TARGET") || this.FeedLabel == null || !this.FeedLabel.Visible)
      { Dbg.Print("FEEDPROBE FAIL reset"); this.GetTree().Quit(1); return; }
      foreach (var a in this.Allies)
      {
        if (a.Team == 0 && !a.Guard) { a.Hp = 0f; a.Dead = true; }
      }

      SendKey(Key.Key3, shift: true);
      this.FpPhase = FeedPhase.CheckWing; this.FpT = 0;
    }
    else if (this.FpPhase == FeedPhase.CheckWing && this.FpT > FpCheckSeconds)
    {
      Dbg.Print($"FEEDPROBE wing dead: order={this.CurrentTeamOrder} feedClosest={this.FeedHas("ATTACK CLOSEST ENEMY")} labelVisible={(this.FeedLabel != null
        && this.FeedLabel.Visible)}");
      bool ok = this.CurrentTeamOrder == TeamOrder.AttackNearby && this.FeedHas("ATTACK CLOSEST ENEMY") && this.FeedLabel != null && this.FeedLabel.Visible;
      Dbg.Print(ok ? "FEEDPROBE PASS" : "FEEDPROBE FAIL wing");
      this.GetTree().Quit(ok ? 0 : 1);
    }
  }

  private void UpdateAmbientProbe(float dt)
  {
    this.AmbT += dt;
    this.StepAmbient(AmbStepSeconds);
    if (this.AmbPhase == AmbientPhase.Rest && this.AmbT > AmbRestSeconds)
    {
      this.AmbRestServo = this.ServoPlayer.VolumeDb;
      Dbg.Print($"AMBPROBE rest: windPlaying={this.WindPlayer.Playing} windDb={this.WindPlayer.VolumeDb:F1} servoPlaying={this.ServoPlayer.Playing}"
        + $" servoDb={this.AmbRestServo:F1}");
      this.AmbPhase = AmbientPhase.Walking; this.AmbT = 0;
    }
    else if (this.AmbPhase == AmbientPhase.Walking)
    {
      this.PlayerVel = new Vector3(0f, 0f, AmbWalkSpeedZ);
      if (this.AmbT > AmbWalkSeconds)
      {
        Dbg.Print($"AMBPROBE walking: servoDb={this.ServoPlayer.VolumeDb:F1} pitch={this.ServoPlayer.PitchScale:F2}");
        // Playing itself is not asserted: on this
        // VM's headless dummy audio driver it reads
        // False even for the pool voices that are
        // audibly fine on the owner's build (the sfx
        // probe showed the same). Stream assignment
        // and the gain/pitch mapping are the parts
        // observable here; audibility is his playtest.
        bool ok = this.WindPlayer.Stream == this.SfxWind && this.ServoPlayer.Stream == this.SfxServo
                  && this.WindPlayer.VolumeDb > AmbWindDbMin && this.WindPlayer.VolumeDb < AmbWindDbMax
                  && this.AmbRestServo <= AmbRestServoMaxDb && this.ServoPlayer.VolumeDb > AmbWalkServoMinDb && this.ServoPlayer.VolumeDb < AmbWalkServoMaxDb;
        Dbg.Print(ok ? "AMBPROBE PASS" : "AMBPROBE FAIL");
        this.GetTree().Quit(ok ? 0 : 1);
      }
    }
  }

  private void UpdateTargetProbe(float dt)
  {
    this.TgtT += dt;
    if (this.TgtPhase == TargetPhase.FirstPick && this.TgtT > TgtFirstPickSeconds)
    {
      var (idx, range, name) = this.ActiveTargetReadout();
      Dbg.Print($"TGTPROBE first pick idx={idx} name={name} range={range:F0}");
      Dbg.Print($"TGTPROBE labels [{this.LblRange.Text}] [{this.LblReticle.Text}]");
      this.TgtFirstIdx = idx; this.TgtFirstRange = range;
      if (idx >= 0)
      {
        this.KillTarget(idx);
      }

      this.TgtPhase = TargetPhase.AfterKill; this.TgtT = 0;
    }
    else if (this.TgtPhase == TargetPhase.AfterKill && this.TgtT > TgtAfterKillSeconds)
    {
      var (idx, range, name) = this.ActiveTargetReadout();
      Dbg.Print($"TGTPROBE after kill idx={idx} name={name} range={range:F0}");
      bool ok = this.TgtFirstIdx >= 0 && this.TgtFirstRange > 0f && this.TgtFirstRange < TgtNearRangeMax
                && idx != this.TgtFirstIdx && range > 0f && range < TgtNearRangeMax && range >= this.TgtFirstRange - TgtRangeSlack;
      Dbg.Print(ok ? "TGTPROBE PASS" : "TGTPROBE FAIL");
      this.GetTree().Quit(ok ? 0 : 1);
    }
  }

  private void UpdateSfxProbe(float dt)
  {
    this.SfxT += dt;
    if (this.CurrentSfxPhase == SfxPhase.LaserBurst && this.SfxT > SfxLaserSeconds)
    {
      this.PlaySfx(this.SfxLaser, this.Player.RootPos);
      for (int i = 0; i < SfxLaserBurstCount; i++)
      {
        this.PlaySfx(i % 2 == 0 ? this.SfxStepA : this.SfxHit, this.Player.RootPos);
      }

      this.CurrentSfxPhase = SfxPhase.CannonBurst; this.SfxT = 0;
    }
    else if (this.CurrentSfxPhase == SfxPhase.CannonBurst && this.SfxT > SfxStepSeconds)
    {
      int holders = 0; bool playing = false;
      foreach (var p in this.SfxPool)
      {
        if (p.Stream == this.SfxLaser) { holders++; playing |= p.Playing; }
      }

      Dbg.Print($"SFXPROBE laser stream holders={holders} anyPlaying={playing} pool={this.SfxPool.Count}");
      if (holders != 1) { Dbg.Print("SFXPROBE FAIL laser"); this.GetTree().Quit(1); return; }
      // Phase 2 (2026-11-24): the cannon's turn - its
      // clip runs 1.92s, and a 24-sound expendable
      // burst (more than the whole pool) must not take
      // its player: protected voices are never stolen
      // while an expendable one is playing.
      this.PlaySfx(this.SfxCannon, this.Player.RootPos);
      for (int i = 0; i < SfxBurstCount; i++)
      {
        this.PlaySfx(i % 2 == 0 ? this.SfxStepA : this.SfxHit, this.Player.RootPos);
      }

      int cHolders = 0;
      foreach (var p in this.SfxPool)
      {
        if (p.Stream == this.SfxCannon)
        {
          cHolders++;
        }
      }

      Dbg.Print($"SFXPROBE cannon stream holders={cHolders}");
      if (cHolders != 1) { Dbg.Print("SFXPROBE FAIL cannon"); this.GetTree().Quit(1); return; }
      this.CurrentSfxPhase = SfxPhase.HitBurst; this.SfxT = 0;
    }
    else if (this.CurrentSfxPhase == SfxPhase.HitBurst && this.SfxT > SfxStepSeconds)
    {
      // Phase 3 (2026-11-24): the hit's turn - his
      // explosion recording (1.5s) was the one fight
      // sound left expendable, and salvo traffic kept
      // cutting it to a 'plastic bottle' pop. Reset the
      // pool, stage one hit, burst 24 expendable steps:
      // the hit's player must survive.
      foreach (var p in this.SfxPool) { p.Stop(); p.Stream = null; }
      for (int i = 0; i < this.SfxProtected.Count; i++)
      {
        this.SfxProtected[i] = false;
      }

      this.PlaySfx(this.SfxHit, this.Player.RootPos);
      for (int i = 0; i < SfxBurstCount; i++)
      {
        this.PlaySfx(this.SfxStepA, this.Player.RootPos);
      }

      int hHolders = 0;
      foreach (var p in this.SfxPool)
      {
        if (p.Stream == this.SfxHit)
        {
          hHolders++;
        }
      }

      Dbg.Print($"SFXPROBE hit stream holders={hHolders}");
      Dbg.Print(hHolders == 1 ? "SFXPROBE PASS" : "SFXPROBE FAIL hit");
      this.GetTree().Quit(hHolders == 1 ? 0 : 1);
    }
  }

  // Gait dev-shot driver: the enemy AI advances on the idle
  // player on its own; capture it mid-stride from the side.
  private void UpdateGaitShot(float dt)
  {
    this.GaitT += dt;
    // Lateral audit, continuous: hip/knee/ankle laterals in the
    // enemy's facing frame, dumped through the whole stride so
    // the worst inward instant is visible, not just one sample.
    this.GaitDumpT += dt;
    if (this.GaitT > GaitDumpStartSeconds && this.GaitDumpT > GaitDumpIntervalSeconds)
    {
      this.GaitDumpT = 0f;
      var fwd = new Vector3(Mathf.Sin(this.Enemy.LegsYaw), 0f, Mathf.Cos(this.Enemy.LegsYaw));
      var right = new Vector3(fwd.Z, 0f, -fwd.X);
      foreach (var (legName, hip, knee, ankle, planted, stepT) in this.Enemy.DebugLegJoints())
      {
        float Lat(Vector3 p) => (p - this.Enemy.RootPos).Dot(right);
        Dbg.Print($"GAITDBG t={this.GaitT:F2} {legName}: hipLat={Lat(hip):F3} kneeLat={Lat(knee):F3} "
          + $"ankleLat={Lat(ankle):F3} planted={planted} stepT={stepT:F2}");
      }
      // Ground-contact audit (owner, 2026-11-15: "legs don't
      // touch the ground, gap between leg and shadow"): the
      // walker's sole-point error next to the VISUAL foot
      // bottom (lowest skinned foot vertex vs the terrain
      // under it), so a solver error and a bind/geometry
      // mismatch read as different numbers.
      Dbg.Print($"GAITDBG t={this.GaitT:F2} CONTACT soleDiffMax={this.Enemy.MaxPlantedDiff():F3} " +
          $"footGapL={this.PartsEnemy.FootVisualGap(PartId.LegL):F3} footGapR={this.PartsEnemy.FootVisualGap(PartId.LegR):F3}");
      var joints = this.Enemy.DebugLegJoints();
      var fwdW = RiderWalker.HeadingVec(this.Enemy.LegsYaw);
      for (int i = 0; i < 2; i++)
      {
        if (!joints[i].Item5)
        {
          continue; // planted legs only
        }

        var pg = this.PartsEnemy.FootPitchGaps(i == 0 ? PartId.LegL : PartId.LegR, joints[i].Item4, fwdW);
        Dbg.Print($"GAITDBG t={this.GaitT:F2} PITCH {(i == 0 ? "L" : "R")}: toeGap={pg.Toe:F3} heelGap={pg.Heel:F3}");
      }
    }
    if (this.GaitT > GaitCaptureSeconds && this.CamMode != CamMode.EnemySide && this.CamMode != CamMode.EnemyFront)
    {
      this.QueueCapture(ProofDir + "gait_demeter.png", CaptureTags.Gait, CamMode.EnemySide, () =>
                this.QueueCapture(ProofDir + "gait_demeter_front.png", CaptureTags.GaitF, CamMode.EnemyFront, () => this.GetTree().Quit()));
    }
  }

  // Death dev-shot (owner, 2026-12-29): kill through the real
  // death path, capture the fireball, then the settled wreck.
  private const float DeathShotKillSeconds = 0.5f, DeathShotBoomSeconds = 0.9f, DeathShotCaptureSeconds = 4.5f;
  private void UpdateDeathShot(float dt)
  {
    this.GaitT += dt;
    if (!this.DeathShotKilled && this.GaitT > DeathShotKillSeconds) { this.DeathShotKilled = true; this.Die(this.Enemy); }
    if (this.DeathShotKilled && !this.DeathShotBoom && this.GaitT > DeathShotBoomSeconds)
    { this.DeathShotBoom = true; this.QueueCapture(ProofDir + "death_boom.png", CaptureTags.Gait, CamMode.EnemySide, () => { }); }
    if (this.DeathShotKilled && this.GaitT > DeathShotCaptureSeconds
        && this.CamMode != CamMode.EnemySide && this.CamMode != CamMode.EnemyFront)
    {
      this.PartsEnemy.DumpDebris("death-shot");
      this.QueueCapture(ProofDir + "death_wreck.png", CaptureTags.Gait, CamMode.EnemySide, () =>
                this.QueueCapture(ProofDir + "death_wreck_front.png", CaptureTags.GaitF, CamMode.EnemyFront, () => this.GetTree().Quit()));
    }
  }

  private void UpdatePhotoTest(float dt)
  {
    this.PhotoT += dt;
    if (this.PhotoT > PhotoFpsWarmupSeconds) { this.FpsSum += (float)Engine.GetFramesPerSecond(); this.FpsN++; }
    if (this.CurrentPhotoPhase == PhotoPhase.Settle && this.PhotoT > PhotoSettleSeconds)
    {
      this.CurrentPhotoPhase = PhotoPhase.Capture;
      this.QueueCapture(ProofDir + "photo_tuft.png", CaptureTags.PTuft, CamMode.PhotoTuft, () =>
            this.QueueCapture(ProofDir + "photo_overview.png", CaptureTags.POver, CamMode.PhotoOver, () =>
                this.QueueCapture(ProofDir + "photo_ground.png", CaptureTags.PGround, CamMode.PhotoGround, () =>
                {
                  long draws = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
                  long prims = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
                  Dbg.Print($"PHOTO STATS drawCalls={draws} primitives={prims} avgFps={(this.FpsN > 0 ? this.FpsSum / this.FpsN : 0f):F1}"
                    + $" (llvmpipe - not representative)");
                  Dbg.Print("PHOTO DONE");
                  this.GetTree().Quit();
                })));
    }
  }

  // Photoreal probe driver: settle, capture the overview and the
  // ground frame, report draw calls / primitives / fps (fps on
  // this GPU-less VM is llvmpipe software rendering - the number
  // that matters is measured on the owner's laptop).
  // TEMP probe (square-grass report): census the hero-clump
  // MultiMesh - which sub-mesh it carries, its AABB and tri
  // count - then capture one instance close, from directly
  // above, and the field from a chase-like elevation.
  private void UpdateGrassShot(float dt)
  {
    this.PhotoT += dt;
    if (this.GrassStaged || this.PhotoT < GrassSettleSeconds)
    {
      return;
    }

    this.GrassStaged = true;
    MultiMeshInstance3D found = null;
    var stack = new Stack<Node>();
    stack.Push(this);
    while (stack.Count > 0)
    {
      var n = stack.Pop();
      if (n is MultiMeshInstance3D mm && mm.Multimesh != null
          && mm.Multimesh.InstanceCount >= GrassMinInstances) { found = mm; break; }
      foreach (var c in n.GetChildren())
      {
        stack.Push(c);
      }
    }
    if (found == null) { Dbg.Err("GRASSSHOT FAIL: no clump multimesh found"); this.GetTree().Quit(1); return; }
    var m = found.Multimesh;
    var am = m.Mesh as ArrayMesh;
    long tris = 0;
    if (am != null)
    {
      for (int i = 0; i < am.GetSurfaceCount(); i++)
      {
        var verts = am.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var idx = am.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Index].AsInt32Array();
        tris += (idx.Length > 0 ? idx.Length : verts.Length) / 3;
      }
    }

    Dbg.Print($"GRASSSHOT instances={m.InstanceCount} meshAabb={m.Mesh.GetAabb()} trisPerInstance={tris} surfaces={(am != null ? am.GetSurfaceCount() : -1)}");
    var t0 = m.GetInstanceTransform(0);
    var t5 = m.GetInstanceTransform(5);
    Dbg.Print($"GRASSSHOT inst0 pos={t0.Origin} scale={t0.Basis.Scale} inst5 pos={t5.Origin} scale={t5.Basis.Scale}");
    this.GrassPos = t5.Origin;
    this.QueueCapture(ProofDir + "grass_close.png", CaptureTags.GClose, CamMode.GrassClose, () =>
        this.QueueCapture(ProofDir + "grass_top.png", CaptureTags.GTop, CamMode.GrassTop, () =>
        this.QueueCapture(ProofDir + "grass_field.png", CaptureTags.GField, CamMode.GrassField, () =>
        {
          Dbg.Print("GRASSSHOT DONE");
          this.GetTree().Quit(0);
        })));
  }

}
