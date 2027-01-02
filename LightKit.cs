using System;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Setting up lights

    /// <summary>The Light2Ds that gauges, indicators and lamps are made of.</summary>
    public static class LightKit
    {
        /// <summary>
        /// The falloff rate that marks a point lamp's spreading light. It rounds as 2 does, and no
        /// light of the game's has it.
        /// </summary>
        public const float PointFalloffRate = 2.0625f;

        /// <summary>
        /// Makes a light the rays and colour of a point lamp, which give no light. A colour that
        /// takes away is kept close to the lamp, so its rays are on a light of their own.
        /// </summary>
        public static void AsGlow(Light2D light, bool rays)
        {
            light.Lux = 0;
            if (rays)
            {
                light.Range = 2f;
                light.FalloffRate = 2f;
                light.drawOverlay = true;
            }
        }

        /// <summary>Lights the tiles about a point lamp, drawing nothing.</summary>
        public static void AsSpread(Light2D light, int lux)
        {
            Configure(light, LightStyle.NoGlow);
            light.Lux = lux;
            light.Range = 2f;
            light.FalloffRate = PointFalloffRate;
        }

        /// <param name="halved">Half the brightness.</param>
        public static void Configure(Light2D light, Color colour, bool halved = false)
        {
            light.shape = LightShape.Circle;
            light.Range = LightStyle.Range;
            light.Lux = halved ? LightStyle.VeryDim / 2 : LightStyle.VeryDim;
            light.Color = colour;
            // The overlay is what draws the rays.
            light.drawOverlay = false;
            light.IntensityAnimation = LightStyle.Chosen.GaugeColourStrength;
        }

        /// <summary>Makes a disabled light at the base of the given object.</summary>
        public static Light2D CreateLight(Transform parent)
        {
            var child = new GameObject("GaugeLight");
            // Inactive until the light is disabled, so that it does not register with its defaults.
            child.SetActive(false);
            child.transform.SetParent(parent, worldPositionStays: false);
            var light = child.AddComponent<Light2D>();
            light.enabled = false;
            light.autoRespondToOperational = false;
            child.SetActive(true);
            return light;
        }

        /// <summary>Shines a light at a place, which is from the light's own object.</summary>
        public static void Shine(Light2D light, Vector2 place)
        {
            // Moving the glow is cheap, but a refresh is only needed on reaching another cell.
            // Light2D follows only the cell changes of its own object, not of one it is a child of.
            light.Offset = place;
            if (light.enabled
                && light.cachedCell == Grid.PosToCell(light.transform.GetPosition() + (Vector3)place))
            {
                return;
            }

            light.enabled = true;
            light.FullRefresh();
        }
    }

    #endregion

    #region Power to light by

    public static class PowerSupply
    {
        /// <summary>
        /// Gives whether a building that needs electricity has none, to be asked as often as needed.
        /// Peter Han's Airlock Door works on from a charge of its own when its circuit is dead, so
        /// it has none only once that has run out too.
        /// </summary>
        /// <param name="consumer">Null for a building that needs no electricity.</param>
        public static Func<bool> Lacking(EnergyConsumer consumer)
        {
            if (consumer == null)
            {
                return () => false;
            }

            Component airlock = consumer.GetComponent("AirlockDoor");
            if (airlock == null)
            {
                return () => !consumer.IsPowered;
            }

            var charge = Traverse.Create(airlock).Property<float>("EnergyAvailable");
            return () => !consumer.IsPowered && charge.Value <= 0f;
        }
    }

    #endregion

    #region Falloff of a point lamp

    // The game divides a light's lux by round(falloffRate * max(distance, 1)), which gives a
    // light's own tile no more than the tiles beside it. A point lamp's own tile is given its full
    // lux.
    [HarmonyPatch(typeof(LightGridManager.LightGridEmitter), "ComputeFalloff")]
    public static class LightGridEmitter_ComputeFalloff_Patch
    {
        public static void Postfix(
            int cell, LightGridManager.LightGridEmitter.State ___state, ref int __result)
        {
            if (cell == ___state.origin && ___state.falloffRate == LightKit.PointFalloffRate)
            {
                __result = 1;
            }
        }
    }

    #endregion
}
