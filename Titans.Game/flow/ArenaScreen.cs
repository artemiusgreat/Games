using Godot;
using Titans.Definitions;

namespace Titans;

// Wizard step 2 (Tournament, owner - teams stage): pick the
// arena. Left: the info slider (the arena selector with its
// briefing on a monitor); right: the arena visualized top-down.
// The three arenas are predefined maps - desert, forest, city -
// with Greek names (owner). Menu: [Back] [Continue].
public partial class ArenaScreen : Control
{
  public FlowMain Flow { get; set; }

  private const float ArenaScrollMinHeight = 132f;
  private const int ArenaNameFontSize = 16;
  private const int ArenaSelectorFontSize = 15;
  private const float DescScrollStretchRatio = 1.25f;
  private const float ArenaScrollStretchRatio = 0.8f;
  private const float ViewHolderMinWidth = 386f;
  private const float ViewHolderMinHeight = 420f;
  private const float ViewMinSize = 380f;
  private const float ArenaSize = 260f;

  private Label NameLabel, SubLabel, DescLabel, ArenaName, ArenaBody;
  private TextureRect View;

  private sealed class BiomeDef { public string Name, Sub, Desc; }
  private static readonly BiomeDef[] Biomes =
  {
        new()
        {
            Name = "Desert",
            Sub = "Open dunes · Rock cover · Long sightlines",
            Desc = "Sand and rock under a hard sun. Sightlines run to the horizon, " +
                   "rocks are the only hard cover, and the high ground stands bare."
        },
        new()
        {
            Name = "Forest",
            Sub = "Woodland hills · Tree cover · Broken sightlines",
            Desc = "Rolling woodland. Tree crowns stop shells and break every " +
                   "sightline - but a trunk falls to a touch, so cover is spent " +
                   "as the fight goes."
        },
        new()
        {
            Name = "City",
            Sub = "Ruined city grid · Building cover · Standable roofs",
            Desc = "A dead city of towers and blocks. Buildings block movement " +
                   "and shells, their roofs are fighting ground, and every " +
                   "street corner is close range."
        }
    };

  private static BiomeDef BiomeText(WorldConfig.BiomeKind b) => Biomes[(int)b];

  public override void _Ready()
  {
    this.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    var margin = new MarginContainer();
    margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    margin.AddThemeConstantOverride("margin_left", GameTheme.FlowUi.ScreenMarginHorizontal);
    margin.AddThemeConstantOverride("margin_right", GameTheme.FlowUi.ScreenMarginHorizontal);
    margin.AddThemeConstantOverride("margin_top", GameTheme.FlowUi.ScreenMarginVertical);
    margin.AddThemeConstantOverride("margin_bottom", GameTheme.FlowUi.ScreenMarginVertical);
    this.AddChild(margin);
    var root = new VBoxContainer();
    root.AddThemeConstantOverride("separation", GameTheme.FlowUi.ScreenSeparation);
    margin.AddChild(root);

    // ---- menu bar ----
    var menu = new HBoxContainer();
    menu.AddThemeConstantOverride("separation", GameTheme.FlowUi.MenuSeparation);
    root.AddChild(menu);
    var back = FlowUi.MakeButton("Back", GameTheme.FlowUi.MenuButtonFontSize);
    back.Pressed += () => this.Flow.GoPlanet();
    menu.AddChild(back);
    menu.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
    var next = FlowUi.MakeButton("Continue", GameTheme.FlowUi.MenuButtonFontSize);
    next.Pressed += () => this.Flow.GoTeams();
    menu.AddChild(next);

    // ---- middle: info slider | visualized map ----
    var mid = new HBoxContainer();
    mid.AddThemeConstantOverride("separation", GameTheme.FlowUi.MidSeparation);
    mid.SizeFlagsVertical = SizeFlags.ExpandFill;
    root.AddChild(mid);

    var side = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    side.AddThemeStyleboxOverride("panel", FlowUi.Panel(GameTheme.FlowUi.Navy));
    var sideScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    side.AddChild(sideScroll);
    var sv = new VBoxContainer
    {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill
    };
    sv.AddThemeConstantOverride("separation", GameTheme.FlowUi.PanelColumnSeparation);
    sideScroll.AddChild(sv);
    mid.AddChild(side);

    // Map section: displays the arena.
    sv.AddChild(FlowUi.NavHeading("Map", GameTheme.FlowUi.SectionHeadingFontSize, GameTheme.FlowUi.Gold));
    this.NameLabel = FlowUi.NavHeading("", ArenaNameFontSize, GameTheme.FlowUi.Gold);
    sv.AddChild(this.NameLabel);
    this.SubLabel = FlowUi.MakeLabel("", GameTheme.FlowUi.SubTextFontSize, GameTheme.FlowUi.Dim);
    sv.AddChild(this.SubLabel);
    var descScroll = new ScrollContainer
    {
      CustomMinimumSize = new Vector2(0f, GameTheme.FlowUi.DescriptionScrollMinHeight),
      SizeFlagsVertical = SizeFlags.ExpandFill,
      SizeFlagsStretchRatio = DescScrollStretchRatio,
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
    };
    this.DescLabel = FlowUi.MakeLabel("", GameTheme.FlowUi.BodyTextFontSize, GameTheme.FlowUi.ScreenInk, HorizontalAlignment.Left, wrap: true);
    this.DescLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    descScroll.AddChild(this.DescLabel);
    descScroll.Resized += () => FlowUi.FitTextWidth(descScroll, this.DescLabel);
    var descMonitor = FlowUi.Monitor(descScroll);
    descMonitor.SizeFlagsVertical = SizeFlags.ExpandFill;
    sv.AddChild(descMonitor);

    // Arena section: the chooser.
    sv.AddChild(FlowUi.NavHeading("Arena", GameTheme.FlowUi.SectionHeadingFontSize, GameTheme.FlowUi.Gold));
    sv.AddChild(FlowUi.SelectorRow(out this.ArenaName, ArenaSelectorFontSize, this.StepArena));
    var arenaScroll = new ScrollContainer
    {
      CustomMinimumSize = new Vector2(0f, ArenaScrollMinHeight),
      SizeFlagsVertical = SizeFlags.ExpandFill,
      SizeFlagsStretchRatio = ArenaScrollStretchRatio,
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
    };
    this.ArenaBody = FlowUi.MakeLabel("", GameTheme.FlowUi.BodyTextFontSize, GameTheme.FlowUi.ScreenInk, HorizontalAlignment.Left, wrap: true);
    this.ArenaBody.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    arenaScroll.AddChild(this.ArenaBody);
    arenaScroll.Resized += () => FlowUi.FitTextWidth(arenaScroll, this.ArenaBody);
    var arenaMonitor = FlowUi.Monitor(arenaScroll);
    arenaMonitor.SizeFlagsVertical = SizeFlags.ExpandFill;
    sv.AddChild(arenaMonitor);

    // Visual panel: the arena top-down.
    var centerPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    centerPanel.AddThemeStyleboxOverride("panel", FlowUi.Panel(GameTheme.FlowUi.NavySoft, GameTheme.FlowUi.VisualPanelAlpha));
    mid.AddChild(centerPanel);
    var holder = new Control
    {
      CustomMinimumSize = new Vector2(ViewHolderMinWidth, ViewHolderMinHeight),
      SizeFlagsVertical = SizeFlags.ExpandFill,
      SizeFlagsHorizontal = SizeFlags.ExpandFill
    };
    centerPanel.AddChild(holder);
    this.View = new TextureRect
    {
      ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
      StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
      MouseFilter = MouseFilterEnum.Ignore
    };
    this.View.SetAnchorsPreset(LayoutPreset.Center);
    this.View.CustomMinimumSize = new Vector2(ViewMinSize, ViewMinSize);
    this.View.GrowHorizontal = GrowDirection.Both;
    this.View.GrowVertical = GrowDirection.Both;
    holder.AddChild(this.View);

    this.Refresh();
    this.CallDeferred("Refresh");
  }

  private void StepArena(int d)
  {
    int n = ArenaCatalog.Arenas.Length;
    FlowMain.ArenaIndex = (FlowMain.ArenaIndex + d + n) % n;
    this.Refresh();
  }

  private void Refresh()
  {
    if (this.NameLabel == null)
    {
      return;
    }

    var a = ArenaCatalog.Arenas[FlowMain.ArenaIndex];
    this.NameLabel.Text = a.Name;
    this.SubLabel.Text = a.Sub;
    this.DescLabel.Text = a.Desc;
    this.ArenaName.Text = a.Name;
    var bt = BiomeText(a.Biome);
    this.ArenaBody.Text =
            $"Arena: {a.Name}\nTerrain: {bt.Name}\nSize: {Units.Km(ArenaSize)}\nFormat: Team battle - teams are formed on the next step\n" +
            $"Purse: Last team standing\n\n{bt.Desc}";
    this.View.Texture = FlowUi.ArenaTexture(GameTheme.FlowUi.ArenaTextureSize, (int)a.Biome);
  }
}
