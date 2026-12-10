using Godot;
using System.Collections.Generic;

namespace Titans;

// Cockpit radar (owner): a SQUARE, semi-transparent panel in
// the top-right corner carrying a CIRCULAR scope - the
// square stays (it matches the dashboard), the plot inside
// is round (owner, 2026-11-11: 'the inner part needs to be
// a circle'). HEADING-UP (owner, 2026-11-11): the plot
// rotates with the rider's legs, so a contact dead ahead
// sits at the top centre and the rim ticks read as relative
// bearing; the cardinal letters (N, E, S, W) travel around
// the rim to wherever each world side actually is. Dressed like the reference
// instrument: a grid clipped to the circle (15u minor / 30u
// major), circular range rings at 30/60/90 and bearing
// ticks around the rim every 10 degrees (major at 30). NO
// numbers anywhere (owner: 'remove numbers, they are fake
// anyway'). The player is a fixed up-triangle in the center,
// contacts are clamped to the rim - allies blue, enemies
// OrangeRed (owner, 2026-11-27; blue at his word, 2026-11-30,
// was SkyBlue); buildings are NOT shown
// (owner). Pure presentation - it reads
// walker positions each redraw and owns no state.
public partial class RadarView : Control
{
  public RiderWalker Player { get; set; }
  public RiderWalker Enemy { get; set; }
  public bool EnemyDown { get; set; }
  public RiderWalker Enemy2 { get; set; }
  public bool Enemy2Down { get; set; }
  // Story teammates (owner, teams stage): friendly contacts
  // in blue. Refreshed by the HUD each
  // frame like the enemy references (walkers are rebuilt on
  // lab swaps and leader changes).
  public List<(RiderWalker W, bool Down)> Allies { get; }
  // Tournament bracket (Stage D3): opposing-team NPC riders
  // beyond the two seats, drawn as ordinary enemy contacts.
  public List<(RiderWalker W, bool Down)> Foes { get; }
  // Neutral contacts (owner, 2026-12-09): a guard that is
  // not hostile - a rogue camp, or a house camp the player
  // stands well with - reads in white, so it is distinct
  // from a hostile foe (orange-red) at a glance. The HUD
  // sorts Team-1 records into Foes or Neutrals each frame.
  public List<(RiderWalker W, bool Down)> Neutrals { get; }

  // Scope range in world units (owner, 2026-11-11 round 6:
  // 'radar seems broken, dot positions don't change' - at
  // the old fixed 90u the mission enemies sat ~1,074u away,
  // so both contacts were rim-clamped for the entire
  // approach and only their bearing crept). Set by the HUD
  // from the world: 600u on missions (the firefight reads
  // in the inner half, bearings track along the rim before
  // that), 160u in the arena (spawns ~139u apart now read
  // just inside the rim instead of clamped on it).
  public float Range { get; set; }

  // Weapon-reach filter (owner, 2026-11-30): a contact is
  // plotted only while it is within this reach - the HUD
  // sets it each frame to the longest Range among the
  // player's fitted weapons. The default is unfiltered.
  public float Reach { get; set; }

  public RadarView()
  {
    this.Allies = new();
    this.Foes = new();
    this.Neutrals = new();
    this.Range = 160f;
    this.Reach = float.MaxValue;
  }

  // Scope palette and layout (owner, 2026-12-09): the
  // values live in res://theme.ini (GameTheme.Radar) so the
  // look can be tuned in a text file; these are just
  // the radar's names for them, and the drawing code
  // below is unchanged.
  private static Color ScopeInkColor => GameTheme.Radar.ScopeInk;
  private static Color PanelColor => GameTheme.Radar.Panel;
  private static Color EnemyContactColor => GameTheme.Radar.EnemyContact;
  private static Color NeutralContactColor => GameTheme.Radar.NeutralContact;
  private static Color FriendlyColor => GameTheme.Radar.Friendly;
  private static Color HeightDeepColor => GameTheme.Radar.HeightDeep;
  private static Color HeightMidColor => GameTheme.Radar.HeightMid;
  private static Color HeightCrestColor => GameTheme.Radar.HeightCrest;
  private static Color HeightTintColor => GameTheme.Radar.HeightTint;
  private static float ContactRadius => GameTheme.Radar.ContactRadius;
  private static float ContactRimInset => GameTheme.Radar.ContactRimInset;
  private static float ScopeInset => GameTheme.Radar.ScopeInset;
  private static int HeightFanSegments => GameTheme.Radar.HeightFanSegments;
  private static float GridDivisions => GameTheme.Radar.GridDivisions;
  private static float GridMinorAlpha => GameTheme.Radar.GridMinorAlpha;
  private static float GridMajorAlpha => GameTheme.Radar.GridMajorAlpha;
  private static int RingCount => GameTheme.Radar.RingCount;
  private static int RingSegments => GameTheme.Radar.RingSegments;
  private static float RingAlpha => GameTheme.Radar.RingAlpha;
  private static float RimRingAlpha => GameTheme.Radar.RimRingAlpha;
  private static float RimAlpha => GameTheme.Radar.RimAlpha;
  private static int TickStepDeg => GameTheme.Radar.TickStepDeg;
  private static int MajorTickDeg => GameTheme.Radar.MajorTickDeg;
  private static float TickLength => GameTheme.Radar.TickLength;
  private static float MajorTickLength => GameTheme.Radar.MajorTickLength;
  private static float TickAlpha => GameTheme.Radar.TickAlpha;
  private static float MajorTickAlpha => GameTheme.Radar.MajorTickAlpha;
  private static float MajorTickWidth => GameTheme.Radar.MajorTickWidth;
  private static float MinNorthDirSq => GameTheme.Radar.MinNorthDirSq;
  private static float CardinalLabelInset => GameTheme.Radar.CardinalLabelInset;
  private static int CardinalLabelFontSize => GameTheme.Radar.CardinalLabelFontSize;
  private static float CardinalLabelAlpha => GameTheme.Radar.CardinalLabelAlpha;
  private static float CardinalLabelBoxWidth => GameTheme.Radar.CardinalLabelBoxWidth;
  private static float OuterRingGap => GameTheme.Radar.OuterRingGap;
  private static float OuterRingAlpha => GameTheme.Radar.OuterRingAlpha;
  private static float CornerBracketInset => GameTheme.Radar.CornerBracketInset;
  private static float CornerBracketLength => GameTheme.Radar.CornerBracketLength;
  private static float CornerBracketAlpha => GameTheme.Radar.CornerBracketAlpha;

  // Heightmap underlay (owner ask, 2026-11-20): a semi-
  // transparent relief of the current world's heightfield
  // inside the scope. Generated lazily on first draw from
  // Main.HeightAt (the world's own grid - mesas, valleys,
  // river carves and the ascent all included), hillshaded
  // under a fixed NW light with a hypsometric ramp in the
  // scope's ink family. Drawn as a triangle fan whose rim
  // vertices carry world-mapped UVs, so the layer rotates
  // heading-up exactly like the contacts and is clipped
  // to the circle by construction.
  public Texture2D HeightTex { get; set; }

  private static Vector2 WorldUv(Vector2 w)
  {
    float halfW = Main.TerrainSize * 0.5f;
    return new Vector2((w.X + halfW) / Main.TerrainSize,
                       (w.Y + halfW) / Main.TerrainSize);
  }

  // Inverse of ToScope for a scope offset in world units.
  private Vector2 ScopeToWorld(Vector2 sc)
  {
    float yaw = this.Player.LegsYaw;
    float cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw);
    return new Vector2(sc.X * cy + sc.Y * sy, -sc.X * sy + sc.Y * cy);
  }

  public static Texture2D BuildHeightTexture()
  {
    const int N = 256;
    float halfW = Main.TerrainSize * 0.5f;
    var hs = new float[N * N];
    float lo = float.MaxValue, hi = float.MinValue;
    for (int j = 0; j < N; j++)
    {
      for (int i = 0; i < N; i++)
      {
        float wx = -halfW + (i + 0.5f) / N * Main.TerrainSize;
        float wz = -halfW + (j + 0.5f) / N * Main.TerrainSize;
        float h = Main.HeightAt(wx, wz);
        hs[j * N + i] = h;
        if (h < lo)
        {
          lo = h;
        }

        if (h > hi)
        {
          hi = h;
        }
      }
    }

    float span = Mathf.Max(hi - lo, 1f);
    float cellW = Main.TerrainSize / (float)N;
    var light = new Vector3(-0.55f, 0.75f, -0.35f).Normalized();
    var img = Image.CreateEmpty(N, N, false, Image.Format.Rgb8);
    var deep = HeightDeepColor;
    var mid = HeightMidColor;
    var crest = HeightCrestColor;
    for (int j = 0; j < N; j++)
    {
      for (int i = 0; i < N; i++)
      {
        int iL = Mathf.Max(i - 1, 0), iR = Mathf.Min(i + 1, N - 1);
        int jU = Mathf.Max(j - 1, 0), jD = Mathf.Min(j + 1, N - 1);
        var n = new Vector3(
            (hs[j * N + iL] - hs[j * N + iR]) / (2f * cellW), 1f,
            (hs[jU * N + i] - hs[jD * N + i]) / (2f * cellW)).Normalized();
        float shade = 0.45f + 0.55f * Mathf.Max(0f, n.Dot(light));
        float t = Mathf.Clamp((hs[j * N + i] - lo) / span, 0f, 1f);
        var col = t < 0.5f
            ? deep.Lerp(mid, t * 2f)
            : mid.Lerp(crest, (t - 0.5f) * 2f);
        img.SetPixel(i, j, col * shade);
      }
    }

    return ImageTexture.CreateFromImage(img);
  }

  // World XZ offset -> heading-up screen offset: the
  // player's forward maps to screen-up, their right to
  // screen-right (owner: walking straight at an enemy must
  // put it at the top centre).
  private Vector2 ToScope(Vector2 dWorld)
  {
    float yaw = this.Player.LegsYaw;
    var f = new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw)); // forward in (X, Z)
    var r = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));  // right in (X, Z)
    return new Vector2(dWorld.Dot(r), -dWorld.Dot(f));
  }

  // Scope offset of a world position, in world units,
  // unclamped: (0, -dist) is dead ahead, (+dist, 0) is
  // dead right. Public so the harness can assert the
  // instrument's geometry directly (phase 17).
  public Vector2 ScopeOf(Vector3 world)
  {
    var p = this.Player.RootPos;
    return this.ToScope(new Vector2(world.X - p.X, world.Z - p.Z));
  }

  private void DrawContact(RiderWalker w, bool down, Vector2 c, float px, float maxOff,
      Color? col = null)
  {
    if (w == null || down || this.Player == null)
    {
      return;
    }

    var sc = this.ScopeOf(w.RootPos);
    if (sc.Length() > this.Reach)
    {
      return; // beyond weapon reach: not plotted (owner, 2026-11-30)
    }

    if (sc.Length() > this.Range)
    {
      return; // beyond the scope itself: not plotted - the rim clamp
              // below used to pin out-of-scope contacts to the circle's
              // edge, where they read as contacts AT the edge (owner,
              // 2026-12-05: dots belong inside the circle or nowhere)
    }

    var d = sc * px;
    if (d.Length() > maxOff)
    {
      d = d.Normalized() * maxOff; // clamp to the rim
    }

    this.DrawCircle(c + d, ContactRadius, col ?? EnemyContactColor);
  }

  public override void _Draw()
  {
    var ink = ScopeInkColor;
    float W = this.Size.X, H = this.Size.Y;
    var border = new Rect2(1f, 1f, W - 2f, H - 2f);
    this.DrawRect(border, PanelColor);
    var c = this.Size * 0.5f;
    float half = Mathf.Min(W, H) * 0.5f - ScopeInset; // scope radius in px
    float px = half / this.Range;                  // pixels per world unit

    // Heightmap underlay: a fan over the scope disc; the
    // centre vertex maps to the player's position, each
    // rim vertex to the world point at bearing/Range, so
    // the relief tracks and rotates with the scope.
    if (this.Player != null)
    {
      this.DrawHeightmapUnderlay(c, half);
    }

    // Grid clipped to the circle: each line is drawn only
    // across its chord.
    var minor = new Color(ink, GridMinorAlpha);
    var major = new Color(ink, GridMajorAlpha);
    float cell = this.Range / GridDivisions;
    int cells = Mathf.CeilToInt(half / (cell * px)) + 1;
    for (int k = -cells; k <= cells; k++)
    {
      if (k == 0)
      {
        continue;
      }

      var col = k % 2 == 0 ? major : minor;
      float o = k * cell * px;
      float ch = Mathf.Sqrt(Mathf.Max(0f, half * half - o * o));
      this.DrawLine(c + new Vector2(o, -ch), c + new Vector2(o, ch), col, 1f);
      this.DrawLine(c + new Vector2(-ch, o), c + new Vector2(ch, o), col, 1f);
    }
    // Centre cross.
    this.DrawLine(c + new Vector2(-half, 0f), c + new Vector2(half, 0f), major, 1f);
    this.DrawLine(c + new Vector2(0f, -half), c + new Vector2(0f, half), major, 1f);

    // Circular range rings at Range/3 steps (the rim is Range).
    for (int r = 1; r <= RingCount; r++)
    {
      float o = r * (this.Range / RingCount) * px;
      this.DrawArc(c, o, 0f, Mathf.Tau, RingSegments, new Color(ink, r == RingCount ? RimRingAlpha : RingAlpha), 1f);
    }

    // Bearing ticks around the rim every 10 degrees,
    // pointing inward; major at 30.
    for (int deg = 0; deg < 360; deg += TickStepDeg)
    {
      float a = Mathf.DegToRad(deg);
      var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); // 0 = north (up)
      var rim = c + dir * half;
      bool maj = deg % MajorTickDeg == 0;
      this.DrawLine(rim, rim - dir * (maj ? MajorTickLength : TickLength), new Color(ink, maj ? MajorTickAlpha : TickAlpha), maj ? MajorTickWidth : 1f);
      if (maj)
      {
        this.DrawLine(rim, rim + dir * OuterRingGap, new Color(ink, MajorTickAlpha), MajorTickWidth);
      }
    }
    this.DrawPanelDressing(c, half, ink);
    // Cardinal markers just inside the rim (letters, not
    // numbers), riding to wherever each world side falls
    // under the current heading (owner, 2026-11-27: N, E,
    // S, W - the N marker used to ride alone).
    var font = this.GetThemeDefaultFont();
    if (this.Player != null)
    {
      var nd = this.ToScope(new Vector2(0f, -1f)).Normalized(); // world north in scope space
      if (nd.LengthSquared() > MinNorthDirSq)
      {
        var ed = new Vector2(-nd.Y, nd.X); // east: north rotated a quarter turn clockwise on screen
        var cardinals = new (Vector2 Dir, string Letter)[]
            { (nd, "N"), (ed, "E"), (-nd, "S"), (-ed, "W") };
        foreach (var (dir, letter) in cardinals)
        {
          var lp = c + dir * (half - CardinalLabelInset);
          this.DrawString(font, lp + new Vector2(-CardinalLabelBoxWidth * 0.5f, 3f), letter,
                        HorizontalAlignment.Center, CardinalLabelBoxWidth, CardinalLabelFontSize, new Color(ink, CardinalLabelAlpha));
        }
      }
    }

    // Thin round rim on top of the dressing (owner,
    // 2026-11-23: the internal border goes thinner and
    // round - a ring on the scope disc, not the square).
    this.DrawArc(c, half, 0f, Mathf.Tau, RingSegments, new Color(ink, RimAlpha), 1.0f, true);
    if (this.Player == null)
    {
      return;
    }

    // Enemy contacts, clamped to the rim when out of range.
    this.DrawContact(this.Enemy, this.EnemyDown, c, px, half - ContactRimInset);
    this.DrawContact(this.Enemy2, this.Enemy2Down, c, px, half - ContactRimInset);
    foreach (var (fw, fdown) in this.Foes)
    {
      this.DrawContact(fw, fdown, c, px, half - ContactRimInset);
    }
    // Neutral contacts in white.
    foreach (var (nw, ndown) in this.Neutrals) { this.DrawContact(nw, ndown, c, px, half - ContactRimInset, NeutralContactColor); }
    // Friendly contacts in blue.
    foreach (var (aw, adown) in this.Allies)
    {
      this.DrawContact(aw, adown, c, px, half - ContactRimInset, FriendlyColor);
    }
    // Player triangle: fixed, pointing up - up IS the
    // player's facing on a heading-up scope.
    var pts = new[]
        {
            c + new Vector2(0f, -8f),
            c + new Vector2(5f, 6f),
            c + new Vector2(-5f, 6f)
        };
    this.DrawPolygon(pts, new[] { FriendlyColor });
  }

  // Panel dressing (owner, 2026-11-30): the decorative
  // outer ring around the scope, bridged to the rim by
  // the major bearing ticks, and the corner brackets
  // that frame the square panel.
  private void DrawPanelDressing(Vector2 c, float half, Color ink)
  {
    float W = this.Size.X, H = this.Size.Y;
    this.DrawArc(c, half + OuterRingGap, 0f, Mathf.Tau, RingSegments, new Color(ink, OuterRingAlpha), 1f);
    // Corner brackets on the square panel (owner,
    // 2026-11-30): the corners carry hardware marks so
    // the panel reads as an instrument frame, not a void.
    var bracketCol = new Color(ink, CornerBracketAlpha);
    float bi = CornerBracketInset, bl = CornerBracketLength;
    this.DrawLine(new Vector2(bi, bi + bl), new Vector2(bi, bi), bracketCol, 1.5f);
    this.DrawLine(new Vector2(bi, bi), new Vector2(bi + bl, bi), bracketCol, 1.5f);
    this.DrawLine(new Vector2(W - bi - bl, bi), new Vector2(W - bi, bi), bracketCol, 1.5f);
    this.DrawLine(new Vector2(W - bi, bi), new Vector2(W - bi, bi + bl), bracketCol, 1.5f);
    this.DrawLine(new Vector2(bi, H - bi - bl), new Vector2(bi, H - bi), bracketCol, 1.5f);
    this.DrawLine(new Vector2(bi, H - bi), new Vector2(bi + bl, H - bi), bracketCol, 1.5f);
    this.DrawLine(new Vector2(W - bi - bl, H - bi), new Vector2(W - bi, H - bi), bracketCol, 1.5f);
    this.DrawLine(new Vector2(W - bi, H - bi - bl), new Vector2(W - bi, H - bi), bracketCol, 1.5f);
  }

  private void DrawHeightmapUnderlay(Vector2 c, float half)
  {
    this.HeightTex ??= BuildHeightTexture();
    // Per-triangle draws: a single fan polygon with a
    // centre vertex does NOT triangulate reliably in
    // Godot (only one wedge of it rendered - the layer
    // was effectively invisible in play, 2026-11-20).
    // Triangles always rasterize.
    int seg = HeightFanSegments;
    var tint = HeightTintColor;
    var pw = new Vector2(this.Player.RootPos.X, this.Player.RootPos.Z);
    var uvC = WorldUv(pw);
    for (int k = 0; k < seg; k++)
    {
      float a0 = (float)k / seg * Mathf.Tau;
      float a1 = (float)(k + 1) / seg * Mathf.Tau;
      var d0 = new Vector2(Mathf.Sin(a0), -Mathf.Cos(a0)); // 0 = ahead (up)
      var d1 = new Vector2(Mathf.Sin(a1), -Mathf.Cos(a1));
      this.DrawPolygon(
                  new[] { c, c + d0 * half, c + d1 * half },
                  new[] { tint, tint, tint },
                  new[] { uvC, WorldUv(pw + this.ScopeToWorld(d0 * this.Range)), WorldUv(pw + this.ScopeToWorld(d1 * this.Range)) },
                  this.HeightTex);
    }
  }
}
