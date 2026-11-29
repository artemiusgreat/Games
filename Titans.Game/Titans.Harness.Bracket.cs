using Godot;
using System.Collections.Generic;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateBracketTest(float dt)
  {
    this._bracketT += dt;
    if (this._bracketT > BracketTimeoutSeconds) { this.BracketFail("timeout"); return; }
    if (!this._bracketStaged)
    {
      this._bracketStaged = true;
      if (!this._bracketActive) { this.BracketFail("bracket not active"); return; }
      if (this._playerSpec.Id != RiderSpecs.AvailableRiders[0].Id || this._enemySpec.Id != RiderSpecs.AvailableRiders[1].Id)
      { this.BracketFail($"seats wrong: player={this._playerSpec.Id} enemy={this._enemySpec.Id}"); return; }
      if (this._foe == null || this._foe.Spec.Id != RiderId.Prometheus)
      { this.BracketFail($"foe seat should host Prometheus, got {this._foe?.Spec.Id.ToString() ?? "none"}"); return; }
      if (this._allies.Count != 2)
      { this.BracketFail($"expected 2 NPC records, got {this._allies.Count}"); return; }
      foreach (var a in this._allies)
      {
        if (a.Spec.Id == RiderId.Demeter)
        {
          this._bracketFriend = a;
        }

        if (a.Spec.Id == RiderId.Medea)
        {
          this._bracketNpc = a;
        }
      }
      if (this._bracketFriend == null || this._bracketFriend.Team != 0)
      { this.BracketFail("Demeter should be a team-1 NPC record"); return; }
      if (this._bracketNpc == null || this._bracketNpc.Team != 2)
      { this.BracketFail("Medea should be a team-3 NPC record"); return; }
      // Muster check: every bracket rider stands at its
      // own team's anchor, not on a fixed pad - the foe
      // seat (Prometheus, team 2) included.
      if (FlatDist(this._foe.Walker.RootPos, TeamAnchor(1)) > BracketAnchorTolerance)
      { this.BracketFail($"foe seat musters off its team anchor: {FlatDist(this._foe.Walker.RootPos, TeamAnchor(1)):F1}u"); return; }
      if (FlatDist(this._bracketNpc.Walker.RootPos, TeamAnchor(2)) > BracketAnchorTolerance)
      { this.BracketFail("Medea musters off the team-3 anchor"); return; }
      if (FlatDist(this._bracketFriend.Walker.RootPos, TeamAnchor(0)) > BracketAnchorTolerance)
      { this.BracketFail("Demeter musters off the team-1 anchor"); return; }
      Dbg.Print("BRACKETTEST STAGE PASS seats host members; NPC records carry teams; musters are per-team");
      // Stage the fight: Medea 30u from the driven rider.
      var s = PadPos(Main.SpawnPads[0]);
      var mp = s + new Vector3(BracketNpcOffsetX, 0f, 0f);
      mp.Y = Main.HeightAt(mp.X, mp.Z);
      this._bracketNpc.Walker.Teleport(mp, -Mathf.Pi / 2f);
      this._bracketNpc.Yaw = -Mathf.Pi / 2f;
      this._bracketNpc.PrevRoot = this._bracketNpc.Walker.RootPos;
      this._bracketNpcHome = mp;
      return;
    }
    this.UpdateEnemyAI(dt);
    if (this._foe != null)
    {
      this.UpdateFoeAI(dt);
    }

    this.UpdateAlliesAI(dt);
    this.UpdateBracketAI(dt);
    this._player.SetDrive(this._playerYaw, 0f);

    if (this._bracketPhase == BracketPhase.Fight)
    {
      // The team filter, checked live: Prometheus's
      // nearest rider is his own teammate Hector (~12u);
      // he must never pick him.
      if (this._foeTargetW == this._enemy) { this.BracketFail("foe seat targeted its own teammate"); return; }
      if (this._bracketT > BracketFightSeconds)
      {
        float moved = FlatDist(this._bracketNpc.Walker.RootPos, this._bracketNpcHome);
        var bracketNpcTarget = this._bracketNpc.TargetW == null ? "none"
          : this.TeamOf(this._bracketNpc.TargetW).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Dbg.Print($"BRACKETTEST fight: npcMoved={moved:F1} bracketShots={this._bracketShots} "
          + $"npcTarget={bracketNpcTarget} playerHp={this._hpPlayer:F0}");
        if (this._bracketNpc.TargetW == null) { this.BracketFail("hostile NPC never picked a target"); return; }
        if (this.TeamOf(this._bracketNpc.TargetW) == 2) { this.BracketFail("hostile NPC targeted its own team"); return; }
        if (moved <= BracketMoveMin && this._bracketShots <= 0) { this.BracketFail("hostile NPC neither moved nor fired"); return; }
        Dbg.Print("BRACKETTEST FIGHT PASS hostile NPC engages another team; the foe seat never targets its teammate");
        this._bracketPhase = BracketPhase.End;
      }
    }
    else if (this._bracketPhase == BracketPhase.End)
    {
      // Last team standing: kill team 2's seats - teams
      // 1 and 3 remain, so no decision yet. Then kill
      // Medea: team 1 alone remains and the arena is
      // announced decided.
      if (!this._enemyDead)
      {
        this.ApplyDamage(this._enemy, BracketKillDamage, DummyHit(this._enemy, Roles.Enemy), Roles.Player);
      }

      if (this._foe != null && !this._foe.Dead)
      {
        this.ApplyDamage(this._foe.Walker, BracketKillDamage, DummyHit(this._foe.Walker, Roles.Foe), Roles.Player);
      }

      if (this._bracketDecided) { this.BracketFail("arena decided with two teams still standing"); return; }
      this.ApplyDamage(this._bracketNpc.Walker, BracketKillDamage, DummyHit(this._bracketNpc.Walker, this._bracketNpc.Role), Roles.Player);
      if (!this._bracketDecided)
      { this.BracketFail($"arena not decided when the second-to-last team fell (decided={this._bracketDecided})"); return; }
      Dbg.Print("BRACKETTEST END PASS last team standing decided exactly when the second-to-last team fell");
      Dbg.Print("BRACKETTEST DONE");
      this.GetTree().Quit(0);
    }
  }

  // The seeded bracket, by AvailableRiders index: team 1 = [0] (driven) + [4],
  // team 2 = [1] (enemy seat) + [2] (foe seat),
  // team 3 = [3] (hostile NPC record).
  private static void SeedBracketTest()
  {
    TeamRoster.Tourney.Clear();
    TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.AvailableRiders[0]), TeamRoster.Make(RiderSpecs.AvailableRiders[4]) });
    TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.AvailableRiders[1]), TeamRoster.Make(RiderSpecs.AvailableRiders[2]) });
    TeamRoster.Tourney.Add(new List<TeamMember> { TeamRoster.Make(RiderSpecs.AvailableRiders[3]) });
    TeamRoster.TourneyTeam = 0;
  }

  // The reported bug, staged exactly: the scene loads with
  // a one-rider roster (no NPC records), members are added
  // through the lab's own Add path, and the DEPLOY rebuild
  // must field them.
  private void UpdateDeployTest(float dt)
  {
    this._deployT += dt;
    if (this._deployT > DeployTimeoutSeconds) { this.DeployFail("timeout"); return; }
    if (!this._deployStaged)
    {
      this._deployStaged = true;
      if (this._allies.Count != 0) { this.DeployFail($"expected a solo deploy start, got {this._allies.Count} allies"); return; }
      AddStoryMember();
      AddStoryMember();
      if (TeamRoster.Story.Count != 3) { this.DeployFail($"lab Add path should give 3 roster members, got {TeamRoster.Story.Count}"); return; }
      this.RebuildAlliesForDeploy();
      if (this._allies.Count != 2) { this.DeployFail($"deploy rebuild fielded {this._allies.Count} allies, expected 2"); return; }
      foreach (var a in this._allies)
      {
        if (a.Walker == null || !IsInstanceValid(a.Walker)) { this.DeployFail("rebuilt ally has no live walker"); return; }
        bool capped = false;
        foreach (var cap in this._hit.Riders)
        {
          if (cap.Id == a.Role)
          {
            capped = true;
          }
        }

        if (!capped) { this.DeployFail($"rebuilt ally {a.Role} missing from the hit caps"); return; }
      }
      Dbg.Print($"DEPLOYTEST REBUILD PASS lab-added members take the field: {this._allies[0].Spec.Id} + {this._allies[1].Spec.Id}");
      // A second deploy with an unchanged roster is a
      // no-op: the same walkers stay.
      var w0 = this._allies[0].Walker;
      this.RebuildAlliesForDeploy();
      if (this._allies.Count != 2 || this._allies[0].Walker != w0) { this.DeployFail("unchanged roster rebuilt anyway"); return; }
      Dbg.Print("DEPLOYTEST NOOP PASS an unchanged roster deploys as-is");
      Dbg.Print("DEPLOYTEST DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdateFfaTest(float dt)
  {
    this._ffaT += dt;
    if (!this._ffaStaged)
    {
      this._ffaStaged = true;
      var c = new Vector3(0f, 0f, 0f);
      this._player.Teleport(new Vector3(0f, Main.HeightAt(0f, FfaPlayerZ), FfaPlayerZ),
                RiderWalker.YawOf((c - this._player.RootPos).Normalized()));
      this._enemy.Teleport(new Vector3(FfaEnemyX, Main.HeightAt(FfaEnemyX, FfaEnemyZ), FfaEnemyZ),
                RiderWalker.YawOf((c - this._enemy.RootPos).Normalized()));
      this._foe.Walker.Teleport(new Vector3(FfaFoeX, Main.HeightAt(FfaFoeX, FfaEnemyZ), FfaEnemyZ),
                RiderWalker.YawOf((c - this._foe.Walker.RootPos).Normalized()));
      this._ffaHome0 = this._enemy.RootPos;
      this._ffaHome1 = this._foe.Walker.RootPos;
      Dbg.Print("FFATEST staged: three riders, 97u triangle around the mesa");
      return;
    }
    this.UpdateEnemyAI(dt);
    this.UpdateFoeAI(dt);
    if (this._ffaT > FfaTimeoutSeconds)
    {
      float moved0 = new Vector2(this._enemy.RootPos.X - this._ffaHome0.X, this._enemy.RootPos.Z - this._ffaHome0.Z).Length();
      float moved1 = new Vector2(this._foe.Walker.RootPos.X - this._ffaHome1.X, this._foe.Walker.RootPos.Z - this._ffaHome1.Z).Length();
      bool dmg = this._hpPlayer < this._playerSpec.MaxHp || this._hpEnemy < this._enemySpec.MaxHp || this._foe.Hp < this._foe.Spec.MaxHp
          || AnyPartDamaged(this._partsPlayer) || AnyPartDamaged(this._partsEnemy) || AnyPartDamaged(this._foe.Parts);
      Dbg.Print($"FFATEST moved foe0={moved0:F1} foe={moved1:F1} shots foe0={this._enemyShots} foe={this._foeShots} anyDamage={dmg} hp P={this._hpPlayer:F0}"
        + $" E={this._hpEnemy:F0} F1={this._foe.Hp:F0}");
      if (moved0 > FfaMoveMin && moved1 > FfaMoveMin && this._enemyShots > 0 && this._foeShots > 0 && dmg)
      {
        Dbg.Print("FFATEST PASS both opponents closed, fired, and drew blood in the free-for-all");
        this.GetTree().Quit(0);
      }
      else
      {
        Dbg.Err("FFATEST FAIL: the free-for-all did not develop as required");
        this.GetTree().Quit(1);
      }
    }
  }

  private void UpdateBrakeTest(float dt)
  {
    if (this._brakeStage < BrakeStage.Accelerate)
    {
      this._brakeStage = BrakeStage.Accelerate;
      this._enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, ParkedEnemyZ), ParkedEnemyZ), 0f);
      this._player.Teleport(new Vector3(BrakeStageX, Main.HeightAt(BrakeStageX, BrakeStageZ), BrakeStageZ), Mathf.Pi);
      this._player.SetDrive(Mathf.Pi, BrakeRunSpeed);
      Dbg.Print($"BRAKE staged: {this._playerSpec.Name} accelerating to run speed");
      return;
    }
    if (this._brakeStage == BrakeStage.Accelerate)
    {
      if (this._player.Speed >= BrakeReleaseSpeed)
      {
        this._brakeT = 0f;
        this._player.SetDrive(this._player.LegsYaw, 0f);
        this._brakeStage++;
        Dbg.Print($"BRAKE released at speed {this._player.Speed:F2} - timing the stop");
      }
      return;
    }
    this._brakeT += dt;
    if (this._player.Speed <= BrakeStoppedSpeed || this._brakeT > BrakeTimeoutSeconds)
    {
      string who = this._playerSpec.Name;
      bool pass = this._player.Speed <= BrakeStoppedSpeed && this._brakeT <= BrakePassSeconds;
      Dbg.Print($"BRAKE {who} stopTime={this._brakeT:F2}s fromSpeed={BrakeRunSpeed} finalSpeed={this._player.Speed:F2}");
      Dbg.Print(pass ? $"BRAKE {who} PASS stopped within one second" : $"BRAKE {who} FAIL stop took too long");
      int next = this._brakeSubject + 1;
      if (next < BrakeSubjects.Length)
      {
        this.SetRiderSelection(BrakeSubjects[next], this._playerSpec.Id);
        this.ApplyLoadout();
        this._player.Teleport(new Vector3(BrakeStageX, Main.HeightAt(BrakeStageX, BrakeStageZ), BrakeStageZ), Mathf.Pi);
        this._player.SetDrive(Mathf.Pi, BrakeRunSpeed);
        this._brakeSubject = next;
        this._brakeStage = BrakeStage.Accelerate;
        Dbg.Print($"BRAKE staged: {this._playerSpec.Name} accelerating to run speed");
      }
      else
      {
        this.GetTree().Quit();
      }
    }
  }

}
