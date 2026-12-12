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
    // Payload: "WeaponId:class" - the catalog entry's
    // explicit class travels with the drag.
    private static (WeaponDef Weapon, int WeaponClass) DropWeapon(Variant data)
    {
      var parts = data.AsString().Split(':');
      if (parts.Length != 2 || !Enum.TryParse<WeaponId>(parts[0], out var id)
        || !int.TryParse(parts[1], out int weaponClass))
      {
        return (null, 1);
      }

      return (WeaponCatalog.ById(id), weaponClass);
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
      var (w, weaponClass) = DropWeapon(data);
      var err = this.Lab.Loadout.Check(this.Lab.Spec, this.SlotId, w, weaponClass);
      return err == null;
    }
    public override void _DropData(Vector2 atPosition, Variant data)
    {
      var (w, weaponClass) = DropWeapon(data);
      this.Lab.Loadout.TryAssign(this.Lab.Spec, this.SlotId, w, weaponClass);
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
    labTheme.SetColor("font_shadow_color", "Label", GameTheme.RiderLab.FontShadow);
    labTheme.SetColor("font_shadow_color", "Button", GameTheme.RiderLab.FontShadow);
    this.Theme = labTheme;
    // Anchors AND offsets: SetAnchorsPreset alone left this
    // code-created control at a 0x0 rect under its CanvasLayer
    // (measured live), which collapsed the backdrop ColorRect
    // to nothing while the containers overflowed visibly - the
    // lab's text sat directly on the bright scene.
    this.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    // light dim (owner): the rider is the lab's centerpiece and must read clearly through it; panels and rows carry their own opaque backgrounds
    var bg = new ColorRect { Color = GameTheme.RiderLab.LabBackground };
    bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    this.AddChild(bg);

    var root = new VBoxContainer();
    root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    root.AddThemeConstantOverride("separation", GameTheme.RiderLab.RootSeparation);
    root.OffsetLeft = GameTheme.RiderLab.RootSideMargin; root.OffsetTop = GameTheme.RiderLab.RootTopMargin; root.OffsetRight =
      -GameTheme.RiderLab.RootSideMargin; root.OffsetBottom = -GameTheme.RiderLab.RootBottomMargin;
    this.AddChild(root);

    // title is the rider name only (owner, 2026-11-23); tonnage/class/house moved to the status stack below the weapon list
    var title = new Label { Text = this.Spec.Name };
    FlowUi.Heading(title);
    title.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.TitleFontSize);
    title.AddThemeColorOverride("font_color", GameTheme.RiderLab.TitleText);
    root.AddChild(title);
    var sub = new Label
    {
      Text = "Drag a weapon's icon onto a hardpoint - or click the icon, then click a hardpoint. "
        + "A hardpoint fits as many weapons of its type as its tonnage allows. "
        + "Click an occupied hardpoint with nothing selected to remove its last weapon; right-click empties it. "
        + "The list carries every weapon at each class up to the rider's - the entry you pick is the class fitted. "
        + "The G-button on a fitted weapon sets its firing group (keys 1-6 in the duel); the C-button changes its class."
    };
    sub.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextSubtle);
    sub.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    root.AddChild(sub);

    // The rider selector lives in the bottom bar now, just
    // before Deploy, with no 'RIDER:' label (owner,
    // 2026-11-14).

    var mid = new HBoxContainer();
    mid.AddThemeConstantOverride("separation", GameTheme.RiderLab.MidSeparation);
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
    public int WeaponClass = 1;
    public RiderLab Lab;
    public override Variant _GetDragData(Vector2 atPosition)
    {
      var w = WeaponCatalog.ById(this.Weapon);
      var preview = new PanelContainer();
      var sb = new StyleBoxFlat
      {
        BgColor = GameTheme.RiderLab.DragPreviewBackground,
        ContentMarginLeft = GameTheme.RiderLab.DragPreviewMarginX,
        ContentMarginRight = GameTheme.RiderLab.DragPreviewMarginX,
        ContentMarginTop = GameTheme.RiderLab.DragPreviewMarginY,
        ContentMarginBottom = GameTheme.RiderLab.DragPreviewMarginY
      };
      sb.SetCornerRadiusAll(GameTheme.RiderLab.DragPreviewCornerRadius);
      preview.AddThemeStyleboxOverride("panel", sb);
      var pl = new Label { Text = $"{Abbrev(w)} C{this.WeaponClass}" };
      pl.AddThemeFontSizeOverride("font_size", GameTheme.RiderLab.DragPreviewFontSize);
      pl.AddThemeColorOverride("font_color", GameTheme.RiderLab.DragPreviewText);
      preview.AddChild(pl);
      this.SetDragPreview(preview);
      return $"{this.Weapon}:{this.WeaponClass}";
    }
    public override void _GuiInput(InputEvent e)
    {
      if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
      { UiSfx.Play(); this.Lab?.SelectWeapon(this.Weapon, this.WeaponClass); }
    }
  }






}
