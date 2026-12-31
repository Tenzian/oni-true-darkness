using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Rocketry lamps

    // The lamps of rocket modules, and of the buildings that serve them, that need more to go by
    // than a sprite being drawn: some change only which picture of the sprite is shown, and some
    // move. Places are in tiles from the origin of the art.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_Rocketry_Patch
    {
        private static readonly Dictionary<string, Action<GameObject, KBatchedAnimController>>
            Buildings = new Dictionary<string, Action<GameObject, KBatchedAnimController>>
            {
                #region Rocketry
                { ClusterTelescopeConfig.ID, LightTelescope },
                { ClusterTelescopeEnclosedConfig.ID, LightEnclosedTelescope },
                { MissionControlConfig.ID, LightMissionControl },
                { MissionControlClusterConfig.ID, LightMissionControl },
                { LaunchPadConfig.ID, LightRocketPlatform },
                { RoboPilotCommandModuleConfig.ID, LightRoboPilot },
                { RocketControlStationConfig.ID, LightControlStation },
                { RailGunConfig.ID, LightInterplanetaryLauncher },
                { MissileLauncherConfig.ID, LightMeteorBlaster },
                #endregion

                #region Rocket modules
                { RoboPilotModuleConfig.ID, LightRoboPilot },
                { OrbitalCargoModuleConfig.ID, LightOrbitalCargoModule },
                { ScoutModuleConfig.ID, LightRoversModule },
                { ResearchClusterModuleConfig.ID, LightResearchModule },
                #endregion
            };

        public static void Postfix(BuildingComplete __instance)
        {
            if (Buildings.TryGetValue(__instance.PrefabID().Name, out var light))
            {
                light(__instance.gameObject, __instance.GetComponent<KBatchedAnimController>());
            }
        }

        // A bulb or indicator, as against the screens, glows and gauges that Lamp lights.
        private static void Bulb(
            GameObject owner, Func<Color> colour, float across, float up, params Vector2[] tiles)
        {
            StateLight.Add(owner, colour).Point(tiles).Pin(new Vector2(across, up));
        }

        /// <summary>
        /// The sprites of one symbol that the current frame draws: which picture of the symbol each
        /// shows, and where its middle is in the units of the art.
        /// </summary>
        private static IEnumerable<(int Picture, Vector2 Middle)> Drawn(
            KBatchedAnimController anim, string name)
        {
            KBatchGroupData data = anim.GetBatch()?.group.data;
            if (data == null
                || !data.TryGetFrame(anim.GetCurrentFrameIndex(), out KAnim.Anim.Frame frame))
            {
                yield break;
            }

            var symbol = new KAnimHashedString(name);
            for (int i = frame.firstElementIdx; i < frame.firstElementIdx + frame.numElements; i++)
            {
                KAnim.Anim.FrameElement element = data.GetFrameElement(i);
                if (element.symbol != symbol)
                {
                    continue;
                }

                var sprite = data.GetSymbol(symbol).GetFrame(element.frame, data);
                Vector2 middle = ((Matrix4x4)element.transform)
                    .MultiplyPoint((sprite.bboxMin + sprite.bboxMax) / 2f);
                yield return (element.frame, middle);
            }
        }

        private static bool IsDrawn(KBatchedAnimController anim, string name)
        {
            return Drawn(anim, name).Any();
        }

        private static bool IsDrawn(KBatchedAnimController anim, string name, int picture)
        {
            return Drawn(anim, name).Any(sprite => sprite.Picture == picture);
        }

        private static void Lamp(GameObject owner, Func<Color> colour, float across, float up)
        {
            StateLight.Add(owner, colour).Pin(new Vector2(across, up));
        }

        // The screens of the Rocket Control Station while it is flown from, and the glow that fills
        // it while it calls for a pilot or flies itself.
        private static void LightControlStation(GameObject owner, KBatchedAnimController anim)
        {
            Lamp(owner, () => While(IsDrawn(anim, "screen_glow1"), LightStyle.Green), -0.6f, 0.9f);
            Lamp(owner, () => While(IsDrawn(anim, "screen_glow2"), LightStyle.Orange), 0.6f, 0.8f);
            Bulb(owner, () => While(IsDrawn(anim, "hull_light", 1), LightStyle.Blue), -0.6f, 1.5f);

            Color AlertColour()
            {
                if (IsDrawn(anim, "yellow_glow"))
                {
                    return LightStyle.Yellow;
                }

                // The art of the glow that the game names red is magenta.
                return While(IsDrawn(anim, "red_glow"), LightStyle.Magenta);
            }

            foreach (float across in new[] { -0.5f, 0.5f })
            {
                foreach (float up in new[] { 0.5f, 1.5f })
                {
                    StateLight.Add(owner, AlertColour).Halve().Pin(new Vector2(across, up));
                }
            }
        }

        // The one indicator, which moves to the other side of the dome as it turns.
        private static void LightEnclosedTelescope(GameObject owner, KBatchedAnimController anim)
        {
            // It is on the border between two rows of tiles. Its light stays on the side where it
            // rests.
            var tiles = new[] { new Vector2(1.41f, 3.75f), new Vector2(1.41f, 4.25f) };
            StateLight.Add(owner, () => While(IsDrawn(anim, "glow_green"), LightStyle.Green))
                .Point(tiles)
                .Follow("glow_green");
            StateLight.Add(owner, () => While(IsDrawn(anim, "glow_red"), LightStyle.Red))
                .Point(tiles)
                .Follow("glow_red");
        }

        // Its lamp is yellow when on, and a red one below it shows that it is cooling down.
        private static void LightInterplanetaryLauncher(
            GameObject owner, KBatchedAnimController anim)
        {
            StateLight.Add(owner, () => Drawn(anim, "light_bloom")
                    .Select(sprite => sprite.Picture == 0 ? LightStyle.Yellow : LightStyle.Red)
                    .FirstOrDefault())
                .Point()
                .TakeAway()
                .Pin(new Vector2(-1.25f, 1.5f));
        }

        // One lamp, which the art draws green while ready, red as it cools or cannot work, yellow
        // as it fires, and grey while out of ammunition. The next column of tiles holds the gauges
        // of both kinds of ammunition: the striped one, and the right half of the five rockets.
        private static void LightMeteorBlaster(GameObject owner, KBatchedAnimController anim)
        {
            StateLight.Add(owner, () => IsDrawn(anim, "light", 0) ? LightStyle.Green
                    : IsDrawn(anim, "light", 1) ? LightStyle.Red
                    : While(IsDrawn(anim, "light", 3), LightStyle.Yellow))
                .Point()
                .TakeAway()
                .Pin(new Vector2(-1.11f, 1.57f));

            bool HasAmmunition()
            {
                var launcher = owner.GetSMI<MissileLauncher.Instance>();
                return launcher?.MissileStorage != null
                    && (launcher.MissileStorage.MassStored() > 0f
                        || launcher.LongRangeStorage.MassStored() > 0f);
            }

            foreach (float up in new[] { 0.6f, 1.6f })
            {
                Lamp(owner, () => While(HasAmmunition(), LightStyle.Green), -0.35f, up);
            }
        }

        private static void LightMissionControl(GameObject owner, KBatchedAnimController anim)
        {
            Lamp(owner, () => While(IsDrawn(anim, "screen_left", 1), LightStyle.Green),
                -1.04f, 2.1f);
            Lamp(owner, () => While(IsDrawn(anim, "screen_right", 1), LightStyle.Green),
                1.17f, 1.85f);
        }

        // Two lamps that take turns to blink, drawn with the one symbol.
        private static void LightOrbitalCargoModule(GameObject owner, KBatchedAnimController anim)
        {
            Color BlinkColour(bool right)
            {
                return While(Drawn(anim, "blink_anim").Any(sprite => sprite.Middle.x > 0 == right),
                    LightStyle.Teal);
            }

            Bulb(owner, () => BlinkColour(false), -0.7f, 0.8f);
            Bulb(owner, () => BlinkColour(true), 0.8f, 0.6f);
        }

        // Two buttons in one tile, which share a light so that it is no brighter while both show.
        private static void LightResearchModule(GameObject owner, KBatchedAnimController anim)
        {
            Bulb(owner, () => IsDrawn(anim, "button_red_fx") ? LightStyle.Red
                : While(IsDrawn(anim, "button_blue_fx"), LightStyle.Blue), 0.75f, 0.65f);
        }

        // A lamp that runs around the rim as the rocket is readied and launched. The databank gauge
        // is lit with the other gauges.
        private static void LightRoboPilot(GameObject owner, KBatchedAnimController anim)
        {
            StateLight.Add(owner, () => While(IsDrawn(anim, "glow_fx"), LightStyle.Yellow))
                .Point()
                .Follow("glow_fx");
        }

        private static void LightRocketPlatform(GameObject owner, KBatchedAnimController anim)
        {
            Lamp(owner, () => While(IsDrawn(anim, "screen", 1), LightStyle.Cyan), 0f, 1.67f);
        }

        // The cyan and red diamonds of the Rover's Module.
        private static void LightRoversModule(GameObject owner, KBatchedAnimController anim)
        {
            // The cyan one is on a corner, and the red one on the border between two columns.
            Bulb(owner, () => While(IsDrawn(anim, "blink", 0), LightStyle.Cyan), 0.4f, 2.1f,
                new Vector2(0.15f, 1.85f), new Vector2(0.65f, 1.85f),
                new Vector2(0.15f, 2.35f), new Vector2(0.65f, 2.35f));
            Bulb(owner, () => While(IsDrawn(anim, "blink", 1), LightStyle.Red), 0.4f, 1.5f,
                new Vector2(0.15f, 1.5f), new Vector2(0.65f, 1.5f));
        }

        // The lens, which moves from one side to the other as the dish turns.
        private static void LightTelescope(GameObject owner, KBatchedAnimController anim)
        {
            StateLight.Add(owner, () => While(IsDrawn(anim, "glow"), LightStyle.Cyan))
                .Point()
                .Follow("glow");
        }

        private static Color While(bool lit, Color colour)
        {
            return lit ? colour : Color.clear;
        }
    }

    #endregion
}
