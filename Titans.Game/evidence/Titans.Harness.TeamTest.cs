using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: the team test (--team-test) - the Story
// team under fire, asserting the leader's orders end to
// end. Split from Titans.Harness.Team.cs (2026-12-06):
// the orders work outgrew that file's line cap.
public partial class Titans
{

  private void UpdateTeamTest(float dt)
  {
    this.TeamT += dt;
    if (!this.TeamStaged)
    {
      this.TeamStaged = true;
      if (this.Allies.Count != 2) { this.TeamFail($"expected 2 allies from the seeded roster, got {this.Allies.Count}"); return; }
      Dbg.Print($"TEAMTEST staged: leader slot {this.LeaderSlot} {this.PlayerSpec.Id}, allies {this.Allies[0].Spec.Id} + {this.Allies[1].Spec.Id}");
      // FORM phase first (owner, 2026-11-15): the
      // leader stands still at the home pad, both
      // followers start AHEAD of him - ally 0 dead ahead,
      // its station dead astern, the hardest case - and
      // must form up behind him without ever displacing
      // him or closing inside the universal separation.
      var hBase = PadPos(Main.SpawnPads[0]);
      var eBase = PadPos(Main.SpawnPads[1]);
      var dir = eBase - hBase; dir.Y = 0; dir = dir.Normalized();
      float face = RiderWalker.YawOf(dir);
      var pPos = hBase; pPos.Y = Main.HeightAt(pPos.X, pPos.Z);
      this.Player.Teleport(pPos, face);
      this.PlayerYaw = face;
      this.TeamPlayerHome = this.Player.RootPos;
      this.TeamMinSep = TeamMinSepUnmeasured;
      var rgt = new Vector3(-dir.Z, 0, dir.X);
      var ap0 = pPos + dir * TeamAllyAhead0; ap0.Y = Main.HeightAt(ap0.X, ap0.Z);
      this.Allies[0].Walker.Teleport(ap0, face + Mathf.Pi);
      this.Allies[0].Yaw = face + Mathf.Pi;
      this.Allies[0].PrevRoot = this.Allies[0].Walker.RootPos;
      var ap1 = pPos + dir * TeamAllyAhead1 + rgt * TeamAllySide1; ap1.Y = Main.HeightAt(ap1.X, ap1.Z);
      this.Allies[1].Walker.Teleport(ap1, face + Mathf.Pi);
      this.Allies[1].Yaw = face + Mathf.Pi;
      this.Allies[1].PrevRoot = this.Allies[1].Walker.RootPos;
      this.TeamAllyPrev0 = this.Allies[0].Walker.RootPos;
      this.TeamAllyPrev1 = this.Allies[1].Walker.RootPos;
      this.TeamAllyPeak = 0f;
      this.CurrentTeamPhase = TeamPhase.Forming;
      return;
    }
    this.PassCommandIfNeeded();
    this.UpdateEnemyAI(dt);
    if (this.Foe0 != null)
    {
      this.UpdateFoeAI(dt);
    }

    this.UpdateAlliesAI(dt);
    this.Player.SetDrive(this.PlayerYaw, 0f);

    // Sparring rule: both sides are topped up through
    // the live-fire phases - those phases judge movement,
    // fire, engagement and the orders' fallbacks, and
    // the command-pass phase after them needs a living
    // ally. The harness still executes each phase's
    // kill itself, so no fallback is faked.
    if (this.CurrentTeamPhase == TeamPhase.Fight || this.CurrentTeamPhase == TeamPhase.Attack
        || this.CurrentTeamPhase == TeamPhase.Nearby)
    {
      if (this.HpEnemy < TeamSparEnemyHp)
      {
        this.HpEnemy = TeamSparEnemyHp;
      }

      if (this.Foe0 != null && !this.Foe0.Dead && this.Foe0.Hp < TeamSparEnemyHp)
      {
        this.Foe0.Hp = TeamSparEnemyHp;
      }

      foreach (var a in this.Allies)
      {
        if (!a.Dead && a.Hp < TeamSparEnemyHp)
        {
          a.Hp = TeamSparEnemyHp;
        }
      }
    }

    this.TeamPhaseTick(dt);
  }

  private void TeamPhaseTick(float dt)
  {
    if (this.CurrentTeamPhase == TeamPhase.Forming)
    {
      this.TeamForming(dt);
    }

    if (this.CurrentTeamPhase == TeamPhase.Attack)
    {
      this.TeamAttackTick();
    }
    else if (this.CurrentTeamPhase == TeamPhase.AttackFallback && this.TeamT > TeamFallbackSeconds)
    {
      this.TeamAttackFallback();
    }
    else if (this.CurrentTeamPhase == TeamPhase.Nearby)
    {
      this.TeamNearbyTick();
    }
    else if (this.CurrentTeamPhase == TeamPhase.NearbyFallback && this.TeamT > TeamFallbackSeconds)
    {
      this.TeamNearbyFallback();
    }
    else if (this.CurrentTeamPhase == TeamPhase.Protect)
    {
      this.TeamProtectTick();
    }
    else if (this.CurrentTeamPhase == TeamPhase.ProtectFallback && this.TeamT > TeamFallbackSeconds)
    {
      this.TeamProtectFallback();
    }

    if (this.CurrentTeamPhase == TeamPhase.Hold && !this.TeamHoldSnapped && this.TeamT > TeamHoldSettleSeconds)
    {
      this.TeamHoldPos = this.Allies[0].Walker.RootPos + this.Allies[1].Walker.RootPos;
      this.TeamHoldSnapped = true;
    }

    if (this.CurrentTeamPhase == TeamPhase.Fight && this.TeamT > TeamFightSeconds)
    {
      this.TeamFight();
    }
    else if (this.CurrentTeamPhase == TeamPhase.Hold && this.TeamT > TeamHoldSeconds)
    {
      var now = this.Allies[0].Walker.RootPos + this.Allies[1].Walker.RootPos;
      float drift = (now - this.TeamHoldPos).Length();
      Dbg.Print($"TEAMTEST hold: drift={drift:F2} shots {this.TeamHoldShots}->{this.AllyShots}");
      if (drift > TeamHoldDriftMax) { this.TeamFail("FULL STOP did not freeze the team"); return; }
      if (this.AllyShots != this.TeamHoldShots) { this.TeamFail("allies fired under FULL STOP"); return; }
      Dbg.Print("TEAMTEST HOLD PASS full stop froze movement and fire");
      this.CurrentTeamPhase = TeamPhase.PassSetup;
    }
    else if (this.CurrentTeamPhase == TeamPhase.PassSetup)
    {
      Ally want = null;
      foreach (var a in this.Allies)
      {
        if (!a.Dead && (want == null || a.Slot < want.Slot))
        {
          want = a;
        }
      }

      if (want == null) { this.TeamFail("no living ally to take command"); return; }
      this.TeamWantSlot = want.Slot;
      this.TeamWantSpec = want.Spec.Id;
      this.ApplyDamage(this.Player, TeamKillDamage, DummyHit(this.Player, Roles.Player), Roles.Enemy);
      if (!this.PlayerDead) { this.TeamFail("leader death did not register"); return; }
      this.CurrentTeamPhase = TeamPhase.PassCheck; // the pass lands at the top of the next frame
    }
    else if (this.CurrentTeamPhase == TeamPhase.PassCheck)
    {
      if (this.LeaderSlot != this.TeamWantSlot || this.PlayerSpec.Id != this.TeamWantSpec)
      {
        this.TeamFail($"command pass wrong: leaderSlot={this.LeaderSlot} spec={this.PlayerSpec.Id}, wanted {this.TeamWantSlot}/{this.TeamWantSpec}"
        + $""); return;
      }
      if (this.PlayerDead) { this.TeamFail("the new leader is still flagged dead"); return; }
      Dbg.Print($"TEAMTEST PASS PASS command passed to slot {this.LeaderSlot} ({this.PlayerSpec.Id})");
      this.TeamDialog?.Open(this.TeamRows());
      this.QueueCapture("/tmp/team_screen.png", CaptureTags.TeamScreen, CamMode.Chase);
      this.CurrentTeamPhase = TeamPhase.End;
    }
    else if (this.CurrentTeamPhase == TeamPhase.End && this.TeamT > TeamEndSeconds)
    {
      if (!this.EnemyDead)
      {
        this.ApplyDamage(this.Enemy, TeamKillDamage, DummyHit(this.Enemy, Roles.Enemy), Roles.Player);
      }

      if (this.Foe0 != null && !this.Foe0.Dead)
      {
        this.ApplyDamage(this.Foe0.Walker, TeamKillDamage, DummyHit(this.Foe0.Walker, Roles.Foe), Roles.Player);
      }

      if (!this.MissionDone) { this.TeamFail("mission did not complete with both defenders down and the team standing"); return; }
      Dbg.Print("TEAMTEST END PASS mission completed on the team rule");
      Dbg.Print("TEAMTEST DONE");
      this.GetTree().Quit(0);
    }
  }

  private void TeamForming(float dt)
  {
    foreach (var a in this.Allies)
    {
      this.TeamMinSep = Mathf.Min(this.TeamMinSep, FlatDist(a.Walker.RootPos, this.Player.RootPos));
    }

    if (dt > 0f)
    {
      this.TeamAllyPeak = Mathf.Max(this.TeamAllyPeak,
        Mathf.Max(FlatDist(this.Allies[0].Walker.RootPos, this.TeamAllyPrev0),
                  FlatDist(this.Allies[1].Walker.RootPos, this.TeamAllyPrev1)) / dt);
    }

    this.TeamAllyPrev0 = this.Allies[0].Walker.RootPos;
    this.TeamAllyPrev1 = this.Allies[1].Walker.RootPos;

    if (this.TeamT > TeamFormSeconds)
    {
      float drift = FlatDist(this.Player.RootPos, this.TeamPlayerHome);
      float need = this.Player.CollisionRadius + RiderBody.Gap - TeamSepSlack
          + Mathf.Min(this.Allies[0].Walker.CollisionRadius, this.Allies[1].Walker.CollisionRadius);
      float d0 = FlatDist(this.Allies[0].Walker.RootPos, this.Player.RootPos);
      float d1 = FlatDist(this.Allies[1].Walker.RootPos, this.Player.RootPos);
      Dbg.Print($"TEAMTEST form: drift={drift:F2} minSep={this.TeamMinSep:F2} (need >= {need:F2}) allyDist={d0:F1}/{d1:F1}");
      Dbg.Print($"TEAMTEST form run: allyPeak={this.TeamAllyPeak:F1} (run needs > {this.Allies[0].Spec.MaxSpeed * TeamRunPeakFactor:F1})");
      if (this.TeamAllyPeak <= this.Allies[0].Spec.MaxSpeed * TeamRunPeakFactor)
      { this.TeamFail("followers travelled at walk under an explicit order - the run rule did not apply"); return; }
      if (drift > TeamFormDriftMax) { this.TeamFail("a follower displaced the stationary leader"); return; }
      if (this.TeamMinSep < need) { this.TeamFail("a follower closed inside the universal separation"); return; }
      if (d0 > TeamFormReachMax || d1 > TeamFormReachMax) { this.TeamFail("followers did not reach the formation"); return; }
      Dbg.Print("TEAMTEST FORM PASS followers formed up without touching the leader");
      // Re-stage the fight (the original staging).
      var eBase = PadPos(Main.SpawnPads[1]);
      var hBase = PadPos(Main.SpawnPads[0]);
      var dir = hBase - eBase; dir.Y = 0; dir = dir.Normalized();
      var pPos = eBase + dir * TeamFightPlayerOffset; pPos.Y = Main.HeightAt(pPos.X, pPos.Z);
      float face = RiderWalker.YawOf(-dir);
      this.Player.Teleport(pPos, face);
      this.PlayerYaw = face;
      foreach (var a in this.Allies)
      {
        var ap = eBase + dir * TeamFightAllyOffset + new Vector3(-dir.Z, 0, dir.X) * (a.Slot == 1 ? -TeamFightAllySide : TeamFightAllySide);
        ap.Y = Main.HeightAt(ap.X, ap.Z);
        a.Walker.Teleport(ap, face);
        a.Yaw = face;
        a.PrevRoot = a.Walker.RootPos;
      }
      this.TeamAllyHome0 = this.Allies[0].Walker.RootPos;
      this.TeamAllyHome1 = this.Allies[1].Walker.RootPos;
      this.CurrentTeamPhase = TeamPhase.Fight;
      this.TeamT = 0f;
    }
  }

  private void TeamFight()
  {
    float m0 = FlatDist(this.Allies[0].Walker.RootPos, this.TeamAllyHome0);
    float m1 = FlatDist(this.Allies[1].Walker.RootPos, this.TeamAllyHome1);
    Dbg.Print($"TEAMTEST fight: allyMoved={m0:F1}/{m1:F1} allyShots={this.AllyShots} enemyShots={this.EnemyShots} engaged={this.Foe0Engaged}"
      + $" hpE={this.HpEnemy:F0} hpF={(this.Foe0?.Hp ?? -1):F0} teamHp={this.HpPlayer:F0}/{this.Allies[0].Hp:F0}/{this.Allies[1].Hp:F0}");
    if (m0 + m1 <= TeamFightMoveMin) { this.TeamFail("allies did not move to engage"); return; }
    if (this.AllyShots <= 0) { this.TeamFail("allies never fired"); return; }
    if (!this.Foe0Engaged) { this.TeamFail("defender never engaged the team"); return; }
    Dbg.Print("TEAMTEST FIGHT PASS allies closed and fired; the defender engaged the team");
    this.QueueCapture("/tmp/team_fight.png", CaptureTags.TeamFight, CamMode.Chase);
    // ATTACK phase (owner, 2026-12-06): the bounded
    // order - bind Attack my target to a living foe (the
    // duel seat preferred), assert the team engages only
    // that rider, then destroy it and assert the order
    // fell back to Follow me by itself.
    var foes = this.OpposingTargets();
    int pick = -1;
    for (int i = 0; i < foes.Count; i++)
    {
      if (!foes[i].Dead && foes[i].W != null) { pick = i; break; }
    }

    if (pick < 0) { this.TeamFail("no living foe to bind the attack order to"); return; }
    // The ordered foe is staged at engagement range of
    // the first ally: this phase verifies the order's
    // binding, exclusivity and fallback - cross-map
    // travel is the Forming phase's run proof, and the
    // mission's other defender stands ~900u away.
    var ow = foes[pick].W;
    var anchor = this.Allies[0].Walker.RootPos;
    var dir = ow.RootPos - anchor; dir.Y = 0f;
    dir = dir.LengthSquared() > 1f ? dir.Normalized() : new Vector3(1f, 0f, 0f);
    var spot = anchor + dir * TeamAttackStageDist;
    spot.Y = Main.HeightAt(spot.X, spot.Z);
    ow.Teleport(spot, RiderWalker.YawOf(-dir));
    this.TargetIdx = pick;
    this.TeamOrderedW = foes[pick].W;
    this.TeamAttackShots = this.AllyShots;
    this.SetTeamOrder(TeamOrder.AttackTarget);
    this.TeamT = 0f;
    this.CurrentTeamPhase = TeamPhase.Attack;
  }

  private void TeamAttackTick()
  {
    foreach (var a in this.Allies)
    {
      if (!a.Dead && a.TargetW != null && a.TargetW != this.TeamOrderedW)
      {
        this.TeamFail("an ally engaged a non-ordered target under ATTACK MY TARGET");
        return;
      }
    }

    if (this.TeamT <= TeamAttackSeconds)
    {
      return;
    }

    if (this.AllyShots <= this.TeamAttackShots) { this.TeamFail("allies never fired on the ordered target"); return; }
    if (!this.KillFoeWalker(this.TeamOrderedW)) { this.TeamFail("the ordered target did not die"); return; }
    this.TeamT = 0f;
    this.CurrentTeamPhase = TeamPhase.AttackFallback;
  }

  private bool KillFoeWalker(RiderWalker w)
  {
    if (w == this.Enemy)
    {
      this.ApplyDamage(this.Enemy, TeamKillDamage, DummyHit(this.Enemy, Roles.Enemy), Roles.Player);
      return this.EnemyDead;
    }

    if (this.Foe0 != null && w == this.Foe0.Walker)
    {
      this.ApplyDamage(this.Foe0.Walker, TeamKillDamage, DummyHit(this.Foe0.Walker, Roles.Foe), Roles.Player);
      return this.Foe0.Dead;
    }

    return false;
  }

  private void TeamAttackFallback()
  {
    if (this.CurrentTeamOrder != TeamOrder.Follow)
    {
      this.TeamFail("ATTACK MY TARGET did not fall back to Follow me when the ordered target was destroyed");
      return;
    }

    Dbg.Print("TEAMTEST ATTACK PASS the order fell back to Follow me on the kill; the team never engaged the other foe");
    // NEARBY setup: the surviving foe is re-staged inside
    // the trigger range of the LEADER (the 2026-12-07
    // anchor rule) - Attack closest must latch onto it,
    // clear it, and fall back on its own.
    RiderWalker survivor = null;
    foreach (var t in this.OpposingTargets())
    {
      if (!t.Dead && t.W != null) { survivor = t.W; break; }
    }

    if (survivor == null)
    {
      this.TeamToHold();
      return;
    }

    this.TeamNearbyW = survivor;
    var from = this.Player.RootPos;
    var dir = survivor.RootPos - from; dir.Y = 0f;
    dir = dir.LengthSquared() > 1f ? dir.Normalized() : new Vector3(1f, 0f, 0f);
    var spot = from + dir * TeamNearbyStageDist;
    spot.Y = Main.HeightAt(spot.X, spot.Z);
    survivor.Teleport(spot, RiderWalker.YawOf(-dir));
    this.TeamNearbyShots = this.AllyShots;
    this.SetTeamOrder(TeamOrder.AttackNearby);
    this.TeamT = 0f;
    this.CurrentTeamPhase = TeamPhase.Nearby;
  }

  private void TeamNearbyTick()
  {
    if (this.TeamT <= TeamNearbySeconds)
    {
      return;
    }

    if (this.AllyShots <= this.TeamNearbyShots) { this.TeamFail("ATTACK CLOSEST ENEMY never engaged the foe staged inside its trigger range"); return; }
    if (!this.KillFoeWalker(this.TeamNearbyW)) { this.TeamFail("the staged foe did not die"); return; }
    this.TeamT = 0f;
    this.CurrentTeamPhase = TeamPhase.NearbyFallback;
  }

  private void TeamNearbyFallback()
  {
    if (this.CurrentTeamOrder != TeamOrder.Follow)
    {
      this.TeamFail("ATTACK CLOSEST ENEMY did not fall back to Follow me once its range was clear");
      return;
    }

    Dbg.Print("TEAMTEST NEARBY PASS the order latched on the staged foe, cleared it and fell back to Follow me");
    this.SetTeamOrder(TeamOrder.ProtectCompanion);
    this.TeamT = 0f;
    this.CurrentTeamPhase = TeamPhase.Protect;
  }

  private void TeamProtectTick()
  {
    if (this.TeamT <= TeamProtectSeconds)
    {
      return;
    }

    if (this.CurrentTeamOrder != TeamOrder.ProtectCompanion) { this.TeamFail("PROTECT MY COMPANION dropped while its companion still stands"); return; }
    if (this.BoundCompanion == null) { this.TeamFail("PROTECT MY COMPANION never bound a companion"); return; }
    this.BoundCompanion.Hp = 0f;
    this.BoundCompanion.Dead = true;
    this.TeamT = 0f;
    this.CurrentTeamPhase = TeamPhase.ProtectFallback;
  }

  private void TeamProtectFallback()
  {
    if (this.CurrentTeamOrder != TeamOrder.Follow)
    {
      this.TeamFail("PROTECT MY COMPANION did not fall back to Follow me when its companion was killed");
      return;
    }

    Dbg.Print("TEAMTEST PROTECT PASS the order stood by its companion and fell back to Follow me on his death");
    this.TeamToHold();
  }

  private void TeamToHold()
  {
    this.SetTeamOrder(TeamOrder.Hold);
    this.TeamHoldPos = this.Allies[0].Walker.RootPos + this.Allies[1].Walker.RootPos;
    this.TeamHoldShots = this.AllyShots;
    this.TeamHoldSnapped = false;
    this.TeamT = 0f;
    this.CurrentTeamPhase = TeamPhase.Hold;
  }


  // ---------- team test (--team-test) ----------
  // The Story team under fire: three roster riders staged in
  // engagement range of defender 1's base. Asserts, in order:
  // the followers form up at RUN under the standing order;
  // the allies close and fire under the default order while
  // the defender engages the team; ATTACK MY TARGET binds
  // the team to the one ordered rider and falls back to
  // Follow me by itself when that rider is destroyed; FULL
  // STOP freezes movement and fire; ATTACK CLOSEST ENEMY
  // latches on a foe staged inside its trigger range,
  // clears it and falls back on its own; PROTECT MY
  // COMPANION stands until its companion is killed and
  // falls back on its own; killing the leader passes
  // command to the first living ally; killing both
  // defenders completes the mission on the team rule.
  private float TeamT;
  private bool TeamStaged;
  private enum TeamPhase { Forming = -1, Fight, Attack, AttackFallback, Nearby, NearbyFallback, Protect, ProtectFallback, Hold, PassSetup, PassCheck, End }
  private const float TeamAttackSeconds = 16f;
  private const float TeamAttackStageDist = 120f;
  private const float TeamFallbackSeconds = 6f;
  private const float TeamNearbySeconds = 14f;
  private const float TeamNearbyStageDist = 120f; // inside the leader-anchored trigger (150)
  private const float TeamProtectSeconds = 5f;
  private const float TeamRunPeakFactor = 1.5f; // order movement must peak past walk x this - the run gait is x3
  private int TeamAttackShots, TeamNearbyShots;
  private RiderWalker TeamOrderedW, TeamNearbyW;
  private Vector3 TeamAllyPrev0, TeamAllyPrev1;
  private float TeamAllyPeak;
  private const float TeamKillDamage = 99999f;
  private const float TeamMinSepUnmeasured = 9999f;
  private const float TeamAllyAhead0 = 30f;
  private const float TeamAllyAhead1 = 36f;
  private const float TeamAllySide1 = 12f;
  private const float TeamFormSeconds = 24f;
  private const float TeamFormDriftMax = 0.5f;
  private const float TeamFormReachMax = 30f;
  private const float TeamSepSlack = 0.75f;
  private const float TeamFightPlayerOffset = 120f; // inside the leader-anchored Follow trigger (150): the foe must be in the LEADER's range
  private const float TeamFightAllyOffset = 138f;
  private const float TeamFightAllySide = 14f;
  private const float TeamFightSeconds = 26f;
  private const float TeamFightMoveMin = 15f;
  private const float TeamHoldSeconds = 31f;
  private const float TeamHoldSettleSeconds = 3f;
  private const float TeamSparEnemyHp = 100f;
  private bool TeamHoldSnapped;
  private const float TeamHoldDriftMax = 2.5f;
  private const float TeamEndSeconds = 35f;
  private TeamPhase CurrentTeamPhase;
  private Vector3 TeamAllyHome0, TeamAllyHome1, TeamHoldPos;
  private Vector3 TeamPlayerHome;
  private float TeamMinSep;
  private int TeamHoldShots, TeamWantSlot;
  private RiderId TeamWantSpec;
}
