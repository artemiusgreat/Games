using Godot;
using Titans.Definitions;

namespace Titans;

// Pre-game RiderLab (owner's ask, after the MW4/MW5 labs in his
// screenshots): drag weapons from the catalog onto the rider's
// hardpoints. Slot type and slot weight capacity rule what fits - a
// light rider cannot carry a heavy rider's gun. Click-to-select +
// click-to-assign works alongside drag-and-drop. The screen owns no
// game state: it edits the shared LoadoutState and reports START.
public partial class RiderLab : Control
{
  // The left column's three slide views (owner,
  // 2026-12-12): available weapons, shields and
  // equipment. The column takes the minimum width
  // its rows need; the centre rider column takes
  // the rest.
  private void BuildShieldsPage(VBoxContainer catBox)
  {
    // Available shields by explicit class, C1..C10
    // like the weapons (owner, 2026-12-12): clicking
    // a shield fits that class. Classes above the
    // rider show greyed and refuse - the carry gate
    // (shield class at most rider class) decides.
    var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, Visible = false };
    scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
    scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    var rowsBox = new VBoxContainer();
    rowsBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowsSeparation);
    rowsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    var rowsMargin = new MarginContainer();
    rowsMargin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    rowsMargin.AddThemeConstantOverride("margin_right", GameTheme.RiderLab.SidebarPadding);
    rowsMargin.AddChild(rowsBox);
    scroll.AddChild(rowsMargin);
    catBox.AddChild(scroll);
    this.PageShields = scroll;
    for (int shieldClass = CombatMath.MinClass; shieldClass <= CombatMath.MaxClass; shieldClass++)
    {
      int capturedClass = shieldClass;
      var row = new Button
      {
        CustomMinimumSize = new Vector2(0f, GameTheme.RiderLab.CatalogRowHeight),
        Alignment = HorizontalAlignment.Left,
        TooltipText = shieldClass <= this.Spec.Class
          ? $"Fit the class {shieldClass} shield"
          : $"Class {shieldClass} shield - above this rider's class {this.Spec.Class}, cannot be fitted",
      };
      row.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponNameFontSize);
      row.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
      LabBorder(row);
      row.Pressed += () =>
      {
        UiSfx.Play();
        this.Loadout.ShieldClass = capturedClass;
        this.Refresh();
      };
      rowsBox.AddChild(row);
      this.ShieldButtons[shieldClass] = row;
    }
    this.RefreshShieldRows();
  }

  // Shield rows read their state fresh on every
  // refresh: capacity at the row's class, the fitted
  // marker on the installed class, greyed above the
  // rider's class.
  private void RefreshShieldRows()
  {
    int fitted = this.Loadout.ShieldClassFor(this.Spec);
    foreach (var (shieldClass, row) in this.ShieldButtons)
    {
      row.Text = $"Shield - C{shieldClass} · {CombatMath.ShieldCapacity(shieldClass):F0} capacity"
        + (shieldClass == fitted ? " - fitted" : "");
      row.Disabled = shieldClass > this.Spec.Class;
      row.Modulate = shieldClass > this.Spec.Class
        ? GameTheme.RiderLab.ClassUnavailableTint : Colors.White;
    }
  }
}
