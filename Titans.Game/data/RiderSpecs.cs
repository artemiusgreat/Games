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

  // Phase 3b: the riders of one house - a camp's guards
  // are mustered from its own house (a rogue camp takes
  // anyone, so it uses the whole roster instead).
  public static RiderSpec[] OfHouse(House house)
  {
    var list = new List<RiderSpec>();
    foreach (var s in AvailableRiders)
    {
      if (s.House == house)
      {
        list.Add(s);
      }
    }

    return list.ToArray();
  }

  // Lab flavour stories (owner, 2026-12-12): one short
  // made-up history per rider, shown under the rider's
  // name in place of the old instruction paragraph.
  public static string StoryFor(RiderId id) =>
    Stories.TryGetValue(id, out var story) ? story : "";

  private static readonly Dictionary<RiderId, string> Stories = new()
  {
    [RiderId.Enyo] =
      "Built for the Harpies' hit-and-run contracts, Enyo trades heavy plating for speed, jump jets, and a pilot's nerve. "
      + "Freelancers who earn her house's trust get a rider that arrives from above, finishes fast, and is gone before an outpost can answer. "
      + "If you like choosing the moment of the fight, she is your opening move.",
    [RiderId.Hector] =
      "Hector is the Hounds' wall on legs, a hundred tons of patience built to hold a gate while lighter riders do the running. "
      + "His crews swear he has never left a contract early, even when the pay was thin and the odds were worse. "
      + "Take him when the job says stand here, and mean it.",
    [RiderId.Prometheus] =
      "The lightest rider on the roster, Prometheus belongs to the Shadows and to no one else for long. "
      + "His jump jets let him cross ground other riders have to fight through, which makes him a favourite for quiet work around hostile outposts. "
      + "He will not win a slugging match, but he rarely has to fight one.",
    [RiderId.Medea] =
      "Medea is what the Harpies send when a contract needs both grace and consequences. "
      + "At eighty-five tons she carries enough armour to stay in the fight and enough speed to leave it on her own terms. "
      + "Pilots who keep their reputation clean with her house find her loyal, precise, and quietly unforgiving.",
    [RiderId.Demeter] =
      "Demeter does not hurry. The Dragons built her to outlast sieges, bad weather, and worse employers, "
      + "and her hundred-ton frame shrugs off punishment that would cripple lighter riders. "
      + "If a freelance contract looks too dangerous for anyone else, that is usually the one she was made for.",
    [RiderId.Theseus] =
      "Theseus earned his name the Hounds' way, by going into places other riders would not and coming back with the contract done. "
      + "He is heavy enough to brawl, quick enough to reposition, and steady under fire when an outpost turns hostile. "
      + "A reliable choice for pilots who want one rider for almost any job.",
    [RiderId.Hermes] =
      "Hermes is the Scorpions' messenger, and the message is usually bad news delivered at speed. "
      + "He favours short contracts, fast strikes, and exits planned before the first shot is fired. "
      + "Keep your standing with his house in good shape and he will get you in, get you paid, and get you out.",
    [RiderId.Hades] =
      "Do not let the name fool you into expecting drama. Hades is a cold, methodical Dragons rider built for night work, "
      + "ambushes, and contracts where nobody is meant to know you were there. "
      + "He hits hard for his weight, then goes quiet again while the outpost is still guessing.",
    [RiderId.Ares] =
      "Ares is the Scorpions' answer to subtlety, which is to say he is not subtle at all. "
      + "Eighty-five tons of direct firepower, he is hired when a house wants a rival outpost reminded who holds the contract board. "
      + "Bring him when negotiation has failed and reputation needs a louder voice.",
    [RiderId.Amadeus] =
      "Amadeus fights like he is conducting something, every salvo timed, every step placed. "
      + "The Shadows prize him for long contracts where discipline matters more than daring, and his ninety-ton frame can anchor a line or lead a push. "
      + "Expensive to run, worth every credit when the plan has to hold.",
  };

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
            (PartId.PodL, new[] { WeaponId.Lrm }),                                     // 10/10t
            (PartId.PodR, new[] { WeaponId.Lrm }),                                     // 10/10t
        },
    [RiderId.Theseus] = new[]
      {
            (PartId.ArmL, new[] { WeaponId.Autocannon, WeaponId.Autocannon }), // 24/24t
            (PartId.ArmR, new[] { WeaponId.Autocannon, WeaponId.Autocannon }), // 24/24t
            (PartId.Torso, new[] { WeaponId.Ppc, WeaponId.LargeLaser, WeaponId.MediumLaser, WeaponId.SmallLaser, WeaponId.SmallLaser }), // 19/19t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Srm }),                              // 14/14t
            (PartId.PodR, new[] { WeaponId.Lrm, WeaponId.Srm }),                              // 14/14t
        },
    [RiderId.Amadeus] = new[]
      {
            (PartId.ArmL, new[] { WeaponId.HeavyCannon, WeaponId.MachineGun, WeaponId.MachineGun }),   // 20/20t
            (PartId.ArmR, new[] { WeaponId.HeavyCannon, WeaponId.MachineGun, WeaponId.MachineGun }),   // 20/20t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Srm }),                                   // 14/15t
            (PartId.PodR, new[] { WeaponId.Lrm, WeaponId.Srm }),                                   // 14/15t
            (PartId.GunL, new[] { WeaponId.LargeLaser, WeaponId.LargeLaser }),                     // 10/10t
            (PartId.GunR, new[] { WeaponId.LargeLaser, WeaponId.LargeLaser }),                     // 10/10t
        },
    [RiderId.Hades] = new[]
      {
            (PartId.ArmL, new[] { WeaponId.HeavyCannon, WeaponId.MachineGun, WeaponId.MachineGun }),   // 20/20t
            (PartId.ArmR, new[] { WeaponId.HeavyCannon, WeaponId.MachineGun, WeaponId.MachineGun }),   // 20/20t
            (PartId.Torso, new[] { WeaponId.Ppc, WeaponId.LargeLaser }),                           // 14/15t
            (PartId.PodL, new[] { WeaponId.Lrm }),                                   // 10/10t
            (PartId.PodR, new[] { WeaponId.Lrm }),                                   // 10/10t
        },
    [RiderId.Ares] = new[]
      {
            (PartId.ArmL, new[] { WeaponId.Ppc, WeaponId.LargeLaser }), // 14/14t
            (PartId.ArmR, new[] { WeaponId.Ppc, WeaponId.LargeLaser }), // 14/14t
            (PartId.PodL, new[] { WeaponId.Lrm, WeaponId.Srm }),             // 14/14t
            (PartId.PodR, new[] { WeaponId.Lrm, WeaponId.Srm }),             // 14/14t
            (PartId.GunL, new[] { WeaponId.Autocannon, WeaponId.MachineGun }), // 14/14t
            (PartId.GunR, new[] { WeaponId.Autocannon, WeaponId.MachineGun }), // 14/14t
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
