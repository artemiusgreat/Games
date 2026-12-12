namespace Titans.Definitions;

public sealed class SlotDef
{
  public PartId Id { get; set; } // matches the breakable-parts id
  public string Display { get; set; }
  public WeaponSlotType Type { get; set; }
  public float MaxWeight { get; set; } // tons
  // Anchor offset from the part's centre, in the torso
  // frame (owner, 2026-12-12): where the mount actually
  // sits on the model when the part centre is not it -
  // Hector's handguns are below his arm centres, his
  // waist cannons below the cannon housings' centre,
  // his missile rack is in his chest though the pod
  // part claims no mesh (its centre falls back to the
  // root). The lab dot and the muzzle both read this,
  // so they cannot disagree. Zero = the part centre.
  public float AnchorUp { get; set; }
  public float AnchorSide { get; set; } // + = rider's right
  public float AnchorForward { get; set; }
  public bool HasAnchorOffset => this.AnchorUp != 0f || this.AnchorSide != 0f || this.AnchorForward != 0f;
}
