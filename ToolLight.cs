using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Tool glow

    // The glow at the end of a Duplicant's mining tool while its beam is on: yellow for the
    // usual digging, and red for the specialist's. The game gives each kind of work a beam of
    // its own, carried at the Duplicant's hand and switched on only while it is in use.
    [HarmonyPatch(typeof(MinionIdentity), "OnSpawn")]
    public static class MinionIdentity_OnSpawn_Patch
    {
        public static void Postfix(MinionIdentity __instance)
        {
            // Duplicants shown on the start and printing pod screens have no skills, and are
            // not in a colony.
            if (__instance.GetComponent<MinionResume>() == null)
            {
                return;
            }

            foreach (var beams in
                __instance.GetComponentsInChildren<KBatchedAnimEventToggler>(true))
            {
                foreach (KBatchedAnimEventToggler.Entry beam in beams.entries)
                {
                    if (beam.context == "dig")
                    {
                        Add(__instance.gameObject, beam.controller, LightStyle.Yellow);
                    }
                    else if (beam.context == "specialistdig")
                    {
                        Add(__instance.gameObject, beam.controller, LightStyle.Red);
                    }
                }
            }
        }

        private static void Add(GameObject duplicant, KBatchedAnimController beam, Color colour)
        {
            // Very dim, so that the glow and a hat together do not make a tile well lit.
            StateLight.Add(duplicant,
                () => beam.gameObject.activeInHierarchy ? colour : Color.clear)
                .Restyle(lamp => lamp.Lux = LightStyle.VeryDim)
                .Track(() => beam.transform.GetPosition());
        }
    }

    #endregion
}
