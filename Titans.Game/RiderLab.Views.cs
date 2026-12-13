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

  // The right column's four slide views (owner,
  // 2026-12-12): metrics, installed weapons, the
  // installed shield and installed equipment. Like
  // the left column it takes the minimum width its
  // text needs; the centre rider column takes the
  // rest.
  private void BuildRightColumn(HBoxContainer mid)
  {
    var panel = new PanelContainer
    {
      CustomMinimumSize = new Vector2(GameTheme.RiderLab.RightColumnWidth, GameTheme.RiderLab.SidebarMinHeight)
    };
    panel.SizeFlagsVertical = SizeFlags.ExpandFill;
    var sb = new StyleBoxFlat
    {
      BgColor = GameTheme.RiderLab.SidebarBackground,
      BorderColor = GameTheme.RiderLab.SteelBorder,
      ContentMarginLeft = GameTheme.RiderLab.SidebarPadding,
      ContentMarginRight = GameTheme.RiderLab.SidebarPadding,
      ContentMarginTop = GameTheme.RiderLab.SidebarPadding,
      ContentMarginBottom = GameTheme.RiderLab.SidebarPadding
    };
    sb.SetBorderWidthAll(GameTheme.RiderLab.ThinBorderWidth);
    sb.SetCornerRadiusAll(GameTheme.RiderLab.PanelCornerRadius);
    panel.AddThemeStyleboxOverride("panel", sb);
    var wrap = new MarginContainer();
    wrap.SizeFlagsVertical = SizeFlags.ExpandFill;
    wrap.AddThemeConstantOverride("margin_top", GameTheme.RiderLab.SidebarWrapMargin);
    wrap.AddThemeConstantOverride("margin_bottom", GameTheme.RiderLab.SidebarWrapMargin);
    mid.AddChild(wrap);
    wrap.AddChild(panel);
    var box = new VBoxContainer();
    box.AddThemeConstantOverride("separation", GameTheme.RiderLab.SidebarSeparation);
    panel.AddChild(box);
    var slider = FlowUi.SelectorRow(out this.InfoTabName, GameTheme.RiderLab.TabSelectorFontSize,
      step => this.ShowInfoTab((InfoTab)(((int)this.Info + step + 4) % 4)));
    foreach (var ch in slider.GetChildren())
    {
      if (ch is Button ab)
      {
        LabBorder(ab);
      }
    }
    this.InfoTabName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    this.InfoTabName.HorizontalAlignment = HorizontalAlignment.Center;
    box.AddChild(slider);
    this.BuildMetricsPage(box);
    this.BuildInstalledPage(box);
    this.BuildShieldInfoPage(box);
    this.BuildEquipmentInfoPage(box);
    this.ShowInfoTab(InfoTab.Metrics);
  }

  private static Label InfoLabel(string text)
  {
    var label = new Label { Text = text };
    label.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.StatusFontSize);
    label.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
    label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    return label;
  }

  private static VBoxContainer InfoPage(VBoxContainer box)
  {
    var page = new VBoxContainer { Visible = false };
    page.AddThemeConstantOverride("separation", GameTheme.RiderLab.StatusSeparation);
    page.SizeFlagsVertical = SizeFlags.ExpandFill;
    box.AddChild(page);
    return page;
  }

  // Metrics: class, speed, house, tonnage and the
  // live figures (weapons weight, shield) that used
  // to stack in the bottom bar.
  private void BuildMetricsPage(VBoxContainer box)
  {
    var page = InfoPage(box);
    this.PageMetrics = page;
    page.AddChild(InfoLabel($"Tonnage: {this.Spec.Tonnage:F0}t"));
    page.AddChild(InfoLabel($"Class: {this.Spec.Class}"));
    page.AddChild(InfoLabel($"House: {this.Spec.House}"));
    this.Speed = InfoLabel("");
    page.AddChild(this.Speed);
    this.Tonnage = InfoLabel("");
    page.AddChild(this.Tonnage);
    this.MetricsShield = InfoLabel("");
    page.AddChild(this.MetricsShield);
  }

  // Installed weapons, styled like the catalog on the
  // left (owner, 2026-12-12): a gold subheader per
  // slot in normal case, the same spacing and margins
  // as Lasers / Cannons / Missiles, and one catalog row
  // per fitted weapon - icon, name with its class,
  // full metrics - with the firing group at the row's
  // right edge. Rebuilt on each refresh.
  private void BuildInstalledPage(VBoxContainer box)
  {
    var scroll = new ScrollContainer
    {
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
      Visible = false
    };
    scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
    scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    this.InstalledBox = new VBoxContainer();
    this.InstalledBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowsSeparation);
    this.InstalledBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    var rowsMargin = new MarginContainer();
    rowsMargin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    // Air between the rows and the scrollbar, as in
    // the catalog (owner, 2026-11-14).
    rowsMargin.AddThemeConstantOverride("margin_right", GameTheme.RiderLab.SidebarPadding);
    rowsMargin.AddChild(this.InstalledBox);
    scroll.AddChild(rowsMargin);
    box.AddChild(scroll);
    this.PageInstalled = scroll;
  }

  private void RefreshInstalled()
  {
    if (this.InstalledBox == null)
    {
      return;
    }

    foreach (var child in this.InstalledBox.GetChildren())
    {
      child.QueueFree();
    }

    bool firstSlot = true;
    foreach (var slot in this.Spec.Slots)
    {
      if (!firstSlot)
      {
        this.InstalledBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, GameTheme.RiderLab.GroupSpacerHeight) });
      }

      firstSlot = false;
      var head = new Label { Text = NameCase(slot.Display) };
      head.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.GroupHeadingFontSize);
      head.AddThemeColorOverride("font_color", GameTheme.RiderLab.AccentGold);
      this.InstalledBox.AddChild(head);
      var ids = this.Loadout.WeaponsIn(slot.Id);
      if (ids.Count == 0)
      {
        var empty = new Label
        {
          Text = "- EMPTY -",
          CustomMinimumSize = new Vector2(0, GameTheme.RiderLab.CatalogRowHeight),
          VerticalAlignment = VerticalAlignment.Center
        };
        empty.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.EmptySlotFontSize);
        empty.AddThemeColorOverride("font_color", GameTheme.RiderLab.EmptySlotText);
        this.InstalledBox.AddChild(empty);
      }
      for (int i = 0; i < ids.Count; i++)
      {
        var def = WeaponCatalog.ById(ids[i]);
        if (def == null)
        {
          continue;
        }

        int wcls = this.Loadout.ClassAt(slot.Id, i, this.Spec);
        var tile = TileVisual(def, GameTheme.RiderLab.TileSize);
        tile.MouseFilter = MouseFilterEnum.Ignore;
        this.InstalledBox.AddChild(WeaponRow(def, wcls, tile, $"G{this.Loadout.GroupAt(slot.Id, i)}"));
      }
    }
  }

  // The installed shield: its explicit class and
  // capacity. Fitting happens in the left column's
  // Shields view.
  private void BuildShieldInfoPage(VBoxContainer box)
  {
    var page = InfoPage(box);
    this.PageShieldInfo = page;
    this.ShieldInfo = InfoLabel("");
    page.AddChild(this.ShieldInfo);
    var note = InfoLabel("Fit a shield from the Shields view on the left.");
    note.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
    note.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
    page.AddChild(note);
  }

  // Installed equipment: the thrusters today, the
  // trading consumables later.
  private void BuildEquipmentInfoPage(VBoxContainer box)
  {
    var page = InfoPage(box);
    this.PageEquipmentInfo = page;
    this.EquipmentInfo = InfoLabel("");
    page.AddChild(this.EquipmentInfo);
    var note = InfoLabel("Nanobots and batteries arrive with trading.");
    note.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
    note.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
    page.AddChild(note);
  }

  private void ShowInfoTab(InfoTab tab)
  {
    this.Info = tab;
    if (this.PageMetrics != null)
    {
      this.PageMetrics.Visible = tab == InfoTab.Metrics;
    }

    if (this.PageInstalled != null)
    {
      this.PageInstalled.Visible = tab == InfoTab.Installed;
    }

    if (this.PageShieldInfo != null)
    {
      this.PageShieldInfo.Visible = tab == InfoTab.Shield;
    }

    if (this.PageEquipmentInfo != null)
    {
      this.PageEquipmentInfo.Visible = tab == InfoTab.Equipment;
    }

    if (this.InfoTabName != null)
    {
      this.InfoTabName.Text = tab switch
      {
        InfoTab.Installed => InstalledTabName,
        InfoTab.Shield => ShieldTabName,
        InfoTab.Equipment => EquipmentTabName,
        _ => MetricsTabName,
      };
    }
  }

  // Dev-flag support (--lab-right=<view>): open the
  // right column on one view for captures.
  public void OpenOnInfoTab(string view)
  {
    this.ShowInfoTab(view switch
    {
      "installed" => InfoTab.Installed,
      "shield" => InfoTab.Shield,
      "equipment" => InfoTab.Equipment,
      _ => InfoTab.Metrics,
    });
  }
}
