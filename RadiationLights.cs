using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Radbolts

    // The Radbolt Reflector and Joint Plates hold a radbolt for a moment before sending it on, while
    // the ring that it came in by glows. Places are in tiles from the origin of the art.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_Redirector_Patch
    {
        private static readonly Dictionary<string, Vector2> Rings = new Dictionary<string, Vector2>
        {
            { HighEnergyParticleRedirectorConfig.ID, new Vector2(0f, 0.57f) },
            { HEPBridgeTileConfig.ID, new Vector2(0.48f, 0.51f) },
            // Sanchozz's Insulated Radbolt Joint Plate, in either of its two styles of art.
            { "HighEnergyParticleWallBridgeRedirector", new Vector2(-1f, 0.5f) },
        };

        public static void Postfix(BuildingComplete __instance)
        {
            if (!Rings.TryGetValue(__instance.PrefabID().Name, out Vector2 ring))
            {
                return;
            }

            var store = __instance.GetComponent<HighEnergyParticleStorage>();
            StateLight.Add(__instance.gameObject,
                    () => store.Particles > 0f ? LightStyle.Green : Color.clear)
                .Pin(ring);
        }
    }

    // A radbolt in flight is a ball of light, though the game gives it none.
    [HarmonyPatch(typeof(HighEnergyParticle), "OnSpawn")]
    public static class HighEnergyParticle_OnSpawn_Patch
    {
        public static void Postfix(HighEnergyParticle __instance)
        {
            StateLight.Add(__instance.gameObject, () => LightStyle.BlueWhite);
        }
    }

    #endregion
}
