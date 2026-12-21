using Godot;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateHud()
  {
    if (this.BarPlayer == null)
    {
      return;
    }

    this.UpdateTargetFrame();
    this.BarPlayer.Value = this.HpPlayer / this.PlayerSpec.MaxHp;
    this.BarPlayerShield.Value = this.ShieldPlayer / this.PlayerSpec.ShieldCapacity;
    // No class in the corner titles (owner, 2026-12-14).
    this.LblPlayerHp.Text =
      $"{Capitalized(this.PlayerSpec.Name)} - {this.HpPlayer:F0} HP · {this.ShieldPlayer:F0} SH";
    // The framed icon follows the active rider and its
    // per-part damage (UpdateRiderIcon).
    UpdateRiderIcon(this.PlayerIcon, this.PlayerSpec, this.PartsPlayer,
      this.PlayerSpec.MaxHp > 0f ? this.HpPlayer / this.PlayerSpec.MaxHp : 0f, this.PlayerDead,
      GameTheme.Team.RiderIconTint, GameTheme.Team.RiderIconDamagedTint,
      GameTheme.Team.RiderIconDestroyedTint);
    this.UpdateTeamHp();
    // Group aliveness (owner's lab groups): a group is dead when every mounting part that carries it is lost.
    var grpDead = new bool[this.Groups.Count];
    for (int gi = 0; gi < this.Groups.Count; gi++)
    {
      grpDead[gi] = !this.WeaponAlive(gi);
    }

    // ONE active enemy (owner): Tab cycles the living foes, and
    // the red bar belongs to the active one only - and even then
    // it appears only while a living weapon group can reach it.
    var foes = this.OpposingTargets();
    this.PickTargetIdx(foes); // a live pick stands; an empty/dead one becomes the nearest living foe
    var tgt = foes[this.TargetIdx];
    float tgtRange = tgt.W != null
        ? new Vector2(tgt.W.RootPos.X - this.Player.RootPos.X,
                      tgt.W.RootPos.Z - this.Player.RootPos.Z).Length()
        : float.MaxValue;
    float reach = 0f;
    for (int gi = 0; gi < this.Groups.Count; gi++)
    {
      if (grpDead[gi])
      {
        continue;
      }

      foreach (var g in this.Groups[gi].Guns)
      {
        if (this.PartsPlayer.Alive(g.Slot))
        {
          reach = Mathf.Max(reach, g.Def.Range);
        }
      }
    }
    bool tgtShown = tgt.W != null && !tgt.Dead && tgtRange <= reach;
    this.TargetHeader.Visible = tgtShown;
    if (tgtShown)
    {
      this.LblEnemyHp.Text = $"{Capitalized(tgt.Spec.Name)} - {tgt.Hp:F0} HP · {tgt.Shield:F0} SH";
      this.BarEnemy.Value = tgt.Hp / tgt.Spec.MaxHp;
      this.BarEnemyShield.Value = tgt.Shield / tgt.Spec.ShieldCapacity;
      // The target icon shows the enemy's per-part damage
      // (owner, 2026-12-14), same layered system as the
      // team side, styled from [target].
      UpdateRiderIcon(this.TargetIcon, tgt.Spec, tgt.Parts,
        tgt.Spec.MaxHp > 0f ? tgt.Hp / tgt.Spec.MaxHp : 0f, false,
        GameTheme.Target.RiderIconTint, GameTheme.Target.RiderIconDamagedTint,
        GameTheme.Target.RiderIconDestroyedTint);
    }
    // The second foe's own readout is retired - one target only.
    this.LblFoeHp.Visible = false;
    this.BarFoe.Visible = false;
    this.UpdateWeaponRowsHud();
    this.UpdateThrusterRow();
    this.UpdateRangeReadout(tgt, tgtRange);
    this.UpdateRadarAndFeed();
  }

  private void SetHudPanelsVisible(bool v)
  {
    if (this.PanelHealth != null)
    {
      this.PanelHealth.Visible = v;
    }

    if (this.PanelWeapons != null)
    {
      this.PanelWeapons.Visible = v;
    }

    if (this.PanelTarget != null)
    {
      this.PanelTarget.Visible = v;
    }

    if (this.PanelRadar != null)
    {
      this.PanelRadar.Visible = v;
    }

    if (this.FeedLabel != null)
    {
      this.FeedLabel.Visible = v;
    }

  }

  // Corner blocks hug their content: widths and heights come
  // from the panels' combined minimum sizes, re-fitted as
  // group rows and status lines come and go. The event feed
  // rides under the weapons block.
  private void FitCornerPanels()
  {
    if (this.PanelWeapons == null)
    {
      return;
    }
    // One width for every dashboard panel (owner): the
    // target block's - the narrowest - sets it; heights stay
    // per panel.
    float w = this.PanelTarget.GetCombinedMinimumSize().X;
    var ws = this.PanelWeapons.GetCombinedMinimumSize();
    this.PanelWeapons.OffsetLeft = GameTheme.Hud.PanelScreenMarginX; this.PanelWeapons.OffsetTop = GameTheme.Hud.PanelScreenMarginY;
    this.PanelWeapons.OffsetRight = GameTheme.Hud.PanelScreenMarginX + w; this.PanelWeapons.OffsetBottom = GameTheme.Hud.PanelScreenMarginY + ws.Y;
    // The orders feed rides under the panel (owner,
    // 2026-12-14: orders only in this area), its left edge
    // on the HUD section's left margin - the panels' left
    // line, screen margin plus content margin.
    if (this.FeedLabel != null)
    {
      this.FeedLabel.OffsetLeft = GameTheme.Hud.PanelScreenMarginX + GameTheme.Hud.PanelContentMarginX;
      this.FeedLabel.OffsetTop = GameTheme.Hud.PanelScreenMarginY + ws.Y + GameTheme.Hud.FeedTopGap;
    }

    var hs = this.PanelHealth.GetCombinedMinimumSize();
    this.PanelHealth.OffsetLeft = GameTheme.Hud.PanelScreenMarginX; this.PanelHealth.OffsetBottom = -GameTheme.Hud.PanelScreenMarginY;
    this.PanelHealth.OffsetRight = GameTheme.Hud.PanelScreenMarginX + w; this.PanelHealth.OffsetTop = -GameTheme.Hud.PanelScreenMarginY - hs.Y;
    var ts = this.PanelTarget.GetCombinedMinimumSize();
    this.PanelTarget.OffsetRight = -GameTheme.Hud.PanelScreenMarginX; this.PanelTarget.OffsetBottom = -GameTheme.Hud.PanelScreenMarginY;
    this.PanelTarget.OffsetLeft = -GameTheme.Hud.PanelScreenMarginX - w; this.PanelTarget.OffsetTop = -GameTheme.Hud.PanelScreenMarginY - ts.Y;
    if (this.PanelRadar != null)
    {
      var rs = this.PanelRadar.GetCombinedMinimumSize();
      this.PanelRadar.OffsetRight = -GameTheme.Hud.PanelScreenMarginX; this.PanelRadar.OffsetTop = GameTheme.Hud.PanelScreenMarginY;
      this.PanelRadar.OffsetLeft = -GameTheme.Hud.PanelScreenMarginX - rs.X; this.PanelRadar.OffsetBottom = GameTheme.Hud.PanelScreenMarginY + rs.Y;
    }
  }

  private static float DroopCurve(float t) => t * t * (3f - 2f * t) * GameTheme.Hud.DroopScale;

  private void UpdateDroop(float dt)
  {
    if (this.Foe0 != null && this.Foe0.Dead && this.Foe0.DroopT < 1f)
    {
      this.Foe0.DroopT = Mathf.Min(this.Foe0.DroopT + dt / GameTheme.Hud.DroopDurationSeconds, 1f);
      float t1 = this.Foe0.DroopT;
      this.Foe0.Walker.Droop = DroopCurve(t1);
    }
    if (this.EnemyDead && this.EnemyDroopT < 1f)
    {
      this.EnemyDroopT = Mathf.Min(this.EnemyDroopT + dt / GameTheme.Hud.DroopDurationSeconds, 1f);
      float t = this.EnemyDroopT;
      this.Enemy.Droop = DroopCurve(t);
    }
    if (this.PlayerDead && this.PlayerDroopT < 1f)
    {
      this.PlayerDroopT = Mathf.Min(this.PlayerDroopT + dt / GameTheme.Hud.DroopDurationSeconds, 1f);
      float t = this.PlayerDroopT;
      this.Player.Droop = DroopCurve(t);
    }
    foreach (var a in this.Allies)
    {
      if (!a.Dead || a.DroopT >= 1f)
      {
        continue;
      }

      a.DroopT = Mathf.Min(a.DroopT + dt / GameTheme.Hud.DroopDurationSeconds, 1f);
      float t = a.DroopT;
      a.Walker.Droop = DroopCurve(t);
    }
  }

  // Demeter waist-gun gunnery: range + line-of-sight gated, leads the player's
  // velocity at time-of-flight, seeded ±1.2° inaccuracy cone.


  private void UpdateTeamHp()
  {
    // Team HP (owner, 2026-11-14): every NPC teammate of
    // the player's own team, in the player's own idiom.
    int ti = 0;
    foreach (var a in this.Allies)
    {
      if (a.Team != 0 || ti >= this.TeamHpRows.Length)
      {
        continue;
      }

      var (tlab, tbar, tshield, tbox, ticon) = this.TeamHpRows[ti++];
      tbox.Visible = true;
      tlab.Text = a.Dead ? $"{Capitalized(a.Spec.Name)} - Destroyed" : $"{Capitalized(a.Spec.Name)} - {a.Hp:F0} HP · {a.Shield:F0} SH";
      SetHudLabelColor(tlab,
          a.Dead ? GameTheme.Team.DeadLabelText : GameTheme.Team.HealthText);
      // Hull and shield read as two thin lines (owner,
      // 2026-12-13); a destroyed member empties both.
      tbar.Value = !a.Dead && a.Spec.MaxHp > 0f ? a.Hp / a.Spec.MaxHp : 0f;
      var tfill = tbar.GetThemeStylebox("fill") as StyleBoxFlat;
      if (tfill != null)
      {
        tfill.BgColor = a.Dead ? GameTheme.Team.DeadFill : GameTheme.Team.TeamHullFill;
      }

      // The member icon shows their per-part damage (owner,
      // 2026-12-14); a destroyed member's icon ghosts whole.
      UpdateRiderIcon(ticon, a.Spec, a.Parts,
        a.Spec.MaxHp > 0f ? a.Hp / a.Spec.MaxHp : 0f, a.Dead,
        GameTheme.Team.RiderIconTint, GameTheme.Team.RiderIconDamagedTint,
        GameTheme.Team.RiderIconDestroyedTint);
      tshield.Value = !a.Dead && a.Spec.ShieldCapacity > 0f ? a.Shield / a.Spec.ShieldCapacity : 0f;
      var sfill = tshield.GetThemeStylebox("fill") as StyleBoxFlat;
      if (sfill != null)
      {
        sfill.BgColor = a.Dead ? GameTheme.Team.DeadFill : GameTheme.Team.ShieldFill;
      }
    }
    for (; ti < this.TeamHpRows.Length; ti++)
    {
      this.TeamHpRows[ti].Box.Visible = false;
    }
  }

  private void UpdateWeaponRowsHud()
  {
    // Per-weapon rows (owner, MW4-style): name, group
    // number, and the weapon's OWN cooldown bar; a
    // destroyed mount's weapons read red and empty. The
    // active group reads dark orange against the light
    // yellow text - no selection arrow (owner, 2026-12-13).
    int wi = 0;
    var rowsPerGroup = new int[MaxWeaponGroups];
    for (int gi = 0; gi < this.Groups.Count && gi < MaxWeaponGroups && wi < GameTheme.World.MaxWeaponRows; gi++)
    {
      var grp = this.Groups[gi];
      foreach (var gun in grp.Guns)
      {
        if (wi >= GameTheme.World.MaxWeaponRows)
        {
          break;
        }

        // Seat the row in its group's panel (owner,
        // 2026-12-14). Rows only move when the grouping
        // changes in the lab; in a mission the parent
        // already matches and this is a reference check.
        var row = this.WpnRows[wi];
        var box = this.WpnGroupBoxes[gi];
        if (row.GetParent() != box)
        {
          row.GetParent()?.RemoveChild(row);
          box.AddChild(row);
        }
        if (row.GetIndex() != rowsPerGroup[gi])
        {
          box.MoveChild(row, rowsPerGroup[gi]);
        }
        rowsPerGroup[gi]++;

        bool dead = !this.PartsPlayer.Alive(gun.Slot);
        bool sel = this.WeaponSel == gi;
        this.WpnRows[wi].Visible = true;
        this.WpnGroupCells[wi].Text = grp.Num.ToString(CultureInfo.InvariantCulture);
        SetHudLabelColor(this.WpnGroupCells[wi],
                    sel ? GameTheme.Hud.SelectedText : GameTheme.Hud.GroupText);
        this.WpnLabels[wi].Text = gun.Def.Name;
        float wfrac = gun.Def.Cooldown > 0f ? 1f - gun.Component.CooldownRemaining / gun.Def.Cooldown : 1f;
        this.UpdateCdRow(this.WpnBars[wi], this.WpnLabels[wi], wfrac, dead, grp.DenyT);
        if (sel && !dead)
        {
          SetHudLabelColor(this.WpnLabels[wi], GameTheme.Hud.MarkerText);
        }

        wi++;
      }
    }
    for (; wi < GameTheme.World.MaxWeaponRows; wi++)
    {
      this.WpnRows[wi].Visible = false;
    }
    // An empty group earns no panel (owner, 2026-12-14).
    for (int gi = 0; gi < MaxWeaponGroups; gi++)
    {
      this.WpnGroupPanels[gi].Visible = rowsPerGroup[gi] > 0;
    }
  }

  private void UpdateThrusterRow()
  {
    // Thrusters (owner): charge readout in its own
    // panel section - violet when the full jump
    // charge is ready, red while charging.
    if (this.CdBarThr != null)
    {
      bool fitted = this.Player.JumpJets;
      // Thrusters panel (owner, 2026-11-25): the label
      // reads exactly "Thrusters" - no dash, no state
      // symbols - and when thrusters are not fitted
      // the whole panel (label + charge bar) is hidden.
      this.RowThr.Visible = fitted;
      if (fitted)
      {
        this.CdBarThr.Value = this.Player.JumpCharge;
        var tfg = this.CdBarThr.GetThemeStylebox("fill") as StyleBoxFlat;
        if (tfg != null)
        {
          tfg.BgColor = this.Player.JumpCharge >= GameTheme.Hud.ThrusterFullChargeFraction ? GameTheme.Hud.ThrusterReady : GameTheme.Hud.ThrusterCharging;
        }

        SetHudLabelColor(this.LblThr, GameTheme.Hud.ThrusterLabelText);
        this.LblThr.Text = "Thrusters";
      }
    }

  }

  // Systems readouts. TARGET RANGE is the distance to
  // the ACTIVE TARGET (owner, corrected 2026-11-23: the
  // reticle rangefinder reading was mistaken for the
  // target's range at 0.91 km - the number now always
  // names the target). The old rangefinder survives only
  // as the no-target fallback (harness cameras, no foes).
  private void UpdateRangeReadout(TargetInfo tgt, float tgtRange)
  {
    bool liveTgt = tgt.W != null && !tgt.Dead;
    if (this.CamMode == CamMode.Chase && this.Cam != null && !liveTgt && tgt.W == null)
    {
      var rHit = this.AimRay(this.Cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange);
      this.LblRange.Text = rHit.Hit
                ? $"Target range: {Units.Km(this.Player.RootPos.DistanceTo(rHit.Point))}"
                : $"Target range: {Units.KmVal(Aim.FarRange):0.##}+ km";
    }
    else
    {
      this.LblRange.Text = !liveTgt ? "Target: destroyed" : $"Target range: {Units.Km(tgtRange)}";
    }
    // RANGE (owner, 2026-11-23): its own line under
    // TARGET RANGE - the reticle rangefinder, the
    // distance from the rider to whatever the
    // crosshair is on (terrain included). AimRay's
    // team rule applies: a mate on the camera side
    // does not block it, one in the line of fire does.
    if (this.Cam != null)
    {
      var pHit = this.AimRay(this.Cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange);
      this.LblReticle.Text = pHit.Hit
                ? $"Range: {Units.Km(this.Player.RootPos.DistanceTo(pHit.Point))}"
                : $"Range: {Units.KmVal(Aim.FarRange):0.##}+ km";
    }
    else
    {
      this.LblReticle.Text = "Range: -";
    }

    this.LblSpeed.Text = $"Speed: {Units.Kmh(this.PlayerVel.Length())}" + (this.Running && this.PlayerVel.Length() > GameTheme.Target.RunIndicatorMinSpeed
      ? " - Run" : "");

  }

  private void UpdateRadarAndFeed()
  {
    if (this.Radar != null)
    {
      // Refresh EVERY reference every frame (owner,
      // 2026-11-11 round 7: 'radar is still broken' -
      // measured off his screenshot: both contacts sat
      // at exactly +/-30 degrees, rim-clamped, the view
      // from the HOME PAD at spawn yaw. The lab rebuilds
      // the player and enemy walkers on a rider swap
      // (QueueFree + BuildRider), so the references the
      // radar captured at BuildHud went stale and it
      // plotted from the first walker, parked at spawn,
      // forever). Enemy2 was already refreshed here;
      // Player and Enemy now are too.
      this.Radar.Player = this.Player;
      this.Radar.Reach = this.WeaponReach();
      this.Radar.Enemy = this.Enemy;
      this.Radar.EnemyDown = this.EnemyDead;
      this.Radar.Enemy2 = this.Foe0?.Walker;
      this.Radar.Enemy2Down = this.Foe0?.Dead ?? true;
      this.Radar.Allies.Clear();
      this.Radar.Foes.Clear();
      this.Radar.Neutrals.Clear();
      foreach (var a in this.Allies)
      {
        if (a.Team == 0) { this.Radar.Allies.Add((a.Walker, a.Dead)); }
        else if (a.Guard && !Titans.IsGuardHostile(a)) { this.Radar.Neutrals.Add((a.Walker, a.Dead)); }
        else { this.Radar.Foes.Add((a.Walker, a.Dead)); }
      }
      this.Radar.QueueRedraw();
    }
    if (this.FeedLabel != null)
    {
      this.FeedLabel.Text = string.Join("\n",
                Enumerable.Select(this.Feed, e => e.Text));
    }

    // Head-loss HUD disturbance: while the flicker timer runs, the
    // whole HUD stutters (seeded, visual only).
    float alpha = 1f;
    if (this.HudFlickerT > 0f)
    {
      alpha = this.Rng.NextDouble() < HudFlickerChance ? GameTheme.Hud.HudFlickerAlpha : 1f;
    }
    // Sniper scope overlay (owner, 2026-11-23): shown
    // while the sniper view is on, replacing the plain
    // crosshair. Toggled here, not in the camera step -
    // the camera's ease block is delta-gated and harness
    // cameras call it with delta 0, which left the scope
    // stuck hidden in captures.
    if (this.Scope != null)
    {
      bool show = this.Sniper && !this.LabOpen;
      this.Scope.Visible = show;
      if (show)
      {
        this.Cross.Visible = false;
      }
      else if (!this.LabOpen && this.CamMode == CamMode.Chase)
      {
        this.Cross.Visible = true;
      }
    }
    this.UpdateSniperModelVisibility();

    foreach (var c in new Control[] { this.PanelHealth, this.PanelWeapons, this.PanelTarget, this.FeedLabel, this.Cross })
    {
      var m = c.Modulate;
      m.A = alpha;
      c.Modulate = m;
    }
    this.FitCornerPanels();
  }
}
