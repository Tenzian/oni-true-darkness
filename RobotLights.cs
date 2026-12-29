using System.Collections.Generic;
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

        /// <returns>Whether the switch is a robot's, which then needs no other light.</returns>
        public static bool TryAdd(Switch robot)
        {
            // The "Control your Robots" mod turns robots off and on with a Switch. The Flydo's
            // head shows a green symbol while it runs on a charged power bank, and a red one when
            // the bank is low or flat, or the Flydo is off.
            if (robot.PrefabID() == FetchDroneConfig.ID)
            {
                bool IsCharged()
                {
                    var battery = robot.GetSMI<RobotElectroBankMonitor.Instance>();
                    return battery != null
                        && battery.IsInsideState(battery.sm.powered.highBattery);
                }

                StateLight.Add(robot.gameObject,
                    () => robot.IsSwitchedOn && IsCharged(), 0.5f)
                    .Halve(strengthToo: true)
                    .Restyle(SpreadForRobot)
                    .Follow("meter_target");
                return true;
            }

            // Other robots are left dark while off or defunct.
            if (RobotColours.TryGetValue(robot.PrefabID(), out Color eyes))
            {
                StateLight.Add(robot.gameObject,
                    () => robot.IsSwitchedOn && !robot.HasTag(GameTags.Dead), 0.5f,
                    eyes, Color.clear)
                    .Halve(strengthToo: true)
                    .Restyle(SpreadForRobot)
                    .Follow("scout_body");
                return true;
            }

            return false;
        }

        // Robots move, and the game lights whole tiles, so a light of one tile visibly hops after
        // them. A wide, soft light hides that, as do the rays that Duplicants' and Shine Bugs'
        // lights have too, which move smoothly.
        private static void SpreadForRobot(Light2D light)
        {
            // The tiles next to the middle one get as much light as it, then a half and a third.
            light.Range = 3f;
            light.FalloffRate = 1f;
            light.drawOverlay = true;
            light.overlayColour = TUNING.LIGHT2D.LIGHT_OVERLAY;
        }
    }

    #endregion
}
