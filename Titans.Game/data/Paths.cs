namespace Titans.Definitions;

// Resource paths (owner, 2026-11-27): every res:// reference
// the code loads is a named constant here, so a moved asset is
// one edit and every load site is searchable. Data tables keep
// their own paths as content (RiderSpec's per-rider models,
// MissionDef's skies) - those are data, not references.
public static class Paths
{
  // Scenes
  public const string FlowScene = "res://flow/Flow.tscn";
  // The look-and-feel theme (owner, 2026-12-09): the UI's
  // colours, sizes and spacings in one res://theme.ini.
  public const string Theme = "res://theme.ini";
  // The single save file (owner, 2026-12-09): all player
  // data lives in one user://titans_data.ini in Godot
  // ConfigFile format. The three old comma-separated
  // files below are legacy - migrated once on first load,
  // kept as .bak. LegacyTitansSave is the previous
  // .cfg name of the same file (owner, 2026-12-10: all
  // configs use .ini now) - carried over once on first
  // load after the rename, then kept as .bak.
  public const string TitansSave = "user://titans_data.ini";
  public const string LegacyTitansSave = "user://titans_data.cfg";
  public const string StoryProgressSave = "user://story_progress.cfg";
  public const string StoryCompletedSave = "user://story_completed.cfg";
  public const string ReputationSave = "user://reputation.cfg";
  public const string DuelScene = "res://Duel.tscn";

  // Fonts
  public const string CinzelBold = "res://assets/fonts/Cinzel-Bold.ttf";
  public const string CinzelRegular = "res://assets/fonts/Cinzel-Regular.ttf";
  public const string OpenSansRegular = "res://assets/fonts/OpenSans-Regular.ttf";
  public const string OpenSansSemiBold = "res://assets/fonts/OpenSans-SemiBold.ttf";

  // Flow and menu art
  public const string SpaceBackground = "res://assets/flow/space_bg.png";
  public const string TitleCard = "res://assets/flow/title_card.png";
  public const string CardTournament = "res://assets/flow/card_tournament.jpg";
  public const string CardMission = "res://assets/flow/card_mission.jpg";
  public const string LoadingTarget = "res://assets/ui/loading_target.png";
  public const string UniverseBackground = "res://assets/ui/universe_bg.jpg";

  // Skies (a mission/arena names a FILE inside SkiesDir; the
  // full path is built from the directory constant)
  public const string SkiesDir = "res://assets/skies/";
  public const string SkyJungle = SkiesDir + "sky_jungle.jpg";
  public const string SkySphereShader = SkiesDir + "sky_sphere.gdshader";

  // Sound effects and order voices
  public const string SfxLaser = "res://assets/sfx/laser.mp3";
  public const string SfxPpc = "res://assets/sfx/ppc.mp3";
  public const string SfxCannon = "res://assets/sfx/cannon.mp3";
  public const string SfxRocket = "res://assets/sfx/rocket.mp3";
  public const string SfxHit = "res://assets/sfx/hit.mp3";
  public const string SfxTree = "res://assets/sfx/tree.wav";
  public const string SfxExplosion = "res://assets/sfx/explosion.wav";
  public const string SfxStepA = "res://assets/sfx/step_a.wav";
  public const string SfxStepB = "res://assets/sfx/step_b.wav";
  public const string SfxThruster = "res://assets/sfx/thruster.wav";
  public const string SfxWind = "res://assets/sfx/wind.wav";
  public const string SfxServo = "res://assets/sfx/servo.wav";
  public const string SfxClick = "res://assets/sfx/click.wav";
  public const string VoxFollow = "res://assets/sfx/vox_follow.mp3";
  public const string VoxAttackTarget = "res://assets/sfx/vox_attack_target.mp3";
  public const string VoxAttackNearby = "res://assets/sfx/vox_attack_nearby.mp3";
  public const string VoxProtect = "res://assets/sfx/vox_protect.mp3";
  public const string VoxStop = "res://assets/sfx/vox_stop.mp3";

  // Rider models (RiderSpec's ModelPath fields reference
  // these - the path is a reference, not spec data)
  public const string EnyoModel = "res://assets/enyo.fbx";
  public const string DemeterModel = "res://assets/demeter.fbx";
  public const string TheseusModel = "res://assets/theseus.fbx";
  public const string HadesModel = "res://assets/hades.fbx";
  public const string AresModel = "res://assets/ares.fbx";
  public const string AmadeusModel = "res://assets/amadeus.fbx";

  // Mission selector bar interior (owner's Baranco-Mexico
  // futuristic v2, 2026-12-17): GLB plus the PBR material
  // set and textures under assets/flow/bar/ (the GLB's
  // embedded maps were stripped; the .tres set supplies
  // albedo/normal/ORM/emission per material name).
  public const string BarModel = "res://assets/flow/bar/baranco-mexico.glb";
  public const string BarMaterials = "res://assets/flow/bar/materials/";

  // Bar patrons (owner, 2026-12-21): human characters from
  // Tripo bar characters (owner, 2026-12-26): standing
  // bartender behind the counter plus two seated visitors,
  // one per contract shown (two at most). Static posed
  // models as supplied, decimated to about 25k tris each
  // with 1024px base-colour maps, exported as GLBs; the
  // visitors' own FBX stools are removed so they sit on
  // the bar chairs. No licence file in the archive -
  // confirm before release.
  public const string PatronBartenderModel = "res://assets/flow/bar/patron_bartender.glb";
  public const string PatronVisitorManModel = "res://assets/flow/bar/patron_visitor_man.glb";
  public const string PatronVisitorWomanModel = "res://assets/flow/bar/patron_visitor_woman.glb";

  // Bar sub-game player (owner, 2027-01-01): her
  // Soldier.zip rigged FBX (Mixamo skeleton, no
  // animation - procedural pose in BarPlayer), converted
  // to GLB with the base-colour map at 1024px. No licence
  // file in the archive - confirm before release, same
  // as the Tripo patrons above.
  public const string SoldierPlayerModel = "res://assets/flow/bar/soldier_player.glb";
  // Handgun (owner, 2027-01-01): Poly Haven "Service
  // Pistol" by Mateusz Sadek, CC0 1.0, glTF 1K set.
  public const string HandgunModel = "res://assets/flow/bar/service_pistol/service_pistol_1k.gltf";
  // Bar music (owner, 2027-01-01): "jazz improvisation
  // looped" by Pro Sensory (Alex McCulloch), CC0 via
  // OpenGameArt; credit line kept here at author's ask.
  public const string BarMusic = "res://assets/sfx/bar_jazz.mp3";

  // Rider HUD icons (owner, 2026-12-14): front-on
  // silhouette renders of each model above, drawn in
  // the framed box left of the player's title and
  // hull/shield bars (RiderSpec's IconPath fields
  // reference these). Each value is a file PREFIX: the
  // icon is one layer per breakable part
  // (<prefix>_torso.png, <prefix>_arm_l.png, ... - see
  // Titans.Hud.Player), stacked so a damaged part tints
  // and a shot-off part disappears from the icon like it
  // does in the world. Rendered in Godot with an
  // orthographic front camera and one shared material,
  // so the shading is grey and the [hud]
  // rider_icon_tint theme key sets the cyan.
  public const string EnyoIcon = "res://assets/ui/rider_icons/enyo";
  public const string DemeterIcon = "res://assets/ui/rider_icons/demeter";
  public const string TheseusIcon = "res://assets/ui/rider_icons/theseus";
  public const string HadesIcon = "res://assets/ui/rider_icons/hades";
  public const string AresIcon = "res://assets/ui/rider_icons/ares";
  public const string AmadeusIcon = "res://assets/ui/rider_icons/amadeus";

  // Mission skies (MissionDef's sky field references these)
  // Babylon ringed-planet skybox (owner, 2026-12-26):
  // "realistic-night-alien-planet-ringed" equirect supplied
  // in a zip with a manifest only - no licence file or
  // author recorded, licence to confirm before release.
  // Shipped at native 4096x2048, seam-healed and rolled so
  // the ringed planet faces the direction of advance. The
  // painted snow horizon sits just below eye level and the
  // pole rows are near-uniform, so no pole cap is needed.
  public const string SkyBabylonRinged = SkiesDir + "sky_babylon_ringed.jpg";
  public const string SkyGalaxy = SkiesDir + "sky_galaxy.jpg";
  public const string SkyCoast = SkiesDir + "sky_coast.jpg";
  public const string SkyIce = SkiesDir + "sky_ice.jpg";

  // World assets
  public const string BabylonHillsScene = "res://assets/babylon_hills.fbx";
  public const string BabylonHillsHeight = "res://assets/hills/babylon_hills_height.bin";
  public const string TerrainNormal = "res://photo/textures/aerial_rocks_02/aerial_rocks_02_nor_gl_2k.jpg";
  public const string TerrainArm = "res://photo/textures/aerial_rocks_02/aerial_rocks_02_arm_2k.jpg";
  public const string ExplosionSheet = "res://assets/fx/explosion_fireball.png";
  // {0} = kit number, {1} = building index inside the kit.
}
