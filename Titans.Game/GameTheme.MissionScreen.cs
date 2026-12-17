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
    public static Color DioramaBgColor => GameTheme.Config.GetValue("mission_screen", "diorama_bg_color", new Color(0.07f, 0.055f, 0.04f)).AsColor();
    public static Color DioramaAmbientColor => GameTheme.Config.GetValue("mission_screen", "diorama_ambient_color", new Color(0.35f, 0.5f, 0.75f)).AsColor();
    public static float DioramaAmbientEnergy => GameTheme.Config.GetValue("mission_screen", "diorama_ambient_energy", 1.7f).AsSingle();
    public static float HoloRadius => GameTheme.Config.GetValue("mission_screen", "holo_radius", 0.42f).AsSingle();
    public static int HoloSegments => GameTheme.Config.GetValue("mission_screen", "holo_segments", 24).AsInt32();
    public static int HoloRings => GameTheme.Config.GetValue("mission_screen", "holo_rings", 12).AsInt32();
    public static int HoloTextureSize => GameTheme.Config.GetValue("mission_screen", "holo_texture_size", 256).AsInt32();
    public static float HoloTextureSeed => GameTheme.Config.GetValue("mission_screen", "holo_texture_seed", 3.3f).AsSingle();
    public static Color HoloEmissionColor => GameTheme.Config.GetValue("mission_screen", "holo_emission_color", new Color(0.6f, 0.75f, 1.0f)).AsColor();
    public static float HoloEmissionEnergy => GameTheme.Config.GetValue("mission_screen", "holo_emission_energy", 0.7f).AsSingle();
    public static float HoloSpinRate => GameTheme.Config.GetValue("mission_screen", "holo_spin_rate", 0.35f).AsSingle();
    public static float DioramaTonemapExposure => GameTheme.Config.GetValue("mission_screen", "diorama_tonemap_exposure", 1.35f).AsSingle();
    public static Color PendantLightColorA => GameTheme.Config.GetValue("mission_screen", "pendant_light_color_a", new Color(0.3f, 0.85f, 1f)).AsColor();
    public static Color PendantLightColorB => GameTheme.Config.GetValue("mission_screen", "pendant_light_color_b", new Color(1f, 0.25f, 0.8f)).AsColor();
    public static float PendantLightEnergy => GameTheme.Config.GetValue("mission_screen", "pendant_light_energy", 3.06f).AsSingle();
    public static float PendantLightRange => GameTheme.Config.GetValue("mission_screen", "pendant_light_range", 9f).AsSingle();
    public static float CeilingFillEnergy => GameTheme.Config.GetValue("mission_screen", "ceiling_fill_energy", 2.52f).AsSingle();
    public static float SeatingFillEnergy => GameTheme.Config.GetValue("mission_screen", "seating_fill_energy", 1.8f).AsSingle();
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
