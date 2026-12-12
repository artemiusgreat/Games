using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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
        sb.BorderColor = GameTheme.RiderLab.SteelBorder;
        sb.SetBorderWidthAll(GameTheme.RiderLab.ThinBorderWidth);
        b.AddThemeStyleboxOverride(state, sb);
      }
    }
  }

  // Dev-flag support (--lab-tab=equip): open the sidebar
  // on the Equipment page for captures.
  public void OpenOnEquipmentTab() => this.ShowLabTab(LabTab.Equipment);

  // Dev-flag support (--lab-class=<n>): open the weapon
  // catalog on one class tab for captures.
  public void OpenOnWeaponClass(int weaponClass)
  {
    this.ShowLabTab(LabTab.Weapons);
    this.ShowWeaponClass(weaponClass);
  }

  // The class tabs (owner, 2026-12-12): one catalog
  // page per class; switching tabs only changes which
  // page shows - the fitted class travels with the
  // row the player drags or clicks.
  private void ShowWeaponClass(int weaponClass)
  {
    if (!this.WeaponClassPages.ContainsKey(weaponClass))
    {
      return;
    }

    this.SelectedCatalogClass = weaponClass;
    foreach (var (cls, page) in this.WeaponClassPages)
    {
      page.Visible = cls == weaponClass;
    }

    foreach (var (cls, tab) in this.WeaponClassButtons)
    {
      tab.ButtonPressed = cls == weaponClass;
    }
  }

  // Sidebar pages (owner, 2026-11-14): Weapon / Equipment,
  // switched by the slider at the sidebar's head.
  private void ShowLabTab(LabTab tab)
  {
    this.Tab = tab;
    if (this.PageWeapons != null)
    {
      this.PageWeapons.Visible = tab == LabTab.Weapons;
    }

    if (this.PageEquipment != null)
    {
      this.PageEquipment.Visible = tab == LabTab.Equipment;
    }

    if (this.TabName != null)
    {
      this.TabName.Text = tab == LabTab.Weapons ? WeaponsTabName : EquipmentTabName;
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
        sb.ContentMarginLeft = GameTheme.RiderLab.ButtonPaddingSide; sb.ContentMarginRight = GameTheme.RiderLab.ButtonPaddingSide;
        sb.ContentMarginTop = GameTheme.RiderLab.ButtonPaddingVertical; sb.ContentMarginBottom = GameTheme.RiderLab.ButtonPaddingVertical;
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
      ContentMarginLeft = GameTheme.RiderLab.LabPanelMarginSide,
      ContentMarginRight = GameTheme.RiderLab.LabPanelMarginSide,
      ContentMarginTop = GameTheme.RiderLab.LabPanelMarginTop,
      ContentMarginBottom = GameTheme.RiderLab.LabPanelMarginBottom
    };
    sb.SetBorderWidthAll(GameTheme.RiderLab.ThinBorderWidth); // 1px like Deploy (owner, 2026-11-15: all lab borders thin)
    sb.SetCornerRadiusAll(GameTheme.RiderLab.SmallPanelCornerRadius);
    return sb;
  }

  // Slideshow selector (owner): chips don't scale to tens of
  // riders - arrows cycle through the registry, wrapping around.
  private HBoxContainer RiderSelector(string role, bool playerSide)
  {
    var box = new HBoxContainer();
    box.AddThemeConstantOverride("separation", GameTheme.RiderLab.SelectorSeparation);
    if (!string.IsNullOrEmpty(role))
    {
      var lab = new Label { Text = role + ":", VerticalAlignment = VerticalAlignment.Center };
      lab.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextSubtle);
      box.AddChild(lab);
      // Wider gap between the role label and the selector
      // (owner, 2026-11-04).
      box.AddChild(new Control { CustomMinimumSize = new Vector2(GameTheme.RiderLab.SelectorRoleGap, 0) });
    }
    var name = new Label
    {
      CustomMinimumSize = new Vector2(GameTheme.RiderLab.SelectorNameWidth, 0),
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center
    };
    name.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.SelectorFontSize); // Deploy size (owner, 2026-11-15: the selector read smaller)
    name.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextBright);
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

      ab.AddThemeColorOverride("font_hover_color", GameTheme.RiderLab.SelectorArrowHover);
    }
    name.Text = NameCase(RiderSpecs.AvailableRiders[Index()].Name);
    box.AddChild(prev);
    box.AddChild(name);
    box.AddChild(next);
    return box;
  }

  // Damage is the fitted-class formula (spec section 1):
  // shown solo at the given class - in a fitted family
  // the shot carries its share of the group budget.
  private static string StatsLine(WeaponDef d, bool full, int atClass, bool withCd = true)
  {
    var rangePart = full ? $" · rng {Units.Km(d.Range)}" : "";
    var cdPart = withCd ? $" · cd {d.Cooldown:0.00}s" : "";
    float shot = CombatMath.ShotDamage(d.VolleyFamily, atClass, d.Cooldown, 1);
    return d.Type == WeaponSlotType.Missile
      ? $"{d.Weight:F0}t · {shot / d.Rockets:F0} dmg ×{d.Rockets}{cdPart}{rangePart}"
      : $"{d.Weight:F0}t · dmg {shot:F0}{cdPart}{rangePart}";
  }

  // Fitted rows drop the cooldown segment: with the two
  // picker buttons on the row, the full line clipped
  // mid-token - the catalog keeps the complete line.
  private string Metrics(WeaponDef d, int atClass = 0, bool fitted = false) =>
    StatsLine(d, full: false, atClass > 0 ? atClass : this.Spec.Class, withCd: !fitted);

  // The fitted row's two pickers: the G-button cycles the
  // firing group 1..6 (owner: the duel fires a group as
  // one volley); the C-button cycles the fitted class
  // 1..the rider's class (owner's ruling, 2026-12-07) -
  // the carry gate's ceiling. Damage follows the fitted
  // class, so a cheaper class is a real trade, not a label.
  private (Button Grp, Button Cls) AddFittedRowButtons(HBoxContainer rhb, PartId sid, int idx, int wcls)
  {
    var grpBtn = new Button
    {
      Text = $"G{this.Loadout.GroupAt(sid, idx)}",
      CustomMinimumSize = new Vector2(GameTheme.RiderLab.GroupButtonWidth, GameTheme.RiderLab.TileSize),
      TooltipText = "Firing group - click to change"
    };
    grpBtn.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.GroupButtonFontSize);
    grpBtn.Pressed += () =>
    {
      int n = this.Loadout.GroupAt(sid, idx);
      this.Loadout.SetGroup(sid, idx, n % LoadoutState.MaxGroup + 1);
      this.Refresh();
    };
    rhb.AddChild(grpBtn);
    var clsBtn = new Button
    {
      Text = $"C{wcls}",
      CustomMinimumSize = new Vector2(GameTheme.RiderLab.GroupButtonWidth, GameTheme.RiderLab.TileSize),
      TooltipText = "Weapon class - click to change"
    };
    clsBtn.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.GroupButtonFontSize);
    clsBtn.Pressed += () =>
    {
      int n = this.Loadout.ClassAt(sid, idx, this.Spec);
      this.Loadout.SetClass(sid, idx, n % this.Spec.Class + 1, this.Spec);
      this.Refresh();
    };
    rhb.AddChild(clsBtn);
    return (grpBtn, clsBtn);
  }

  // Dev measurement: panel centers vs live projected anchors,
  // in viewport pixels - the slot-flip investigation record.
  public string DumpLayout()
  {
    var sb = new StringBuilder();
    sb.AppendLine(CultureInfo.InvariantCulture,
      $"LABLAYOUT live={this.Paperdoll?.LiveCount} areaPos={this.Paperdoll?.GetGlobalPosition()}"
        + $" areaSize={this.Paperdoll?.Size} catalogClass={this.SelectedCatalogClass}");
    foreach (var (id, panel) in this.Slots)
    {
      var rect = panel.GetGlobalRect();
      var c = rect.GetCenter();
      var a = this.Paperdoll?.LiveAnchor(id);
      var areaPos = this.Paperdoll?.GetGlobalPosition() ?? Vector2.Zero;
      var areaSize = this.Paperdoll?.Size ?? Vector2.Zero;
      bool inside = rect.Position.X >= areaPos.X - 0.5f && rect.Position.Y >= areaPos.Y - 0.5f
        && rect.End.X <= areaPos.X + areaSize.X + 0.5f && rect.End.Y <= areaPos.Y + areaSize.Y + 0.5f;
      sb.AppendLine(CultureInfo.InvariantCulture,
        $"LABLAYOUT {id} panel=({c.X:F0},{c.Y:F0}) size=({panel.Size.X:F0},{panel.Size.Y:F0}"
          + $") rect=({rect.Position.X:F0},{rect.Position.Y:F0},{rect.Size.X:F0},{rect.Size.Y:F0}) inside={inside}"
          + $" anchor={(a.HasValue ? $"({a.Value.X:F0},{a.Value.Y:F0})" : "none")}");
    }
    return sb.ToString();
  }


  private void MeasureNeedWidth(SlotPanel panel, IReadOnlyList<WeaponId> ids)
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

      textW = Mathf.Max(textW, font.GetStringSize(d.Name, HorizontalAlignment.Left, -1f, GameTheme.RiderLab.WeaponNameFontSize).X);
      textW = Mathf.Max(textW, font.GetStringSize(Metrics(d), HorizontalAlignment.Left, -1f, GameTheme.RiderLab.WeaponStatsFontSize).X);
    }
    panel.NeedW = ids.Count == 0 ? 0f : GameTheme.RiderLab.NeedWMargins + GameTheme.RiderLab.NeedWScrollbar + GameTheme.RiderLab.TileSize
      + GameTheme.RiderLab.FittedRowSeparation + textW + GameTheme.RiderLab.FittedRowSeparation
      + GameTheme.RiderLab.GroupButtonWidth + GameTheme.RiderLab.NeedWTrailingSlack;
  }

  public void Refresh()
  {
    if (this.JetsTileBtn != null)
    {
      this.JetsTileBtn.Disabled = !this.Spec.JumpCapable;
      this.JetsTileBtn.Modulate = this.Spec.JumpCapable ? Colors.White : GameTheme.RiderLab.JetsDisabledTint;
      var jetsText = "Not fitted";
      if (!this.Spec.JumpCapable) { jetsText = "This chassis cannot fit thrusters"; }
      else if (this.Loadout.JumpJets) { jetsText = "Fitted - hold Space in the duel to fly"; }
      this.JetsLine.Text = jetsText;
    }
    this.RefreshSlotPanels();
    this.Paperdoll?.Layout();
    if (this.Tonnage != null)
    {
      this.Tonnage.Text = $"Weapons: {this.Loadout.TotalWeaponWeight:F0}t of {this.Spec.Tonnage:F0}t chassis";
    }

    this.Speed.Text = $"Speed: {Units.Kmh(this.Spec.MaxSpeed)} walk / {Units.Kmh(this.Spec.MaxSpeed * RunSpeedMultiplier)} run";
  }

  private void RefreshSlotPanels()
  {
    foreach (var (id, panel) in this.Slots)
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
        empty.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.EmptySlotFontSize);
        empty.AddThemeColorOverride("font_color", GameTheme.RiderLab.EmptySlotText);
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
        var rsb = new StyleBoxFlat { BgColor = GameTheme.RiderLab.FittedRowBackground };
        rsb.SetCornerRadiusAll(GameTheme.RiderLab.SmallPanelCornerRadius);
        rsb.ContentMarginLeft = GameTheme.RiderLab.FittedRowMarginSide; rsb.ContentMarginRight = GameTheme.RiderLab.FittedRowMarginSide;
        rsb.ContentMarginTop = GameTheme.RiderLab.FittedRowMarginTop; rsb.ContentMarginBottom = GameTheme.RiderLab.FittedRowMarginBottom;
        rowPanel.AddThemeStyleboxOverride("panel", rsb);
        var rhb = new HBoxContainer();
        rhb.AddThemeConstantOverride("separation", GameTheme.RiderLab.FittedRowSeparation);
        rowPanel.AddChild(rhb);
        var tile = TileVisual(def, GameTheme.RiderLab.TileSize); // same size as the catalog tiles (owner: the fitted icons read smaller)
        tile.MouseFilter = MouseFilterEnum.Ignore;
        rhb.AddChild(tile);
        // ExpandFill is load-bearing: an HBox gives a
        // plain child only its minimum width, and the
        // metrics label's minimum is ~0 (ClipText) - the
        // texts column collapsed to the name's width and
        // the metrics clipped at ~10 characters (measured).
        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var nm = new Label { Text = def.Name };
        nm.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponNameFontSize);
        nm.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextPrimary);
        texts.AddChild(nm);
        // No wrap (owner): a fitted weapon is exactly two
        // lines - name, metrics. The label's full-width
        // minimum is what sizes the panel; if a panel is
        // ever capped narrower, ClipText shortens the line
        // instead of wrapping it onto extra lines.
        int wcls = this.Loadout.ClassAt(sid, idx, this.Spec);
        var mt = new Label { Text = Metrics(def, wcls, fitted: true), ClipText = true };
        mt.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.WeaponStatsFontSize);
        mt.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextMuted);
        texts.AddChild(mt);
        rhb.AddChild(texts);
        // Firing-group pick (owner): the G-button cycles
        // this weapon's group 1..6; the duel fires the
        // group as one volley and the dashboard lists
        // groups, not types.
        var (grpBtn, clsBtn) = this.AddFittedRowButtons(rhb, sid, idx, wcls);
        rowPanel.GuiInput += (InputEvent e) =>
        {
          if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
          {
            if (grpBtn.GetGlobalRect().HasPoint(mb.GlobalPosition) || clsBtn.GetGlobalRect().HasPoint(mb.GlobalPosition))
            {
              return; // a picker's click is not a removal
            }

            UiSfx.Play();
            this.Loadout.RemoveAt(sid, idx, out _);

            this.Refresh();
          }
        };
        panel.ListBox.AddChild(rowPanel);
      }
    }
  }

}
