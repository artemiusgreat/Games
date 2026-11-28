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

  private static string NameCase(string n) => FlowUi.NameCase(n);

  // Frame for the bottom-bar buttons (owner, 2026-11-14;
  // calibrated 2026-11-15): the first pass - a light 2px
  // border - read too bright, so Back and Deploy now take
  // the sidebar's own dim steel at 1px. The selector
  // panel, which duplicates Deploy's face, inherits it.
  private static void LabBorder(Button b)
  {
    foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
    {
      if (b.GetThemeStylebox(state).Duplicate() is StyleBoxFlat sb)
      {
        sb.BorderColor = SteelBorder;
        sb.SetBorderWidthAll(ThinBorderWidth);
        b.AddThemeStyleboxOverride(state, sb);
      }
    }
  }

  // Dev-flag support (--lab-tab=equip): open the sidebar
  // on the Equipment page for captures.
  public void OpenOnEquipmentTab() => this.ShowLabTab(LabTab.Equipment);

  // Sidebar pages (owner, 2026-11-14): Weapon / Equipment,
  // switched by the slider at the sidebar's head.
  private void ShowLabTab(LabTab tab)
  {
    this._tab = tab;
    if (this._pageWeapons != null)
    {
      this._pageWeapons.Visible = tab == LabTab.Weapons;
    }

    if (this._pageEquipment != null)
    {
      this._pageEquipment.Visible = tab == LabTab.Equipment;
    }

    if (this._tabName != null)
    {
      this._tabName.Text = tab == LabTab.Weapons ? WeaponsTabName : EquipmentTabName;
    }
  }

  // Roomier inner padding for the bottom action chips (owner,
  // 2026-11-04): duplicate the theme styleboxes so only the content
  // margins grow - colors, corners and borders stay the theme's.
  private static void PadButton(Button b)
  {
    foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
    {
      if (b.GetThemeStylebox(state).Duplicate() is StyleBox sb)
      {
        sb.ContentMarginLeft = ButtonPaddingSide; sb.ContentMarginRight = ButtonPaddingSide;
        sb.ContentMarginTop = ButtonPaddingVertical; sb.ContentMarginBottom = ButtonPaddingVertical;
        b.AddThemeStyleboxOverride(state, sb);
      }
    }
  }

  // A flat bordered stylebox in the lab's idiom (the flow
  // screens' panel look, built locally so the lab stays
  // theme-self-contained).
  private static StyleBoxFlat LabPanel(Color bg, Color border, bool drawCenter = true)
  {
    var sb = new StyleBoxFlat
    {
      BgColor = bg,
      BorderColor = border,
      DrawCenter = drawCenter,
      ContentMarginLeft = LabPanelMarginSide,
      ContentMarginRight = LabPanelMarginSide,
      ContentMarginTop = LabPanelMarginTop,
      ContentMarginBottom = LabPanelMarginBottom
    };
    sb.SetBorderWidthAll(ThinBorderWidth); // 1px like Deploy (owner, 2026-11-15: all lab borders thin)
    sb.SetCornerRadiusAll(SmallPanelCornerRadius);
    return sb;
  }

  // Slideshow selector (owner): chips don't scale to tens of
  // riders - arrows cycle through the registry, wrapping around.
  private HBoxContainer RiderSelector(string role, bool playerSide)
  {
    var box = new HBoxContainer();
    box.AddThemeConstantOverride("separation", SelectorSeparation);
    if (!string.IsNullOrEmpty(role))
    {
      var lab = new Label { Text = role + ":", VerticalAlignment = VerticalAlignment.Center };
      lab.AddThemeColorOverride("font_color", TextSubtle);
      box.AddChild(lab);
      // Wider gap between the role label and the selector
      // (owner, 2026-11-04).
      box.AddChild(new Control { CustomMinimumSize = new Vector2(SelectorRoleGap, 0) });
    }
    var name = new Label
    {
      CustomMinimumSize = new Vector2(SelectorNameWidth, 0),
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center
    };
    name.AddThemeFontSizeOverride("font_size", SelectorFontSize); // Deploy size (owner, 2026-11-15: the selector read smaller)
    name.AddThemeColorOverride("font_color", TextBright);
    int Index()
    {
      var id = playerSide ? this.PlayerSpecId : this.EnemySpecId;
      for (int i = 0; i < RiderSpecs.AvailableRiders.Length; i++)
      {
        if (RiderSpecs.AvailableRiders[i].Id == id)
        {
          return i;
        }
      }

      return 0;
    }
    void Cycle(int d)
    {
      var all = RiderSpecs.AvailableRiders;
      int i = (Index() + d + all.Length) % all.Length;
      if (playerSide)
      {
        this.PlayerSpecId = all[i].Id;
      }
      else
      {
        this.EnemySpecId = all[i].Id;
      }

      this.OnSelectionChanged?.Invoke();
    }
    var prev = new Button { Text = "◀" };
    prev.Pressed += () => Cycle(-1);
    var next = new Button { Text = "▶" };
    next.Pressed += () => Cycle(1);
    // Faceless arrows (owner, 2026-11-14): the selector's
    // panel carries the face now; a gold tint on hover is
    // the only feedback.
    foreach (var ab in new[] { prev, next })
    {
      foreach (var bst in new[] { "normal", "hover", "pressed", "focus" })
      {
        ab.AddThemeStyleboxOverride(bst, new StyleBoxEmpty());
      }

      ab.AddThemeColorOverride("font_hover_color", SelectorArrowHover);
    }
    name.Text = NameCase(RiderSpecs.AvailableRiders[Index()].Name);
    box.AddChild(prev);
    box.AddChild(name);
    box.AddChild(next);
    return box;
  }

  private static string StatsLine(WeaponDef d, bool full)
  {
    var rangePart = full ? $" · rng {Units.Km(d.Range)}" : "";
    return d.Type == WeaponSlotType.Missile
      ? $"{d.Weight:F0}t · {d.Damage} dmg ×{d.Rockets} · cd {d.Cooldown:0.00}s{rangePart}"
      : $"{d.Weight:F0}t · dmg {d.Damage:F0} · cd {d.Cooldown:0.00}s{rangePart}";
  }

  private static string Metrics(WeaponDef d) => StatsLine(d, full: false);

  // Dev measurement: panel centers vs live projected anchors,
  // in viewport pixels - the slot-flip investigation record.
  public string DumpLayout()
  {
    var sb = new System.Text.StringBuilder();
    sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture,
      $"LABLAYOUT live={this._paperdoll?.LiveCount} areaPos={this._paperdoll?.GetGlobalPosition()} areaSize={this._paperdoll?.Size}");
    foreach (var (id, panel) in this._slots)
    {
      var c = panel.GetGlobalRect().GetCenter();
      var a = this._paperdoll?.LiveAnchor(id);
      sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture,
        $"LABLAYOUT {id} panel=({c.X:F0},{c.Y:F0}) size=({panel.Size.X:F0},{panel.Size.Y:F0}"
          + $") anchor={(a.HasValue ? $"({a.Value.X:F0},{a.Value.Y:F0})" : "none")}");
    }
    return sb.ToString();
  }

  public void SetHint(string text)
  {
    if (this._hint != null)
    {
      this._hint.Text = text;
    }
  }

  private void MeasureNeedWidth(SlotPanel panel, System.Collections.Generic.IReadOnlyList<WeaponId> ids)
  {
    var font = this.GetThemeDefaultFont();
    float textW = 0f;
    foreach (var wid in ids)
    {
      var d = WeaponCatalog.ById(wid);
      if (d == null)
      {
        continue;
      }

      textW = Mathf.Max(textW, font.GetStringSize(d.Name, HorizontalAlignment.Left, -1f, WeaponNameFontSize).X);
      textW = Mathf.Max(textW, font.GetStringSize(Metrics(d), HorizontalAlignment.Left, -1f, WeaponStatsFontSize).X);
    }
    panel.NeedW = ids.Count == 0 ? 0f : NeedWMargins + NeedWScrollbar + FittedTileSize + FittedRowSeparation + textW + FittedRowSeparation
      + GroupButtonWidth + NeedWTrailingSlack;
  }

  public void Refresh()
  {
    if (this._jetsTileBtn != null)
    {
      this._jetsTileBtn.Disabled = !this.Spec.JumpCapable;
      this._jetsTileBtn.Modulate = this.Spec.JumpCapable ? Colors.White : JetsDisabledTint;
      var jetsText = "Not fitted";
      if (!this.Spec.JumpCapable) { jetsText = "This chassis cannot fit thrusters"; }
      else if (this.Loadout.JumpJets) { jetsText = "Fitted - hold Space in the duel to fly"; }
      this._jetsLine.Text = jetsText;
    }
    this.RefreshSlotPanels();
    this._paperdoll?.Layout();
    if (this._tonnage != null)
    {
      this._tonnage.Text = $"Weapons: {this.Loadout.TotalWeaponWeight:F0}t of {this.Spec.Tonnage:F0}t chassis";
    }

    this._speed.Text = $"Speed: {Units.Kmh(this.Spec.MaxSpeed)} walk / {Units.Kmh(this.Spec.MaxSpeed * RunSpeedMultiplier)} run";
  }

  private void RefreshSlotPanels()
  {
    foreach (var (id, panel) in this._slots)
    {
      var ids = this.Loadout.WeaponsIn(id);
      var slotDef = this.Spec.Slot(id);
      panel.HeadLabel.Text = $"{slotDef?.Type} · {this.Loadout.SlotWeight(id):F0}/{slotDef?.MaxWeight:F0}t";
      // Fitted weapons as a list (owner): each row carries
      // the weapon's icon tile with its abbreviation, the
      // name, and slash-separated metrics - the same visual
      // language as the catalog. Clicking a row removes
      // exactly that weapon.
      // Panel width need (owner: a fitted weapon is two
      // lines, never clipped mid-word at this size): the
      // rows live inside the panel's scroll, whose minimum
      // size reports ~0, so measure the texts directly -
      // panel margins + scrollbar + tile + gap + the
      // longest name/metrics line.
      this.MeasureNeedWidth(panel, ids);
      foreach (var child in panel.ListBox.GetChildren())
      {
        child.QueueFree();
      }

      if (ids.Count == 0)
      {
        var empty = new Label { Text = "- EMPTY -" };
        empty.AddThemeFontSizeOverride("font_size", EmptySlotFontSize);
        empty.AddThemeColorOverride("font_color", EmptySlotText);
        panel.ListBox.AddChild(empty);
      }
      for (int i = 0; i < ids.Count; i++)
      {
        var def = WeaponCatalog.ById(ids[i]);
        if (def == null)
        {
          continue;
        }

        int idx = i; PartId sid = id;
        var rowPanel = new PanelContainer();
        var rsb = new StyleBoxFlat { BgColor = FittedRowBackground };
        rsb.SetCornerRadiusAll(SmallPanelCornerRadius);
        rsb.ContentMarginLeft = FittedRowMarginSide; rsb.ContentMarginRight = FittedRowMarginSide;
        rsb.ContentMarginTop = FittedRowMarginTop; rsb.ContentMarginBottom = FittedRowMarginBottom;
        rowPanel.AddThemeStyleboxOverride("panel", rsb);
        var rhb = new HBoxContainer();
        rhb.AddThemeConstantOverride("separation", FittedRowSeparation);
        rowPanel.AddChild(rhb);
        var tile = TileVisual(def, FittedTileSize); // same size as the catalog tiles (owner: the fitted icons read smaller)
        tile.MouseFilter = MouseFilterEnum.Ignore;
        rhb.AddChild(tile);
        // ExpandFill is load-bearing: an HBox gives a
        // plain child only its minimum width, and the
        // metrics label's minimum is ~0 (ClipText) - the
        // texts column collapsed to the name's width and
        // the metrics clipped at ~10 characters (measured).
        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var nm = new Label { Text = def.Name };
        nm.AddThemeFontSizeOverride("font_size", WeaponNameFontSize);
        nm.AddThemeColorOverride("font_color", TextPrimary);
        texts.AddChild(nm);
        // No wrap (owner): a fitted weapon is exactly two
        // lines - name, metrics. The label's full-width
        // minimum is what sizes the panel; if a panel is
        // ever capped narrower, ClipText shortens the line
        // instead of wrapping it onto extra lines.
        var mt = new Label { Text = Metrics(def), ClipText = true };
        mt.AddThemeFontSizeOverride("font_size", WeaponStatsFontSize);
        mt.AddThemeColorOverride("font_color", TextMuted);
        texts.AddChild(mt);
        rhb.AddChild(texts);
        // Firing-group pick (owner): the G-button cycles
        // this weapon's group 1..6; the duel fires the
        // group as one volley and the dashboard lists
        // groups, not types.
        var grpBtn = new Button
        {
          Text = $"G{this.Loadout.GroupAt(sid, idx)}",
          CustomMinimumSize = new Vector2(GroupButtonWidth, FittedTileSize),
          TooltipText = "Firing group - click to change"
        };
        grpBtn.AddThemeFontSizeOverride("font_size", GroupButtonFontSize);
        grpBtn.Pressed += () =>
        {
          int n = this.Loadout.GroupAt(sid, idx);
          this.Loadout.SetGroup(sid, idx, n % LoadoutState.MaxGroup + 1);
          this.Refresh();
        };
        rhb.AddChild(grpBtn);
        rowPanel.GuiInput += (InputEvent e) =>
        {
          if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
          {
            if (grpBtn.GetGlobalRect().HasPoint(mb.GlobalPosition))
            {
              return; // the G-button's click is not a removal
            }

            UiSfx.Play();
            if (this.Loadout.RemoveAt(sid, idx, out var rid))
            {
              this.SetHint($"{WeaponCatalog.ById(rid.Value)?.Name} removed from the {this.Spec.Slot(sid)?.Display}.");
            }

            this.Refresh();
          }
        };
        panel.ListBox.AddChild(rowPanel);
      }
    }
  }

}
