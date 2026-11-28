using Godot;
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
    this._standTestFrames++;
    switch (this._standTestStage)
    {
      case StandTestStage.FirstSwap:
        if (this._standTestFrames > StandFirstSwapFrame)
        {
          this.SetRiderSelection(RiderSpecs.AvailableRiders[1].Id,
          RiderSpecs.AvailableRiders[0].Id); this._standTestStage = StandTestStage.SecondSwap;
        }
        break;
      case StandTestStage.SecondSwap:
        if (this._standTestFrames > StandSecondSwapFrame)
        {
          this.SetRiderSelection(RiderSpecs.AvailableRiders[0].Id,
          RiderSpecs.AvailableRiders[1].Id); this._standTestStage = StandTestStage.Deploy;
        }
        break;
      case StandTestStage.Deploy:
        if (this._standTestFrames > StandDeployFrame)
        {
          int n = this.StandCount();
          Dbg.Print($"STANDTEST in-lab stands={n} (expect 1)");
          if (n != 1) { Dbg.Err("STANDTEST FAIL: stands stacked in the lab"); this.GetTree().Quit(1); return; }
          this._lab.OnStart?.Invoke();
          this._standTestStage = StandTestStage.AfterDeploy;
        }
        break;
      case StandTestStage.AfterDeploy:
        if (this._standTestFrames > StandWorldBackFrame)
        {
          int n = this.StandCount();
          bool worldBack = this._enemy != null && this._enemy.Visible;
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
    foreach (var id in new[] { PartId.Head, PartId.Torso, PartId.ArmL, PartId.ArmR, PartId.Gun, PartId.PodL, PartId.PodR, PartId.LegL, PartId.LegR })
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
    if (this._targetIdx < 0 || this._targetIdx >= foes.Count)
    {
      return (-1, -1f, "?");
    }

    var t = foes[this._targetIdx];
    float r = t.W != null
        ? new Vector2(t.W.RootPos.X - this._player.RootPos.X, t.W.RootPos.Z - this._player.RootPos.Z).Length()
        : -1f;
    return (this._targetIdx, r, t.Spec != null ? t.Spec.Name : "?");
  }

  private void KillTarget(int idx)
  {
    var foes = this.OpposingTargets();
    var t = foes[idx];
    if (idx == 0) { this._hpEnemy = 0f; this._enemyDead = true; return; }
    if (this._foe != null && t.W == this._foe.Walker) { this._foe.Hp = 0f; this._foe.Dead = true; return; }
    foreach (var a in this._allies)
    {
      if (a.Walker == t.W) { a.Hp = 0f; a.Dead = true; return; }
    }
  }

  private bool FeedHas(string frag)
  {
    foreach (var e in this._feed)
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
    this._fpT += dt;
    if (this._fpPhase == FeedPhase.ResetOrder && this._fpT > FpResetSeconds)
    {
      this.ResetDuel();
      SendKey(Key.Key2, shift: true);
      this._fpPhase = FeedPhase.CheckReset; this._fpT = 0;
    }
    else if (this._fpPhase == FeedPhase.CheckReset && this._fpT > FpCheckSeconds)
    {
      Dbg.Print($"FEEDPROBE after reset: order={this._teamOrder} feedAttack={this.FeedHas("ATTACK MY TARGET")} labelVisible={(this._feedLabel != null
        && this._feedLabel.Visible)} labelText=[{(this._feedLabel != null ? this._feedLabel.Text : "null")}]");
      if (this._teamOrder != TeamOrder.AttackTarget || !this.FeedHas("ATTACK MY TARGET") || this._feedLabel == null || !this._feedLabel.Visible)
      { Dbg.Print("FEEDPROBE FAIL reset"); this.GetTree().Quit(1); return; }
      foreach (var a in this._allies)
      {
        if (a.Team == 0 && !a.Guard) { a.Hp = 0f; a.Dead = true; }
      }

      SendKey(Key.Key3, shift: true);
      this._fpPhase = FeedPhase.CheckWing; this._fpT = 0;
    }
    else if (this._fpPhase == FeedPhase.CheckWing && this._fpT > FpCheckSeconds)
    {
      Dbg.Print($"FEEDPROBE wing dead: order={this._teamOrder} feedClosest={this.FeedHas("ATTACK CLOSEST ENEMY")} labelVisible={(this._feedLabel != null
        && this._feedLabel.Visible)}");
      bool ok = this._teamOrder == TeamOrder.AttackNearby && this.FeedHas("ATTACK CLOSEST ENEMY") && this._feedLabel != null && this._feedLabel.Visible;
      Dbg.Print(ok ? "FEEDPROBE PASS" : "FEEDPROBE FAIL wing");
      this.GetTree().Quit(ok ? 0 : 1);
    }
  }

  private void UpdateAmbientProbe(float dt)
  {
    this._ambT += dt;
    this.StepAmbient(AmbStepSeconds);
    if (this._ambPhase == AmbientPhase.Rest && this._ambT > AmbRestSeconds)
    {
      this._ambRestServo = this._servoPlayer.VolumeDb;
      Dbg.Print($"AMBPROBE rest: windPlaying={this._windPlayer.Playing} windDb={this._windPlayer.VolumeDb:F1} servoPlaying={this._servoPlayer.Playing}"
        + $" servoDb={this._ambRestServo:F1}");
      this._ambPhase = AmbientPhase.Walking; this._ambT = 0;
    }
    else if (this._ambPhase == AmbientPhase.Walking)
    {
      this._playerVel = new Vector3(0f, 0f, AmbWalkSpeedZ);
      if (this._ambT > AmbWalkSeconds)
      {
        Dbg.Print($"AMBPROBE walking: servoDb={this._servoPlayer.VolumeDb:F1} pitch={this._servoPlayer.PitchScale:F2}");
        // Playing itself is not asserted: on this
        // VM's headless dummy audio driver it reads
        // False even for the pool voices that are
        // audibly fine on the owner's build (the sfx
        // probe showed the same). Stream assignment
        // and the gain/pitch mapping are the parts
        // observable here; audibility is his playtest.
        bool ok = this._windPlayer.Stream == this._sfxWind && this._servoPlayer.Stream == this._sfxServo
                  && this._windPlayer.VolumeDb > AmbWindDbMin && this._windPlayer.VolumeDb < AmbWindDbMax
                  && this._ambRestServo <= AmbRestServoMaxDb && this._servoPlayer.VolumeDb > AmbWalkServoMinDb;
        Dbg.Print(ok ? "AMBPROBE PASS" : "AMBPROBE FAIL");
        this.GetTree().Quit(ok ? 0 : 1);
      }
    }
  }

  private void UpdateTargetProbe(float dt)
  {
    this._tgtT += dt;
    if (this._tgtPhase == TargetPhase.FirstPick && this._tgtT > TgtFirstPickSeconds)
    {
      var (idx, range, name) = this.ActiveTargetReadout();
      Dbg.Print($"TGTPROBE first pick idx={idx} name={name} range={range:F0}");
      Dbg.Print($"TGTPROBE labels [{this._lblRange.Text}] [{this._lblReticle.Text}]");
      this._tgtFirstIdx = idx; this._tgtFirstRange = range;
      if (idx >= 0)
      {
        this.KillTarget(idx);
      }

      this._tgtPhase = TargetPhase.AfterKill; this._tgtT = 0;
    }
    else if (this._tgtPhase == TargetPhase.AfterKill && this._tgtT > TgtAfterKillSeconds)
    {
      var (idx, range, name) = this.ActiveTargetReadout();
      Dbg.Print($"TGTPROBE after kill idx={idx} name={name} range={range:F0}");
      bool ok = this._tgtFirstIdx >= 0 && this._tgtFirstRange > 0f && this._tgtFirstRange < TgtNearRangeMax
                && idx != this._tgtFirstIdx && range > 0f && range < TgtNearRangeMax && range >= this._tgtFirstRange - TgtRangeSlack;
      Dbg.Print(ok ? "TGTPROBE PASS" : "TGTPROBE FAIL");
      this.GetTree().Quit(ok ? 0 : 1);
    }
  }

  private void UpdateSfxProbe(float dt)
  {
    this._sfxT += dt;
    if (this._sfxPhase == SfxPhase.LaserBurst && this._sfxT > SfxLaserSeconds)
    {
      this.PlaySfx(this._sfxLaser, this._player.RootPos);
      for (int i = 0; i < SfxLaserBurstCount; i++)
      {
        this.PlaySfx(i % 2 == 0 ? this._sfxStepA : this._sfxHit, this._player.RootPos);
      }

      this._sfxPhase = SfxPhase.CannonBurst; this._sfxT = 0;
    }
    else if (this._sfxPhase == SfxPhase.CannonBurst && this._sfxT > SfxStepSeconds)
    {
      int holders = 0; bool playing = false;
      foreach (var p in this._sfxPool)
      {
        if (p.Stream == this._sfxLaser) { holders++; playing |= p.Playing; }
      }

      Dbg.Print($"SFXPROBE laser stream holders={holders} anyPlaying={playing} pool={this._sfxPool.Count}");
      if (holders != 1) { Dbg.Print("SFXPROBE FAIL laser"); this.GetTree().Quit(1); return; }
      // Phase 2 (2026-11-24): the cannon's turn - its
      // clip runs 1.92s, and a 24-sound expendable
      // burst (more than the whole pool) must not take
      // its player: protected voices are never stolen
      // while an expendable one is playing.
      this.PlaySfx(this._sfxCannon, this._player.RootPos);
      for (int i = 0; i < SfxBurstCount; i++)
      {
        this.PlaySfx(i % 2 == 0 ? this._sfxStepA : this._sfxHit, this._player.RootPos);
      }

      int cHolders = 0;
      foreach (var p in this._sfxPool)
      {
        if (p.Stream == this._sfxCannon)
        {
          cHolders++;
        }
      }

      Dbg.Print($"SFXPROBE cannon stream holders={cHolders}");
      if (cHolders != 1) { Dbg.Print("SFXPROBE FAIL cannon"); this.GetTree().Quit(1); return; }
      this._sfxPhase = SfxPhase.HitBurst; this._sfxT = 0;
    }
    else if (this._sfxPhase == SfxPhase.HitBurst && this._sfxT > SfxStepSeconds)
    {
      // Phase 3 (2026-11-24): the hit's turn - his
      // explosion recording (1.5s) was the one fight
      // sound left expendable, and salvo traffic kept
      // cutting it to a 'plastic bottle' pop. Reset the
      // pool, stage one hit, burst 24 expendable steps:
      // the hit's player must survive.
      foreach (var p in this._sfxPool) { p.Stop(); p.Stream = null; }
      for (int i = 0; i < this._sfxProtected.Count; i++)
      {
        this._sfxProtected[i] = false;
      }

      this.PlaySfx(this._sfxHit, this._player.RootPos);
      for (int i = 0; i < SfxBurstCount; i++)
      {
        this.PlaySfx(this._sfxStepA, this._player.RootPos);
      }

      int hHolders = 0;
      foreach (var p in this._sfxPool)
      {
        if (p.Stream == this._sfxHit)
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
    this._gaitT += dt;
    // Lateral audit, continuous: hip/knee/ankle laterals in the
    // enemy's facing frame, dumped through the whole stride so
    // the worst inward instant is visible, not just one sample.
    this._gaitDumpT += dt;
    if (this._gaitT > GaitDumpStartSeconds && this._gaitDumpT > GaitDumpIntervalSeconds)
    {
      this._gaitDumpT = 0f;
      var fwd = new Vector3(Mathf.Sin(this._enemy.LegsYaw), 0f, Mathf.Cos(this._enemy.LegsYaw));
      var right = new Vector3(fwd.Z, 0f, -fwd.X);
      foreach (var (legName, hip, knee, ankle, planted, stepT) in this._enemy.DebugLegJoints())
      {
        float Lat(Vector3 p) => (p - this._enemy.RootPos).Dot(right);
        Dbg.Print($"GAITDBG t={this._gaitT:F2} {legName}: hipLat={Lat(hip):F3} kneeLat={Lat(knee):F3} "
          + $"ankleLat={Lat(ankle):F3} planted={planted} stepT={stepT:F2}");
      }
      // Ground-contact audit (owner, 2026-11-15: "legs don't
      // touch the ground, gap between leg and shadow"): the
      // walker's sole-point error next to the VISUAL foot
      // bottom (lowest skinned foot vertex vs the terrain
      // under it), so a solver error and a bind/geometry
      // mismatch read as different numbers.
      Dbg.Print($"GAITDBG t={this._gaitT:F2} CONTACT soleDiffMax={this._enemy.MaxPlantedDiff():F3} " +
          $"footGapL={this._partsEnemy.FootVisualGap(PartId.LegL):F3} footGapR={this._partsEnemy.FootVisualGap(PartId.LegR):F3}");
      var joints = this._enemy.DebugLegJoints();
      var fwdW = RiderWalker.HeadingVec(this._enemy.LegsYaw);
      for (int i = 0; i < 2; i++)
      {
        if (!joints[i].Item5)
        {
          continue; // planted legs only
        }

        var pg = this._partsEnemy.FootPitchGaps(i == 0 ? PartId.LegL : PartId.LegR, joints[i].Item4, fwdW);
        Dbg.Print($"GAITDBG t={this._gaitT:F2} PITCH {(i == 0 ? "L" : "R")}: toeGap={pg.Toe:F3} heelGap={pg.Heel:F3}");
      }
    }
    if (this._gaitT > GaitCaptureSeconds && this._camMode != CamMode.EnemySide && this._camMode != CamMode.EnemyFront)
    {
      this.QueueCapture(ProofDir + "gait_hector.png", CaptureTags.Gait, CamMode.EnemySide, () =>
                this.QueueCapture(ProofDir + "gait_hector_front.png", CaptureTags.GaitF, CamMode.EnemyFront, () => this.GetTree().Quit()));
    }
  }

  private void UpdatePhotoTest(float dt)
  {
    this._photoT += dt;
    if (this._photoT > PhotoFpsWarmupSeconds) { this._fpsSum += (float)Engine.GetFramesPerSecond(); this._fpsN++; }
    if (this._photoPhase == PhotoPhase.Settle && this._photoT > PhotoSettleSeconds)
    {
      this._photoPhase = PhotoPhase.Capture;
      this.QueueCapture(ProofDir + "photo_tuft.png", CaptureTags.PTuft, CamMode.PhotoTuft, () =>
            this.QueueCapture(ProofDir + "photo_overview.png", CaptureTags.POver, CamMode.PhotoOver, () =>
                this.QueueCapture(ProofDir + "photo_ground.png", CaptureTags.PGround, CamMode.PhotoGround, () =>
                {
                  long draws = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
                  long prims = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
                  Dbg.Print($"PHOTO STATS drawCalls={draws} primitives={prims} avgFps={(this._fpsN > 0 ? this._fpsSum / this._fpsN : 0f):F1}"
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
    this._photoT += dt;
    if (this._grassStaged || this._photoT < GrassSettleSeconds)
    {
      return;
    }

    this._grassStaged = true;
    MultiMeshInstance3D found = null;
    var stack = new System.Collections.Generic.Stack<Node>();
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
    this._grassPos = t5.Origin;
    this.QueueCapture(ProofDir + "grass_close.png", CaptureTags.GClose, CamMode.GrassClose, () =>
        this.QueueCapture(ProofDir + "grass_top.png", CaptureTags.GTop, CamMode.GrassTop, () =>
        this.QueueCapture(ProofDir + "grass_field.png", CaptureTags.GField, CamMode.GrassField, () =>
        {
          Dbg.Print("GRASSSHOT DONE");
          this.GetTree().Quit(0);
        })));
  }

}
