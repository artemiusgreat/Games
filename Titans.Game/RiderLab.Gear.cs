using Godot;
using Titans.Definitions;

namespace Titans;

// Pre-game RiderLab, gear views (owner, 2026-12-12):
// the left column's Shields and Equipment class
// lists - shields and thrusters styled like weapons,
// click the tile to mount that class. Split from
// RiderLab.Views.cs at the file-length cap.
public partial class RiderLab : Control
{
  private void BuildShieldsPage(VBoxContainer catBox)
  {
    // Available shields by explicit class, C1..C10
    // like the weapons (owner, 2026-12-12): icon,
    // name, metrics - click the tile to mount that
    // class. Classes above the rider show greyed
    // and refuse - the carry gate (shield class at
    // most rider class) decides.
    var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, Visible = false };
    scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
    scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    this.ShieldRowsBox = new VBoxContainer();
    this.ShieldRowsBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowsSeparation);
    this.ShieldRowsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    var rowsMargin = new MarginContainer();
    rowsMargin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    rowsMargin.AddThemeConstantOverride("margin_right", GameTheme.RiderLab.SidebarPadding);
    rowsMargin.AddChild(this.ShieldRowsBox);
    scroll.AddChild(rowsMargin);
    catBox.AddChild(scroll);
    this.PageShields = scroll;
    this.RefreshShieldRows();
  }

  // The shield metrics line, in the weapons' format:
  // tonnage, capacity, regeneration. Tonnage is
  // display only (see CombatMath.ShieldWeight).
  private static string ShieldStats(int shieldClass)
  {
    float capacity = CombatMath.ShieldCapacity(shieldClass);
    return $"{CombatMath.ShieldWeight(shieldClass):F0}t · {capacity:F0} capacity"
      + $" · regen {capacity * CombatMath.RegenRatePerSecond:0.0}/s";
  }

  // Shield rows rebuilt on every refresh, like the
  // Installed view: the mounted class reads gold,
  // classes above the rider grey out and their tile
  // refuses the click.
  private void RefreshShieldRows()
  {
    if (this.ShieldRowsBox == null)
    {
      return;
    }

    foreach (var child in this.ShieldRowsBox.GetChildren())
    {
      child.QueueFree();
    }

    int mounted = this.Loadout.ShieldClassFor(this.Spec);
    for (int shieldClass = CombatMath.MinClass; shieldClass <= CombatMath.MaxClass; shieldClass++)
    {
      int capturedClass = shieldClass;
      bool available = shieldClass <= this.Spec.Class;
      var tile = GearTileButton(ShieldIcon(), "SH", available
        ? $"Mount the class {shieldClass} shield"
        : $"Class {shieldClass} shield - above this rider's class {this.Spec.Class}, cannot mount");
      tile.Disabled = !available;
      if (available)
      {
        tile.Pressed += () =>
        {
          UiSfx.Play();
          this.Loadout.ShieldClass = capturedClass;
          this.Refresh();
        };
      }
      var row = CatalogRow(tile, $"Shield - C{shieldClass}", ShieldStats(shieldClass),
        groupText: null, nameGold: shieldClass == mounted);
      if (!available)
      {
        row.Modulate = GameTheme.RiderLab.ClassUnavailableTint;
      }
      this.ShieldRowsBox.AddChild(row);
    }
  }

  // The thruster metrics line, in the weapons'
  // format: tonnage, climb power, burn, recharge.
  // Tonnage is display only, like the shield's.
  private static string ThrusterStats(int thrusterClass) =>
    $"{CombatMath.ThrusterWeight(thrusterClass):F0}t · climb {CombatMath.ThrusterClimbSpeed(thrusterClass):0.0}"
    + $" · burn {CombatMath.ThrusterBurnSeconds:0.0}s"
    + $" · recharge {CombatMath.ThrusterRechargeSeconds(thrusterClass):0.0}s";

  // Equipment view rows rebuilt on every refresh:
  // the toggle row (mounted set, gold while on)
  // and the class list - mounted class gold,
  // classes above the rider greyed, everything
  // greyed on a chassis that cannot mount
  // thrusters. Clicking a class mounts it and
  // switches the thrusters on.
  private void RefreshThrusterRows()
  {
    if (this.ThrusterRowsBox == null)
    {
      return;
    }

    foreach (var child in this.ThrusterToggleBox.GetChildren())
    {
      child.QueueFree();
    }

    foreach (var child in this.ThrusterRowsBox.GetChildren())
    {
      child.QueueFree();
    }

    int mounted = this.Loadout.ThrusterClassFor(this.Spec);
    bool on = this.Spec.JumpCapable && this.Loadout.JumpJets;
    string toggleTip = "Thrusters off - click to mount";
    string toggleLine = "None - click the tile to mount";
    if (!this.Spec.JumpCapable)
    {
      toggleTip = "This chassis cannot mount thrusters";
      toggleLine = toggleTip;
    }
    else if (on)
    {
      toggleTip = "Thrusters on - click to remove";
      toggleLine = "Hold Space in the duel to fly";
    }
    var toggleTile = GearTileButton(ThrustersIcon(), "TH", toggleTip);
    toggleTile.Disabled = !this.Spec.JumpCapable;
    if (this.Spec.JumpCapable)
    {
      toggleTile.Pressed += () =>
      {
        UiSfx.Play();
        this.Loadout.JumpJets = !this.Loadout.JumpJets;
        this.Refresh();
      };
    }
    var toggleRow = CatalogRow(toggleTile, $"Thrusters - C{mounted}", toggleLine,
      groupText: null, nameGold: on);
    if (!this.Spec.JumpCapable)
    {
      toggleRow.Modulate = GameTheme.RiderLab.ClassUnavailableTint;
    }
    this.ThrusterToggleBox.AddChild(toggleRow);
    for (int thrusterClass = CombatMath.MinClass; thrusterClass <= CombatMath.MaxClass; thrusterClass++)
    {
      int capturedClass = thrusterClass;
      bool available = this.Spec.JumpCapable && thrusterClass <= this.Spec.Class;
      string tip = $"Mount the class {thrusterClass} thrusters";
      if (!this.Spec.JumpCapable)
      {
        tip = "This chassis cannot mount thrusters";
      }
      else if (!available)
      {
        tip = $"Class {thrusterClass} thrusters - above this rider's class {this.Spec.Class}, cannot mount";
      }
      var tile = GearTileButton(ThrustersIcon(), "TH", tip);
      tile.Disabled = !available;
      if (available)
      {
        tile.Pressed += () =>
        {
          UiSfx.Play();
          this.Loadout.ThrusterClass = capturedClass;
          this.Loadout.JumpJets = true;
          this.Refresh();
        };
      }
      var row = CatalogRow(tile, $"Thrusters - C{thrusterClass}", ThrusterStats(thrusterClass),
        groupText: null, nameGold: on && thrusterClass == mounted);
      if (!available)
      {
        row.Modulate = GameTheme.RiderLab.ClassUnavailableTint;
      }
      this.ThrusterRowsBox.AddChild(row);
    }
  }

}
