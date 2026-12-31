using System;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Radbolts

    // Places are in tiles from the origin of the art.
    public static class RadiationLights
    {
        // The Radbolt Generator's gauge, of how near its next radbolt is, is lit on the globe that
        // the radbolt gathers in: just above the gauge, and on the globe however the building is
        // turned.
        public static void LightGenerator(GameObject owner, KBatchedAnimController anim)
        {
            var store = owner.GetComponent<HighEnergyParticleStorage>();
            StateLight.Add(owner, () => store.Particles > 0f ? LightStyle.Yellow : Color.clear)
                .Pin(new Vector2(0f, 1.15f));
        }

        // The Radbolt Reflector and Joint Plates hold a radbolt for a moment before sending it on,
        // while the ring that it came in by glows.
        public static Action<GameObject, KBatchedAnimController> Redirector(Vector2 ring)
        {
            return (owner, anim) =>
            {
                var store = owner.GetComponent<HighEnergyParticleStorage>();
                StateLight.Add(owner, () => store.Particles > 0f ? LightStyle.Green : Color.clear)
                    .Pin(ring);
            };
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
