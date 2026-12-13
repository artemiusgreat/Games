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
  // name with its class, metrics line. Mounted gear is
  // not highlighted here; the right column shows it.
  // The Installed view passes its firing-group selector
  // as the trailing control at the row's right edge.
  private static HBoxContainer CatalogRow(Control tile, string name, string stats, Control trailing)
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
    nm.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
    texts.AddChild(nm);
    var st = new Label { Text = stats, MouseFilter = MouseFilterEnum.Ignore, ClipText = true };
    st.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
    st.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
    texts.AddChild(st);
    hb.AddChild(texts);
    if (trailing != null)
    {
      hb.AddChild(trailing);
    }
    return hb;
  }

  // The firing-group selector (owner, 2026-12-12): the
  // G-button lives in the Installed weapons view, not
  // on the centre slot panels. Clicking cycles this
  // weapon's group 1..6; the duel fires a group as one
  // volley (keys 1-6), dashboard lists groups.
  private Button GroupSelectorButton(PartId sid, int idx)
  {
    var grpBtn = new Button
    {
      Text = $"G{this.Loadout.GroupAt(sid, idx)}",
      CustomMinimumSize = new Vector2(GameTheme.RiderLab.GroupButtonWidth, GameTheme.RiderLab.TileSize),
      SizeFlagsVertical = SizeFlags.ShrinkCenter,
      TooltipText = "Firing group - click to change"
    };
    grpBtn.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.GroupButtonFontSize);
    grpBtn.AddThemeColorOverride("font_color", GameTheme.RiderLab.AccentGold);
    grpBtn.AddThemeColorOverride("font_hover_color", GameTheme.RiderLab.TextBright);
    LabBorder(grpBtn);
    grpBtn.Pressed += () =>
    {
      int n = this.Loadout.GroupAt(sid, idx);
      this.Loadout.SetGroup(sid, idx, n % LoadoutState.MaxGroup + 1);
      this.Refresh();
    };
    return grpBtn;
  }

  // Dev-flag support (--lab-group-cycle): press the
  // first Installed selector, report group before/after.
  public string CycleFirstInstalledGroup()
  {
    PartId sid = default;
    bool found = false;
    foreach (var slot in this.Spec.Slots)
    {
      if (this.Loadout.WeaponsIn(slot.Id).Count > 0)
      {
        sid = slot.Id;
        found = true;
        break;
      }
    }
    var btn = this.FirstInstalledGroupButton();
    if (!found || btn == null)
    {
      return "LABGROUP none";
    }
    int before = this.Loadout.GroupAt(sid, 0);
    btn.EmitSignal(BaseButton.SignalName.Pressed);
    int after = this.Loadout.GroupAt(sid, 0);
    var rebuilt = this.FirstInstalledGroupButton();
    return $"LABGROUP slot={sid} index=0 before=G{before} after=G{after} button={rebuilt?.Text}";
  }

  // The first live group selector in the Installed
  // list; rows queued for deletion by a refresh are
  // skipped - their replacements follow them.
  private Button FirstInstalledGroupButton()
  {
    if (this.InstalledBox == null)
    {
      return null;
    }
    foreach (var row in this.InstalledBox.GetChildren())
    {
      if (row.IsQueuedForDeletion() || row is not HBoxContainer hb)
      {
        continue;
      }
      foreach (var child in hb.GetChildren())
      {
        if (child is Button btn)
        {
          return btn;
        }
      }
    }
    return null;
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

  // Metrics: class first (owner, 2026-12-12), then
  // tonnage, house, speed and weapons weight. Shield
  // and thrusters live on their own tabs, not here.
  private void BuildMetricsPage(VBoxContainer box)
  {
    // A two-column table (owner, 2026-12-12): labels
    // right-aligned, values left-aligned, with a
    // semi-transparent separator between rows.
    var page = InfoPage(box);
    this.PageMetrics = page;
    MetricRow(page, "Class", InfoLabel($"{this.Spec.Class}"), separator: false);
    MetricRow(page, "Tonnage", InfoLabel($"{this.Spec.Tonnage:F0}t"), separator: true);
    MetricRow(page, "House", InfoLabel($"{this.Spec.House}"), separator: true);
    this.Speed = InfoLabel("");
    MetricRow(page, "Speed", this.Speed, separator: true);
    this.Tonnage = InfoLabel("");
    MetricRow(page, "Weapons", this.Tonnage, separator: true);
  }

  private static void MetricRow(VBoxContainer page, string label, Label value, bool separator)
  {
    if (separator)
    {
      var line = new HSeparator();
      line.AddThemeStyleboxOverride("separator", new StyleBoxLine
      {
        Color = GameTheme.RiderLab.MetricsSeparatorColor,
        Thickness = GameTheme.RiderLab.ThinBorderWidth
      });
      line.AddThemeConstantOverride("separation", GameTheme.RiderLab.MetricsRowSeparation);
      page.AddChild(line);
    }

    var row = new HBoxContainer();
    row.AddThemeConstantOverride("separation", GameTheme.RiderLab.CatalogRowSeparation);
    var name = new Label
    {
      Text = label,
      HorizontalAlignment = HorizontalAlignment.Right,
      CustomMinimumSize = new Vector2(GameTheme.RiderLab.MetricsLabelWidth, 0f)
    };
    name.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.StatusFontSize);
    name.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
    row.AddChild(name);
    value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    row.AddChild(value);
    page.AddChild(row);
  }

  // Installed weapons, styled like the catalog on the
  // left (owner, 2026-12-12): a gold subheader per
  // slot in normal case, the same spacing and margins
  // as Lasers / Cannons / Missiles, and one catalog row
  // per fitted weapon - icon, name with its class,
  // full metrics - with the working firing-group
  // selector at the row's right edge (owner,
  // 2026-12-12: the selector lives here, not on the
  // centre slot panels). Rebuilt on each refresh.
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
        this.InstalledBox.AddChild(WeaponRow(def, wcls, tile, this.GroupSelectorButton(slot.Id, i)));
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
      ShieldStats(shieldClass), trailing: null));
  }

  // Installed equipment: the thrusters today, the
  // trading consumables later.
  private void BuildEquipmentInfoPage(VBoxContainer box)
  {
    var page = InfoPage(box);
    this.PageEquipmentInfo = page;
    this.EquipmentInfoBox = new VBoxContainer();
    this.EquipmentInfoBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowsSeparation);
    page.AddChild(this.EquipmentInfoBox);
  }

  // The mounted thrusters as a catalog row (owner,
  // 2026-12-12), rebuilt on refresh like Installed.
  // Off or unmountable reads as a plain line.
  private void RefreshEquipmentInfo()
  {
    if (this.EquipmentInfoBox == null)
    {
      return;
    }

    foreach (var child in this.EquipmentInfoBox.GetChildren())
    {
      child.QueueFree();
    }

    if (!this.Spec.JumpCapable)
    {
      this.EquipmentInfoBox.AddChild(InfoLabel("Thrusters: this chassis cannot mount them"));
      return;
    }

    if (!this.Loadout.JumpJets)
    {
      this.EquipmentInfoBox.AddChild(InfoLabel("Thrusters: none"));
      return;
    }

    int thrusterClass = this.Loadout.ThrusterClassFor(this.Spec);
    var tile = TileVisual(ThrustersIcon(), "TH", GameTheme.RiderLab.TileSize);
    tile.MouseFilter = MouseFilterEnum.Ignore;
    this.EquipmentInfoBox.AddChild(CatalogRow(tile, $"Thrusters - C{thrusterClass}",
      ThrusterStats(thrusterClass), trailing: null));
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
