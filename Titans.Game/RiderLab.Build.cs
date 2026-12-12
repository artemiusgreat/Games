using Godot;
using System;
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

  private VBoxContainer BuildSidebarFrame(HBoxContainer mid)
  {
    // -- Available column (left) --
    // The column is FIXED at the minimum its rows need
    // (owner, 2026-12-12: side columns take minimum
    // space, the centre rider column takes the rest):
    // left to content it creeps and the rows stretch.
    // Anything wider clips in the scroll instead of
    // widening the column. (A CustomMaximumSize here
    // collapsed the column entirely - measured.)
    // Sidebar (owner, 2026-11-14): the catalog column is a
    // semi-transparent panel with two tabs - Weapons (the
    // catalog below) and Equipment (jets, same row format).
    // Slightly taller (owner, 2026-11-14): the lists show
    // their first four rows in full. The minimum height
    // below is what guarantees it on a short window; the
    // root's tighter separation above pays for it.
    var sidePanel = new PanelContainer { CustomMinimumSize = new Vector2(GameTheme.RiderLab.SidebarWidth, GameTheme.RiderLab.SidebarMinHeight) };
    sidePanel.SizeFlagsVertical = SizeFlags.ExpandFill; // the list adjusts to the screen height (owner, 2026-11-23)
    var sideSb = new StyleBoxFlat
    {
      BgColor = GameTheme.RiderLab.SidebarBackground,
      BorderColor = GameTheme.RiderLab.SteelBorder,
      ContentMarginLeft = GameTheme.RiderLab.SidebarPadding,
      ContentMarginRight = GameTheme.RiderLab.SidebarPadding,
      ContentMarginTop = GameTheme.RiderLab.SidebarPadding,
      ContentMarginBottom = GameTheme.RiderLab.SidebarPadding
    };
    sideSb.SetBorderWidthAll(GameTheme.RiderLab.ThinBorderWidth); // 1px like Deploy (owner, 2026-11-15: all lab borders thin)
    sideSb.SetCornerRadiusAll(GameTheme.RiderLab.PanelCornerRadius);
    sidePanel.AddThemeStyleboxOverride("panel", sideSb);
    // Air above and below the sidebar (owner, 2026-11-14):
    // it no longer runs flush into the subtitle and the
    // status lines.
    var sideWrap = new MarginContainer();
    sideWrap.SizeFlagsVertical = SizeFlags.ExpandFill;
    sideWrap.AddThemeConstantOverride("margin_top", GameTheme.RiderLab.SidebarWrapMargin);
    sideWrap.AddThemeConstantOverride("margin_bottom", GameTheme.RiderLab.SidebarWrapMargin);
    mid.AddChild(sideWrap);
    sideWrap.AddChild(sidePanel);
    var catBox = new VBoxContainer();
    catBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.SidebarSeparation);
    sidePanel.AddChild(catBox);
    // The page switch is a slider (owner, 2026-11-14):
    // the front-end's selector row cycling the left
    // column's three views - Weapons, Shields,
    // Equipment (owner, 2026-12-12) - the same control
    // as the planet and rider selectors.
    var tabSlider = FlowUi.SelectorRow(out this.TabName, GameTheme.RiderLab.TabSelectorFontSize,
      step => this.ShowLabTab((LabTab)(((int)this.Tab + step + 3) % 3)));
    // The page name reads in Open Sans (owner, 2026-11-15:
    // the same-day Cinzel pass reverted at his word), and
    // the slider's arrows take the bottom bar's 1px frame.
    foreach (var ch in tabSlider.GetChildren())
    {
      if (ch is Button ab)
      {
        LabBorder(ab);
      }
    }
    // Centred between the arrows (owner's correction,
    // 2026-11-15): the shared row only claims the middle
    // space (Expand without Fill), so the label kept its
    // text width at the slot's left edge.
    this.TabName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    this.TabName.HorizontalAlignment = HorizontalAlignment.Center;
    catBox.AddChild(tabSlider);
    return catBox;
  }

  private void AddCatalogRow(VBoxContainer rowsBox, WeaponDef w, int weaponClass, bool available)
  {
      // Row = [draggable tile] + inert text (owner: drag and
      // click live on the square icon, not the text). Rows
      // carry no boxes and no separators (owner, 2026-11-14).
      var hb = new HBoxContainer { CustomMinimumSize = new Vector2(0, GameTheme.RiderLab.CatalogRowHeight) };
      hb.AddThemeConstantOverride("separation",
        GameTheme.RiderLab.CatalogRowSeparation); // clear gap between tile and name (owner); rows compacted (owner, 2026-11-23)
      var drag = new DragTile { Weapon = w.Id, WeaponClass = weaponClass, Lab = this };
      if (available)
      {
        drag.MouseEntered += () => drag.Modulate = GameTheme.RiderLab.HoverBrighten;
        drag.MouseExited += () => drag.Modulate = Colors.White;
      }
      else
      {
        // Above the rider's class (carry gate): the row
        // shows what exists but cannot be picked up -
        // no drag, no click-select, greyed throughout.
        drag.MouseFilter = MouseFilterEnum.Ignore;
        hb.Modulate = GameTheme.RiderLab.ClassUnavailableTint;
      }
      var tileCtl = TileVisual(w, GameTheme.RiderLab.TileSize, drag);
      tileCtl.SizeFlagsVertical = SizeFlags.ShrinkCenter; // the tile fits INSIDE the row band (owner)
      hb.AddChild(tileCtl);
      var texts = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
      texts.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowTextSeparation);
      var nm = new Label { Text = $"{w.Name} - C{weaponClass}", MouseFilter = MouseFilterEnum.Ignore };
      nm.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponNameFontSize);
      nm.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
      texts.AddChild(nm);
      var st = new Label { Text = StatsLine(w, full: true, weaponClass), MouseFilter = MouseFilterEnum.Ignore };
      st.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
      st.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
      texts.AddChild(st);
      hb.AddChild(texts);
      rowsBox.AddChild(hb);
  }

  private void BuildWeaponsPage(VBoxContainer catBox)
  {
    // One tab per weapon class (owner, 2026-12-12):
    // instead of every weapon repeated at every class
    // in one long list, each tab carries the catalog
    // at that tab's class, stats included. The rider's
    // own class opens first - the strongest fit it can
    // carry. The tabs span the full 1..10 ladder for
    // every rider (owner, 2026-12-12): classes above
    // the rider show greyed and refuse fitting - the
    // carry gate (weapon class at most rider class)
    // still decides what mounts.
    var pageBox = new VBoxContainer();
    pageBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.SidebarSeparation);
    pageBox.SizeFlagsVertical = SizeFlags.ExpandFill;
    pageBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    catBox.AddChild(pageBox);
    var tabBar = new HBoxContainer();
    tabBar.AddThemeConstantOverride("separation", GameTheme.RiderLab.ClassTabSeparation);
    pageBox.AddChild(tabBar);
    var tabGroup = new ButtonGroup();
    for (int weaponClass = CombatMath.MinClass; weaponClass <= CombatMath.MaxClass; weaponClass++)
    {
      int capturedClass = weaponClass;
      var tab = new Button
      {
        Text = $"C{weaponClass}",
        ToggleMode = true,
        ButtonGroup = tabGroup,
        CustomMinimumSize = new Vector2(0f, GameTheme.RiderLab.ClassTabHeight),
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        TooltipText = weaponClass <= this.Spec.Class
          ? $"Class {weaponClass} weapons"
          : $"Class {weaponClass} weapons - above this rider's class {this.Spec.Class}, cannot be fitted"
      };
      if (weaponClass > this.Spec.Class)
      {
        tab.Modulate = GameTheme.RiderLab.ClassUnavailableTint;
      }
      tab.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.ClassTabFontSize);
      tab.AddThemeColorOverride("font_pressed_color", GameTheme.RiderLab.AccentGold);
      tab.AddThemeColorOverride("font_hover_color", GameTheme.RiderLab.TextBright);
      LabBorder(tab);
      tab.Pressed += () => this.ShowWeaponClass(capturedClass);
      tabBar.AddChild(tab);
      this.WeaponClassButtons[weaponClass] = tab;
      var page = this.BuildWeaponClassPage(weaponClass);
      pageBox.AddChild(page);
      this.WeaponClassPages[weaponClass] = page;
    }

    this.PageWeapons = pageBox;
    this.ShowWeaponClass(this.Spec.Class);
  }

  private ScrollContainer BuildWeaponClassPage(int weaponClass)
  {
    // The catalog scrolls (owner): the full list outgrows
    // the screen height once tiles made the rows taller.
    var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
    scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    var rowsBox = new VBoxContainer();
    rowsBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowsSeparation);
    rowsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    var rowsMargin = new MarginContainer();
    // rows take the sidebar's full width, like the equipment page (owner, 2026-11-14): without the expand flag the scroll's child chain kept its content
    // minimum and the rows stopped short
    rowsMargin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    // Air between the rows and the scrollbar: equal to the panel
    // padding on the scrollbar's other side (owner, 2026-11-14).
    rowsMargin.AddThemeConstantOverride("margin_right", GameTheme.RiderLab.SidebarPadding);
    rowsMargin.AddChild(rowsBox);
    scroll.AddChild(rowsMargin);
    // The catalog is three stacked lists (owner): Lasers,
    // Cannons, Missiles. The group heading replaces the type
    // named in every row - which also buys back the width
    // the mono font took: the widest row shrinks by the
    // type segment, the slot column gets the room, and the
    // slot backdrops stop spilling over the catalog's.
    var catalogGroups = new (string Title, WeaponSlotType Type)[]
    {
            ("Lasers", WeaponSlotType.Energy),
            ("Cannons", WeaponSlotType.Ballistic),
            ("Missiles", WeaponSlotType.Missile),
    };
    bool firstGroup = true;
    foreach (var (gTitle, gType) in catalogGroups)
    {
      if (!firstGroup)
      {
        rowsBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, GameTheme.RiderLab.GroupSpacerHeight) });
      }

      firstGroup = false;
      var gh = new Label { Text = gTitle };
      gh.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.GroupHeadingFontSize);
      gh.AddThemeColorOverride("font_color", GameTheme.RiderLab.AccentGold);
      rowsBox.AddChild(gh);
      foreach (var w in WeaponCatalog.All)
      {
        if (w.Type != gType || !w.CatalogListed)
        {
          continue;
        }

        // The tab's class is the fitted class (owner,
        // 2026-12-12): mounting a PPC from the C5 tab on
        // a class-8 rider fits a class-5 PPC.
        this.AddCatalogRow(rowsBox, w, weaponClass, weaponClass <= this.Spec.Class);
      }
    }

    return scroll;
  }

  private void BuildEquipmentPage(VBoxContainer catBox)
  {
    // -- Equipment page (owner, 2026-11-14): the same row
    // format as the weapons catalog; the jets toggle lives
    // here now instead of a bottom-bar button.
    var equipBox = new VBoxContainer { Visible = false };
    equipBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.EquipmentSeparation);
    catBox.AddChild(equipBox);
    this.PageEquipment = equipBox;
    // A plain row, like the weapons list (owner,
    // 2026-11-14): no box of its own.
    var jhb = new HBoxContainer { CustomMinimumSize = new Vector2(0, GameTheme.RiderLab.CatalogRowHeight) };
    jhb.AddThemeConstantOverride("separation", GameTheme.RiderLab.CatalogRowSeparation);
    // The TH tile carries the weapon icons' framed look
    // (owner, 2026-11-14): a bordered square, not a plain
    // button face. The Button itself is faceless - the
    // frame and the 'TH' are children that ignore the
    // mouse, so the press lands on the button.
    this.JetsTileBtn = new Button { CustomMinimumSize = new Vector2(GameTheme.RiderLab.TileSize, GameTheme.RiderLab.TileSize) };
    this.JetsTileBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    this.JetsTileBtn.TooltipText = "Fit or remove the thrusters";
    foreach (var bst in new[] { "normal", "hover", "pressed", "disabled", "focus" })
    {
      this.JetsTileBtn.AddThemeStyleboxOverride(bst, new StyleBoxEmpty());
    }

    var thFrame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
    thFrame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    // Thin and square, like the weapon icons' own frames
    // (owner, 2026-11-14).
    var thSb = new StyleBoxFlat { BgColor = GameTheme.RiderLab.TileFrameBackground, BorderColor = GameTheme.RiderLab.TileFrameBorder };
    thSb.SetBorderWidthAll(GameTheme.RiderLab.ThinBorderWidth);
    thSb.SetCornerRadiusAll(0);
    thFrame.AddThemeStyleboxOverride("panel", thSb);
    var thLabel = new Label
    {
      Text = "TH",
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center,
      MouseFilter = MouseFilterEnum.Ignore
    };
    thLabel.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.TileFrameFontSize);
    thLabel.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextBright);
    thFrame.AddChild(thLabel);
    this.JetsTileBtn.AddChild(thFrame);
    this.JetsTileBtn.MouseEntered += () => thFrame.Modulate = GameTheme.RiderLab.HoverBrighten;
    this.JetsTileBtn.MouseExited += () => thFrame.Modulate = Colors.White;
    this.JetsTileBtn.Pressed += () =>
        {
          this.Loadout.JumpJets = !this.Loadout.JumpJets;
          this.Refresh();
        };
    jhb.AddChild(this.JetsTileBtn);
    var jtexts = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    jtexts.AddThemeConstantOverride("separation", GameTheme.RiderLab.RowTextSeparation);
    var jnm = new Label { Text = "Thrusters", MouseFilter = MouseFilterEnum.Ignore };
    jnm.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponNameFontSize);
    jnm.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
    jtexts.AddChild(jnm);
    this.JetsLine = new Label { MouseFilter = MouseFilterEnum.Ignore };
    this.JetsLine.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
    this.JetsLine.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
    jtexts.AddChild(this.JetsLine);
    jhb.AddChild(jtexts);
    equipBox.AddChild(jhb);
    // Honest empty state (owner, 2026-12-12): no
    // consumable equipment exists yet - nanobots and
    // batteries arrive with trading (phase 3c).
    var equipNote = new Label { Text = "Nanobots and batteries arrive with trading." };
    equipNote.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
    equipNote.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
    equipNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    equipBox.AddChild(equipNote);
    this.ShowLabTab(LabTab.Weapons);

  }

  private void BuildSlotSection(HBoxContainer mid)
  {
    // -- Hardpoints (centre): static slot panels around
    // the rider (owner, 2026-12-12) - shoulders, hands,
    // chest, the same places for every rider.
    var slotArea = new SlotArea();
    this.StaticSlots = slotArea;
    slotArea.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    slotArea.SizeFlagsVertical = SizeFlags.ExpandFill;
    mid.AddChild(slotArea);
    foreach (var slot in this.Spec.Slots)
    {
      var panel = new SlotPanel
      {
        SlotId = slot.Id,
        Lab = this,
        CustomMinimumSize = new Vector2(GameTheme.RiderLab.SlotPanelMinWidth,
        GameTheme.RiderLab.SlotPanelMinHeight)
      };
      var sb = new StyleBoxFlat
      {
        BgColor = GameTheme.RiderLab.SlotPanelBackground, // translucent (owner): the rider shows through the slot backdrops
        BorderColor = GameTheme.RiderLab.SteelBorder, // Deploy's steel (owner, 2026-11-15)
        ContentMarginLeft = GameTheme.RiderLab.SlotPanelMarginSide,
        ContentMarginRight = GameTheme.RiderLab.SlotPanelMarginSide,
        ContentMarginTop = GameTheme.RiderLab.SlotPanelMarginVertical,
        ContentMarginBottom = GameTheme.RiderLab.SlotPanelMarginVertical
      };
      sb.SetBorderWidthAll(GameTheme.RiderLab.ThinBorderWidth); // 1px like Deploy (owner, 2026-11-15)
      sb.SetCornerRadiusAll(GameTheme.RiderLab.PanelCornerRadius);
      panel.AddThemeStyleboxOverride("panel", sb);
      var vb = new VBoxContainer();
      panel.AddChild(vb);
      var head = new Label { Text = $"{slot.Type} · max {slot.MaxWeight:F0}t" }; // slot names removed (owner): type + capacity only
      panel.HeadLabel = head;
      head.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.SlotHeadFontSize); // smaller head: the panel's width is no longer forced by its title
      head.AddThemeColorOverride("font_color", GameTheme.RiderLab.SlotHeadText);
      vb.AddChild(head);
      // The weapon list scrolls inside the panel (owner,
      // round 30): the panel's height is fixed by the
      // layout, the list shows a viewport of one or two
      // rows and scrolls for the rest - however many
      // weapons the slot carries, the panel never grows
      // into its neighbors.
      panel.Scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
      vb.AddChild(panel.Scroll);
      panel.ListBox = new VBoxContainer();
      panel.ListBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.SlotListSeparation);
      panel.ListBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
      panel.Scroll.AddChild(panel.ListBox);
      var capturedSlot = slot;
      panel.GuiInput += (InputEvent e) =>
      {
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && this.SelectedWeapon != null)
        {
          UiSfx.Play();
          var w = WeaponCatalog.ById(this.SelectedWeapon.Value);
          this.Loadout.TryAssign(this.Spec, capturedSlot.Id, w, this.SelectedWeaponClass);
          this.Refresh();
        }
        else if (e is InputEventMouseButton mb3 && mb3.Pressed && mb3.ButtonIndex == MouseButton.Left
                       && this.SelectedWeapon == null && this.Loadout.WeaponIn(capturedSlot.Id) != null)
        {
          // Peel ONE weapon by click: left-click an occupied
          // hardpoint with no weapon selected removes the
          // last one fitted (right-click empties the slot).
          UiSfx.Play();
          this.Loadout.RemoveLast(capturedSlot.Id, out _);

          this.Refresh();
        }
        else if (e is InputEventMouseButton mb2 && mb2.Pressed && mb2.ButtonIndex == MouseButton.Right)
        {
          this.Loadout.Clear(capturedSlot.Id);
          this.Refresh();
        }
      };
      this.Slots[slot.Id] = panel;
      slotArea.AddPanel(slot.Id, panel);
    }
    slotArea.Layout();

  }

  private void BuildBottomBar(VBoxContainer root)
  {
    // -- Bottom bar (owner, 2026-11-14): Weapons and Speed
    // stacked on the left with no parenthetical; Strip all
    // is removed; Deploy sits on the right with the rider
    // selector just before it.
    var statusBox = new VBoxContainer();
    statusBox.AddThemeConstantOverride("separation", GameTheme.RiderLab.StatusSeparation);
    root.AddChild(statusBox);
    // Identity under the list (owner, 2026-11-23):
    // tonnage, class and house, moved out of the title.
    // Stacked, one labeled field per line (owner's
    // report: the three ran inline on one line).
    foreach (var field in new[]
    {
      $"Tonnage: {this.Spec.Tonnage:F0}t",
      $"Class: {this.Spec.Class}",
      $"Shield: C{this.Loadout.ShieldClassFor(this.Spec)} - {this.Loadout.ShieldCapacityFor(this.Spec):F0} capacity",
      $"House: {this.Spec.House}"
    })
    {
      var ident = new Label { Text = field };
      ident.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.StatusFontSize);
      ident.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
      statusBox.AddChild(ident);
    }
    this.Tonnage = new Label();
    this.Tonnage.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.StatusFontSize);
    this.Tonnage.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
    statusBox.AddChild(this.Tonnage);
    this.Speed = new Label();
    this.Speed.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.StatusFontSize);
    this.Speed.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
    statusBox.AddChild(this.Speed);
    // No feedback line (owner, 2026-12-12): the yellow
    // hardpoint message is not needed - a refused fit
    // simply does not happen.
    var btnRow = new HBoxContainer();
    btnRow.AddThemeConstantOverride("separation", GameTheme.RiderLab.ButtonRowSeparation);
    root.AddChild(btnRow);
    // Back to the briefing / arena screen (owner) - only
    // when the front-end flow brought the player here; a
    // standalone duel has nowhere to go back to.
    if (FlowMain.FromFlow)
    {
      var backBtn = new Button { Text = "Back" };
      backBtn.Pressed += () =>
      {
        // Back to the previous wizard step (owner, teams
        // stage): the mission team selector in Story
        // (owner, 2026-11-15: the team is formed there,
        // not in the lab); the team selector in
        // Tournament.
        FlowMain.StartScreen = WorldConfig.IsMission ? FlowMain.FlowScreen.StoryTeam : FlowMain.FlowScreen.Teams;
        this.GetTree().ChangeSceneToFile(Paths.FlowScene);
      };
      btnRow.AddChild(backBtn);
      PadButton(backBtn);
      LabBorder(backBtn);
    }
    btnRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
    var start = new Button { Text = "Deploy" };
    start.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.DeployFontSize);
    start.Pressed += () => this.OnStart?.Invoke();
    PadButton(start);
    LabBorder(start); // before the selector panel duplicates this face, so it inherits the border
                      // The selector is the same control as Deploy (owner,
                      // 2026-11-14): its panel duplicates Deploy's own
                      // stylebox - same colour, border and transparency by
                      // construction - with extra air on the sides, on the
                      // left of the left arrow and the right of the right.
    var selPanel = new PanelContainer();
    var selSb = (StyleBox)start.GetThemeStylebox("normal").Duplicate();
    if (selSb is StyleBoxFlat selFlat)
    {
      selFlat.ContentMarginLeft += GameTheme.RiderLab.SelectorPanelExtraMargin;
      selFlat.ContentMarginRight += GameTheme.RiderLab.SelectorPanelExtraMargin;
    }
    selPanel.AddThemeStyleboxOverride("panel", selSb);
    selPanel.AddChild(this.RiderSelector("", true));
    btnRow.AddChild(selPanel);
    btnRow.AddChild(start);

    this.Refresh();
  }

}
