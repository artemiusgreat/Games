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
    this.LblPlayerHp.Text = $"{this.PlayerSpec.Name} - {this.HpPlayer:F0} HP · {this.ShieldPlayer:F0} SH";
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
    this.LblEnemyHp.Visible = tgtShown;
    this.BarEnemy.Visible = tgtShown;
    this.BarEnemyShield.Visible = tgtShown;
    if (tgtShown)
    {
      this.LblEnemyHp.Text = $"{tgt.Spec.Name} - {tgt.Hp:F0} HP · {tgt.Shield:F0} SH";
      this.BarEnemy.Value = tgt.Hp / tgt.Spec.MaxHp;
      this.BarEnemyShield.Value = tgt.Shield / tgt.Spec.ShieldCapacity;
    }
    // The second foe's own readout is retired - one target only.
    this.LblFoeHp.Visible = false;
    this.BarFoe.Visible = false;
    this.UpdateWeaponRowsHud();
    this.UpdateThrusterRow();
    this.UpdatePartCells();
    this.UpdateRangeReadout(tgt, tgtRange);
    this.UpdateRadarAndStatus(grpDead);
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

    if (this.LblWeaponStatus != null)
    {
      this.LblWeaponStatus.Visible = v;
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
    this.PanelWeapons.OffsetLeft = PanelScreenMarginX; this.PanelWeapons.OffsetTop = PanelScreenMarginY;
    this.PanelWeapons.OffsetRight = PanelScreenMarginX + w; this.PanelWeapons.OffsetBottom = PanelScreenMarginY + ws.Y;
    // Loss lines under the panel (owner, 2026-11-25), the
    // order feed under them; with no losses the feed sits
    // exactly where it always did.
    float feedTop = PanelScreenMarginY + ws.Y + FeedTopGap;
    if (this.LblWeaponStatus != null)
    {
      this.LblWeaponStatus.OffsetLeft = StatusLabelLeft;
      this.LblWeaponStatus.OffsetRight = PanelScreenMarginX + w;
      this.LblWeaponStatus.OffsetTop = PanelScreenMarginY + ws.Y + StatusTopGap;
      float lh = this.LblWeaponStatus.GetCombinedMinimumSize().Y;
      if (lh > 0f)
      {
        feedTop = PanelScreenMarginY + ws.Y + StatusTopGap + lh + FeedAfterStatusGap;
      }
    }
    if (this.FeedLabel != null)
    {
      this.FeedLabel.OffsetTop = feedTop;
    }

    var hs = this.PanelHealth.GetCombinedMinimumSize();
    this.PanelHealth.OffsetLeft = PanelScreenMarginX; this.PanelHealth.OffsetBottom = -PanelScreenMarginY;
    this.PanelHealth.OffsetRight = PanelScreenMarginX + w; this.PanelHealth.OffsetTop = -PanelScreenMarginY - hs.Y;
    var ts = this.PanelTarget.GetCombinedMinimumSize();
    this.PanelTarget.OffsetRight = -PanelScreenMarginX; this.PanelTarget.OffsetBottom = -PanelScreenMarginY;
    this.PanelTarget.OffsetLeft = -PanelScreenMarginX - w; this.PanelTarget.OffsetTop = -PanelScreenMarginY - ts.Y;
    if (this.PanelRadar != null)
    {
      var rs = this.PanelRadar.GetCombinedMinimumSize();
      this.PanelRadar.OffsetRight = -PanelScreenMarginX; this.PanelRadar.OffsetTop = PanelScreenMarginY;
      this.PanelRadar.OffsetLeft = -PanelScreenMarginX - rs.X; this.PanelRadar.OffsetBottom = PanelScreenMarginY + rs.Y;
    }
  }

  private static float DroopCurve(float t) => t * t * (3f - 2f * t) * DroopScale;

  private void UpdateDroop(float dt)
  {
    if (this.Foe0 != null && this.Foe0.Dead && this.Foe0.DroopT < 1f)
    {
      this.Foe0.DroopT = Mathf.Min(this.Foe0.DroopT + dt / DroopDurationSeconds, 1f);
      float t1 = this.Foe0.DroopT;
      this.Foe0.Walker.Droop = DroopCurve(t1);
    }
    if (this.EnemyDead && this.EnemyDroopT < 1f)
    {
      this.EnemyDroopT = Mathf.Min(this.EnemyDroopT + dt / DroopDurationSeconds, 1f);
      float t = this.EnemyDroopT;
      this.Enemy.Droop = DroopCurve(t);
    }
    if (this.PlayerDead && this.PlayerDroopT < 1f)
    {
      this.PlayerDroopT = Mathf.Min(this.PlayerDroopT + dt / DroopDurationSeconds, 1f);
      float t = this.PlayerDroopT;
      this.Player.Droop = DroopCurve(t);
    }
    foreach (var a in this.Allies)
    {
      if (!a.Dead || a.DroopT >= 1f)
      {
        continue;
      }

      a.DroopT = Mathf.Min(a.DroopT + dt / DroopDurationSeconds, 1f);
      float t = a.DroopT;
      a.Walker.Droop = DroopCurve(t);
    }
  }

  // Hector waist-gun gunnery: range + line-of-sight gated, leads the player's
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

      var (tlab, tbar, tbox) = this.TeamHpRows[ti++];
      tbox.Visible = true;
      tlab.Text = a.Dead ? $"{a.Spec.Name} - DESTROYED" : $"{a.Spec.Name} - {a.Hp:F0} HP · {a.Shield:F0} SH";
      tlab.AddThemeColorOverride("font_color",
          a.Dead ? CdLabelDead : HealthTextColor);
      tbar.Value = a.Spec.MaxHp > 0f ? (a.Hp + a.Shield) / (a.Spec.MaxHp + a.Spec.ShieldCapacity) : 0f;
      var tfill = tbar.GetThemeStylebox("fill") as StyleBoxFlat;
      if (tfill != null)
      {
        tfill.BgColor = a.Dead ? CdDead : HealthFillColor;
      }
    }
    for (; ti < this.TeamHpRows.Length; ti++)
    {
      this.TeamHpRows[ti].Box.Visible = false;
    }
  }

  private void UpdateWeaponRowsHud()
  {
    // Per-weapon rows (owner, MW4-style): group number,
    // name, and the weapon's OWN cooldown bar; a destroyed
    // mount's weapons read red and empty. The selection
    // triangle rides the selected group's first live row.
    int wi = 0;
    bool markPlaced = false;
    for (int gi = 0; gi < this.Groups.Count && wi < MaxWeaponRows; gi++)
    {
      var grp = this.Groups[gi];
      foreach (var gun in grp.Guns)
      {
        if (wi >= MaxWeaponRows)
        {
          break;
        }

        bool dead = !this.PartsPlayer.Alive(gun.Slot);
        bool sel = this.WeaponSel == gi;
        this.WpnRows[wi].Visible = true;
        this.WpnGroupCells[wi].Text = grp.Num.ToString(CultureInfo.InvariantCulture);
        this.WpnGroupCells[wi].AddThemeColorOverride("font_color",
                    sel ? SelectedTextColor : GroupTextColor);
        this.WpnLabels[wi].Text = gun.Def.Name;
        float wfrac = gun.Def.Cooldown > 0f ? 1f - gun.Component.CooldownRemaining / gun.Def.Cooldown : 1f;
        this.UpdateCdRow(this.WpnBars[wi], this.WpnLabels[wi], wfrac, dead, grp.DenyT);
        if (sel && !dead)
        {
          this.WpnLabels[wi].AddThemeColorOverride("font_color", MarkerTextColor);
        }

        bool mark = sel && !markPlaced;
        if (this.WpnMarks[wi].On != mark) { this.WpnMarks[wi].On = mark; this.WpnMarks[wi].QueueRedraw(); }
        if (mark)
        {
          markPlaced = true;
        }

        wi++;
      }
    }
    for (; wi < MaxWeaponRows; wi++)
    {
      this.WpnRows[wi].Visible = false;
    }
  }

  private void UpdateThrusterRow()
  {
    // Thrusters (owner): charge readout alongside the weapon
    // cooldowns - teal when the full jump charge is ready.
    if (this.CdBarThr != null)
    {
      bool fitted = this.Player.JumpJets;
      // Thrusters line (owner, 2026-11-25): the label
      // reads exactly "Thrusters" - no dash, no state
      // symbols - and when thrusters are not fitted
      // the whole line (label + charge bar) is hidden.
      this.LblThr.Visible = fitted;
      this.CdBarThr.Visible = fitted;
      if (fitted)
      {
        this.CdBarThr.Value = this.Player.JumpCharge;
        var tfg = this.CdBarThr.GetThemeStylebox("fill") as StyleBoxFlat;
        if (tfg != null)
        {
          tfg.BgColor = this.Player.JumpCharge >= ThrusterFullChargeFraction ? ThrusterReadyColor : CdNormal;
        }

        this.LblThr.AddThemeColorOverride("font_color", CdLabelNormal);
        this.LblThr.Text = "Thrusters";
      }
    }

  }

  private void UpdatePartCells()
  {
    // Per-part status cells (player rider).
    foreach (var (id, cell) in this.PartCells)
    {
      var part = this.PartsPlayer.GetPart(id);
      var cellBox = cell.Lab.GetParent() as Control;
      if (part == null) { if (cellBox != null) { cellBox.Visible = false; } continue; } // chassis lacks this part (Hector: no pods)
      if (cellBox != null)
      {
        cellBox.Visible = true;
      }

      float frac = part.MaxHp > 0f ? part.Hp / part.MaxHp : 0f;
      cell.Bar.Value = frac;
      var fg = cell.Bar.GetThemeStylebox("fill") as StyleBoxFlat;
      if (fg != null)
      {
        var fillColor = PartFillColor;
        if (part.Destroyed) { fillColor = CdDead; }
        else if (frac < PartLowHealthFraction) { fillColor = PartWarningFillColor; }
        fg.BgColor = fillColor;
      }

      cell.Lab.AddThemeColorOverride("font_color",
                part.Destroyed ? CdLabelDead : PartTextColor);
    }

    // Systems readouts. TARGET RANGE is the distance to
    // the ACTIVE TARGET (owner, corrected 2026-11-23: the
    // reticle rangefinder reading was mistaken for the
    // target's range at 0.91 km - the number now always
    // names the target). The old rangefinder survives only
    // as the no-target fallback (harness cameras, no foes).
  }

  private void UpdateRangeReadout(TargetInfo tgt, float tgtRange)
  {
    bool liveTgt = tgt.W != null && !tgt.Dead;
    if (this.CamMode == CamMode.Chase && this.Cam != null && !liveTgt && tgt.W == null)
    {
      var rHit = this.AimRay(this.Cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange);
      this.LblRange.Text = rHit.Hit
                ? $"TARGET RANGE: {Units.Km(this.Player.RootPos.DistanceTo(rHit.Point))}"
                : $"TARGET RANGE: {Units.KmVal(Aim.FarRange):0.##}+ km";
    }
    else
    {
      this.LblRange.Text = !liveTgt ? "TARGET: DESTROYED" : $"TARGET RANGE: {Units.Km(tgtRange)}";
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
                ? $"RANGE: {Units.Km(this.Player.RootPos.DistanceTo(pHit.Point))}"
                : $"RANGE: {Units.KmVal(Aim.FarRange):0.##}+ km";
    }
    else
    {
      this.LblReticle.Text = "RANGE: -";
    }

    this.LblSpeed.Text = $"SPEED: {Units.Kmh(this.PlayerVel.Length())}" + (this.Running && this.PlayerVel.Length() > RunIndicatorMinSpeed ? " - RUN" : "");

  }

  private void UpdateRadarAndStatus(bool[] grpDead)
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
      foreach (var a in this.Allies)
      {
        if (a.Team == 0)
        {
          this.Radar.Allies.Add((a.Walker, a.Dead));
        }
        else
        {
          this.Radar.Foes.Add((a.Walker, a.Dead));
        }
      }
      this.Radar.QueueRedraw();
    }
    var status = new List<string>();
    for (int gi = 0; gi < this.Groups.Count; gi++)
    {
      if (grpDead[gi])
      {
        status.Add($"GROUP {this.Groups[gi].Num} DESTROYED - ALL MOUNTS LOST");
      }
    }
    // Pod status: only for pods the chassis actually HAS (the
    // Hector carries a single rack - an absent right pod is not
    // a "lost" one). Wording follows the equipped pod weapon.
    string podName = (this.DefPodL ?? this.DefPodR)?.ShortName ?? "LRM";
    bool hasPodL = this.PartsPlayer.Has(PartId.PodL), hasPodR = this.PartsPlayer.Has(PartId.PodR);
    int podRocketsL = 0, podRocketsR = 0;
    foreach (var g in this.PodGunsL)
    {
      podRocketsL += g.Def.Rockets;
    }

    foreach (var g in this.PodGunsR)
    {
      podRocketsR += g.Def.Rockets;
    }

    if (this.DefPodL != null && hasPodL && !this.PartsPlayer.Alive(PartId.PodL) && (podRocketsR > 0 || !hasPodR))
    {
      status.Add($"{podName} DEGRADED - LEFT POD LOST ({podRocketsL} ROCKETS)");
    }
    else if (this.DefPodR != null && hasPodR && !this.PartsPlayer.Alive(PartId.PodR) && (podRocketsL > 0 || !hasPodL))
    {
      status.Add($"{podName} DEGRADED - RIGHT POD LOST ({podRocketsR} ROCKETS)");
    }

    if (!this.PartsPlayer.Alive(PartId.Head))
    {
      status.Add("SENSORS DESTROYED");
    }

    this.LblWeaponStatus.Text = string.Join("\n", status);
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
      alpha = this.Rng.NextDouble() < HudFlickerChance ? HudFlickerAlpha : 1f;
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
