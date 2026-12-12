using Godot;
using Titans.Definitions;

namespace Titans;

// GameTheme section file (see GameTheme.cs for the pattern):
// [rider_lab] in theme.ini (owner, 2026-12-11, config
// variables to .ini everywhere). Every value falls back
// to the constant the code used before the move.
public static partial class GameTheme
{
  public static class RiderLab
  {
    public static Color DragPreviewBackground =>
      GameTheme.Config.GetValue("rider_lab", "drag_preview_background", new Color(0.1f, 0.13f, 0.17f, 0.95f)).AsColor();
    public static Color DragPreviewText => GameTheme.Config.GetValue("rider_lab", "drag_preview_text", new Color(1f, 0.95f, 0.6f)).AsColor();
    public static Color PpcAccent => GameTheme.Config.GetValue("rider_lab", "ppc_accent", new Color(0.45f, 0.72f, 1f)).AsColor();
    public static Color EnergyAccent => GameTheme.Config.GetValue("rider_lab", "energy_accent", new Color(1f, 0.45f, 0.32f)).AsColor();
    public static Color BallisticAccent => GameTheme.Config.GetValue("rider_lab", "ballistic_accent", new Color(1f, 0.8f, 0.35f)).AsColor();
    public static Color MissileAccent => GameTheme.Config.GetValue("rider_lab", "missile_accent", new Color(0.95f, 0.6f, 0.3f)).AsColor();
    public static Color MissileFlame => GameTheme.Config.GetValue("rider_lab", "missile_flame", new Color(1f, 0.55f, 0.2f)).AsColor();
    public static Color IconBackground => GameTheme.Config.GetValue("rider_lab", "icon_background", new Color(0.07f, 0.09f, 0.12f, 1f)).AsColor();
    public static Color IconBand => GameTheme.Config.GetValue("rider_lab", "icon_band", new Color(0.04f, 0.05f, 0.07f, 1f)).AsColor();
    public static Color TileStripBackground => GameTheme.Config.GetValue("rider_lab", "tile_strip_background", new Color(0f, 0f, 0f, 0.62f)).AsColor();
    public static Color TileShadow => GameTheme.Config.GetValue("rider_lab", "tile_shadow", new Color(0f, 0f, 0f, 0.9f)).AsColor();
    public static Color LabBackground => GameTheme.Config.GetValue("rider_lab", "lab_background", new Color(0.012f, 0.02f, 0.035f, 0.55f)).AsColor();
    public static Color TitleText => GameTheme.Config.GetValue("rider_lab", "title_text", new Color(0.97f, 0.98f, 1f)).AsColor();
    public static Color TextPrimary => GameTheme.Config.GetValue("rider_lab", "text_primary", new Color(0.93f, 0.96f, 0.98f)).AsColor();
    public static Color TextBright => GameTheme.Config.GetValue("rider_lab", "text_bright", new Color(0.95f, 0.97f, 1f)).AsColor();
    public static Color TextMuted => GameTheme.Config.GetValue("rider_lab", "text_muted", new Color(0.62f, 0.68f, 0.75f)).AsColor();
    public static Color TextSubtle => GameTheme.Config.GetValue("rider_lab", "text_subtle", new Color(0.82f, 0.88f, 0.94f)).AsColor();
    public static Color AccentGold => GameTheme.Config.GetValue("rider_lab", "accent_gold", new Color(1f, 0.85f, 0.5f)).AsColor();
    public static Color SteelBorder => GameTheme.Config.GetValue("rider_lab", "steel_border", new Color(0.42f, 0.48f, 0.56f, 0.8f)).AsColor();
    public static Color FontShadow => GameTheme.Config.GetValue("rider_lab", "font_shadow", new Color(0f, 0f, 0f, 0.85f)).AsColor();
    public static Color HoverBrighten => GameTheme.Config.GetValue("rider_lab", "hover_brighten", new Color(1.3f, 1.3f, 1.3f)).AsColor();
    public static Color SidebarBackground => GameTheme.Config.GetValue("rider_lab", "sidebar_background", new Color(0.045f, 0.065f, 0.105f, 0.85f)).AsColor();
    public static Color SlotPanelBackground =>
      GameTheme.Config.GetValue("rider_lab", "slot_panel_background", new Color(0.06f, 0.085f, 0.12f, 0.72f)).AsColor();
    public static Color TileFrameBackground => GameTheme.Config.GetValue("rider_lab", "tile_frame_background", new Color(0.10f, 0.12f, 0.16f, 0.95f)).AsColor();
    public static Color TileFrameBorder => GameTheme.Config.GetValue("rider_lab", "tile_frame_border", new Color(0.62f, 0.68f, 0.75f, 0.95f)).AsColor();
    public static Color SlotHeadText => GameTheme.Config.GetValue("rider_lab", "slot_head_text", new Color(0.8f, 0.86f, 0.92f)).AsColor();
    public static Color SelectorArrowHover => GameTheme.Config.GetValue("rider_lab", "selector_arrow_hover", new Color(0.98f, 0.80f, 0.35f)).AsColor();
    public static Color EmptySlotText => GameTheme.Config.GetValue("rider_lab", "empty_slot_text", new Color(0.55f, 0.5f, 0.45f)).AsColor();
    public static Color FittedRowBackground => GameTheme.Config.GetValue("rider_lab", "fitted_row_background", new Color(0.10f, 0.12f, 0.15f, 0.55f)).AsColor();
    public static Color JetsDisabledTint => GameTheme.Config.GetValue("rider_lab", "jets_disabled_tint", new Color(1f, 1f, 1f, 0.45f)).AsColor();
    public static int IconSize => GameTheme.Config.GetValue("rider_lab", "icon_size", 48).AsInt32();
    public static int IconBandTop => GameTheme.Config.GetValue("rider_lab", "icon_band_top", 37).AsInt32();
    public static float IconShadeFactor => GameTheme.Config.GetValue("rider_lab", "icon_shade_factor", 0.55f).AsSingle();
    public static int DragPreviewMarginX => GameTheme.Config.GetValue("rider_lab", "drag_preview_margin_x", 8).AsInt32();
    public static int DragPreviewMarginY => GameTheme.Config.GetValue("rider_lab", "drag_preview_margin_y", 6).AsInt32();
    public static int DragPreviewCornerRadius => GameTheme.Config.GetValue("rider_lab", "drag_preview_corner_radius", 4).AsInt32();
    public static int DragPreviewFontSize => GameTheme.Config.GetValue("rider_lab", "drag_preview_font_size", 15).AsInt32();
    public static float LargeTileThreshold => GameTheme.Config.GetValue("rider_lab", "large_tile_threshold", 44f).AsSingle();
    public static float TileStripInset => GameTheme.Config.GetValue("rider_lab", "tile_strip_inset", 2f).AsSingle();
    public static float TileStripLargeHeight => GameTheme.Config.GetValue("rider_lab", "tile_strip_large_height", 18f).AsSingle();
    public static float TileStripSmallHeight => GameTheme.Config.GetValue("rider_lab", "tile_strip_small_height", 16f).AsSingle();
    public static int TileAbbrevLargeFontSize => GameTheme.Config.GetValue("rider_lab", "tile_abbrev_large_font_size", 12).AsInt32();
    public static int TileAbbrevSmallFontSize => GameTheme.Config.GetValue("rider_lab", "tile_abbrev_small_font_size", 10).AsInt32();
    public static int TileLabelShadowOffset => GameTheme.Config.GetValue("rider_lab", "tile_label_shadow_offset", 1).AsInt32();
    public static int ThinBorderWidth => GameTheme.Config.GetValue("rider_lab", "thin_border_width", 1).AsInt32();
    public static int PanelCornerRadius => GameTheme.Config.GetValue("rider_lab", "panel_corner_radius", 6).AsInt32();
    public static int SmallPanelCornerRadius => GameTheme.Config.GetValue("rider_lab", "small_panel_corner_radius", 4).AsInt32();
    public static int RootSeparation => GameTheme.Config.GetValue("rider_lab", "root_separation", 6).AsInt32();
    public static float RootSideMargin => GameTheme.Config.GetValue("rider_lab", "root_side_margin", 40f).AsSingle();
    public static float RootTopMargin => GameTheme.Config.GetValue("rider_lab", "root_top_margin", 28f).AsSingle();
    public static float RootBottomMargin => GameTheme.Config.GetValue("rider_lab", "root_bottom_margin", 24f).AsSingle();
    public static int TitleFontSize => GameTheme.Config.GetValue("rider_lab", "title_font_size", 26).AsInt32();
    public static int MidSeparation => GameTheme.Config.GetValue("rider_lab", "mid_separation", 28).AsInt32();
    public static float SidebarWidth => GameTheme.Config.GetValue("rider_lab", "sidebar_width", 400f).AsSingle();
    public static float SidebarMinHeight => GameTheme.Config.GetValue("rider_lab", "sidebar_min_height", 280f).AsSingle();
    public static int SidebarPadding => GameTheme.Config.GetValue("rider_lab", "sidebar_padding", 10).AsInt32();
    public static int SidebarWrapMargin => GameTheme.Config.GetValue("rider_lab", "sidebar_wrap_margin", 16).AsInt32();
    public static int SidebarSeparation => GameTheme.Config.GetValue("rider_lab", "sidebar_separation", 8).AsInt32();
    public static int TabSelectorFontSize => GameTheme.Config.GetValue("rider_lab", "tab_selector_font_size", 14).AsInt32();
    public static float ClassTabHeight => GameTheme.Config.GetValue("rider_lab", "class_tab_height", 28f).AsSingle();
    public static int ClassTabFontSize => GameTheme.Config.GetValue("rider_lab", "class_tab_font_size", 12).AsInt32();
    public static int ClassTabSeparation => GameTheme.Config.GetValue("rider_lab", "class_tab_separation", 4).AsInt32();
    public static Color ClassUnavailableTint =>
      GameTheme.Config.GetValue("rider_lab", "class_unavailable_tint", new Color(0.45f, 0.45f, 0.45f, 0.55f)).AsColor();
    public static int RowsSeparation => GameTheme.Config.GetValue("rider_lab", "rows_separation", 3).AsInt32();
    public static float GroupSpacerHeight => GameTheme.Config.GetValue("rider_lab", "group_spacer_height", 6f).AsSingle();
    public static int GroupHeadingFontSize => GameTheme.Config.GetValue("rider_lab", "group_heading_font_size", 12).AsInt32();
    public static float CatalogRowHeight => GameTheme.Config.GetValue("rider_lab", "catalog_row_height", 44f).AsSingle();
    public static int CatalogRowSeparation => GameTheme.Config.GetValue("rider_lab", "catalog_row_separation", 12).AsInt32();
    public static int RowTextSeparation => GameTheme.Config.GetValue("rider_lab", "row_text_separation", 1).AsInt32();
    public static int WeaponNameFontSize => GameTheme.Config.GetValue("rider_lab", "weapon_name_font_size", 13).AsInt32();
    public static int WeaponStatsFontSize => GameTheme.Config.GetValue("rider_lab", "weapon_stats_font_size", 11).AsInt32();
    public static float TileSize => GameTheme.Config.GetValue("rider_lab", "tile_size", 40f).AsSingle();
    public static float NeedWMargins => GameTheme.Config.GetValue("rider_lab", "need_w_margins", 24f).AsSingle();
    public static float NeedWScrollbar => GameTheme.Config.GetValue("rider_lab", "need_w_scrollbar", 14f).AsSingle();
    public static float NeedWTrailingSlack => GameTheme.Config.GetValue("rider_lab", "need_w_trailing_slack", 4f).AsSingle();
    public static int FittedRowSeparation => GameTheme.Config.GetValue("rider_lab", "fitted_row_separation", 7).AsInt32();
    public static float GroupButtonWidth => GameTheme.Config.GetValue("rider_lab", "group_button_width", 38f).AsSingle();
    public static int GroupButtonFontSize => GameTheme.Config.GetValue("rider_lab", "group_button_font_size", 12).AsInt32();
    public static int TileFrameFontSize => GameTheme.Config.GetValue("rider_lab", "tile_frame_font_size", 12).AsInt32();
    public static int SlotHeadFontSize => GameTheme.Config.GetValue("rider_lab", "slot_head_font_size", 13).AsInt32();
    public static float SlotPanelMinWidth => GameTheme.Config.GetValue("rider_lab", "slot_panel_min_width", 215f).AsSingle();
    public static float SlotPanelMinHeight => GameTheme.Config.GetValue("rider_lab", "slot_panel_min_height", 64f).AsSingle();
    public static int SlotPanelMarginSide => GameTheme.Config.GetValue("rider_lab", "slot_panel_margin_side", 12).AsInt32();
    public static int SlotPanelMarginVertical => GameTheme.Config.GetValue("rider_lab", "slot_panel_margin_vertical", 10).AsInt32();
    public static int SlotListSeparation => GameTheme.Config.GetValue("rider_lab", "slot_list_separation", 4).AsInt32();
    public static int StatusSeparation => GameTheme.Config.GetValue("rider_lab", "status_separation", 2).AsInt32();
    public static int StatusFontSize => GameTheme.Config.GetValue("rider_lab", "status_font_size", 15).AsInt32();
    public static int ButtonRowSeparation => GameTheme.Config.GetValue("rider_lab", "button_row_separation", 12).AsInt32();
    public static int DeployFontSize => GameTheme.Config.GetValue("rider_lab", "deploy_font_size", 18).AsInt32();
    public static float SelectorPanelExtraMargin => GameTheme.Config.GetValue("rider_lab", "selector_panel_extra_margin", 8f).AsSingle();
    public static int ButtonPaddingSide => GameTheme.Config.GetValue("rider_lab", "button_padding_side", 18).AsInt32();
    public static int ButtonPaddingVertical => GameTheme.Config.GetValue("rider_lab", "button_padding_vertical", 11).AsInt32();
    public static int LabPanelMarginSide => GameTheme.Config.GetValue("rider_lab", "lab_panel_margin_side", 6).AsInt32();
    public static int LabPanelMarginTop => GameTheme.Config.GetValue("rider_lab", "lab_panel_margin_top", 5).AsInt32();
    public static int LabPanelMarginBottom => GameTheme.Config.GetValue("rider_lab", "lab_panel_margin_bottom", 5).AsInt32();
    public static int SelectorSeparation => GameTheme.Config.GetValue("rider_lab", "selector_separation", 8).AsInt32();
    public static float SelectorRoleGap => GameTheme.Config.GetValue("rider_lab", "selector_role_gap", 22f).AsSingle();
    public static float SelectorNameWidth => GameTheme.Config.GetValue("rider_lab", "selector_name_width", 170f).AsSingle();
    public static int SelectorFontSize => GameTheme.Config.GetValue("rider_lab", "selector_font_size", 18).AsInt32();
    public static int EmptySlotFontSize => GameTheme.Config.GetValue("rider_lab", "empty_slot_font_size", 12).AsInt32();
    public static int FittedRowMarginSide => GameTheme.Config.GetValue("rider_lab", "fitted_row_margin_side", 5).AsInt32();
    public static int FittedRowMarginTop => GameTheme.Config.GetValue("rider_lab", "fitted_row_margin_top", 4).AsInt32();
    public static int FittedRowMarginBottom => GameTheme.Config.GetValue("rider_lab", "fitted_row_margin_bottom", 4).AsInt32();
    public static float IconArtCenter => GameTheme.Config.GetValue("rider_lab", "icon_art_center", 24f).AsSingle();
    public static float IconArtScaleX => GameTheme.Config.GetValue("rider_lab", "icon_art_scale_x", 0.82f).AsSingle();
    public static float IconArtTop => GameTheme.Config.GetValue("rider_lab", "icon_art_top", 1f).AsSingle();
    public static float IconArtScaleY => GameTheme.Config.GetValue("rider_lab", "icon_art_scale_y", 0.68f).AsSingle();
    public static int EquipmentSeparation => GameTheme.Config.GetValue("rider_lab", "equipment_separation", 4).AsInt32();
    public static Color PaperdollAreaConnectorLineColor =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_connector_line_color", new Color(0.5f, 0.58f, 0.66f, 0.5f)).AsColor();
    public static Color PaperdollAreaAnchorDotColor =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_anchor_dot_color", new Color(0.95f, 0.8f, 0.45f, 0.9f)).AsColor();
    public static float PaperdollAreaStackGap => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_stack_gap", 40f).AsSingle();
    public static float PaperdollAreaStackGapSpread =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_stack_gap_spread", 24f).AsSingle();
    public static float PaperdollAreaMinStackGap =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_min_stack_gap", 12f).AsSingle();
    public static float PaperdollAreaMinLivePanelAreaHeight =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_min_live_panel_area_height", 60f).AsSingle();
    public static float PaperdollAreaTwoRowPanelHeight => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_two_row_panel_height", 142f).AsSingle();
    public static float PaperdollAreaOneRowPanelHeight => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_one_row_panel_height", 89f).AsSingle();
    public static float PaperdollAreaPaperdollRowPitch => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_paperdoll_row_pitch", 48f).AsSingle();
    public static float PaperdollAreaPaperdollRowGap => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_paperdoll_row_gap", 4f).AsSingle();
    public static float PaperdollAreaMinScrollHeight => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_min_scroll_height", 20f).AsSingle();
    public static float PaperdollAreaOneRowPanelOverhead => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_one_row_panel_overhead", 42f).AsSingle();
    public static float PaperdollAreaNearCenterDistance => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_near_center_distance", 40f).AsSingle();
    public static float PaperdollAreaPanelOutwardClearance => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_panel_outward_clearance", 14f).AsSingle();
    public static float PaperdollAreaDirectionComponentEpsilon =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_direction_component_epsilon", 0.02f).AsSingle();
    public static float PaperdollAreaFallbackDirectionLengthSquared =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_fallback_direction_length_squared", 0.001f).AsSingle();
    public static int PaperdollAreaSeparationPasses => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_separation_passes", 8).AsInt32();
    public static float PaperdollAreaPairSeparationPadding => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_pair_separation_padding", 6f).AsSingle();
    public static float PaperdollAreaLevelPairGap => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_level_pair_gap", 12f).AsSingle();
    public static float PaperdollAreaDrawMinWidth => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_draw_min_width", 10f).AsSingle();
    public static float PaperdollAreaConnectorLineWidth => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_connector_line_width", 2f).AsSingle();
    public static float PaperdollAreaAnchorDotRadius => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_anchor_dot_radius", 3.5f).AsSingle();
    public static float PaperdollAreaRectEdgeEpsilon => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_rect_edge_epsilon", 0.001f).AsSingle();
    public static float PaperdollAreaSpreadReferenceWidth =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_spread_reference_width", 800f).AsSingle();
    public static float PaperdollAreaSpreadReferenceHeight =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_spread_reference_height", 700f).AsSingle();
    public static float PaperdollAreaSpreadMax => GameTheme.Config.GetValue("rider_lab", "paperdoll_area_spread_max", 0.5f).AsSingle();
    public static float PaperdollAreaSpreadEdgeMargin =>
      GameTheme.Config.GetValue("rider_lab", "paperdoll_area_spread_edge_margin", 8f).AsSingle();
  }
}
