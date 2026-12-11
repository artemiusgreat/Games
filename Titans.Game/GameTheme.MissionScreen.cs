using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [mission_screen] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class MissionScreen
  {
    public static float BriefScrollMinHeight => GameTheme.Config.GetValue("mission_screen", "brief_scroll_min_height", 120f).AsSingle();
    public static float BriefScrollStretchRatio => GameTheme.Config.GetValue("mission_screen", "brief_scroll_stretch_ratio", 0.8f).AsSingle();
    public static float OffersStretchRatio => GameTheme.Config.GetValue("mission_screen", "offers_stretch_ratio", 1.2f).AsSingle();
    public static float BarPanelStretchRatio => GameTheme.Config.GetValue("mission_screen", "bar_panel_stretch_ratio", 1.25f).AsSingle();
    public static float AcceptButtonWidth => GameTheme.Config.GetValue("mission_screen", "accept_button_width", 124f).AsSingle();
    public static int OfferTitleFontSize => GameTheme.Config.GetValue("mission_screen", "offer_title_font_size", 14).AsInt32();
    public static int OfferRowSeparation => GameTheme.Config.GetValue("mission_screen", "offer_row_separation", 12).AsInt32();
    public static int DioramaWidth => GameTheme.Config.GetValue("mission_screen", "diorama_width", 1152).AsInt32();
    public static int DioramaHeight => GameTheme.Config.GetValue("mission_screen", "diorama_height", 648).AsInt32();
    public static float DioramaCameraFov => GameTheme.Config.GetValue("mission_screen", "diorama_camera_fov", 62f).AsSingle();
    public static Color DioramaBgColor => GameTheme.Config.GetValue("mission_screen", "diorama_bg_color", new Color(0.015f, 0.02f, 0.03f)).AsColor();
    public static Color DioramaAmbientColor => GameTheme.Config.GetValue("mission_screen", "diorama_ambient_color", new Color(0.42f, 0.45f, 0.55f)).AsColor();
    public static float DioramaAmbientEnergy => GameTheme.Config.GetValue("mission_screen", "diorama_ambient_energy", 0.85f).AsSingle();
    public static float DioramaSunEnergy => GameTheme.Config.GetValue("mission_screen", "diorama_sun_energy", 0.55f).AsSingle();
    public static Color DioramaSunColor => GameTheme.Config.GetValue("mission_screen", "diorama_sun_color", new Color(1f, 0.9f, 0.78f)).AsColor();
    public static float DioramaDefaultRoughness => GameTheme.Config.GetValue("mission_screen", "diorama_default_roughness", 0.9f).AsSingle();
    public static float StoolSeatRadius => GameTheme.Config.GetValue("mission_screen", "stool_seat_radius", 0.30f).AsSingle();
    public static float StoolSeatHeight => GameTheme.Config.GetValue("mission_screen", "stool_seat_height", 0.09f).AsSingle();
    public static int StoolSeatSegments => GameTheme.Config.GetValue("mission_screen", "stool_seat_segments", 12).AsInt32();
    public static int StoolCount => GameTheme.Config.GetValue("mission_screen", "stool_count", 4).AsInt32();
    public static float StoolStartX => GameTheme.Config.GetValue("mission_screen", "stool_start_x", -1.6f).AsSingle();
    public static float StoolSpacing => GameTheme.Config.GetValue("mission_screen", "stool_spacing", 1.5f).AsSingle();
    public static float StoolZ => GameTheme.Config.GetValue("mission_screen", "stool_z", -1.55f).AsSingle();
    public static float StoolSeatY => GameTheme.Config.GetValue("mission_screen", "stool_seat_y", 0.60f).AsSingle();
    public static float TableTopRadius => GameTheme.Config.GetValue("mission_screen", "table_top_radius", 0.62f).AsSingle();
    public static float TableTopHeight => GameTheme.Config.GetValue("mission_screen", "table_top_height", 0.06f).AsSingle();
    public static int TableTopSegments => GameTheme.Config.GetValue("mission_screen", "table_top_segments", 14).AsInt32();
    public static float TableZ => GameTheme.Config.GetValue("mission_screen", "table_z", -0.6f).AsSingle();
    public static float TableTopY => GameTheme.Config.GetValue("mission_screen", "table_top_y", 0.78f).AsSingle();
    public static float ChairOffsetX => GameTheme.Config.GetValue("mission_screen", "chair_offset_x", -0.95f).AsSingle();
    public static float ChairY => GameTheme.Config.GetValue("mission_screen", "chair_y", 0.45f).AsSingle();
    public static int ShelfRowCount => GameTheme.Config.GetValue("mission_screen", "shelf_row_count", 2).AsInt32();
    public static float HoloRadius => GameTheme.Config.GetValue("mission_screen", "holo_radius", 0.42f).AsSingle();
    public static int HoloSegments => GameTheme.Config.GetValue("mission_screen", "holo_segments", 24).AsInt32();
    public static int HoloRings => GameTheme.Config.GetValue("mission_screen", "holo_rings", 12).AsInt32();
    public static int HoloTextureSize => GameTheme.Config.GetValue("mission_screen", "holo_texture_size", 256).AsInt32();
    public static float HoloTextureSeed => GameTheme.Config.GetValue("mission_screen", "holo_texture_seed", 3.3f).AsSingle();
    public static Color HoloEmissionColor => GameTheme.Config.GetValue("mission_screen", "holo_emission_color", new Color(0.6f, 0.75f, 1.0f)).AsColor();
    public static float HoloEmissionEnergy => GameTheme.Config.GetValue("mission_screen", "holo_emission_energy", 0.7f).AsSingle();
    public static float HoloSpinRate => GameTheme.Config.GetValue("mission_screen", "holo_spin_rate", 0.35f).AsSingle();
    public static Color PendantLightColor => GameTheme.Config.GetValue("mission_screen", "pendant_light_color", new Color(1f, 0.72f, 0.42f)).AsColor();
    public static float PendantLightEnergy => GameTheme.Config.GetValue("mission_screen", "pendant_light_energy", 2.4f).AsSingle();
    public static float PendantLightRange => GameTheme.Config.GetValue("mission_screen", "pendant_light_range", 7f).AsSingle();
    public static float PatronLabelPixelSize => GameTheme.Config.GetValue("mission_screen", "patron_label_pixel_size", 0.0042f).AsSingle();
    public static int PatronLabelFontSize => GameTheme.Config.GetValue("mission_screen", "patron_label_font_size", 52).AsInt32();
    public static int PatronLabelOutlineSize => GameTheme.Config.GetValue("mission_screen", "patron_label_outline_size", 10).AsInt32();
    public static Color PatronLabelOutlineColor =>
      GameTheme.Config.GetValue("mission_screen", "patron_label_outline_color", new Color(0f, 0f, 0f, 0.85f)).AsColor();
    public static float PatronRingInnerRadius => GameTheme.Config.GetValue("mission_screen", "patron_ring_inner_radius", 0.44f).AsSingle();
    public static float PatronRingOuterRadius => GameTheme.Config.GetValue("mission_screen", "patron_ring_outer_radius", 0.56f).AsSingle();
    public static int PatronRingSegments => GameTheme.Config.GetValue("mission_screen", "patron_ring_segments", 24).AsInt32();
    public static int PatronRingSegmentSides => GameTheme.Config.GetValue("mission_screen", "patron_ring_segment_sides", 6).AsInt32();
    public static float PatronRingEmissionEnergy => GameTheme.Config.GetValue("mission_screen", "patron_ring_emission_energy", 1.4f).AsSingle();
    public static float PatronClickRadius => GameTheme.Config.GetValue("mission_screen", "patron_click_radius", 1.0f).AsSingle();
    public static float PatronBodyRadius => GameTheme.Config.GetValue("mission_screen", "patron_body_radius", 0.30f).AsSingle();
    public static float PatronBodyHeight => GameTheme.Config.GetValue("mission_screen", "patron_body_height", 1.45f).AsSingle();
    public static int PatronBodySegments => GameTheme.Config.GetValue("mission_screen", "patron_body_segments", 10).AsInt32();
    public static float PatronSuitRoughness => GameTheme.Config.GetValue("mission_screen", "patron_suit_roughness", 0.9f).AsSingle();
    public static float PatronHeadRadius => GameTheme.Config.GetValue("mission_screen", "patron_head_radius", 0.20f).AsSingle();
    public static int PatronHeadSegments => GameTheme.Config.GetValue("mission_screen", "patron_head_segments", 12).AsInt32();
    public static int PatronHeadRings => GameTheme.Config.GetValue("mission_screen", "patron_head_rings", 8).AsInt32();
    public static Color PatronSkinColor => GameTheme.Config.GetValue("mission_screen", "patron_skin_color", new Color(0.78f, 0.62f, 0.50f)).AsColor();
    public static float PatronSkinRoughness => GameTheme.Config.GetValue("mission_screen", "patron_skin_roughness", 0.7f).AsSingle();
    public static Color FloorColor => GameTheme.Config.GetValue("mission_screen", "floor_color", new Color(0.16f, 0.11f, 0.07f)).AsColor();
    public static float FloorRoughness => GameTheme.Config.GetValue("mission_screen", "floor_roughness", 0.95f).AsSingle();
    public static Color WallColor => GameTheme.Config.GetValue("mission_screen", "wall_color", new Color(0.10f, 0.11f, 0.14f)).AsColor();
    public static float WallRoughness => GameTheme.Config.GetValue("mission_screen", "wall_roughness", 0.95f).AsSingle();
    public static Color WoodColor => GameTheme.Config.GetValue("mission_screen", "wood_color", new Color(0.30f, 0.19f, 0.10f)).AsColor();
    public static float WoodRoughness => GameTheme.Config.GetValue("mission_screen", "wood_roughness", 0.7f).AsSingle();
    public static Color BrassColor => GameTheme.Config.GetValue("mission_screen", "brass_color", new Color(0.55f, 0.42f, 0.18f)).AsColor();
    public static float BrassRoughness => GameTheme.Config.GetValue("mission_screen", "brass_roughness", 0.45f).AsSingle();
    public static Color StripLightColor => GameTheme.Config.GetValue("mission_screen", "strip_light_color", new Color(0.25f, 0.85f, 0.95f)).AsColor();
    public static float StripLightRoughness => GameTheme.Config.GetValue("mission_screen", "strip_light_roughness", 0.4f).AsSingle();
    public static float StripLightEmission => GameTheme.Config.GetValue("mission_screen", "strip_light_emission", 1.6f).AsSingle();
    public static Color SeatColor => GameTheme.Config.GetValue("mission_screen", "seat_color", new Color(0.45f, 0.16f, 0.12f)).AsColor();
    public static float SeatRoughness => GameTheme.Config.GetValue("mission_screen", "seat_roughness", 0.8f).AsSingle();
    public static Color ChairColor => GameTheme.Config.GetValue("mission_screen", "chair_color", new Color(0.13f, 0.15f, 0.19f)).AsColor();
    public static Color CandleColor => GameTheme.Config.GetValue("mission_screen", "candle_color", new Color(0.95f, 0.7f, 0.25f)).AsColor();
    public static float CandleRoughness => GameTheme.Config.GetValue("mission_screen", "candle_roughness", 0.25f).AsSingle();
    public static float CandleEmission => GameTheme.Config.GetValue("mission_screen", "candle_emission", 0.8f).AsSingle();
    public static float ShelfRowStep => GameTheme.Config.GetValue("mission_screen", "shelf_row_step", 0.75f).AsSingle();
    public static int BottleCount => GameTheme.Config.GetValue("mission_screen", "bottle_count", 26).AsInt32();
    public static float BottleStartX => GameTheme.Config.GetValue("mission_screen", "bottle_start_x", -2.2f).AsSingle();
    public static float BottleSpacing => GameTheme.Config.GetValue("mission_screen", "bottle_spacing", 0.235f).AsSingle();
    public static float BottleBaseY => GameTheme.Config.GetValue("mission_screen", "bottle_base_y", 2.06f).AsSingle();
    public static float BottleYOffset => GameTheme.Config.GetValue("mission_screen", "bottle_y_offset", 0.14f).AsSingle();
    public static float ShelfZ => GameTheme.Config.GetValue("mission_screen", "shelf_z", -3.95f).AsSingle();
    public static float BottleRoughness => GameTheme.Config.GetValue("mission_screen", "bottle_roughness", 0.3f).AsSingle();
    public static float BottleEmission => GameTheme.Config.GetValue("mission_screen", "bottle_emission", 0.55f).AsSingle();
    public static float ContractsStretchRatio => GameTheme.Config.GetValue("mission_screen", "contracts_stretch_ratio", 1.0f).AsSingle();
    public static int MissionSelectorFontSize => GameTheme.Config.GetValue("mission_screen", "mission_selector_font_size", 15).AsInt32();
    public static float OfferRowPanelAlpha => GameTheme.Config.GetValue("mission_screen", "offer_row_panel_alpha", 0.9f).AsSingle();
    public static int OfferTextSeparation => GameTheme.Config.GetValue("mission_screen", "offer_text_separation", 2).AsInt32();
    public static float PatronLabelHeight => GameTheme.Config.GetValue("mission_screen", "patron_label_height", 2.12f).AsSingle();
    public static float PatronRingHeight => GameTheme.Config.GetValue("mission_screen", "patron_ring_height", 0.04f).AsSingle();
    public static float PatronClickHeight => GameTheme.Config.GetValue("mission_screen", "patron_click_height", 1.15f).AsSingle();
    public static float PatronBodyHeightOffset => GameTheme.Config.GetValue("mission_screen", "patron_body_height_offset", 0.78f).AsSingle();
    public static float PatronHeadHeightOffset => GameTheme.Config.GetValue("mission_screen", "patron_head_height_offset", 1.68f).AsSingle();
  }
}
