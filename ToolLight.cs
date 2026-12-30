using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Tool glow

    // The glow at the end of a mining tool while its beam is on: yellow for the usual digging,
    // and red for the specialist's. The game gives a Duplicant or a rover a beam of its own for
    // each kind of work, carried where the tool is and switched on only while it is in use.
    public static class ToolLights
    {
        public static void Add(GameObject owner)
        {
            foreach (var beams in owner.GetComponentsInChildren<KBatchedAnimEventToggler>(true))
            {
                foreach (KBatchedAnimEventToggler.Entry beam in beams.entries)
                {
                    if (beam.context == "dig")
                    {
                        Add(owner, beam.controller, LightStyle.Yellow);
                    }
                    else if (beam.context == "specialistdig")
                    {
                        Add(owner, beam.controller, LightStyle.Red);
                    }
                }
            }
        }

        private static void Add(GameObject owner, KBatchedAnimController beam, Color colour)
        {
            // Very dim, so that the glow and a hat together do not make a tile well lit.
            StateLight.Add(owner, () => beam.gameObject.activeInHierarchy ? colour : Color.clear)
                .Restyle(lamp => lamp.Lux = LightStyle.VeryDim)
                .Track(() => beam.transform.GetPosition());
        }
    }

    [HarmonyPatch(typeof(MinionIdentity), "OnSpawn")]
    public static class MinionIdentity_OnSpawn_Patch
    {
        public static void Postfix(MinionIdentity __instance)
        {
            // Duplicants shown on the start and printing pod screens have no skills, and are
            // not in a colony.
            if (__instance.GetComponent<MinionResume>() != null)
            {
                ToolLights.Add(__instance.gameObject);
            }
        }
    }

    // The Rover and the Biobot.
    [HarmonyPatch(typeof(BaseRoverConfig), nameof(BaseRoverConfig.OnSpawn))]
    public static class BaseRoverConfig_OnSpawn_ToolPatch
    {
        public static void Postfix(GameObject inst)
        {
            ToolLights.Add(inst);
        }
    }

    #endregion
}
