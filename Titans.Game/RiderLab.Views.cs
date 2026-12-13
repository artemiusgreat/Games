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
  // The shared catalog row (owner, 2026-12-12): weapons,
  // shields and thrusters all read the same - icon tile,
  // name with its class, metrics line. The installed
  // shield / thruster class carries a gold name instead
  // of a text marker.
  private static HBoxContainer CatalogRow(Control tile, string name, string stats, string groupText, bool nameGold)
  {
    var hb = new HBoxContainer { CustomMinimumSize = new Vector2(0, GameTheme.RiderLab.CatalogRowHeight) };
    hb.AddThemeConstantOverride("separation",
      GameTheme.RiderLab.CatalogRowSeparation); // clear gap between tile and name (owner); rows compacted (owner, 2026-11-23)
    tile.SizeFlagsVertical = SizeFlags.ShrinkCenter; // the tile fits INSIDE the row band (owner)
    hb.AddChild(tile);
    var texts = new VBoxContainer
    {
      MouseFilter = MouseFilterEnum.Ignore,
      SizeFlagsVertical = SizeFlags.ShrinkCenter,
      SizeFlagsHorizontal = SizeFlags.ExpandFill
    };
    texts.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowTextSeparation);
    var nm = new Label { Text = name, MouseFilter = MouseFilterEnum.Ignore };
    nm.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponNameFontSize);
    nm.AddThemeColorOverride("font_color", nameGold ? GameTheme.RiderLab.AccentGold : GameTheme.RiderLab.TextPrimary);
    texts.AddChild(nm);
    var st = new Label { Text = stats, MouseFilter = MouseFilterEnum.Ignore, ClipText = true };
    st.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
    st.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
    texts.AddChild(st);
    hb.AddChild(texts);
    if (groupText != null)
    {
      var grp = new Label { Text = groupText, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
      grp.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.GroupButtonFontSize);
      grp.AddThemeColorOverride("font_color", GameTheme.RiderLab.AccentGold);
      hb.AddChild(grp);
    }
    return hb;
  }

  // A clickable gear tile (shield, thrusters): the
  // weapon tile's framed look on a faceless button,
  // the press landing on the button while the tile
  // art ignores the mouse - click the icon to mount,
  // like click-select on a weapon.
  private static Button GearTileButton(ImageTexture icon, string abbrev, string tooltip)
  {
    var btn = new Button
    {
      CustomMinimumSize = new Vector2(GameTheme.RiderLab.TileSize, GameTheme.RiderLab.TileSize),
      TooltipText = tooltip
    };
    btn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    foreach (var bst in new[] { "normal", "hover", "pressed", "disabled", "focus" })
    {
      btn.AddThemeStyleboxOverride(bst, new StyleBoxEmpty());
    }

    var tile = TileVisual(icon, abbrev, GameTheme.RiderLab.TileSize);
    tile.MouseFilter = MouseFilterEnum.Ignore;
    tile.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    btn.AddChild(tile);
    btn.MouseEntered += () => tile.Modulate = GameTheme.RiderLab.HoverBrighten;
    btn.MouseExited += () => tile.Modulate = Colors.White;
    return btn;
  }

  // The left column's three slide views (owner,
  // 2026-12-12): available weapons, shields and
  // equipment. The column takes the minimum width
  // its rows need; the centre rider column takes
  // the rest.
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
    this.ShieldInfoBox = new VBoxContainer();
    this.ShieldInfoBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowsSeparation);
    page.AddChild(this.ShieldInfoBox);
    var note = InfoLabel("Mount a shield from the Shields view on the left. "
      + "Shield tonnage is not counted against the chassis.");
    note.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
    note.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
    page.AddChild(note);
  }

  // The mounted shield as a catalog row (owner,
  // 2026-12-12), rebuilt on refresh like Installed.
  private void RefreshShieldInfo()
  {
    if (this.ShieldInfoBox == null)
    {
      return;
    }

    foreach (var child in this.ShieldInfoBox.GetChildren())
    {
      child.QueueFree();
    }

    int shieldClass = this.Loadout.ShieldClassFor(this.Spec);
    var tile = TileVisual(ShieldIcon(), "SH", GameTheme.RiderLab.TileSize);
    tile.MouseFilter = MouseFilterEnum.Ignore;
    this.ShieldInfoBox.AddChild(CatalogRow(tile, $"Shield - C{shieldClass}",
      ShieldStats(shieldClass), groupText: null, nameGold: false));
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
