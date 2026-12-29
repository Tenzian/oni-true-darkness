using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Robots

    // The lights of the Flydo, Rover and Biobot.
    public static class RobotLights
    {
        // The colour of light a robot gives: that of its eyes, or for a Biobot of its lamp. The
        // Flydo is not listed, as it shows the state of its power bank instead.
        private static readonly Dictionary<Tag, Color> RobotColours = new Dictionary<Tag, Color>
        {
            { MorbRoverConfig.ID, LightStyle.Magenta },
            { ScoutRoverConfig.ID, LightStyle.Cyan },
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
                    .Restyle(SpreadForRobot)
                    .Follow("meter_target");
            }
            // Other robots are left dark while off or defunct.
            else if (RobotColours.TryGetValue(robot.PrefabID(), out Color eyes))
            {
                StateLight.Add(robot,
                    () => IsOn() && !robot.HasTag(GameTags.Dead), 0.5f, eyes, Color.clear)
                    .Restyle(SpreadForRobot)
                    .Follow("scout_body");
            }
        }

        /// <summary>Whether this is a robot lit here, whose switch needs no light of its own.</summary>
        public static bool Lights(Tag prefab)
        {
            return prefab == FetchDroneConfig.ID || RobotColours.ContainsKey(prefab);
        }

        // Robots move, and the game lights whole tiles, so a light of one tile visibly hops after
        // them. A wide, soft light hides that, as do the rays that Duplicants' and Shine Bugs'
        // lights have too, which move smoothly.
        private static void SpreadForRobot(Light2D light)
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
