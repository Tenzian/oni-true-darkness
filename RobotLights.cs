using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Robots

    // The lights of the Flydo, Rover, Biobot and Sweepy.
    public static class RobotLights
    {
        // The colour of light a robot gives, that of its eyes, or for a Biobot of its lamp, and
        // the sprite that the light follows. The Flydo is not listed, as it shows the state of
        // its power bank instead.
        private static readonly Dictionary<Tag, (Color Colour, string Sprite)> Robots =
            new Dictionary<Tag, (Color, string)>
            {
                { MorbRoverConfig.ID, (LightStyle.Magenta, "scout_body") },
                { ScoutRoverConfig.ID, (LightStyle.Cyan, "scout_body") },
                { SweepBotConfig.ID, (LightStyle.Green, "head") },
            };

        /// <summary>Lights a robot. Anything else built as a Rover is left alone.</summary>
        public static void Add(GameObject robot)
        {
            // The game's robots cannot be turned off, but mods such as "Control your Robots" give
            // them a Switch to do it with.
            bool IsOn()
            {
                return !robot.TryGetComponent(out Switch toggle) || toggle.IsSwitchedOn;
            }

            // The Flydo's head shows a green symbol while it runs on a charged power bank, and a
            // red one when the bank is low or flat, or the Flydo is off.
            if (robot.PrefabID() == FetchDroneConfig.ID)
            {
                bool IsCharged()
                {
                    var battery = robot.GetSMI<RobotElectroBankMonitor.Instance>();
                    return battery != null
                        && battery.IsInsideState(battery.sm.powered.highBattery);
                }

                StateLight.Add(robot, () => IsOn() && IsCharged(), 0.5f)
                    .Restyle(AsRobot)
                    .Follow("meter_target");
            }
            // Other robots are left dark while off or defunct, and Sweepy while its eyes are shut
            // in its dock.
            else if (Robots.TryGetValue(robot.PrefabID(), out var kind))
            {
                var anim = robot.GetComponent<KBatchedAnimController>();
                StateLight.Add(robot,
                    () => IsOn() && !robot.HasTag(GameTags.Dead) && anim.currentAnim != "sleep_idle",
                    0.5f, kind.Colour, Color.clear)
                    .Restyle(AsRobot)
                    .Follow(kind.Sprite);
            }
        }

        /// <summary>A robot's light, which moves, and gives as much lux as a hat does.</summary>
        private static void AsRobot(Light2D light)
        {
            SpreadForMoving(light);
            light.Lux = LightStyle.Lux();
        }

        /// <summary>Whether this is a robot lit here, whose switch needs no light of its own.</summary>
        public static bool Lights(Tag prefab)
        {
            return prefab == FetchDroneConfig.ID || Robots.ContainsKey(prefab);
        }

        /// <summary>For a light that moves, as a robot's does.</summary>
        // The game lights whole tiles, so a light of one tile visibly hops after what it follows.
        // A wide, soft light hides that, as do the rays that Duplicants' and Shine Bugs' lights
        // have too, which move smoothly.
        public static void SpreadForMoving(Light2D light)
        {
            // The tiles next to the middle one get as much light as it, then a half, a third and on.
            light.Range = LightStyle.Chosen.RobotRange;
            light.FalloffRate = 1f;
            light.IntensityAnimation = LightStyle.Chosen.RobotColourStrength;
            light.drawOverlay = true;
            light.overlayColour = TUNING.LIGHT2D.LIGHT_OVERLAY;
        }
    }

    // The Rover and the Biobot.
    [HarmonyPatch(typeof(BaseRoverConfig), nameof(BaseRoverConfig.OnSpawn))]
    public static class BaseRoverConfig_OnSpawn_Patch
    {
        public static void Postfix(GameObject inst)
        {
            RobotLights.Add(inst);
        }
    }

    // Sweepy.
    [HarmonyPatch(typeof(SweepBotConfig), nameof(SweepBotConfig.OnSpawn))]
    public static class SweepBotConfig_OnSpawn_Patch
    {
        public static void Postfix(GameObject inst)
        {
            RobotLights.Add(inst);
        }
    }

    // The Flydo.
    [HarmonyPatch(typeof(FetchDroneConfig), nameof(FetchDroneConfig.OnSpawn))]
    public static class FetchDroneConfig_OnSpawn_Patch
    {
        public static void Postfix(GameObject inst)
        {
            RobotLights.Add(inst);
        }
    }

    #endregion
}
