namespace Titans.Definitions;

public sealed class SlotDef
{
  public PartId Id { get; set; } // matches the breakable-parts id
  public string Display { get; set; }
  public WeaponSlotType Type { get; set; }
  public float MaxWeight { get; set; } // tons
}
