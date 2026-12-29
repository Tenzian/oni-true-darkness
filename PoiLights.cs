using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TUNING;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Geysers and vents

    // An analysed geyser or vent carries a spinner with a green lamp, which becomes a green screen
    // while a Geotuner is tuning it. The art bobs the spinner about as the geyser erupts, and the
    // light goes with it. On the liquid geysers that takes it in and out of the tile above, which
    // flashes, so both tiles are then lit,
    // at no more than the brightest a tile can be and still count as very dim.
    [HarmonyPatch(typeof(Studyable), "OnSpawn")]
    public static class Studyable_OnSpawn_Patch
    {
        public static void Postfix(Studyable __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            KAnim.Anim rest = anim.GetAnim("inactive");
            if (rest == null || !GaugeLights.TryGetExtent(anim, __instance.meterTrackerSymbol,
                anim.GetTransformMatrix(), rest.firstFrameIdx, out Vector2 min, out Vector2 max))
            {
                return;
            }

            Color Colour()
            {
                return __instance.Studied ? LightStyle.Green : Color.clear;
            }

            // The box with the lamp or screen is at the bottom of the spinner.
            Vector2 origin = __instance.transform.GetPosition();
            var box = new Vector2((min.x + max.x) / 2f - origin.x, min.y + 0.35f - origin.y);
            float rise = Rise(anim, __instance.meterTrackerSymbol, (min.y + max.y) / 2f);
            bool crosses =
                Mathf.FloorToInt(origin.y + box.y) != Mathf.FloorToInt(origin.y + box.y + rise);

            bool Bobbing()
            {
                return crosses && anim.currentAnim != "inactive";
            }

            StateLight light = StateLight.Add(
                __instance.gameObject, () => Bobbing() ? Color.clear : Colour());
            light.SetPlaces(box, box);
            light.Follow(__instance.meterTrackerSymbol, above: 0.35f - (max.y - min.y) / 2f);

            if (!crosses)
            {
                return;
            }

            // One at each end of the spinner's travel.
            foreach (float up in new[] { 0f, rise })
            {
                Vector2 place = box + new Vector2(0f, up);
                StateLight.Add(__instance.gameObject, () => Bobbing() ? Colour() : Color.clear)
                    .Restyle(lamp => lamp.Lux =
                        Mathf.Min(lamp.Lux, DUPLICANTSTATS.STANDARD.Light.LOW_LIGHT - 1))
                    .SetPlaces(place, place);
            }
        }

        /// <returns>How far above its resting height an eruption takes the spinner.</returns>
        private static float Rise(KBatchedAnimController anim, string tracker, float rest)
        {
            float rise = 0f;
            KAnim.Anim erupt = anim.GetAnim("erupt");
            if (erupt == null)
            {
                return rise;
            }

            for (int i = erupt.firstFrameIdx; i < erupt.firstFrameIdx + erupt.numFrames; i++)
            {
                if (GaugeLights.TryGetExtent(anim, tracker, anim.GetTransformMatrix(), i,
                    out Vector2 min, out Vector2 max))
                {
                    rise = Mathf.Max(rise, (min.y + max.y) / 2f - rest);
                }
            }

            return rise;
        }
    }

    #endregion

    #region Gravitas screens

    // The blue screens of Gravitas objects. They are found by their art, which takes in the copies
    // that the "POIs Now Included" mod lets the player build, as those have none of the originals'
    // components.
    [HarmonyPatch(typeof(KBatchedAnimController), "OnStart")]
    public static class KBatchedAnimController_OnStart_Patch
    {
        // A light's place for each tile that each screen covers, in tiles from the origin of its
        // art, and the animations in which the screen is off.
        private static readonly Dictionary<string, (Vector2[] Places, string[] Dark)> Screens =
            new Dictionary<string, (Vector2[], string[])>
            {
                { "gravitas_display1_kanim", (Block(1.5f), new string[0]) },
                { "gravitas_display2_kanim", (Block(1.5f), new string[0]) },
                { "gravitas_display3_kanim", (Block(0.5f), new string[0]) },
                { "gravitas_display4_kanim", (Column(0f, 1.5f), new string[0]) },
                { "gravitas_display_showroom_kanim", (Column(0f, 1.5f), new string[0]) },
                // The teleporters.
                { "warp_portal_sender_kanim", (Column(-1f, 0.5f), new[] { "off", "recharge" }) },
                { "warp_portal_receiver_kanim", (Column(-1f, 0.5f), new string[0]) },
                { "warp_conduit_sender_kanim", (Column(-1.5f, 0.5f), new[] { "off" }) },
                { "warp_conduit_receiver_kanim", (Column(1.5f, 0.5f), new[] { "off" }) },
                // The Critter Flux-o-Matic, and the Cryo Tank, whose screen is within one tile.
                { "gravitas_critter_manipulator_kanim",
                    (Column(0f, 0.5f), new[] { "working_cooldown" }) },
                { "cryo_chamber_kanim", (new[] { new Vector2(0.5f, 0.8f) }, new string[0]) },
            };

        public static void Postfix(KBatchedAnimController __instance)
        {
            // Meters and the front layers of buildings share their art but occupy no cells. A
            // building that is only planned has the art too.
            if (!__instance.TryGetComponent<OccupyArea>(out _)
                || __instance.TryGetComponent<BuildingPreview>(out _)
                || __instance.TryGetComponent<BuildingUnderConstruction>(out _)
                || __instance.AnimFiles == null
                || __instance.AnimFiles.Length == 0
                || !Screens.TryGetValue(__instance.AnimFiles[0].name, out var screen))
            {
                return;
            }

            Color ScreenColour()
            {
                return screen.Dark.Any(name => __instance.currentAnim == name)
                    ? Color.clear
                    : LightStyle.ScreenBlue;
            }

            foreach (Vector2 place in screen.Places)
            {
                StateLight light = StateLight.Add(__instance.gameObject, ScreenColour);
                // Four lights together are too bright at full strength.
                if (screen.Places.Length == 4)
                {
                    light.Halve();
                }

                light.Pin(place);
            }
        }

        /// <summary>The places for a screen two tiles each way, on an object two tiles wide.</summary>
        private static Vector2[] Block(float bottom)
        {
            return Column(-0.5f, bottom).Concat(Column(0.5f, bottom)).ToArray();
        }

        /// <summary>The places for a screen two tiles high.</summary>
        private static Vector2[] Column(float across, float bottom)
        {
            return new[] { new Vector2(across, bottom), new Vector2(across, bottom + 1f) };
        }
    }

    #endregion

    #region Printerceptor

    // The Printerceptor's three lamps are red while it is locked, yellow once it is open, and off
    // while it prints. Its antenna glows while it intercepts, and two rods glow once it is ready to
    // print. The lights are steady where the art blinks or pulses. The open portal lights the room.
    [HarmonyPatch(typeof(HijackedHeadquarters.Instance), "StartSM")]
    public static class HijackedHeadquarters_Instance_Patch
    {
        private static readonly string[] Intercepting =
            { "intercept_pre", "intercept_loop", "intercept" };
        private static readonly string[] Locked = { "idle_locked" };
        private static readonly string[] Open = { "unlocking", "idle_unlocked" };
        private static readonly string[] Ready = { "print_ready_pre", "print_ready_loop" };

        public static void Postfix(HijackedHeadquarters.Instance __instance)
        {
            GameObject printer = __instance.gameObject;
            var anim = printer.GetComponent<KBatchedAnimController>();

            bool Showing(string[] names)
            {
                return names.Any(name => anim.currentAnim == name);
            }

            Color LampColour()
            {
                if (Showing(Locked))
                {
                    return LightStyle.Red;
                }

                return Showing(Open) || Showing(Intercepting) ? LightStyle.Yellow : Color.clear;
            }

            // Places are in tiles from the origin of the art.
            void Light(Func<Color> colour, float across, float up)
            {
                StateLight.Add(printer, colour).Pin(new Vector2(across, up));
            }

            // The left and right lamps each reach over two tiles, and the top one is within one.
            Light(LampColour, -1.95f, 1.9f);
            Light(LampColour, -1.05f, 1.9f);
            Light(LampColour, -0.07f, 4.07f);
            Light(LampColour, 1.2f, 1.17f);
            Light(LampColour, 1.7f, 1.17f);

            Light(() => Showing(Intercepting) ? LightStyle.Cyan : Color.clear, 2.35f, 4.65f);
            foreach (float across in new[] { -1.07f, 1.05f })
            {
                Light(() => Showing(Ready) ? LightStyle.Magenta : Color.clear, across, 4.19f);
            }

            // The portal shows while intercepting (first as a small orb, waiting to be told to),
            // while a print is ready, and during printing until its swirl closes.
            bool PortalOpen()
            {
                return Showing(Intercepting) || anim.currentAnim == "print_ready_loop"
                    || (anim.currentAnim == "printing" && GaugeLights.TryGetExtent(
                        anim, "fxvortexloop_bloom", anim.GetTransformMatrix(),
                        anim.GetCurrentFrameIndex(), out _, out _));
            }

            // A lamp's light, rays and all, whatever brightness is chosen for the indicators.
            StateLight.Add(printer, () => PortalOpen() ? LightStyle.Magenta : Color.clear)
                .Restyle(light =>
                {
                    light.Lux = 1800;
                    light.Range = 5f;
                    light.IntensityAnimation = 2f;
                    light.drawOverlay = true;
                    light.overlayColour = LightStyle.Magenta;
                })
                .Pin(new Vector2(0f, 2.05f));
        }
    }

    #endregion
}
