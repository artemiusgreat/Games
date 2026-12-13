using Godot;
using System;
using System.Collections.Generic;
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

  private Label Tonnage;
  private Label TabName;
  // The left column's three slide views (owner,
  // 2026-12-12): available weapons, shields and
  // equipment, cycled by the slider at its head.
  private enum LabTab { Weapons, Shields, Equipment }
  private const string WeaponsTabName = "Weapons";
  private const string ShieldsTabName = "Shields";
  private const string EquipmentTabName = "Equipment";
  private LabTab Tab = LabTab.Weapons;
  // The right column's four slide views (owner,
  // 2026-12-12): metrics, installed weapons, shield
  // and equipment.
  private enum InfoTab { Metrics, Installed, Shield, Equipment }
  private const string MetricsTabName = "Metrics";
  private const string InstalledTabName = "Installed weapons";
  private const string ShieldTabName = "Shield";
  private InfoTab Info = InfoTab.Metrics;
  private Label InfoTabName;
  private Control PageMetrics, PageInstalled, PageShieldInfo, PageEquipmentInfo;
  private VBoxContainer InstalledBox;
  private Label MetricsShield;
  private Label MetricsThrusters;
  private VBoxContainer ShieldInfoBox;
  private VBoxContainer EquipmentInfoBox;
  private Control PageWeapons, PageShields, PageEquipment;
  private VBoxContainer ShieldRowsBox;
  private readonly Dictionary<int, Control> WeaponClassPages = new();
  private readonly Dictionary<int, Button> WeaponClassButtons = new();
  private int SelectedCatalogClass = 1;
  private VBoxContainer ThrusterToggleBox;
  private VBoxContainer ThrusterRowsBox;
  private Label Speed;
  private readonly Dictionary<PartId, SlotPanel> Slots = new();
  private WeaponId? SelectedWeapon; // click-to-assign path
  private int SelectedWeaponClass = 1; // the catalog entry's explicit class
  // The centre column's static slot panels (owner,
  // 2026-12-12): five fixed positions, same for every
  // rider - see RiderLab.SlotArea.cs.
  private SlotArea StaticSlots;

  // The centre column's screen rect: the showroom
  // camera pans so the rider stands at its centre at
  // any window width (owner, 2026-12-12).
  public Rect2 CentreColumnRect => this.StaticSlots?.GetGlobalRect() ?? new Rect2();

  // Lab look and layout values live in theme.ini [rider_lab]
  // (owner, 2026-12-11); derived values stay in code.
  private static int IconLastPixel => GameTheme.RiderLab.IconSize - 1;
  // One tile size for the catalog and the fitted slot
  // rows (owner's report: the catalog icons read smaller
  // and squeezed next to the slot icons - they were 34
  // against the slots' 40 under one shared name in the
  // comments only).
  // NeedW's fixed parts: panel margins, the scroll's
  // scrollbar, and a trailing slack.
  // Icon artwork transform (Icon's Poly): silhouettes are
  // authored on the 48px tile, then squeezed into the top
  // band above the abbreviation strip.
  private const float RunSpeedMultiplier = 3f; // run speed as a multiple of walk speed (the status line's figure)

  public void SelectWeapon(WeaponId id, int weaponClass)
  {
    this.SelectedWeapon = id;
    this.SelectedWeaponClass = weaponClass;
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

  // Slot type names as the owner reads them
  // (2026-12-12): Lasers / Cannons / Missiles - the
  // catalog groups, slot panel heads and every other
  // lab label share these, never the enum's own
  // Energy / Ballistic / Missile names.
  private static string TypeLabel(WeaponSlotType type) => type switch
  {
    WeaponSlotType.Energy => "Lasers",
    WeaponSlotType.Ballistic => "Cannons",
    _ => "Missiles",
  };

  private static readonly Dictionary<WeaponId, ImageTexture> Icons = new();
  private static ImageTexture ShieldIconCache;
  private static ImageTexture ThrustersIconCache;

  // Procedural 48x48 weapon icons: a type silhouette (bolt /
  // shell / rocket) in an accent color on a dark tile.
  public static ImageTexture Icon(WeaponDef w)
  {
    if (Icons.TryGetValue(w.Id, out var cached))
    {
      return cached;
    }

    var accent = GameTheme.RiderLab.MissileAccent;
    if (w.Beam == BeamKind.Ppc) { accent = GameTheme.RiderLab.PpcAccent; }
    else if (w.Type == WeaponSlotType.Energy) { accent = GameTheme.RiderLab.EnergyAccent; }
    else if (w.Type == WeaponSlotType.Ballistic) { accent = GameTheme.RiderLab.BallisticAccent; }
    var shade = accent * GameTheme.RiderLab.IconShadeFactor;
    (Color, Vector2[])[] polys = w.Type switch
    {
      // lightning bolt
      WeaponSlotType.Energy => new[]
      {
        (accent, new[] { new Vector2(28, 3), new Vector2(14, 27), new Vector2(22, 27), new Vector2(17, 45), new Vector2(34, 20), new Vector2(26, 20) }),
      },
      // shell: tip + body + base band
      WeaponSlotType.Ballistic => new[]
      {
        (accent, new[] { new Vector2(19, 16), new Vector2(29, 16), new Vector2(24, 4) }),
        (accent, new[] { new Vector2(19, 16), new Vector2(29, 16), new Vector2(29, 41), new Vector2(19, 41) }),
        (shade, new[] { new Vector2(19, 35), new Vector2(29, 35), new Vector2(29, 41), new Vector2(19, 41) }),
      },
      // Missile: rocket with fins + flame
      _ => new[]
      {
        (accent, new[] { new Vector2(24, 3), new Vector2(30, 13), new Vector2(30, 30), new Vector2(18, 30), new Vector2(18, 13) }),
        (accent, new[] { new Vector2(18, 25), new Vector2(11, 38), new Vector2(18, 38) }),
        (accent, new[] { new Vector2(30, 25), new Vector2(37, 38), new Vector2(30, 38) }),
        (GameTheme.RiderLab.MissileFlame, new[] { new Vector2(21, 39), new Vector2(27, 39), new Vector2(24, 45) }),
      },
    };
    var tex = PaintTile(accent, polys);
    Icons[w.Id] = tex;
    return tex;
  }

  // The shield's tile (owner, 2026-12-12: the shield
  // looks like a weapon in the lab): a shield
  // silhouette in the HUD shield blue, same framed
  // tile as the weapons.
  public static ImageTexture ShieldIcon()
  {
    if (ShieldIconCache != null)
    {
      return ShieldIconCache;
    }

    var accent = GameTheme.RiderLab.ShieldAccent;
    var shade = accent * GameTheme.RiderLab.IconShadeFactor;
    ShieldIconCache = PaintTile(accent, new[]
    {
      (accent, new[] { new Vector2(11, 5), new Vector2(37, 5), new Vector2(37, 20), new Vector2(24, 44), new Vector2(11, 20) }),
      (shade, new[] { new Vector2(16, 10), new Vector2(32, 10), new Vector2(32, 20), new Vector2(24, 37), new Vector2(16, 20) }),
    });
    return ShieldIconCache;
  }

  // The thrusters' tile (owner, 2026-12-12): a
  // nozzle bell over its flame, same framed tile.
  public static ImageTexture ThrustersIcon()
  {
    if (ThrustersIconCache != null)
    {
      return ThrustersIconCache;
    }

    var accent = GameTheme.RiderLab.ThrusterAccent;
    var shade = accent * GameTheme.RiderLab.IconShadeFactor;
    ThrustersIconCache = PaintTile(accent, new[]
    {
      (accent, new[] { new Vector2(17, 4), new Vector2(31, 4), new Vector2(36, 22), new Vector2(12, 22) }),
      (shade, new[] { new Vector2(14, 17), new Vector2(34, 17), new Vector2(36, 22), new Vector2(12, 22) }),
      (GameTheme.RiderLab.MissileFlame, new[] { new Vector2(18, 24), new Vector2(30, 24), new Vector2(24, 44) }),
    });
    return ThrustersIconCache;
  }

  // One framed icon tile: silhouette polygons in an
  // accent color on a dark tile, abbreviation band at
  // the base. Weapons, shields and thrusters share
  // the painter so the tiles cannot drift apart.
  private static ImageTexture PaintTile(Color accent, (Color Fill, Vector2[] Points)[] polys)
  {
    var img = Image.CreateEmpty(GameTheme.RiderLab.IconSize, GameTheme.RiderLab.IconSize, false, Image.Format.Rgba8);
    img.Fill(GameTheme.RiderLab.IconBackground);
    var border = accent * GameTheme.RiderLab.IconShadeFactor; border.A = 1f;
    for (int i = 0; i < GameTheme.RiderLab.IconSize; i++)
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
        pts[i] = new Vector2(GameTheme.RiderLab.IconArtCenter + (pts[i].X - GameTheme.RiderLab.IconArtCenter) * GameTheme.RiderLab.IconArtScaleX,
          GameTheme.RiderLab.IconArtTop + pts[i].Y * GameTheme.RiderLab.IconArtScaleY);
      }

      for (int y = 0; y < GameTheme.RiderLab.IconSize; y++)
      {
        for (int x = 0; x < GameTheme.RiderLab.IconSize; x++)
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
    foreach (var (fill, points) in polys)
    {
      Poly(fill, points);
    }

    // Contrast band (owner): the abbreviation sits on this
    // dark strip instead of over the bright silhouette.
    var band = GameTheme.RiderLab.IconBand;
    for (int y = GameTheme.RiderLab.IconBandTop; y < IconLastPixel; y++)
    {
      for (int x = 1; x < IconLastPixel; x++)
      {
        img.SetPixel(x, y, band);
      }
    }

    for (int i = 0; i < GameTheme.RiderLab.IconSize; i++)
    {
      img.SetPixel(i, 0, border); img.SetPixel(i, IconLastPixel, border);
      img.SetPixel(0, i, border); img.SetPixel(IconLastPixel, i, border);
    }
    return ImageTexture.CreateFromImage(img);
  }

  // Builds the visual tile (icon + abbreviation) at a size; the
  // children ignore the mouse so the tile itself takes the input.
  private static Control TileVisual(WeaponDef w, float size, DragTile drag = null) =>
    TileVisual(Icon(w), Abbrev(w), size, drag);

  private static Control TileVisual(ImageTexture icon, string abbrev, float size, DragTile drag = null)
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
      Texture = icon,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      MouseFilter = MouseFilterEnum.Ignore
    };
    tex.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    root.AddChild(tex);
    // Backdrop strip behind the abbreviation (owner): a real
    // UI element, not just the baked texture band.
    var strip = new ColorRect { Color = GameTheme.RiderLab.TileStripBackground, MouseFilter = MouseFilterEnum.Ignore };
    strip.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
    strip.OffsetLeft = GameTheme.RiderLab.TileStripInset; strip.OffsetRight =
      -GameTheme.RiderLab.TileStripInset; // inset: the strip must not cover the tile's border (owner)
    strip.OffsetTop = -(size >= GameTheme.RiderLab.LargeTileThreshold
      ? GameTheme.RiderLab.TileStripLargeHeight : GameTheme.RiderLab.TileStripSmallHeight) - GameTheme.RiderLab.TileStripInset;
    strip.OffsetBottom = -GameTheme.RiderLab.TileStripInset;
    root.AddChild(strip);
    var ab = new Label
    {
      Text = abbrev,
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center,
      MouseFilter = MouseFilterEnum.Ignore
    };
    ab.AddThemeFontSizeOverride("font_size", size >= GameTheme.RiderLab.LargeTileThreshold
      ? GameTheme.RiderLab.TileAbbrevLargeFontSize : GameTheme.RiderLab.TileAbbrevSmallFontSize);
    ab.AddThemeColorOverride("font_color", GameTheme.RiderLab.TextBright);
    ab.AddThemeColorOverride("font_shadow_color", GameTheme.RiderLab.TileShadow);
    ab.AddThemeConstantOverride("shadow_offset_x", GameTheme.RiderLab.TileLabelShadowOffset);
    ab.AddThemeConstantOverride("shadow_offset_y", GameTheme.RiderLab.TileLabelShadowOffset);
    // The label fills the STRIP's rect (not the whole tile)
    // with the text centered in it: the abbreviation gets a
    // couple of pixels of breathing room at the top and the
    // bottom (owner). Bottom-aligned in the full tile it sat
    // flush on the tile's bottom edge, below the strip.
    ab.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
    ab.OffsetLeft = GameTheme.RiderLab.TileStripInset; ab.OffsetRight = -GameTheme.RiderLab.TileStripInset;
    ab.OffsetTop = strip.OffsetTop; ab.OffsetBottom = -GameTheme.RiderLab.TileStripInset;
    root.AddChild(ab);
    return root;
  }
}
