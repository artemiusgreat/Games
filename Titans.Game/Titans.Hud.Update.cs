using Godot;
using Titans.Definitions;

namespace Titans;

// Titans module: cockpit panel, radar readouts, cooldown rows, droop.
// Split from the single-file build (round 22 cleanup); the class
// stays one partial class - see Titans.cs for the field block.
public partial class Titans
{

  private void UpdateHud()
  {
    if (this._barPlayer == null)
    {
      return;
    }

    this.UpdateTargetFrame();
    this._barPlayer.Value = this._hpPlayer / this._playerSpec.MaxHp;
    this._lblPlayerHp.Text = $"{this._playerSpec.Name} - {this._hpPlayer:F0} HP";
    this.UpdateTeamHp();
    // Group aliveness (owner's lab groups): a group is
    // dead when every mounting part that carries it is lost.
    var grpDead = new bool[this._groups.Count];
    for (int gi = 0; gi < this._groups.Count; gi++)
    {
      grpDead[gi] = !this.WeaponAlive(gi);
    }

    // ONE active enemy (owner): Tab cycles the living foes,
    // and the red bar belongs to the active one only - and
    // even then it appears only while at least one living
    // weapon group can reach that enemy.
    var foes = this.OpposingTargets();
    this.PickTargetIdx(foes); // a live pick stands; an empty/dead one becomes the nearest living foe
    var tgt = foes[this._targetIdx];
    float tgtRange = tgt.W != null
        ? new Vector2(tgt.W.RootPos.X - this._player.RootPos.X,
                      tgt.W.RootPos.Z - this._player.RootPos.Z).Length()
        : float.MaxValue;
    float reach = 0f;
    for (int gi = 0; gi < this._groups.Count; gi++)
    {
      if (grpDead[gi])
      {
        continue;
      }

      foreach (var g in this._groups[gi].Guns)
      {
        if (this._partsPlayer.Alive(g.Slot))
        {
          reach = Mathf.Max(reach, g.Def.Range);
        }
      }
    }
    bool tgtShown = tgt.W != null && !tgt.Dead && tgtRange <= reach;
    this._lblEnemyHp.Visible = tgtShown;
    this._barEnemy.Visible = tgtShown;
    if (tgtShown)
    {
      this._lblEnemyHp.Text = $"{tgt.Spec.Name} - {tgt.Hp:F0} HP";
      this._barEnemy.Value = tgt.Hp / tgt.Spec.MaxHp;
    }
    // The second foe's own readout is retired - one target only.
    this._lblFoeHp.Visible = false;
    this._barFoe.Visible = false;
    this.UpdateWeaponRowsHud();
    this.UpdateThrusterRow();
    this.UpdatePartCells();
    this.UpdateRangeReadout(tgt, tgtRange);
    this.UpdateRadarAndStatus(grpDead);
  }

  private void SetHudPanelsVisible(bool v)
  {
    if (this._panelHealth != null)
    {
      this._panelHealth.Visible = v;
    }

    if (this._panelWeapons != null)
    {
      this._panelWeapons.Visible = v;
    }

    if (this._panelTarget != null)
    {
      this._panelTarget.Visible = v;
    }

    if (this._panelRadar != null)
    {
      this._panelRadar.Visible = v;
    }

    if (this._feedLabel != null)
    {
      this._feedLabel.Visible = v;
    }

    if (this._lblWeaponStatus != null)
    {
      this._lblWeaponStatus.Visible = v;
    }
  }

  // Corner blocks hug their content: widths and heights come
  // from the panels' combined minimum sizes, re-fitted as
  // group rows and status lines come and go. The event feed
  // rides under the weapons block.
  private void FitCornerPanels()
  {
    if (this._panelWeapons == null)
    {
      return;
    }
    // One width for every dashboard panel (owner): the
    // target block's - the narrowest - sets it; heights stay
    // per panel.
    float w = this._panelTarget.GetCombinedMinimumSize().X;
    var ws = this._panelWeapons.GetCombinedMinimumSize();
    this._panelWeapons.OffsetLeft = PanelScreenMarginX; this._panelWeapons.OffsetTop = PanelScreenMarginY;
    this._panelWeapons.OffsetRight = PanelScreenMarginX + w; this._panelWeapons.OffsetBottom = PanelScreenMarginY + ws.Y;
    // Loss lines under the panel (owner, 2026-11-25), the
    // order feed under them; with no losses the feed sits
    // exactly where it always did.
    float feedTop = PanelScreenMarginY + ws.Y + FeedTopGap;
    if (this._lblWeaponStatus != null)
    {
      this._lblWeaponStatus.OffsetLeft = StatusLabelLeft;
      this._lblWeaponStatus.OffsetRight = PanelScreenMarginX + w;
      this._lblWeaponStatus.OffsetTop = PanelScreenMarginY + ws.Y + StatusTopGap;
      float lh = this._lblWeaponStatus.GetCombinedMinimumSize().Y;
      if (lh > 0f)
      {
        feedTop = PanelScreenMarginY + ws.Y + StatusTopGap + lh + FeedAfterStatusGap;
      }
    }
    if (this._feedLabel != null)
    {
      this._feedLabel.OffsetTop = feedTop;
    }

    var hs = this._panelHealth.GetCombinedMinimumSize();
    this._panelHealth.OffsetLeft = PanelScreenMarginX; this._panelHealth.OffsetBottom = -PanelScreenMarginY;
    this._panelHealth.OffsetRight = PanelScreenMarginX + w; this._panelHealth.OffsetTop = -PanelScreenMarginY - hs.Y;
    var ts = this._panelTarget.GetCombinedMinimumSize();
    this._panelTarget.OffsetRight = -PanelScreenMarginX; this._panelTarget.OffsetBottom = -PanelScreenMarginY;
    this._panelTarget.OffsetLeft = -PanelScreenMarginX - w; this._panelTarget.OffsetTop = -PanelScreenMarginY - ts.Y;
    if (this._panelRadar != null)
    {
      var rs = this._panelRadar.GetCombinedMinimumSize();
      this._panelRadar.OffsetRight = -PanelScreenMarginX; this._panelRadar.OffsetTop = PanelScreenMarginY;
      this._panelRadar.OffsetLeft = -PanelScreenMarginX - rs.X; this._panelRadar.OffsetBottom = PanelScreenMarginY + rs.Y;
    }
  }

  private static float DroopCurve(float t) => t * t * (3f - 2f * t) * DroopScale;

  private void UpdateDroop(float dt)
  {
    if (this._foe != null && this._foe.Dead && this._foe.DroopT < 1f)
    {
      this._foe.DroopT = Mathf.Min(this._foe.DroopT + dt / DroopDurationSeconds, 1f);
      float t1 = this._foe.DroopT;
      this._foe.Walker.Droop = DroopCurve(t1);
    }
    if (this._enemyDead && this._enemyDroopT < 1f)
    {
      this._enemyDroopT = Mathf.Min(this._enemyDroopT + dt / DroopDurationSeconds, 1f);
      float t = this._enemyDroopT;
      this._enemy.Droop = DroopCurve(t);
    }
    if (this._playerDead && this._playerDroopT < 1f)
    {
      this._playerDroopT = Mathf.Min(this._playerDroopT + dt / DroopDurationSeconds, 1f);
      float t = this._playerDroopT;
      this._player.Droop = DroopCurve(t);
    }
    foreach (var a in this._allies)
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
    foreach (var a in this._allies)
    {
      if (a.Team != 0 || ti >= this._teamHpRows.Length)
      {
        continue;
      }

      var (tlab, tbar, tbox) = this._teamHpRows[ti++];
      tbox.Visible = true;
      tlab.Text = a.Dead ? $"{a.Spec.Name} - DESTROYED" : $"{a.Spec.Name} - {a.Hp:F0} HP";
      tlab.AddThemeColorOverride("font_color",
          a.Dead ? CdLabelDead : HealthTextColor);
      tbar.Value = a.Spec.MaxHp > 0f ? a.Hp / a.Spec.MaxHp : 0f;
      var tfill = tbar.GetThemeStylebox("fill") as StyleBoxFlat;
      if (tfill != null)
      {
        tfill.BgColor = a.Dead ? CdDead : HealthFillColor;
      }
    }
    for (; ti < this._teamHpRows.Length; ti++)
    {
      this._teamHpRows[ti].Box.Visible = false;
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
    for (int gi = 0; gi < this._groups.Count && wi < MaxWeaponRows; gi++)
    {
      var grp = this._groups[gi];
      foreach (var gun in grp.Guns)
      {
        if (wi >= MaxWeaponRows)
        {
          break;
        }

        bool dead = !this._partsPlayer.Alive(gun.Slot);
        bool sel = this._weaponSel == gi;
        this._wpnRows[wi].Visible = true;
        this._wpnGroupCells[wi].Text = grp.Num.ToString(System.Globalization.CultureInfo.InvariantCulture);
        this._wpnGroupCells[wi].AddThemeColorOverride("font_color",
                    sel ? SelectedTextColor : GroupTextColor);
        this._wpnLabels[wi].Text = gun.Def.Name;
        float wfrac = gun.Def.Cooldown > 0f ? 1f - gun.Component.CooldownRemaining / gun.Def.Cooldown : 1f;
        this.UpdateCdRow(this._wpnBars[wi], this._wpnLabels[wi], wfrac, dead, grp.DenyT);
        if (sel && !dead)
        {
          this._wpnLabels[wi].AddThemeColorOverride("font_color", MarkerTextColor);
        }

        bool mark = sel && !markPlaced;
        if (this._wpnMarks[wi].On != mark) { this._wpnMarks[wi].On = mark; this._wpnMarks[wi].QueueRedraw(); }
        if (mark)
        {
          markPlaced = true;
        }

        wi++;
      }
    }
    for (; wi < MaxWeaponRows; wi++)
    {
      this._wpnRows[wi].Visible = false;
    }
  }

  private void UpdateThrusterRow()
  {
    // Thrusters (owner): charge readout alongside the weapon
    // cooldowns - teal when the full jump charge is ready.
    if (this._cdBarThr != null)
    {
      bool fitted = this._player.JumpJets;
      // Thrusters line (owner, 2026-11-25): the label
      // reads exactly "Thrusters" - no dash, no state
      // symbols - and when thrusters are not fitted
      // the whole line (label + charge bar) is hidden.
      this._lblThr.Visible = fitted;
      this._cdBarThr.Visible = fitted;
      if (fitted)
      {
        this._cdBarThr.Value = this._player.JumpCharge;
        var tfg = this._cdBarThr.GetThemeStylebox("fill") as StyleBoxFlat;
        if (tfg != null)
        {
          tfg.BgColor = this._player.JumpCharge >= ThrusterFullChargeFraction ? ThrusterReadyColor : CdNormal;
        }

        this._lblThr.AddThemeColorOverride("font_color", CdLabelNormal);
        this._lblThr.Text = "Thrusters";
      }
    }

  }

  private void UpdatePartCells()
  {
    // Per-part status cells (player rider).
    foreach (var (id, cell) in this._partCells)
    {
      var part = this._partsPlayer.GetPart(id);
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
    if (this._camMode == CamMode.Chase && this._cam != null && !liveTgt && tgt.W == null)
    {
      var rHit = this.AimRay(this._cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange);
      this._lblRange.Text = rHit.Hit
                ? $"TARGET RANGE: {Units.Km(this._player.RootPos.DistanceTo(rHit.Point))}"
                : $"TARGET RANGE: {Units.KmVal(Aim.FarRange):0.##}+ km";
    }
    else
    {
      this._lblRange.Text = !liveTgt ? "TARGET: DESTROYED" : $"TARGET RANGE: {Units.Km(tgtRange)}";
    }
    // RANGE (owner, 2026-11-23): its own line under
    // TARGET RANGE - the reticle rangefinder, the
    // distance from the rider to whatever the
    // crosshair is on (terrain included). AimRay's
    // team rule applies: a mate on the camera side
    // does not block it, one in the line of fire does.
    if (this._cam != null)
    {
      var pHit = this.AimRay(this._cam.GlobalPosition, this.AimDirWorld(), Aim.FarRange);
      this._lblReticle.Text = pHit.Hit
                ? $"RANGE: {Units.Km(this._player.RootPos.DistanceTo(pHit.Point))}"
                : $"RANGE: {Units.KmVal(Aim.FarRange):0.##}+ km";
    }
    else
    {
      this._lblReticle.Text = "RANGE: -";
    }

    this._lblSpeed.Text = $"SPEED: {Units.Kmh(this._playerVel.Length())}" + (this._running && this._playerVel.Length() > RunIndicatorMinSpeed ? " - RUN" : "");

  }

  private void UpdateRadarAndStatus(bool[] grpDead)
  {
    if (this._radar != null)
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
      this._radar.Player = this._player;
      this._radar.Enemy = this._enemy;
      this._radar.EnemyDown = this._enemyDead;
      this._radar.Enemy2 = this._foe?.Walker;
      this._radar.Enemy2Down = this._foe?.Dead ?? true;
      this._radar.Allies.Clear();
      this._radar.Foes.Clear();
      foreach (var a in this._allies)
      {
        if (a.Team == 0)
        {
          this._radar.Allies.Add((a.Walker, a.Dead));
        }
        else
        {
          this._radar.Foes.Add((a.Walker, a.Dead));
        }
      }
      this._radar.QueueRedraw();
    }
    var status = new System.Collections.Generic.List<string>();
    for (int gi = 0; gi < this._groups.Count; gi++)
    {
      if (grpDead[gi])
      {
        status.Add($"GROUP {this._groups[gi].Num} DESTROYED - ALL MOUNTS LOST");
      }
    }
    // Pod status: only for pods the chassis actually HAS (the
    // Hector carries a single rack - an absent right pod is not
    // a "lost" one). Wording follows the equipped pod weapon.
    string podName = (this._defPodL ?? this._defPodR)?.ShortName ?? "LRM";
    bool hasPodL = this._partsPlayer.Has(PartId.PodL), hasPodR = this._partsPlayer.Has(PartId.PodR);
    int podRocketsL = 0, podRocketsR = 0;
    foreach (var g in this._podGunsL)
    {
      podRocketsL += g.Def.Rockets;
    }

    foreach (var g in this._podGunsR)
    {
      podRocketsR += g.Def.Rockets;
    }

    if (this._defPodL != null && hasPodL && !this._partsPlayer.Alive(PartId.PodL) && (podRocketsR > 0 || !hasPodR))
    {
      status.Add($"{podName} DEGRADED - LEFT POD LOST ({podRocketsL} ROCKETS)");
    }
    else if (this._defPodR != null && hasPodR && !this._partsPlayer.Alive(PartId.PodR) && (podRocketsL > 0 || !hasPodL))
    {
      status.Add($"{podName} DEGRADED - RIGHT POD LOST ({podRocketsR} ROCKETS)");
    }

    if (!this._partsPlayer.Alive(PartId.Head))
    {
      status.Add("SENSORS DESTROYED");
    }

    this._lblWeaponStatus.Text = string.Join("\n", status);
    if (this._feedLabel != null)
    {
      this._feedLabel.Text = string.Join("\n",
                System.Linq.Enumerable.Select(this._feed, e => e.Text));
    }

    // Head-loss HUD disturbance: while the flicker timer runs, the
    // whole HUD stutters (seeded, visual only).
    float alpha = 1f;
    if (this._hudFlickerT > 0f)
    {
      alpha = this._rng.NextDouble() < HudFlickerChance ? HudFlickerAlpha : 1f;
    }
    // Sniper scope overlay (owner, 2026-11-23): shown
    // while the sniper view is on, replacing the plain
    // crosshair. Toggled here, not in the camera step -
    // the camera's ease block is delta-gated and harness
    // cameras call it with delta 0, which left the scope
    // stuck hidden in captures.
    if (this._scope != null)
    {
      bool show = this._sniper && !this._labOpen;
      this._scope.Visible = show;
      if (show)
      {
        this._cross.Visible = false;
      }
      else if (!this._labOpen && this._camMode == CamMode.Chase)
      {
        this._cross.Visible = true;
      }
    }

    foreach (var c in new Control[] { this._panelHealth, this._panelWeapons, this._panelTarget, this._feedLabel, this._cross })
    {
      var m = c.Modulate;
      m.A = alpha;
      c.Modulate = m;
    }
    this.FitCornerPanels();
  }
}
