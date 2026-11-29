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
  public RiderSpec Spec { get; set; }
  public LoadoutState Loadout { get; set; }
  public Action OnStart { get; set; }

  // Rider selection (round 22): which chassis each side fields.
  // Changing one reports through OnSelectionChanged; the duel
  // rebuilds that side and recreates this lab against the new
  // player spec (slots, tonnage, jump capability all follow).
  public RiderId PlayerSpecId { get; set; }
  public RiderId EnemySpecId { get; set; }

  public RiderLab()
  {
    this.PlayerSpecId = RiderSpecs.AvailableRiders[0].Id;
    this.EnemySpecId = RiderId.Hector;
  }
  public Action OnSelectionChanged { get; set; }

  private Label _hint;
  private Label _tonnage;
  private Label _tabName;
  // The sidebar's two tabs (owner, 2026-11-27: an enum and
  // named labels, not a bool and string literals).
  private enum LabTab { Weapons, Equipment }
  private const string WeaponsTabName = "Weapon";
  private const string EquipmentTabName = "Equipment";
  private LabTab _tab = LabTab.Weapons;
  private Control _pageWeapons, _pageEquipment;
  private Button _jetsTileBtn;
  private Label _jetsLine;
  private Label _speed;
  private readonly System.Collections.Generic.Dictionary<PartId, SlotPanel> _slots = new();
  private WeaponId? _selectedWeapon; // click-to-assign path
                                     // Live slot anchors (owner): viewport position of each
                                     // hardpoint's part on the rider, projected from the 3D view
                                     // every frame - the paperdoll dots track the real parts at
                                     // any window size, instead of fixed fractions that drifted
                                     // when the screen was resized.
  public System.Func<PartId, Vector2?> AnchorProjector { get; set; }
  public System.Func<Vector2?> CenterProjector { get; set; }
  private PaperdollArea _paperdoll;

  // Lab look and layout conventions (owner's refactor rules:
  // look-and-feel values live in named fields, defined once;
  // every value below is EXACTLY the value it replaces - this
  // pass changes names, not the lab's appearance or geometry).
  private static readonly Color DragPreviewBackground = new(0.1f, 0.13f, 0.17f, 0.95f);
  private static readonly Color DragPreviewText = new(1f, 0.95f, 0.6f);
  private static readonly Color PpcAccent = new(0.45f, 0.72f, 1f);
  private static readonly Color EnergyAccent = new(1f, 0.45f, 0.32f);
  private static readonly Color BallisticAccent = new(1f, 0.8f, 0.35f);
  private static readonly Color MissileAccent = new(0.95f, 0.6f, 0.3f);
  private static readonly Color MissileFlame = new(1f, 0.55f, 0.2f);
  private static readonly Color IconBackground = new(0.07f, 0.09f, 0.12f, 1f);
  private static readonly Color IconBand = new(0.04f, 0.05f, 0.07f, 1f);
  private static readonly Color TileStripBackground = new(0f, 0f, 0f, 0.62f);
  private static readonly Color TileShadow = new(0f, 0f, 0f, 0.9f);
  private static readonly Color LabBackground = new(0.012f, 0.02f, 0.035f, 0.55f);
  private static readonly Color TitleText = new(0.97f, 0.98f, 1f);
  private static readonly Color TextPrimary = new(0.93f, 0.96f, 0.98f);
  private static readonly Color TextBright = new(0.95f, 0.97f, 1f);
  private static readonly Color TextMuted = new(0.62f, 0.68f, 0.75f);
  private static readonly Color TextSubtle = new(0.82f, 0.88f, 0.94f);
  private static readonly Color AccentGold = new(1f, 0.85f, 0.5f);
  private static readonly Color SteelBorder = new(0.42f, 0.48f, 0.56f, 0.8f);
  private static readonly Color FontShadow = new(0, 0, 0, 0.85f);
  private static readonly Color HoverBrighten = new(1.3f, 1.3f, 1.3f);
  private static readonly Color SidebarBackground = new(0.045f, 0.065f, 0.105f, 0.85f);
  private static readonly Color SlotPanelBackground = new(0.06f, 0.085f, 0.12f, 0.72f);
  private static readonly Color TileFrameBackground = new(0.10f, 0.12f, 0.16f, 0.95f);
  private static readonly Color TileFrameBorder = new(0.62f, 0.68f, 0.75f, 0.95f);
  private static readonly Color SlotHeadText = new(0.8f, 0.86f, 0.92f);
  private static readonly Color SelectorArrowHover = new(0.98f, 0.80f, 0.35f);
  private static readonly Color EmptySlotText = new(0.55f, 0.5f, 0.45f);
  private static readonly Color FittedRowBackground = new(0.10f, 0.12f, 0.15f, 0.55f);
  private static readonly Color JetsDisabledTint = new(1f, 1f, 1f, 0.45f);

  private const int IconSize = 48;
  private const int IconLastPixel = IconSize - 1;
  private const int IconBandTop = 37;
  private const float IconShadeFactor = 0.55f;
  private const int DragPreviewMarginX = 8;
  private const int DragPreviewMarginY = 6;
  private const int DragPreviewCornerRadius = 4;
  private const int DragPreviewFontSize = 15;
  private const float LargeTileThreshold = 44f;
  private const float TileStripInset = 2f;
  private const float TileStripLargeHeight = 18f;
  private const float TileStripSmallHeight = 16f;
  private const int TileAbbrevLargeFontSize = 12;
  private const int TileAbbrevSmallFontSize = 10;
  private const int TileLabelShadowOffset = 1;
  private const int ThinBorderWidth = 1;
  private const int PanelCornerRadius = 6;
  private const int SmallPanelCornerRadius = 4;
  private const int RootSeparation = 6;
  private const float RootSideMargin = 40f;
  private const float RootTopMargin = 28f;
  private const float RootBottomMargin = 24f;
  private const int TitleFontSize = 26;
  private const int MidSeparation = 28;
  private const float SidebarWidth = 400f;
  private const float SidebarMinHeight = 280f;
  private const int SidebarPadding = 10;
  private const int SidebarWrapMargin = 16;
  private const int SidebarSeparation = 8;
  private const int TabSelectorFontSize = 14;
  private const int RowsSeparation = 3;
  private const float GroupSpacerHeight = 6f;
  private const int GroupHeadingFontSize = 12;
  private const float CatalogRowHeight = 44f;
  private const int CatalogRowSeparation = 12;
  private const int RowTextSeparation = 1;
  private const int WeaponNameFontSize = 13;
  private const int WeaponStatsFontSize = 11;
  // One tile size for the catalog and the fitted slot
  // rows (owner's report: the catalog icons read smaller
  // and squeezed next to the slot icons - they were 34
  // against the slots' 40 under one shared name in the
  // comments only).
  private const float TileSize = 40f;
  // NeedW's fixed parts: panel margins, the scroll's
  // scrollbar, and a trailing slack.
  private const float NeedWMargins = 24f, NeedWScrollbar = 14f, NeedWTrailingSlack = 4f;
  private const int FittedRowSeparation = 7;
  private const float GroupButtonWidth = 38f;
  private const int GroupButtonFontSize = 12;
  private const int TileFrameFontSize = 12;
  private const int SlotHeadFontSize = 13;
  private const float SlotPanelMinWidth = 215f;
  private const float SlotPanelMinHeight = 64f;
  private const int SlotPanelMarginSide = 12;
  private const int SlotPanelMarginVertical = 10;
  private const int SlotListSeparation = 4;
  private const int StatusSeparation = 2;
  private const int StatusFontSize = 15;
  private const int ButtonRowSeparation = 12;
  private const int DeployFontSize = 18;
  private const float SelectorPanelExtraMargin = 8f;
  private const int ButtonPaddingSide = 18;
  private const int ButtonPaddingVertical = 11;
  private const int LabPanelMarginSide = 6;
  private const int LabPanelMarginTop = 5;
  private const int LabPanelMarginBottom = 5;
  private const int SelectorSeparation = 8;
  private const float SelectorRoleGap = 22f;
  private const float SelectorNameWidth = 170f;
  private const int SelectorFontSize = 18;
  private const int EmptySlotFontSize = 12;
  private const int FittedRowMarginSide = 5;
  private const int FittedRowMarginTop = 4;
  private const int FittedRowMarginBottom = 4;
  // Icon artwork transform (Icon's Poly): silhouettes are
  // authored on the 48px tile, then squeezed into the top
  // band above the abbreviation strip.
  private const float IconArtCenter = 24f;
  private const float IconArtScaleX = 0.82f;
  private const float IconArtTop = 1f;
  private const float IconArtScaleY = 0.68f;
  private const int EquipmentSeparation = 4; // the equipment page's row separation
  private const float RunSpeedMultiplier = 3f; // run speed as a multiple of walk speed (the status line's figure)

  public override void _Process(double delta)
  {
    if (this._paperdoll != null && this.AnchorProjector != null)
    {
      this._paperdoll.Projector = this.AnchorProjector;
      this._paperdoll.CenterProj = this.CenterProjector;
      this._paperdoll.Layout();
    }
  }


  public void SelectWeapon(WeaponId id)
  {
    this._selectedWeapon = id;
    var w = WeaponCatalog.ById(id);
    this.SetHint($"{w.Name} selected - click a hardpoint to install it, or drag its icon.");
  }

  // Short tile text per weapon.
  public static string Abbrev(WeaponDef w) => w.Id switch
  {
    WeaponId.SmallLaser => "SL",
    WeaponId.MediumLaser => "ML",
    WeaponId.LargeLaser => "LL",
    WeaponId.Ppc => "PPC",
    WeaponId.MachineGun => "MG",
    WeaponId.Autocannon => "AC",
    WeaponId.HeavyCannon => "HC",
    WeaponId.Srm => "SRM",
    WeaponId.Lrm => "LRM",
    _ => w.Name.Length >= 2 ? w.Name.Substring(0, 2).ToUpperInvariant() : w.Name,
  };

  private static readonly System.Collections.Generic.Dictionary<WeaponId, ImageTexture> _icons = new();

  // Procedural 48x48 weapon icons: a type silhouette (bolt /
  // shell / rocket) in an accent color on a dark tile.
  public static ImageTexture Icon(WeaponDef w)
  {
    if (_icons.TryGetValue(w.Id, out var cached))
    {
      return cached;
    }

    var accent = MissileAccent;
    if (w.Beam == BeamKind.Ppc) { accent = PpcAccent; }
    else if (w.Type == WeaponSlotType.Energy) { accent = EnergyAccent; }
    else if (w.Type == WeaponSlotType.Ballistic) { accent = BallisticAccent; }
    var img = Image.CreateEmpty(IconSize, IconSize, false, Image.Format.Rgba8);
    img.Fill(IconBackground);
    var border = accent * IconShadeFactor; border.A = 1f;
    for (int i = 0; i < IconSize; i++)
    {
      img.SetPixel(i, 0, border); img.SetPixel(i, IconLastPixel, border);
      img.SetPixel(0, i, border); img.SetPixel(IconLastPixel, i, border);
    }
    void Poly(Color c, params Vector2[] pts)
    {
      // Artwork lives in the top ~70% of the tile: the
      // abbreviation strip owns the base, and silhouettes
      // drawn full-height disappeared behind it (the
      // 'cut image' in the owner's screenshots).
      for (int i = 0; i < pts.Length; i++)
      {
        pts[i] = new Vector2(IconArtCenter + (pts[i].X - IconArtCenter) * IconArtScaleX, IconArtTop + pts[i].Y * IconArtScaleY);
      }

      for (int y = 0; y < IconSize; y++)
      {
        for (int x = 0; x < IconSize; x++)
        {
          var pt = new Vector2(x + 0.5f, y + 0.5f);
          bool inside = false;
          for (int a = 0, b = pts.Length - 1; a < pts.Length; b = a++)
          {
            if ((pts[a].Y > pt.Y) != (pts[b].Y > pt.Y) &&
                pt.X < (pts[b].X - pts[a].X) * (pt.Y - pts[a].Y) / (pts[b].Y - pts[a].Y) + pts[a].X)
            {
              inside = !inside;
            }
          }
          if (inside)
          {
            img.SetPixel(x, y, c);
          }
        }
      }
    }
    switch (w.Type)
    {
      case WeaponSlotType.Energy: // lightning bolt
        Poly(accent, new Vector2(28, 3), new Vector2(14, 27), new Vector2(22, 27), new Vector2(17, 45), new Vector2(34, 20), new Vector2(26, 20));
        break;
      case WeaponSlotType.Ballistic: // shell: tip + body + base band
        Poly(accent, new Vector2(19, 16), new Vector2(29, 16), new Vector2(24, 4));
        Poly(accent, new Vector2(19, 16), new Vector2(29, 16), new Vector2(29, 41), new Vector2(19, 41));
        Poly(accent * IconShadeFactor, new Vector2(19, 35), new Vector2(29, 35), new Vector2(29, 41), new Vector2(19, 41));
        break;
      default: // Missile: rocket with fins + flame
        Poly(accent, new Vector2(24, 3), new Vector2(30, 13), new Vector2(30, 30), new Vector2(18, 30), new Vector2(18, 13));
        Poly(accent, new Vector2(18, 25), new Vector2(11, 38), new Vector2(18, 38));
        Poly(accent, new Vector2(30, 25), new Vector2(37, 38), new Vector2(30, 38));
        Poly(MissileFlame, new Vector2(21, 39), new Vector2(27, 39), new Vector2(24, 45));
        break;
    }
    // Contrast band (owner): the abbreviation sits on this
    // dark strip instead of over the bright silhouette.
    var band = IconBand;
    for (int y = IconBandTop; y < IconLastPixel; y++)
    {
      for (int x = 1; x < IconLastPixel; x++)
      {
        img.SetPixel(x, y, band);
      }
    }

    for (int i = 0; i < IconSize; i++)
    {
      img.SetPixel(i, 0, border); img.SetPixel(i, IconLastPixel, border);
      img.SetPixel(0, i, border); img.SetPixel(IconLastPixel, i, border);
    }
    var tex = ImageTexture.CreateFromImage(img);
    _icons[w.Id] = tex;
    return tex;
  }

  // Builds the visual tile (icon + abbreviation) at a size; the
  // children ignore the mouse so the tile itself takes the input.
  private static Control TileVisual(WeaponDef w, float size, DragTile drag = null)
  {
    Control root = drag != null ? drag : new Control();
    root.CustomMinimumSize = new Vector2(size, size);
    // else the row stretches the tile and the bottom-anchored abbreviation falls outside the icon (owner's closeup)
    root.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    // ExpandMode IgnoreSize is load-bearing: KeepSize makes
    // the TextureRect's minimum size the texture's 48px, which
    // inflates the whole tile past the row (measured live).
    var tex = new TextureRect
    {
      Texture = Icon(w),
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      MouseFilter = MouseFilterEnum.Ignore
    };
    tex.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    root.AddChild(tex);
    // Backdrop strip behind the abbreviation (owner): a real
    // UI element, not just the baked texture band.
    var strip = new ColorRect { Color = TileStripBackground, MouseFilter = MouseFilterEnum.Ignore };
    strip.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
    strip.OffsetLeft = TileStripInset; strip.OffsetRight = -TileStripInset; // inset: the strip must not cover the tile's border (owner)
    strip.OffsetTop = -(size >= LargeTileThreshold ? TileStripLargeHeight : TileStripSmallHeight) - TileStripInset;
    strip.OffsetBottom = -TileStripInset;
    root.AddChild(strip);
    var ab = new Label
    {
      Text = Abbrev(w),
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center,
      MouseFilter = MouseFilterEnum.Ignore
    };
    ab.AddThemeFontSizeOverride("font_size", size >= LargeTileThreshold ? TileAbbrevLargeFontSize : TileAbbrevSmallFontSize);
    ab.AddThemeColorOverride("font_color", TextBright);
    ab.AddThemeColorOverride("font_shadow_color", TileShadow);
    ab.AddThemeConstantOverride("shadow_offset_x", TileLabelShadowOffset);
    ab.AddThemeConstantOverride("shadow_offset_y", TileLabelShadowOffset);
    // The label fills the STRIP's rect (not the whole tile)
    // with the text centered in it: the abbreviation gets a
    // couple of pixels of breathing room at the top and the
    // bottom (owner). Bottom-aligned in the full tile it sat
    // flush on the tile's bottom edge, below the strip.
    ab.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
    ab.OffsetLeft = TileStripInset; ab.OffsetRight = -TileStripInset;
    ab.OffsetTop = strip.OffsetTop; ab.OffsetBottom = -TileStripInset;
    root.AddChild(ab);
    return root;
  }
}
