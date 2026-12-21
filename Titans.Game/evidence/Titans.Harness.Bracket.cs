using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using Titans.Definitions;

namespace Titans;

// Titans module: test choreography: duel/weapons/breakable/terrain/photo drivers.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateBracketTest(float dt)
  {
    this.BracketT += dt;
    if (this.BracketT > BracketTimeoutSeconds) { this.BracketFail("timeout"); return; }
    if (!this.BracketStaged)
    {
      this.BracketStaged = true;
      if (!this.BracketActive) { this.BracketFail("bracket not active"); return; }
      if (this.PlayerSpec.Id != RiderSpecs.AvailableRiders[0].Id || this.EnemySpec.Id != RiderSpecs.AvailableRiders[1].Id)
      { this.BracketFail($"seats wrong: player={this.PlayerSpec.Id} enemy={this.EnemySpec.Id}"); return; }
      if (this.Foe0 == null || this.Foe0.Spec.Id != RiderSpecs.AvailableRiders[2].Id)
      { this.BracketFail($"foe seat should host the second team-2 rider, got {this.Foe0?.Spec.Id.ToString() ?? "none"}"); return; }
      if (this.Allies.Count != 2)
      { this.BracketFail($"expected 2 NPC records, got {this.Allies.Count}"); return; }
      foreach (var a in this.Allies)
      {
        if (a.Spec.Id == RiderSpecs.AvailableRiders[4].Id)
        {
          this.BracketFriend = a;
        }

        if (a.Spec.Id == RiderSpecs.AvailableRiders[3].Id)
        {
          this.BracketNpc = a;
        }
      }
      if (this.BracketFriend == null || this.BracketFriend.Team != 0)
      { this.BracketFail("the [4] rider should be a team-1 NPC record"); return; }
      if (this.BracketNpc == null || this.BracketNpc.Team != 2)
      { this.BracketFail("the [3] rider should be a team-3 NPC record"); return; }
      // Muster check: every bracket rider stands at its
      // own team's anchor, not on a fixed pad - the foe
      // seat (team 2) included.
      if (FlatDist(this.Foe0.Walker.RootPos, TeamAnchor(1)) > BracketAnchorTolerance)
      { this.BracketFail($"foe seat musters off its team anchor: {FlatDist(this.Foe0.Walker.RootPos, TeamAnchor(1)):F1}u"); return; }
      if (FlatDist(this.BracketNpc.Walker.RootPos, TeamAnchor(2)) > BracketAnchorTolerance)
      { this.BracketFail("team-3 NPC musters off its anchor"); return; }
      if (FlatDist(this.BracketFriend.Walker.RootPos, TeamAnchor(0)) > BracketAnchorTolerance)
      { this.BracketFail("team-1 NPC musters off its anchor"); return; }
      Dbg.Print("BRACKETTEST STAGE PASS seats host members; NPC records carry teams; musters are per-team");
      // Stage the fight: the team-3 NPC 30u from the driven rider.
      var s = PadPos(Main.SpawnPads[0]);
      var mp = s + new Vector3(BracketNpcOffsetX, 0f, 0f);
      mp.Y = Main.HeightAt(mp.X, mp.Z);
      this.BracketNpc.Walker.Teleport(mp, -Mathf.Pi / 2f);
      this.BracketNpc.Yaw = -Mathf.Pi / 2f;
      this.BracketNpc.PrevRoot = this.BracketNpc.Walker.RootPos;
      this.BracketNpcHome = mp;
      return;
    }
    this.UpdateEnemyAI(dt);
    if (this.Foe0 != null)
    {
      this.UpdateFoeAI(dt);
    }

    this.UpdateAlliesAI(dt);
    this.UpdateBracketAI(dt);
    this.Player.SetDrive(this.PlayerYaw, 0f);

    if (this.CurrentBracketPhase == BracketPhase.Fight)
    {
      // The team filter, checked live: the foe seat's
      // nearest rider is its own teammate (~12u); it must
      // never pick him.
      if (this.FoeTargetW == this.Enemy) { this.BracketFail("foe seat targeted its own teammate"); return; }
      if (this.BracketT > BracketFightSeconds)
      {
        float moved = FlatDist(this.BracketNpc.Walker.RootPos, this.BracketNpcHome);
        var bracketNpcTarget = this.BracketNpc.TargetW == null ? "none"
          : this.TeamOf(this.BracketNpc.TargetW).ToString(CultureInfo.InvariantCulture);
        Dbg.Print($"BRACKETTEST fight: npcMoved={moved:F1} bracketShots={this.BracketShots} "
          + $"npcTarget={bracketNpcTarget} playerHp={this.HpPlayer:F0}");
        if (this.BracketNpc.TargetW == null) { this.BracketFail("hostile NPC never picked a target"); return; }
        if (this.TeamOf(this.BracketNpc.TargetW) == 2) { this.BracketFail("hostile NPC targeted its own team"); return; }
        if (moved <= BracketMoveMin && this.BracketShots <= 0) { this.BracketFail("hostile NPC neither moved nor fired"); return; }
        Dbg.Print("BRACKETTEST FIGHT PASS hostile NPC engages another team; the foe seat never targets its teammate");
        this.CurrentBracketPhase = BracketPhase.End;
      }
    }
    else if (this.CurrentBracketPhase == BracketPhase.End)
    {
      // Last team standing: kill team 2's seats - teams
      // 1 and 3 remain, so no decision yet. Then kill
      // the team-3 NPC: team 1 alone remains and the arena is
      // announced decided.
      if (!this.EnemyDead)
      {
        this.ApplyDamage(this.Enemy, BracketKillDamage, DummyHit(this.Enemy, Roles.Enemy), Roles.Player);
      }

      if (this.Foe0 != null && !this.Foe0.Dead)
      {
        this.ApplyDamage(this.Foe0.Walker, BracketKillDamage, DummyHit(this.Foe0.Walker, Roles.Foe), Roles.Player);
      }

      if (this.BracketDecided) { this.BracketFail("arena decided with two teams still standing"); return; }
      this.ApplyDamage(this.BracketNpc.Walker, BracketKillDamage, DummyHit(this.BracketNpc.Walker, this.BracketNpc.Role), Roles.Player);
      if (!this.BracketDecided)
      { this.BracketFail($"arena not decided when the second-to-last team fell (decided={this.BracketDecided})"); return; }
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
    this.DeployT += dt;
    if (this.DeployT > DeployTimeoutSeconds) { this.DeployFail("timeout"); return; }
    if (!this.DeployStaged)
    {
      this.DeployStaged = true;
      if (this.Allies.Count != 0) { this.DeployFail($"expected a solo deploy start, got {this.Allies.Count} allies"); return; }
      AddStoryMember();
      AddStoryMember();
      if (TeamRoster.Story.Count != 3) { this.DeployFail($"lab Add path should give 3 roster members, got {TeamRoster.Story.Count}"); return; }
      this.RebuildAlliesForDeploy();
      if (this.Allies.Count != 2) { this.DeployFail($"deploy rebuild fielded {this.Allies.Count} allies, expected 2"); return; }
      foreach (var a in this.Allies)
      {
        if (a.Walker == null || !IsInstanceValid(a.Walker)) { this.DeployFail("rebuilt ally has no live walker"); return; }
        bool capped = false;
        foreach (var cap in this.Hit.Riders)
        {
          if (cap.Id == a.Role)
          {
            capped = true;
          }
        }

        if (!capped) { this.DeployFail($"rebuilt ally {a.Role} missing from the hit caps"); return; }
      }
      Dbg.Print($"DEPLOYTEST REBUILD PASS lab-added members take the field: {this.Allies[0].Spec.Id} + {this.Allies[1].Spec.Id}");
      // A second deploy with an unchanged roster is a
      // no-op: the same walkers stay.
      var w0 = this.Allies[0].Walker;
      this.RebuildAlliesForDeploy();
      if (this.Allies.Count != 2 || this.Allies[0].Walker != w0) { this.DeployFail("unchanged roster rebuilt anyway"); return; }
      Dbg.Print("DEPLOYTEST NOOP PASS an unchanged roster deploys as-is");
      Dbg.Print("DEPLOYTEST DONE");
      this.GetTree().Quit(0);
    }
  }

  private void UpdateFfaTest(float dt)
  {
    this.FfaT += dt;
    if (!this.FfaStaged)
    {
      this.FfaStaged = true;
      var c = new Vector3(0f, 0f, 0f);
      this.Player.Teleport(new Vector3(0f, Main.HeightAt(0f, FfaPlayerZ), FfaPlayerZ),
                RiderWalker.YawOf((c - this.Player.RootPos).Normalized()));
      this.Enemy.Teleport(new Vector3(FfaEnemyX, Main.HeightAt(FfaEnemyX, FfaEnemyZ), FfaEnemyZ),
                RiderWalker.YawOf((c - this.Enemy.RootPos).Normalized()));
      this.Foe0.Walker.Teleport(new Vector3(FfaFoeX, Main.HeightAt(FfaFoeX, FfaEnemyZ), FfaEnemyZ),
                RiderWalker.YawOf((c - this.Foe0.Walker.RootPos).Normalized()));
      this.FfaHome0 = this.Enemy.RootPos;
      this.FfaHome1 = this.Foe0.Walker.RootPos;
      Dbg.Print("FFATEST staged: three riders, 97u triangle around the mesa");
      return;
    }
    this.UpdateEnemyAI(dt);
    this.UpdateFoeAI(dt);
    if (this.FfaT > FfaTimeoutSeconds)
    {
      float moved0 = new Vector2(this.Enemy.RootPos.X - this.FfaHome0.X, this.Enemy.RootPos.Z - this.FfaHome0.Z).Length();
      float moved1 = new Vector2(this.Foe0.Walker.RootPos.X - this.FfaHome1.X, this.Foe0.Walker.RootPos.Z - this.FfaHome1.Z).Length();
      bool dmg = this.HpPlayer < this.PlayerSpec.MaxHp || this.HpEnemy < this.EnemySpec.MaxHp || this.Foe0.Hp < this.Foe0.Spec.MaxHp
          || this.ShieldPlayer < this.PlayerSpec.ShieldCapacity || this.ShieldEnemy < this.EnemySpec.ShieldCapacity
          || this.Foe0.Shield < this.Foe0.Spec.ShieldCapacity
          || AnyPartDamaged(this.PartsPlayer) || AnyPartDamaged(this.PartsEnemy) || AnyPartDamaged(this.Foe0.Parts);
      Dbg.Print($"FFATEST moved foe0={moved0:F1} foe={moved1:F1} shots foe0={this.EnemyShots} foe={this.FoeShots} anyDamage={dmg} hp P={this.HpPlayer:F0}"
        + $" E={this.HpEnemy:F0} F1={this.Foe0.Hp:F0}");
      if (moved0 > FfaMoveMin && moved1 > FfaMoveMin && this.EnemyShots > 0 && this.FoeShots > 0 && dmg)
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
    if (this.CurrentBrakeStage < BrakeStage.Accelerate)
    {
      this.CurrentBrakeStage = BrakeStage.Accelerate;
      this.Enemy.Teleport(new Vector3(0f, Main.HeightAt(0f, ParkedEnemyZ), ParkedEnemyZ), 0f);
      this.Player.Teleport(new Vector3(BrakeStageX, Main.HeightAt(BrakeStageX, BrakeStageZ), BrakeStageZ), Mathf.Pi);
      this.Player.SetDrive(Mathf.Pi, BrakeRunSpeed);
      Dbg.Print($"BRAKE staged: {this.PlayerSpec.Name} accelerating to run speed");
      return;
    }
    if (this.CurrentBrakeStage == BrakeStage.Accelerate)
    {
      if (this.Player.Speed >= BrakeReleaseSpeed)
      {
        this.BrakeT = 0f;
        this.Player.SetDrive(this.Player.LegsYaw, 0f);
        this.CurrentBrakeStage++;
        Dbg.Print($"BRAKE released at speed {this.Player.Speed:F2} - timing the stop");
      }
      return;
    }
    this.BrakeT += dt;
    if (this.Player.Speed <= BrakeStoppedSpeed || this.BrakeT > BrakeTimeoutSeconds)
    {
      string who = this.PlayerSpec.Name;
      bool pass = this.Player.Speed <= BrakeStoppedSpeed && this.BrakeT <= BrakePassSeconds;
      Dbg.Print($"BRAKE {who} stopTime={this.BrakeT:F2}s fromSpeed={BrakeRunSpeed} finalSpeed={this.Player.Speed:F2}");
      Dbg.Print(pass ? $"BRAKE {who} PASS stopped within one second" : $"BRAKE {who} FAIL stop took too long");
      int next = this.BrakeSubject + 1;
      if (next < BrakeSubjects.Length)
      {
        this.SetRiderSelection(BrakeSubjects[next], this.PlayerSpec.Id);
        this.ApplyLoadout();
        this.Player.Teleport(new Vector3(BrakeStageX, Main.HeightAt(BrakeStageX, BrakeStageZ), BrakeStageZ), Mathf.Pi);
        this.Player.SetDrive(Mathf.Pi, BrakeRunSpeed);
        this.BrakeSubject = next;
        this.CurrentBrakeStage = BrakeStage.Accelerate;
        Dbg.Print($"BRAKE staged: {this.PlayerSpec.Name} accelerating to run speed");
      }
      else
      {
        this.GetTree().Quit();
      }
    }
  }

}
