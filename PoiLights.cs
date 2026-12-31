using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Geysers and vents

    // An analysed geyser or vent carries a spinner with a green lamp, which becomes a green screen
    // while a Geotuner is tuning it. The art bobs the spinner about as the geyser erupts, and the
    // rays go with it, while the light stays put.
    [HarmonyPatch(typeof(Studyable), "OnSpawn")]
    public static class Studyable_OnSpawn_Patch
    {
        public static void Postfix(Studyable __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            KAnim.Anim rest = anim.GetAnim("inactive");
            if (rest == null || !Art.TryGetExtent(anim, __instance.meterTrackerSymbol,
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

            // A gas vent's box is on the border between two tiles, side by side.
            var tiles = new Vector2[0];
            float across = origin.x + box.x;
            if (Mathf.Abs(across - Mathf.Round(across)) < 0.15f)
            {
                Vector2 art = box - (Vector2)anim.Offset;
                tiles = new[] { art + new Vector2(-0.25f, 0f), art + new Vector2(0.25f, 0f) };
            }

            StateLight light = StateLight.Add(__instance.gameObject, Colour).Point(tiles);
            light.SetPlaces(box, box);
            light.Follow(__instance.meterTrackerSymbol, above: 0.35f - (max.y - min.y) / 2f);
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
            if (!Art.IsPlacedObject(__instance)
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
                StateLight.Add(__instance.gameObject, ScreenColour).Pin(place);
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

    #region Gravitas lamps

    // The lamps of other Gravitas objects, found by their art like the screens.
    [HarmonyPatch(typeof(KBatchedAnimController), "OnStart")]
    public static class KBatchedAnimController_OnStart_Lamp_Patch
    {
        private sealed class Lamp
        {
            // In tiles from the origin of the art.
            public Vector2 Place;
            public Color Colour;
            // Null for a lamp that is always lit.
            public Func<KBatchedAnimController, bool> Lit;
            public bool Halved;
            // Whether it is a point lamp, with rays and a light that spreads, and the tiles of one
            // that is on a border.
            public bool Point;
            public Vector2[] Tiles = new Vector2[0];
            // For a lamp that the art moves, the sprite its rays go with, and how far the lamp is
            // to the right of and above the middle of that sprite.
            public (string Symbol, float Aside, float Above)? Follows;
        }

        private static readonly Dictionary<string, Lamp[]> Lamps = new Dictionary<string, Lamp[]>
        {
            // The Crashed, Wrecked and Crushed Satellites. The Crashed one's central lamp is on the
            // border between two tiles, one above the other.
            { "satellite1_kanim", new[]
                {
                    Bulb(0.3f, 1f, LightStyle.Magenta,
                        tiles: new[] { new Vector2(0.3f, 0.5f), new Vector2(0.3f, 1.5f) }),
                } },
            // The dish, and the lamps about the collar below it.
            { "satellite2_kanim", new[]
                {
                    Bulb(0.6f, 1.9f, LightStyle.Orange),
                    At(-0.2f, 1.45f, LightStyle.Orange),
                } },
            { "satellite3_kanim", new[]
                {
                    // The middle one of the three prongs.
                    Bulb(0.95f, 3.65f, LightStyle.White),
                    // The band of lamps around the middle, and the two on the door.
                    At(-2.2f, 1.45f, LightStyle.White),
                    At(-1.45f, 2.2f, LightStyle.White),
                    At(-0.5f, 2.3f, LightStyle.White),
                    At(0.5f, 2.25f, LightStyle.White),
                    At(0.65f, 1.35f, LightStyle.White),
                } },
            { "gravitas_hand_scanner_kanim", new[] { At(0f, 0.55f, LightStyle.Green) } },
            // The Research Portals of the three DLCs that have them.
            { "research_unlock_kanim", Portal() },
            { "research_unlock_dino_kanim", Portal() },
            { "research_unlock_aquatic_kanim", Portal() },
            // The lantern of the Ancient Specimen.
            { "fossil_dig_kanim", new[]
                { Bulb(-0.15f, 2.5f, LightStyle.Yellow, Drawing("lamp_bloom")) } },
            // The brain jar of the Neural Vacillator, while a dupe is in the chair. The dupe's hat
            // gives plenty of light already, so the jar's is dim.
            { "geneshuffler_kanim", new[]
                {
                    At(-1.5f, 1.3f, LightStyle.Pink, InUse, halved: true),
                    At(-0.5f, 1.3f, LightStyle.Pink, InUse, halved: true),
                } },
            // The Geothermal Heat Pump's beacon and pressure gauge, dark until it is repaired. The
            // gauge has its colours painted, and the thermometer is a red liquid one.
            { "gravitas_geoplant_kanim", new[]
                {
                    Beacon(),
                    At(-0.8f, 0.5f, LightStyle.NoGlow, SwitchedOn),
                    At(0f, 0.5f, LightStyle.NoGlow, SwitchedOn),
                    At(0.85f, 0.5f, LightStyle.NoGlow, SwitchedOn),
                } },
            // The painted gauge of a Geo Vent, once the vent is unblocked.
            { "gravitas_geospout_kanim", new[] { At(0.94f, 2.46f, LightStyle.NoGlow, Unblocked) } },
        };

        public static void Postfix(KBatchedAnimController __instance)
        {
            if (!Art.IsPlacedObject(__instance)
                || !Lamps.TryGetValue(__instance.AnimFiles[0].name, out Lamp[] lamps))
            {
                return;
            }

            foreach (Lamp lamp in lamps)
            {
                StateLight light = StateLight.Add(
                    __instance.gameObject,
                    () => lamp.Lit == null || lamp.Lit(__instance) ? lamp.Colour : Color.clear);
                if (lamp.Halved)
                {
                    light.Halve();
                }

                if (lamp.Point)
                {
                    light.Point(lamp.Tiles);
                }

                light.Pin(lamp.Place);
                if (lamp.Follows is (string symbol, float aside, float above))
                {
                    light.Follow(symbol, aside, above);
                }
            }
        }

        private static Lamp At(
            float across, float up, Color colour, Func<KBatchedAnimController, bool> lit = null,
            bool halved = false)
        {
            return new Lamp
            {
                Place = new Vector2(across, up), Colour = colour, Lit = lit, Halved = halved,
            };
        }

        private static Lamp Bulb(
            float across, float up, Color colour, Func<KBatchedAnimController, bool> lit = null,
            Vector2[] tiles = null)
        {
            Lamp lamp = At(across, up, colour, lit);
            lamp.Point = true;
            lamp.Tiles = tiles ?? lamp.Tiles;
            return lamp;
        }

        // On the top of the Geothermal Heat Pump's dome, which rides up and down as it works.
        private static Lamp Beacon()
        {
            var tile = new Vector2(0f, 8.1f);
            Lamp lamp = Bulb(tile.x, tile.y, LightStyle.Violet, SwitchedOn, new[] { tile });
            lamp.Follows = ("top", 0.51f, 1.95f);
            return lamp;
        }

        private static Func<KBatchedAnimController, bool> Drawing(string symbol)
        {
            return anim => anim.Draws(symbol);
        }

        private static bool InUse(KBatchedAnimController anim)
        {
            return anim.currentAnim == "working_pre" || anim.currentAnim == "working_loop"
                || anim.currentAnim == "working_pst";
        }

        private static bool SwitchedOn(KBatchedAnimController anim)
        {
            return anim.currentAnim != "off";
        }

        private static bool Unblocked(KBatchedAnimController anim)
        {
            return SwitchedOn(anim) && anim.currentAnim != "pooped";
        }

        // Red with a yellow beam while it waits, and green while it is being studied.
        private static Lamp[] Portal()
        {
            return new[]
            {
                Bulb(-0.6f, 2.65f, LightStyle.Red, Drawing("signal_jammed_fx"),
                    tiles: new[] { new Vector2(-0.85f, 2.65f), new Vector2(-0.35f, 2.65f) }),
                At(0f, 1.9f, LightStyle.Yellow, Drawing("fx_beam")),
                Bulb(0.75f, 2.7f, LightStyle.Green, Drawing("signal_go_fx")),
            };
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
            void Bulb(Func<Color> colour, float across, float up, params Vector2[] tiles)
            {
                StateLight.Add(printer, colour).Point(tiles).Pin(new Vector2(across, up));
            }

            void Light(Func<Color> colour, float across, float up)
            {
                StateLight.Add(printer, colour).Pin(new Vector2(across, up));
            }

            // The left and right lamps are each drawn across two tiles, and the top one is within
            // one.
            Bulb(LampColour, -1.5f, 1.9f, new Vector2(-1.95f, 1.9f), new Vector2(-1.05f, 1.9f));
            Bulb(LampColour, -0.07f, 4.07f);
            Bulb(LampColour, 1.45f, 1.17f, new Vector2(1.2f, 1.17f), new Vector2(1.7f, 1.17f));

            Bulb(() => Showing(Intercepting) ? LightStyle.Cyan : Color.clear, 2.35f, 4.65f);
            foreach (float across in new[] { -1.07f, 1.05f })
            {
                Light(() => Showing(Ready) ? LightStyle.Magenta : Color.clear, across, 4.19f);
            }

            // The portal shows while intercepting (first as a small orb, waiting to be told to),
            // while a print is ready, and during printing until its swirl closes.
            bool PortalOpen()
            {
                return Showing(Intercepting) || anim.currentAnim == "print_ready_loop"
                    || (anim.currentAnim == "printing" && Art.TryGetExtent(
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
