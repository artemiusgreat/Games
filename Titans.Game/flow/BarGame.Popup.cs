using Godot;
using Titans.Definitions;

namespace Titans;

// NPC mission popup (owner, 2027-01-01): Freelancer-
// style offer - patron, pitch, contract terms - styled
// with the flow panels. Accepting a new mission while
// the active one is unfinished drops reputation with
// the active employer by the gain completing it would
// have given (owner's rule), then signs the new one.
public partial class BarGame : Control
{
  private void OpenPopup(int npcIndex)
  {
    this.PopupNpc = npcIndex;
    var npc = this.Npcs[npcIndex];
    this.PopupTitle.Text = npc.Name;
    if (npc.Mission < 0)
    {
      this.PopupBody.Text = npc.Name == "Bartender"
        ? $"Welcome to {this.OutpostName}. Repair is on the house while you are welcome here. " +
          "The visitors at the counter talk contracts - hear them out before you sign anything."
        : "No work from me today, rider. Ask at the counter.";
      this.PopupAccept.Visible = false;
    }
    else
    {
      var planet = MissionCatalog.Planets[npc.Planet];
      var m = planet.Missions[npc.Mission];
      var active = WorldConfig.SelectedMission;
      string warning = "";
      if (active != null && active != m)
      {
        int penalty = ReputationMath.ContractGain(active.Threat);
        warning = $"\n\nWarning: your active contract ({active.Name}) is unfinished. " +
          $"Accepting this drops your standing with {active.House} by {penalty}.";
      }
      this.PopupBody.Text =
        $"\"{m.Pitch}\"\n\nMission: {m.Name}\nType: {m.Type}\nTerrain: {m.Biome}\n" +
        $"Employer: {m.Employer}\nPayment: {m.Payment:N0} credits\nThreat: {FlowUi.ThreatPips(m.Threat)}\n\n" +
        $"{m.Site} - {m.Briefing}{warning}";
      this.PopupAccept.Visible = true;
      bool canSign = StoryProgress.CanSign(npc.Planet, npc.Mission);
      this.PopupAccept.Text = (active == m, canSign) switch
      {
        (true, _) => "Signed",
        (false, true) => "Accept",
        _ => "Completed",
      };
      this.PopupAccept.Disabled = active == m || !canSign;
    }
    this.Popup.Visible = true;
    Input.MouseMode = Input.MouseModeEnum.Visible;
    Dbg.Print($"BARGAME popup npc={npc.Name} mission={npc.Mission}");
  }

  private void ClosePopup()
  {
    this.Popup.Visible = false;
    this.PopupNpc = -1;
    Input.MouseMode = Input.MouseModeEnum.Captured;
  }

  private void AcceptPopupMission()
  {
    if (this.PopupNpc < 0)
    {
      return;
    }
    var npc = this.Npcs[this.PopupNpc];
    if (npc.Mission < 0 || !StoryProgress.CanSign(npc.Planet, npc.Mission))
    {
      return;
    }
    var planet = MissionCatalog.Planets[npc.Planet];
    var mission = planet.Missions[npc.Mission];
    var active = WorldConfig.SelectedMission;
    if (active != null && active != mission)
    {
      // Abandoning the active contract for a new one:
      // standing drops by the gain completing it would
      // have given (owner, 2027-01-01), applied now.
      Reputation.ApplyAbandonPenalty(active.House, active.Threat);
    }
    FlowMain.PlanetIndex = npc.Planet;
    FlowMain.MissionIndex = npc.Mission;
    WorldConfig.SelectedMission = mission;
    this.Music?.Stop();
    Input.MouseMode = Input.MouseModeEnum.Visible;
    FlowMain.StartScreen = FlowMain.FlowScreen.StoryTeam;
    Dbg.Print($"BARGAME accepted {mission.Name}, leaving to team screen");
    this.GetTree().Paused = false;
    this.GetTree().ChangeSceneToFile(Paths.FlowScene);
  }
}
