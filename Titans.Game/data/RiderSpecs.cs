using System.Collections.Generic;

namespace Titans.Definitions;

// Pure game data - no engine references. A rider spec is its tonnage
// plus the weapon slots the RiderLab can fill. Slot weight capacity is
// the rule that keeps a light rider from carrying a heavy rider's gun.

public static partial class RiderSpecs
{
  public static RiderSpec ById(RiderId id)
  {
    foreach (var s in AvailableRiders)
    {
      if (s.Id == id)
      {
        return s;
      }
    }

    return Enyo;
  }

  // Default fits (owner's rule: every slot filled) - pure
  // data, one row per rider: slot id -> weapon ids in fit
  // order. LoadoutState.DefaultFor builds any rider's factory
  // loadout from its row; there are no per-rider builder
  // methods and no id dispatch in the engine.
  public static readonly Dictionary<RiderId, (PartId Slot, WeaponId[] Weapons)[]> DefaultFits = new()
  {
    [RiderId.Enyo] = new[]
      {
            (PartId.ArmL, new[] { WeaponId.LargeLaser, WeaponId.LargeLaser }),                      // 10/10t
            (PartId.ArmR, new[] { WeaponId.LargeLaser, WeaponId.LargeLaser }),                      // 10/10t
            (PartId.Torso, new[] { WeaponId.Autocannon }),                                      // 12/13t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Lrm }),                                     // 20/21t
            (PartId.PodR, new[] { WeaponId.Lrm, WeaponId.Lrm }),                                     // 20/21t
        },
    [RiderId.Hector] = new[]
      {
            (PartId.ArmL, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.MediumLaser }),             // 17/18t
            (PartId.Gun, new[] { WeaponId.HeavyCannon, WeaponId.Autocannon }),                               // 28/30t
            (PartId.ArmR, new[] { WeaponId.LargeLaser, WeaponId.LargeLaser, WeaponId.MediumLaser }),     // 13/14t
            (PartId.Torso, new[] { WeaponId.Ppc }),                                            // 9/10t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Lrm, WeaponId.Srm, WeaponId.Srm }),                       // 28/28t
        },
    [RiderId.Prometheus] = new[]
      {
            (PartId.ArmL, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.LargeLaser, WeaponId.SmallLaser }), // 20/20t
            (PartId.ArmR, new[] { WeaponId.Ppc, WeaponId.Ppc, WeaponId.MediumLaser }),                        // 21/21t
            (PartId.Torso, new[] { WeaponId.Autocannon, WeaponId.MachineGun }),                         // 14/14t
            (PartId.PodL, new[] { WeaponId.Lrm }),                                               // 10/10t
        },
    [RiderId.Medea] = new[]
      {
            (PartId.Torso, new[] { WeaponId.Autocannon, WeaponId.Autocannon, WeaponId.MachineGun }),       // 26/26t
            (PartId.ArmR, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.LargeLaser, WeaponId.MediumLaser, WeaponId.SmallLaser, WeaponId.SmallLaser }),
              // 24/24t
            (PartId.ArmL, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.SmallLaser }),              // 15/15t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Lrm }),                                     // 20/20t
        },
    [RiderId.Demeter] = new[]
      {
            (PartId.ArmR, new[] { WeaponId.Autocannon, WeaponId.Autocannon, WeaponId.MachineGun, WeaponId.MachineGun }), // 28/28t
            (PartId.ArmL, new[] { WeaponId.Autocannon, WeaponId.Autocannon, WeaponId.MachineGun, WeaponId.MachineGun }), // 28/28t
            (PartId.Torso, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.LargeLaser, WeaponId.MediumLaser, WeaponId.SmallLaser, WeaponId.SmallLaser }),
              // 24/24t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Lrm }),                                     // 20/20t
        },
    [RiderId.Theseus] = new[]
      {
            (PartId.ArmR, new[] { WeaponId.Autocannon, WeaponId.Autocannon, WeaponId.MachineGun, WeaponId.MachineGun }), // 28/28t
            (PartId.ArmL, new[] { WeaponId.Autocannon, WeaponId.Autocannon }), // 24/24t
            (PartId.Torso, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.MediumLaser, WeaponId.SmallLaser, WeaponId.SmallLaser }), // 19/19t
            (PartId.PodR, new[] { WeaponId.Lrm, WeaponId.Lrm, WeaponId.Srm }),                              // 24/24t
        },
    [RiderId.Amadeus] = new[]
      {
            (PartId.ArmL, new[] { WeaponId.HeavyCannon, WeaponId.MachineGun, WeaponId.MachineGun }),   // 20/22t
            (PartId.ArmR, new[] { WeaponId.HeavyCannon, WeaponId.MachineGun, WeaponId.MachineGun }),   // 20/22t
            (PartId.Torso, new[] { WeaponId.Ppc, WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.SmallLaser }),     // 24/24t
            (PartId.PodR, new[] { WeaponId.Lrm, WeaponId.Lrm }),                                   // 20/22t
        },
    [RiderId.Hades] = new[]
      {
            (PartId.ArmR, new[] { WeaponId.HeavyCannon, WeaponId.Autocannon }),                           // 28/28t
            (PartId.ArmL, new[] { WeaponId.Ppc, WeaponId.LargeLaser }),                           // 14/14t
            (PartId.Torso, new[] { WeaponId.LargeLaser, WeaponId.LargeLaser, WeaponId.SmallLaser, WeaponId.SmallLaser }), // 12/12t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Lrm }),                                   // 20/21t
        },
    [RiderId.Ares] = new[]
      {
            (PartId.ArmR, new[] { WeaponId.Autocannon, WeaponId.Autocannon }),                     // 24/24t
            (PartId.ArmL, new[] { WeaponId.HeavyCannon, WeaponId.MachineGun, WeaponId.MachineGun }),    // 20/20t
            (PartId.Torso, new[] { WeaponId.Ppc, WeaponId.Ppc, WeaponId.MediumLaser }),                    // 21/21t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Lrm }),                                   // 20/20t
        },
    [RiderId.Apollo] = new[]
      {
            (PartId.ArmR, new[] { WeaponId.Autocannon, WeaponId.Autocannon, WeaponId.MachineGun }),      // 26/26t
            (PartId.ArmL, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.SmallLaser }),            // 15/16t
            (PartId.Torso, new[] { WeaponId.LargeLaser, WeaponId.LargeLaser, WeaponId.MediumLaser }),   // 13/13t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Srm }),                                   // 14/15t
        },
    [RiderId.Hermes] = new[]
      {
            (PartId.ArmR, new[] { WeaponId.HeavyCannon, WeaponId.MachineGun, WeaponId.MachineGun }),             // 20/24t
            (PartId.ArmL, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.SmallLaser }),              // 15/16t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Lrm }),                                     // 20/21t
            (PartId.Torso, new[] { WeaponId.LargeLaser, WeaponId.LargeLaser, WeaponId.MediumLaser, WeaponId.SmallLaser }), // 14/14t
        },
  };
}
