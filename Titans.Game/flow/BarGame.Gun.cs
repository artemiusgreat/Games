using Godot;

namespace Titans;

// Handgun in the bar (owner, 2027-01-01) - phase 3
// fills this in; phase 2 keeps the hooks compiling.
public partial class BarGame : Control
{
  private void BuildGun()
  {
    // Phase 3 attaches the handgun model here.
    Dbg.Print($"BARGAME gun hook player={this.Player != null}");
  }

  private void ToggleGun()
  {
    this.Player.GunDrawn = !this.Player.GunDrawn;
  }

  private void Shoot()
  {
    // Phase 3 fires the handgun here.
    Dbg.Print($"BARGAME shoot hook drawn={this.Player.GunDrawn}");
  }
}
