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

  private sealed partial class SlotPanel : PanelContainer
  {
    public PartId SlotId;
    public RiderLab Lab;
    public Label HeadLabel;
    public VBoxContainer ListBox;
    public ScrollContainer Scroll;
    public Control Tile;
    public float NeedW; // content width the fitted rows need at full length (set by Refresh; the inner scroll hides it from GetCombinedMinimumSize)
                        // The drag payload is the weapon id's enum name (a
                        // Godot Variant string) - parsed back at this boundary,
                        // the one place the string form survives.
    private static WeaponDef DropWeapon(Variant data) =>
        System.Enum.TryParse<WeaponId>(data.AsString(), out var id) ? WeaponCatalog.ById(id) : null;

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
      var w = DropWeapon(data);
      var err = this.Lab.Loadout.Check(this.Lab.Spec, this.SlotId, w);
      this.Lab.SetHint(err ?? $"{w.Name} fits the {this.Lab.Spec.Slot(this.SlotId).Display}.");
      return err == null;
    }
    public override void _DropData(Vector2 atPosition, Variant data)
    {
      var w = DropWeapon(data);
      var err = this.Lab.Loadout.TryAssign(this.Lab.Spec, this.SlotId, w);
      this.Lab.SetHint(err ?? $"{w.Name} installed in the {this.Lab.Spec.Slot(this.SlotId).Display}.");
      this.Lab.Refresh();
    }
  }

  public override void _Ready()
  {
    // Fonts (owner, 2026-11-13): the lab's texts are Open
    // Sans EXPLICITLY (its headings already take Cinzel via
    // FlowUi.Heading) - a local theme pins the default font
    // for the whole lab subtree, with the game's label and
    // button shadow colours kept from game_theme.tres.
    var labTheme = new Theme { DefaultFont = FlowUi.BodyFont };
    labTheme.SetColor("font_shadow_color", "Label", FontShadow);
    labTheme.SetColor("font_shadow_color", "Button", FontShadow);
    this.Theme = labTheme;
    // Anchors AND offsets: SetAnchorsPreset alone left this
    // code-created control at a 0x0 rect under its CanvasLayer
    // (measured live), which collapsed the backdrop ColorRect
    // to nothing while the containers overflowed visibly - the
    // lab's text sat directly on the bright scene.
    this.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    // light dim (owner): the rider is the lab's centerpiece and must read clearly through it; panels and rows carry their own opaque backgrounds
    var bg = new ColorRect { Color = LabBackground };
    bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    this.AddChild(bg);

    var root = new VBoxContainer();
    root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    root.AddThemeConstantOverride("separation", RootSeparation);
    root.OffsetLeft = RootSideMargin; root.OffsetTop = RootTopMargin; root.OffsetRight = -RootSideMargin; root.OffsetBottom = -RootBottomMargin;
    this.AddChild(root);

    // title is the rider name only (owner, 2026-11-23); tonnage/class/house moved to the status stack below the weapon list
    var title = new Label { Text = this.Spec.Name };
    FlowUi.Heading(title);
    title.AddThemeFontSizeOverride("font_size", TitleFontSize);
    title.AddThemeColorOverride("font_color", TitleText);
    root.AddChild(title);
    var sub = new Label
    {
      Text = "Drag a weapon's icon onto a hardpoint - or click the icon, then click a hardpoint. "
        + "A hardpoint fits as many weapons of its type as its tonnage allows. "
        + "Click an occupied hardpoint with nothing selected to remove its last weapon; right-click empties it. "
        + "The G-button on a fitted weapon sets its firing group (keys 1-6 in the duel)."
    };
    sub.AddThemeColorOverride("font_color", TextSubtle);
    sub.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    root.AddChild(sub);

    // The rider selector lives in the bottom bar now, just
    // before Deploy, with no 'RIDER:' label (owner,
    // 2026-11-14).

    var mid = new HBoxContainer();
    mid.AddThemeConstantOverride("separation", MidSeparation);
    mid.SizeFlagsVertical = SizeFlags.ExpandFill;
    root.AddChild(mid);

    var catBox = this.BuildSidebarFrame(mid);
    this.BuildWeaponsPage(catBox);
    this.BuildEquipmentPage(catBox);
    this.BuildPaperdollSection(mid);
    this.BuildBottomBar(root);
  }

  // Sentence case for display (owner, 2026-11-14): spec
  // names are stored all-caps ('PROMETHEUS'); everywhere
  // except the lab title they read 'Prometheus'.

  // The weapon TILE (owner): the small square icon is the drag
  // handle and the click target - the row's text is inert.
  private sealed partial class DragTile : Control
  {
    public WeaponId Weapon;
    public RiderLab Lab;
    public override Variant _GetDragData(Vector2 atPosition)
    {
      var w = WeaponCatalog.ById(this.Weapon);
      var preview = new PanelContainer();
      var sb = new StyleBoxFlat { BgColor = DragPreviewBackground, ContentMarginLeft = DragPreviewMarginX, ContentMarginRight = DragPreviewMarginX,
        ContentMarginTop = DragPreviewMarginY, ContentMarginBottom = DragPreviewMarginY };
      sb.SetCornerRadiusAll(DragPreviewCornerRadius);
      preview.AddThemeStyleboxOverride("panel", sb);
      var pl = new Label { Text = Abbrev(w) };
      pl.AddThemeFontSizeOverride("font_size", DragPreviewFontSize);
      pl.AddThemeColorOverride("font_color", DragPreviewText);
      preview.AddChild(pl);
      this.SetDragPreview(preview);
      return this.Weapon.ToString();
    }
    public override void _GuiInput(InputEvent e)
    {
      if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
      { UiSfx.Play(); this.Lab?.SelectWeapon(this.Weapon); }
    }
  }

}

  private VBoxContainer BuildSidebarFrame(HBoxContainer mid)
  {
    // -- Catalog (left) --
    // The catalog column is FIXED (400 since the rows went
    // two-line): left to content it creeps, the rows stretch
    // to fill it, and the paperdoll's panels spill back over
    // the rows' backdrops. Anything wider clips in the scroll
    // instead of widening the column. (A CustomMaximumSize
    // here collapsed the column entirely - measured.)
    // Sidebar (owner, 2026-11-14): the catalog column is a
    // semi-transparent panel with two tabs - Weapons (the
    // catalog below) and Equipment (jets, same row format).
    // Slightly taller (owner, 2026-11-14): the lists show
    // their first four rows in full. The minimum height
    // below is what guarantees it on a short window; the
    // root's tighter separation above pays for it.
    var sidePanel = new PanelContainer { CustomMinimumSize = new Vector2(SidebarWidth, SidebarMinHeight) };
    sidePanel.SizeFlagsVertical = SizeFlags.ExpandFill; // the list adjusts to the screen height (owner, 2026-11-23)
    var sideSb = new StyleBoxFlat
    {
      BgColor = SidebarBackground,
      BorderColor = SteelBorder,
      ContentMarginLeft = SidebarPadding,
      ContentMarginRight = SidebarPadding,
      ContentMarginTop = SidebarPadding,
      ContentMarginBottom = SidebarPadding
    };
    sideSb.SetBorderWidthAll(ThinBorderWidth); // 1px like Deploy (owner, 2026-11-15: all lab borders thin)
    sideSb.SetCornerRadiusAll(PanelCornerRadius);
    sidePanel.AddThemeStyleboxOverride("panel", sideSb);
    // Air above and below the sidebar (owner, 2026-11-14):
    // it no longer runs flush into the subtitle and the
    // status lines.
    var sideWrap = new MarginContainer();
    sideWrap.SizeFlagsVertical = SizeFlags.ExpandFill;
    sideWrap.AddThemeConstantOverride("margin_top", SidebarWrapMargin);
    sideWrap.AddThemeConstantOverride("margin_bottom", SidebarWrapMargin);
    mid.AddChild(sideWrap);
    sideWrap.AddChild(sidePanel);
    var catBox = new VBoxContainer();
    catBox.AddThemeConstantOverride("separation", SidebarSeparation);
    sidePanel.AddChild(catBox);
    // The page switch is a slider (owner, 2026-11-14):
    // the front-end's selector row cycling Weapon /
    // Equipment, the same control as the planet and
    // rider selectors. Either arrow flips the page.
    var tabSlider = FlowUi.SelectorRow(out this._tabName, TabSelectorFontSize,
      step => this.ShowLabTab(this._tab == LabTab.Weapons ? LabTab.Equipment : LabTab.Weapons));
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
    this._tabName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    this._tabName.HorizontalAlignment = HorizontalAlignment.Center;
    catBox.AddChild(tabSlider);
    return catBox;
  }

  private void BuildWeaponsPage(VBoxContainer catBox)
  {
    // The catalog scrolls (owner): the full list outgrows the
    // screen height once tiles made the rows taller.
    var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
    scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    catBox.AddChild(scroll);
    var rowsBox = new VBoxContainer();
    rowsBox.AddThemeConstantOverride("separation", RowsSeparation);
    rowsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    var rowsMargin = new MarginContainer();
    // rows take the sidebar's full width, like the equipment page (owner, 2026-11-14): without the expand flag the scroll's child chain kept its content
    // minimum and the rows stopped short
    rowsMargin.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    rowsMargin.AddThemeConstantOverride("margin_right",
      SidebarPadding); // air between the rows and the scrollbar: equal to the panel padding on the scrollbar's other side (owner, 2026-11-14)
    rowsMargin.AddChild(rowsBox);
    scroll.AddChild(rowsMargin);
    // The catalog is three stacked lists (owner): Lasers,
    // Cannons, Missiles. The group heading replaces the type
    // named in every row - which also buys back the width
    // the mono font took: the widest row shrinks by the
    // type segment, the paperdoll gets the room, and the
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
        rowsBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, GroupSpacerHeight) });
      }

      firstGroup = false;
      var gh = new Label { Text = gTitle };
      gh.AddThemeFontSizeOverride("font_size", GroupHeadingFontSize);
      gh.AddThemeColorOverride("font_color", AccentGold);
      rowsBox.AddChild(gh);
      foreach (var w in WeaponCatalog.All)
      {
        if (w.Type != gType || !w.CatalogListed)
        {
          continue;
        }
        // Row = [draggable tile] + inert text (owner: drag and
        // click live on the square icon, not the text). Rows
        // carry no boxes and no separators (owner, 2026-11-14).
        var hb = new HBoxContainer { CustomMinimumSize = new Vector2(0, CatalogRowHeight) };
        hb.AddThemeConstantOverride("separation", CatalogRowSeparation); // clear gap between tile and name (owner); rows compacted (owner, 2026-11-23)
        var drag = new DragTile { Weapon = w.Id, Lab = this };
        drag.MouseEntered += () => drag.Modulate = HoverBrighten;
        drag.MouseExited += () => drag.Modulate = Colors.White;
        var tileCtl = TileVisual(w, CatalogTileSize, drag);
        tileCtl.SizeFlagsVertical = SizeFlags.ShrinkCenter; // the tile fits INSIDE the row band (owner)
        hb.AddChild(tileCtl);
        var texts = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        texts.AddThemeConstantOverride("separation", RowTextSeparation);
        var nm = new Label { Text = w.Name, MouseFilter = MouseFilterEnum.Ignore };
        nm.AddThemeFontSizeOverride("font_size", WeaponNameFontSize);
        nm.AddThemeColorOverride("font_color", TextPrimary);
        texts.AddChild(nm);
        var st = new Label { Text = StatsLine(w, full: true), MouseFilter = MouseFilterEnum.Ignore };
        st.AddThemeFontSizeOverride("font_size", WeaponStatsFontSize);
        st.AddThemeColorOverride("font_color", TextMuted);
        texts.AddChild(st);
        hb.AddChild(texts);
        rowsBox.AddChild(hb);
      }
    }

    this._pageWeapons = scroll;
  }

  private void BuildEquipmentPage(VBoxContainer catBox)
  {
    // -- Equipment page (owner, 2026-11-14): the same row
    // format as the weapons catalog; the jets toggle lives
    // here now instead of a bottom-bar button.
    var equipBox = new VBoxContainer { Visible = false };
    equipBox.AddThemeConstantOverride("separation", EquipmentSeparation);
    catBox.AddChild(equipBox);
    this._pageEquipment = equipBox;
    // A plain row, like the weapons list (owner,
    // 2026-11-14): no box of its own.
    var jhb = new HBoxContainer { CustomMinimumSize = new Vector2(0, CatalogRowHeight) };
    jhb.AddThemeConstantOverride("separation", CatalogRowSeparation);
    // The TH tile carries the weapon icons' framed look
    // (owner, 2026-11-14): a bordered square, not a plain
    // button face. The Button itself is faceless - the
    // frame and the 'TH' are children that ignore the
    // mouse, so the press lands on the button.
    this._jetsTileBtn = new Button { CustomMinimumSize = new Vector2(CatalogTileSize, CatalogTileSize) };
    this._jetsTileBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    this._jetsTileBtn.TooltipText = "Fit or remove the thrusters";
    foreach (var bst in new[] { "normal", "hover", "pressed", "disabled", "focus" })
    {
      this._jetsTileBtn.AddThemeStyleboxOverride(bst, new StyleBoxEmpty());
    }

    var thFrame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
    thFrame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    // Thin and square, like the weapon icons' own frames
    // (owner, 2026-11-14).
    var thSb = new StyleBoxFlat { BgColor = TileFrameBackground, BorderColor = TileFrameBorder };
    thSb.SetBorderWidthAll(ThinBorderWidth);
    thSb.SetCornerRadiusAll(0);
    thFrame.AddThemeStyleboxOverride("panel", thSb);
    var thLabel = new Label { Text = "TH", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
      MouseFilter = MouseFilterEnum.Ignore };
    thLabel.AddThemeFontSizeOverride("font_size", TileFrameFontSize);
    thLabel.AddThemeColorOverride("font_color", TextBright);
    thFrame.AddChild(thLabel);
    this._jetsTileBtn.AddChild(thFrame);
    this._jetsTileBtn.MouseEntered += () => thFrame.Modulate = HoverBrighten;
    this._jetsTileBtn.MouseExited += () => thFrame.Modulate = Colors.White;
    this._jetsTileBtn.Pressed += () =>
        {
          this.Loadout.JumpJets = !this.Loadout.JumpJets;
          this.SetHint(this.Loadout.JumpJets ? "Thrusters fitted - hold Space in the duel to fly." : "Thrusters removed - this rider stays grounded.");
          this.Refresh();
        };
    jhb.AddChild(this._jetsTileBtn);
    var jtexts = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    jtexts.AddThemeConstantOverride("separation", RowTextSeparation);
    var jnm = new Label { Text = "Thrusters", MouseFilter = MouseFilterEnum.Ignore };
    jnm.AddThemeFontSizeOverride("font_size", WeaponNameFontSize);
    jnm.AddThemeColorOverride("font_color", TextPrimary);
    jtexts.AddChild(jnm);
    this._jetsLine = new Label { MouseFilter = MouseFilterEnum.Ignore };
    this._jetsLine.AddThemeFontSizeOverride("font_size", WeaponStatsFontSize);
    this._jetsLine.AddThemeColorOverride("font_color", TextMuted);
    jtexts.AddChild(this._jetsLine);
    jhb.AddChild(jtexts);
    equipBox.AddChild(jhb);
    this.ShowLabTab(LabTab.Weapons);

  }

  private void BuildPaperdollSection(HBoxContainer mid)
  {
    // -- Hardpoints (right): MW4-style paperdoll over the rider --
    var paperdoll = new PaperdollArea();
    this._paperdoll = paperdoll;
    paperdoll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    paperdoll.SizeFlagsVertical = SizeFlags.ExpandFill;
    mid.AddChild(paperdoll);
    foreach (var slot in this.Spec.Slots)
    {
      var panel = new SlotPanel { SlotId = slot.Id, Lab = this, CustomMinimumSize = new Vector2(SlotPanelMinWidth, SlotPanelMinHeight) };
      var sb = new StyleBoxFlat
      {
        BgColor = SlotPanelBackground, // translucent (owner): the rider shows through the slot backdrops
        BorderColor = SteelBorder, // Deploy's steel (owner, 2026-11-15)
        ContentMarginLeft = SlotPanelMarginSide,
        ContentMarginRight = SlotPanelMarginSide,
        ContentMarginTop = SlotPanelMarginVertical,
        ContentMarginBottom = SlotPanelMarginVertical
      };
      sb.SetBorderWidthAll(ThinBorderWidth); // 1px like Deploy (owner, 2026-11-15)
      sb.SetCornerRadiusAll(PanelCornerRadius);
      panel.AddThemeStyleboxOverride("panel", sb);
      var vb = new VBoxContainer();
      panel.AddChild(vb);
      var head = new Label { Text = $"{slot.Type} · max {slot.MaxWeight:F0}t" }; // slot names removed (owner): type + capacity only
      panel.HeadLabel = head;
      head.AddThemeFontSizeOverride("font_size", SlotHeadFontSize); // smaller head: the panel's width is no longer forced by its title
      head.AddThemeColorOverride("font_color", SlotHeadText);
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
      panel.ListBox.AddThemeConstantOverride("separation", SlotListSeparation);
      panel.ListBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
      panel.Scroll.AddChild(panel.ListBox);
      var capturedSlot = slot;
      panel.GuiInput += (InputEvent e) =>
      {
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && this._selectedWeapon != null)
        {
          UiSfx.Play();
          var w = WeaponCatalog.ById(this._selectedWeapon.Value);
          var err = this.Loadout.TryAssign(this.Spec, capturedSlot.Id, w);
          this.SetHint(err ?? $"{w.Name} installed in the {capturedSlot.Display}.");
          this.Refresh();
        }
        else if (e is InputEventMouseButton mb3 && mb3.Pressed && mb3.ButtonIndex == MouseButton.Left
                       && this._selectedWeapon == null && this.Loadout.WeaponIn(capturedSlot.Id) != null)
        {
          // Peel ONE weapon by click: left-click an occupied
          // hardpoint with no weapon selected removes the
          // last one fitted (right-click empties the slot).
          UiSfx.Play();
          if (this.Loadout.RemoveLast(capturedSlot.Id, out var rid))
          {
            this.SetHint($"{WeaponCatalog.ById(rid.Value)?.Name} removed from the {capturedSlot.Display}.");
          }

          this.Refresh();
        }
        else if (e is InputEventMouseButton mb2 && mb2.Pressed && mb2.ButtonIndex == MouseButton.Right)
        {
          this.Loadout.Clear(capturedSlot.Id);
          this.SetHint($"{capturedSlot.Display} emptied.");
          this.Refresh();
        }
      };
      this._slots[slot.Id] = panel;
      paperdoll.AddPanel(slot.Id, panel);
    }
    paperdoll.Layout();

  }

  private void BuildBottomBar(VBoxContainer root)
  {
    // -- Bottom bar (owner, 2026-11-14): Weapons and Speed
    // stacked on the left with no parenthetical; Strip all
    // is removed; Deploy sits on the right with the rider
    // selector just before it.
    var statusBox = new VBoxContainer();
    statusBox.AddThemeConstantOverride("separation", StatusSeparation);
    root.AddChild(statusBox);
    // Identity under the list (owner, 2026-11-23): tonnage,
    // class and house, moved out of the title.
    var ident = new Label { Text = $"{this.Spec.Tonnage:F0}t  ·  {this.Spec.ClassLabel}  ·  HOUSE {this.Spec.House?.ToUpperInvariant()}" };
    ident.AddThemeFontSizeOverride("font_size", StatusFontSize);
    ident.AddThemeColorOverride("font_color", TextPrimary);
    statusBox.AddChild(ident);
    this._tonnage = new Label();
    this._tonnage.AddThemeFontSizeOverride("font_size", StatusFontSize);
    this._tonnage.AddThemeColorOverride("font_color", TextPrimary);
    statusBox.AddChild(this._tonnage);
    this._speed = new Label();
    this._speed.AddThemeFontSizeOverride("font_size", StatusFontSize);
    this._speed.AddThemeColorOverride("font_color", TextPrimary);
    statusBox.AddChild(this._speed);
    // No standing instruction text (owner): the line starts
    // empty - it only speaks as action feedback via SetHint.
    this._hint = new Label();
    this._hint.AddThemeColorOverride("font_color", AccentGold);
    root.AddChild(this._hint);
    var btnRow = new HBoxContainer();
    btnRow.AddThemeConstantOverride("separation", ButtonRowSeparation);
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
    start.AddThemeFontSizeOverride("font_size", DeployFontSize);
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
      selFlat.ContentMarginLeft += SelectorPanelExtraMargin;
      selFlat.ContentMarginRight += SelectorPanelExtraMargin;
    }
    selPanel.AddThemeStyleboxOverride("panel", selSb);
    selPanel.AddChild(this.RiderSelector("", true));
    btnRow.AddChild(selPanel);
    btnRow.AddChild(start);

    this.Refresh();
  }
  }