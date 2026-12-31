using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Automation

    // The Signal Switch draws its indicator itself: one bloom sprite when on, another when off.
    [HarmonyPatch(typeof(LogicSwitch), "OnSpawn")]
    public static class LogicSwitch_OnSpawn_Patch
    {
        public static void Postfix(LogicSwitch __instance)
        {
            var controller = __instance.GetComponent<KBatchedAnimController>();
            var lights = __instance.gameObject.AddOrGet<GaugeLights>();
            lights.Add(controller, "light_bloom", level => LightStyle.Green, point: true);
            lights.Add(controller, "light_bloom_red", level => LightStyle.Red, point: true);
        }
    }

    // Automation sensors are Switches, and most have a red and green indicator.
    [HarmonyPatch(typeof(Switch), "OnSpawn")]
    public static class Switch_OnSpawn_Patch
    {
        // What the art of the various sensors calls the indicator. The gas and liquid pressure
        // sensors have none of these, and their rays stay where the light is.
        private static readonly string[] Indicators = { "blink_light", "glow_bloom", "light_bloom" };

        public static void Postfix(Switch __instance)
        {
            // Power switches and other non-sensors are left alone, as are the Signal Switch and
            // Signal Counter, which are lit elsewhere. A Light Sensor would detect its own light,
            // and the Atmo and Hydro Sensors are plain dials.
            if (__instance is CircuitSwitch
                || __instance is Gantry
                || __instance is LogicCounter
                || __instance is LogicHammer
                || __instance is LogicLightSensor
                || __instance is LogicPressureSensor
                || __instance is LogicSwitch
                || __instance is ObjectDispenser)
            {
                return;
            }

            // Robots are lit as they spawn, whether or not a mod has given them a switch.
            if (RobotLights.Lights(__instance.PrefabID()))
            {
                return;
            }

            StateLight light = StateLight.Add(
                    __instance.gameObject, () => __instance.IsSwitchedOn, 0.5f)
                .Point();
            var build = __instance.GetComponent<KBatchedAnimController>().AnimFiles[0].GetData().build;
            string indicator = Indicators.FirstOrDefault(
                name => build.GetSymbol(new KAnimHashedString(name)) != null);
            if (indicator != null)
            {
                light.Follow(indicator);
            }
        }
    }

    [HarmonyPatch(typeof(LogicAlarm), "OnSpawn")]
    public static class LogicAlarm_OnSpawn_Patch
    {
        private static readonly AccessTools.FieldRef<LogicAlarm, bool> WasOn =
            AccessTools.FieldRefAccess<LogicAlarm, bool>("wasOn");

        public static void Postfix(LogicAlarm __instance)
        {
            StateLight.Add(__instance.gameObject, () => WasOn(__instance), 0.5f)
                .Point()
                .Follow("light_bloom");
        }
    }

    // The Ribbon Reader and Writer each have a lamp for their one-bit signal, and a row of four for
    // the bits of their ribbon, which are only drawn once connected.
    public static class RibbonLights
    {
        public static void Add(GameObject owner, string lamp, Func<int> signal, Func<int, bool> isBitSet)
        {
            var anim = owner.GetComponent<KBatchedAnimController>();
            bool IsDrawn(string symbol)
            {
                anim.GetSymbolLocalTransform(symbol, out bool drawn);
                return drawn;
            }

            Color LampColour()
            {
                if (!IsDrawn(lamp))
                {
                    return Color.clear;
                }

                return LogicCircuitNetwork.IsBitActive(0, signal()) ? LightStyle.Green : LightStyle.Red;
            }

            // The four are too close together for a light each, so they share one.
            Color RowColour()
            {
                if (!IsDrawn("bit2_bloom"))
                {
                    return Color.clear;
                }

                int set = Enumerable.Range(0, 4).Count(isBitSet);
                return set == 4 ? LightStyle.Green : set == 0 ? LightStyle.Red : LightStyle.Yellow;
            }

            StateLight.Add(owner, LampColour).Point().Follow(lamp);
            StateLight.Add(owner, RowColour).Point().Follow("bit2_bloom");
        }
    }

    [HarmonyPatch(typeof(LogicRibbonReader), "OnSpawn")]
    public static class LogicRibbonReader_OnSpawn_Patch
    {
        public static void Postfix(LogicRibbonReader __instance)
        {
            RibbonLights.Add(__instance.gameObject, "output_light_bloom",
                __instance.GetOutputValue, __instance.IsBitActive);
        }
    }

    [HarmonyPatch(typeof(LogicRibbonWriter), "OnSpawn")]
    public static class LogicRibbonWriter_OnSpawn_Patch
    {
        public static void Postfix(LogicRibbonWriter __instance)
        {
            RibbonLights.Add(__instance.gameObject, "input_light_bloom",
                __instance.GetInputValue, __instance.IsBitActive);
        }
    }

    // Each of the Programmable Pixel Pack's four pixels fills a tile, which is lit in the colour
    // that the pixel is showing.
    [HarmonyPatch(typeof(PixelPack), "OnSpawn")]
    public static class PixelPack_OnSpawn_Patch
    {
        public static void Postfix(PixelPack __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            var ports = __instance.GetComponent<LogicPorts>();

            for (int i = 0; i < 4; i++)
            {
                int pixel = i;
                Color PixelColour()
                {
                    if (anim.currentAnim != "on_pre" && anim.currentAnim != "on")
                    {
                        return Color.clear;
                    }

                    // A wire of one bit drives all four pixels with its signal.
                    bool ribbon = ports.GetConnectedWireBitDepth(PixelPack.PORT_ID)
                        == LogicWire.BitDepth.FourBit;
                    PixelPack.ColorPair colours = __instance.colorSettings[pixel];
                    Color colour = LogicCircuitNetwork.IsBitActive(
                        ribbon ? pixel : 0, __instance.logicValue)
                        ? colours.activeColor
                        : colours.standbyColor;
                    // Black is one of the choices, and a black pixel gives no light.
                    return colour.maxColorComponent > 0f ? colour : Color.clear;
                }

                StateLight.Add(__instance.gameObject, PixelColour)
                    .Pin(new Vector2(pixel - 1.5f, 0.5f));
            }
        }
    }

    // The lamp on the tip of the Space Scanner's antenna, which the dish carries as it turns. The
    // art blinks it, and the light is steady.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_Scanner_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.Def.PrefabID != CometDetectorConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            Color TipColour()
            {
                anim.GetSymbolLocalTransform("light_blink", out bool drawn);
                return drawn ? LightStyle.Cyan : Color.clear;
            }

            StateLight.Add(__instance.gameObject, TipColour)
                .Point(new Vector2(0f, 4.3f))
                .Follow("light_blink");
        }
    }

    // The Duplicant Checkpoint's sign is at the top of the three cells it covers.
    [HarmonyPatch(typeof(Checkpoint), "OnSpawn")]
    public static class Checkpoint_OnSpawn_Patch
    {
        public static void Postfix(Checkpoint __instance)
        {
            StateLight.Add(__instance.gameObject, () => !__instance.RedLight, 2.5f);
        }
    }

    #endregion

    #region Suit docks and checkpoint

    // While a suit charges on an Atmo Suit Dock, a gauge runs across its belly, which shows a
    // warning there instead if it cannot charge. The dock's own gauge is lit with the others.
    // There is also a lamp on top, which turns green while the dock waits for a suit, and red
    // while its suit is in use.
    [HarmonyPatch(typeof(SuitLocker), "OnSpawn")]
    public static class SuitLocker_OnSpawn_Patch
    {
        public static void Postfix(SuitLocker __instance)
        {
            // The Jet and Lead Suit Docks have art of their own.
            if (__instance.PrefabID() != SuitLockerConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            Color GaugeColour()
            {
                // The charging gauge sweeps from red to yellow over and over, so a light that
                // followed its colours would pulse.
                if (anim.currentAnim == "charging_loop")
                {
                    return LightStyle.Orange;
                }

                return anim.currentAnim == "not_charging_loop" || anim.currentAnim == "no_o2_loop"
                    ? LightStyle.Red
                    : Color.clear;
            }

            StateLight.Add(__instance.gameObject, GaugeColour).Pin(new Vector2(0f, 1.52f));

            Color LampColour()
            {
                anim.GetSymbolLocalTransform("lamp_bloom", out bool lit);
                if (!lit)
                {
                    return Color.clear;
                }

                if (anim.currentAnim == "awaiting_suit")
                {
                    return LightStyle.Green;
                }

                return anim.currentAnim == "suit_in_use" ? LightStyle.Red : LightStyle.Yellow;
            }

            StateLight.Add(__instance.gameObject, LampColour).Point().Pin(new Vector2(0f, 2.67f));
        }
    }

    // Besides its gauges, the Jet Suit Dock has an arrow for each of the two tanks and a lamp on
    // top. The picture of a suit in the middle of the gauges is left dark: more light there, with
    // the game's bloom, washes out the gauges.
    [HarmonyPatch(typeof(JetSuitLocker), "OnSpawn")]
    public static class JetSuitLocker_OnSpawn_Patch
    {
        public static void Postfix(JetSuitLocker __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            GameObject dock = __instance.gameObject;

            // The arrows and the ring are given lux with no glow, as any glow washes their colours
            // out. An empty dock's arrows get none, as the lamp drops down beside them.
            foreach (string arrow in new[] { "petrol_no_bloom", "oxygen_no_bloom" })
            {
                StateLight.Add(dock, () => __instance.GetStoredOutfit() == null
                        ? Color.clear
                        : LightStyle.NoGlow)
                    .Restyle(light => light.Lux = LightStyle.VeryDim)
                    .Follow(arrow);
            }

            // The lamp is on the line between the dock's two tiles, so both are lit.
            StateLight.Add(dock, () => anim.currentAnim != "off", 0f)
                .Point(new Vector2(-0.25f, 3.81f), new Vector2(0.25f, 3.81f))
                .Follow("dock_light_bloom");

            // The orange of the chamber's floor, below a suit that is waiting, is between the two
            // tiles as well, and gets a light either side.
            foreach (float aside in new[] { -0.25f, 0.25f })
            {
                StateLight.Add(dock, () => __instance.GetStoredOutfit() == null
                        ? Color.clear
                        : LightStyle.Orange)
                    .Halve()
                    .Pin(new Vector2(aside, 2.25f));
            }
        }
    }

    // The Jet Suit Checkpoint's arrow is green while there is a suit to take, and red when not.
    [HarmonyPatch(typeof(SuitMarker), "OnSpawn")]
    public static class SuitMarker_OnSpawn_Patch
    {
        public static void Postfix(SuitMarker __instance)
        {
            // The other checkpoints have art of their own.
            if (__instance.PrefabID() != JetSuitMarkerConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            // The arrow is at the middle of the top four tiles, so each gets a light. They stay put
            // while the arrow sweeps, as moving with it would flicker.
            foreach (float aside in new[] { -0.25f, 0.25f })
            {
                foreach (float above in new[] { -0.25f, 0.25f })
                {
                    StateLight.Add(__instance.gameObject, () => anim.currentAnim != "no_suit", 0f,
                            LightStyle.Lime, LightStyle.DimRed)
                        .Halve()
                        .TakeAway(0.4f, offShare: 0.1f)
                        .Pin(new Vector2(-0.07f + aside, 3.13f + above));
                }
            }
        }
    }

    #endregion
}
