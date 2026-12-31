using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static OniTrueDarkness.Art;

namespace OniTrueDarkness
{
    #region Lamps, and how they differ

    // How a lamp of the tables differs from the usual.
    public enum Look
    {
        Usual,
        // Half the brightness, for lights close enough together to add up.
        Halved,
        // Half the colour strength as well, for a glow that hides what it is on.
        Faded,
        // The other colours are taken away, as adding more cannot tint nearly white art.
        TakesColour,
    }

    // One lamp or glow of the tables. An entry gives its parts in brackets, and But marks one that
    // differs from the usual.
    public struct Lamp
    {
        public Color Colour;
        // The animations in which it is lit, for a lamp of AnimationLamps.
        public string[] LitIn;
        // The sprite whose drawing lights it, for one of SpriteLamps.
        public string Sprite;
        // The tiles of a point lamp, or a place for each light of a diffuse glow.
        public Vector2[] Places;
        public Look Look;

        public static implicit operator Lamp(
            (Color Colour, string[] LitIn, Vector2[] Places) parts)
        {
            return new Lamp { Colour = parts.Colour, LitIn = parts.LitIn, Places = parts.Places };
        }

        public static implicit operator Lamp((string Sprite, Color Colour, Vector2[] Places) parts)
        {
            return new Lamp { Sprite = parts.Sprite, Colour = parts.Colour, Places = parts.Places };
        }

        public void Treat(StateLight light)
        {
            if (Look == Look.Halved || Look == Look.Faded)
            {
                light.Halve(strengthToo: Look == Look.Faded);
            }
            else if (Look == Look.TakesColour)
            {
                light.TakeAway();
            }
        }
    }

    public static class LampParts
    {
        public static Lamp But(this (Color, string[], Vector2[]) parts, Look look)
        {
            Lamp lamp = parts;
            lamp.Look = look;
            return lamp;
        }

        public static Lamp But(this (string, Color, Vector2[]) parts, Look look)
        {
            Lamp lamp = parts;
            lamp.Look = look;
            return lamp;
        }
    }

    #endregion

    #region Lamps lit by the animation

    // The fires, lamps and glowing parts of buildings that have no gauge or state of their own to
    // go by, only their animation. The lights are steady where the art pulses. Bulbs and indicator
    // lamps are point lamps; fires, windows, screens and other soft glows are diffuse.
    public static class AnimationLamps
    {
        private static readonly string[] Working = { "working_pre", "working_loop", "working_pst" };
        // For art that starts to glow only as working_pre ends.
        private static readonly string[] Running = { "working_loop", "working_pst" };
        // For lamps that are also lit while the building is ready to work.
        private static readonly string[] Powered =
            { "on", "working_pre", "working_loop", "working_pst", "working_pst_complete" };
        private static readonly string[] Controlling = { "working_pre", "hat_pre",
            "working_loop_1", "working_loop_2", "working_loop_3", "working_loop_4",
            "working_loop_5", "working_pst", "working_hat_pst" };
        // Every state of the Research Reactor short of the wreck that a meltdown leaves.
        private static readonly string[] Intact = { "on", "off", "working_pre", "working_loop",
            "working_pst", "venting", "venting_issue", "almost_meltdown_pre",
            "almost_meltdown_loop", "meltdown_pre", "meltdown_loop" };

        // The lamp on each of the two doors of Peter Han's Airlock Door. A lamp slides out of
        // sight as its door opens, so it is unlit until that door has closed again, while the
        // other door's stays red. Both are unlit with no power, though the art is red then.
        private static readonly Lamp[] AirlockLamps =
        {
            (LightStyle.Green, new[] { "idle" }, At(-0.99f, 1.5f)),
            (LightStyle.Green, new[] { "idle" }, At(0.99f, 1.5f)),
            // The left door's lamp, then the right's.
            (LightStyle.Red, new[] { "locked_pre", "locked", "locked_pst", "vacuum",
                "open_right", "exit_right", "static_right", "close_right" }, At(-0.99f, 1.5f)),
            (LightStyle.Red, new[] { "locked_pre", "locked", "locked_pst", "vacuum",
                "open_left", "exit_left", "static_left", "close_left" }, At(0.99f, 1.5f)),
        };

        // The point lamps of each building, and the animations in which each is lit. A lamp has a
        // tile, or two on a border, or four on a corner. Places are in tiles from the origin of the
        // art, which others need not share.
        private static readonly Dictionary<string, Lamp[]>
            PointLamps = new Dictionary<string, Lamp[]>
            {
                #region Base
                // The lamp on the console of the Transit Tube Access.
                { TravelTubeEntranceConfig.ID, new Lamp[] {
                    (LightStyle.Yellow,
                        new[] { "on", "working_pre", "working_loop", "working_pst", "wax" },
                        At(1.28f, 1.6f)) } },
                #endregion

                #region Oxygen
                // The Sublimation Station's pair of lamps.
                { SublimationStationConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, Powered, At(0.86f, 0.13f)) } },
                #endregion

                #region Power
                // The Wood Burner's lamp.
                { WoodGasGeneratorConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, new[] { "working_loop" }, At(0.4f, 1.53f)) } },
                // The orange and pink lamps on the end of the Tidal Turbine, across two tiles,
                // lit while the tide is flowing out and giving it power.
                { ReefGeneratorConfig.ID, new Lamp[] {
                    (Color.Lerp(LightStyle.Orange, LightStyle.Magenta, 0.5f),
                        new[] { "exhale_pre", "exhale_loop", "exhale_pst" },
                        At(1f, 2.4f, 1.6f, 2.4f)) } },
                // The Power Shutoff's dome.
                { LogicPowerRelayConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "on_pre", "on" }, At(0f, 0.66f)) } },
                #endregion

                #region Food
                // The Microbe Musher's bulb.
                { MicrobeMusherConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, new[] { "working_loop" }, At(0.9f, 2.68f)) } },
                // The Gas Range's lamp.
                { GourmetCookingStationConfig.ID, new Lamp[] {
                    (LightStyle.Green, Working, At(0.69f, 1.8f)) } },
                // The Dehydrator's lamp.
                { FoodDehydratorConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, Running, At(1f, 1.66f)) } },
                #endregion

                #region Farming
                // The Farm Station's two lamps.
                { FarmStationConfig.ID, new Lamp[] {
                    (LightStyle.Red, new[] { "off", "on" }, At(0.28f, 0.5f)),
                    (LightStyle.Green, Running, At(0.28f, 0.8f)) } },
                // The Botanical Analyzer's small lamp.
                { GeneticAnalysisStationConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "working_loop" }, At(2.88f, 0.84f))
                        .But(Look.TakesColour) } },
                // The Critter Fountain's lamps: one on its base, and one that shows it has milk.
                { MilkFeederConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "on", "empty", "fill", "full", "emptying" },
                        At(-1.09f, 0.31f)),
                    (LightStyle.Green, new[] { "on", "full", "emptying" }, At(1.35f, 2.25f)) } },
                // The Shearing Station's lamp.
                { ShearingStationConfig.ID, new Lamp[] {
                    (LightStyle.Red, new[] { "working_loop" }, At(1.03f, 0.7f)) } },
                // The spotlight of the Aquatic Shearing Station.
                { UnderwaterShearingStationConfig.ID, new Lamp[] {
                    (LightStyle.White, new[] { "working_loop" }, At(-0.7f, 2.2f)) } },
                #endregion

                #region Refinement
                // The Water Sieve's bulb.
                { WaterPurifierConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, Running, At(1.75f, 1.55f)) } },
                // The Vulcanizer's dome.
                { RubberMakerConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, Powered, At(0.98f, 2.8f)) } },
                // The Bleach Stone Hopper's lamp.
                { ChlorinatorConfig.ID, new Lamp[] {
                    (LightStyle.Red, new[] { "working_loop" }, At(1.25f, 1.43f)) } },
                // The Emulsifier's lamp.
                { ChemicalRefineryConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, new[] { "on", "working_pre", "working_loop" },
                        At(-1.74f, 2.62f)) } },
                // The Molecular Forge's panel lamp.
                { SupermaterialRefineryConfig.ID, new Lamp[] {
                    (LightStyle.Green, Powered, At(-1.75f, 2.15f))
                        .But(Look.TakesColour) } },
                // The Diamond Press's lamp.
                { DiamondPressConfig.ID, new Lamp[] {
                    (LightStyle.Green, Powered, At(0f, 2.5f)) } },
                #endregion

                #region Furniture
                // The lamp in the roof of the Sauna's pod.
                { SaunaConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, Powered, At(-0.3f, 2.5f)) } },
                #endregion

                #region Operations
                // The lens of the Materials Study Terminal.
                { NuclearResearchCenterConfig.ID, new Lamp[] {
                    (LightStyle.Green, Powered, At(-2f, 1.5f)) } },
                // The Power Control Station's lamp, green while it can be used and red while not.
                // It is between two tiles.
                { PowerControlStationConfig.ID, new Lamp[] {
                    (LightStyle.Green, Powered, At(-0.25f, 0.78f, 0.25f, 0.78f)),
                    (LightStyle.Red, new[] { "off" }, At(-0.25f, 0.78f, 0.25f, 0.78f)) } },
                // The Artifact Analysis Station's lamp.
                { ArtifactAnalysisStationConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "working_loop" }, At(1.75f, 0.75f)) } },
                // The blue button of the Blastshot Maker, and the light bulb on its side.
                { MissileFabricatorConfig.ID, new Lamp[] {
                    (LightStyle.Blue, Powered, At(2.05f, 0.85f)),
                    (LightStyle.Yellow, Powered, At(2.75f, 2.32f)) } },
                #endregion

                #region Radiation
                // The status lamps on the side of the Uranium Centrifuge.
                { UraniumCentrifugeConfig.ID, new Lamp[] {
                    (LightStyle.Green, Powered,
                        At(1.2f, 1.75f, 1.7f, 1.75f, 1.2f, 2.25f, 1.7f, 2.25f)) } },
                #endregion
            };

        // The diffuse glows of each building, with a light for each tile that each reaches.
        private static readonly Dictionary<string, Lamp[]>
            DiffuseLamps = new Dictionary<string, Lamp[]>
            {
                #region Base
                // The lamps of airlock doors are diffuse, as a closed door is solid: from there a
                // point lamp's light would miss the tiles touching it, but not those beyond them.
                // The Mechanized Airlock's lamp. It slides out of sight as the door opens.
                { PressureDoorConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "closed" }, At(0f, 1.49f)),
                    (LightStyle.Red, new[] { "locked_pre", "locked", "locked_pst" },
                        At(0f, 1.49f)) } },
                #endregion

                #region Power
                // The Wood Burner's fire door.
                { WoodGasGeneratorConfig.ID, new Lamp[] {
                    (LightStyle.Orange, Running, At(-0.53f, 1.08f)) } },
                // The Peat Burner's fire door.
                { PeatGeneratorConfig.ID, new Lamp[] {
                    (LightStyle.Orange, Running, At(-0.85f, 0.45f)) } },
                // The plasma chambers of the dischargers, which arc while they discharge: the
                // sphere of the Large one and the cylinder of the Compact one.
                { LargeElectrobankDischargerConfig.ID, new Lamp[] {
                    (LightStyle.BlueWhite, Working, At(-0.73f, 1.8f)) } },
                // Its chamber shares a tile with the lights of its gauge and lamp.
                { SmallElectrobankDischargerConfig.ID, new Lamp[] {
                    (LightStyle.BlueWhite, new[] { "working_loop" }, At(-0.39f, 0.78f))
                        .But(Look.Halved) } },
                // The two round lightning signs of the transformers, lit while they hold power.
                { PowerTransformerConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f))
                        .But(Look.Halved) } },
                { PowerTransformerSmallConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, Working, At(-0.53f, 1.46f, 0.68f, 0.45f))
                        .But(Look.Halved) } },
                #endregion

                #region Food
                // The strip of heat along the Electric Grill.
                { CookingStationConfig.ID, new Lamp[] {
                    (LightStyle.Orange, new[] { "working_loop" },
                        At(-0.9f, 1.05f, 0.1f, 1.05f, 1.1f, 1.05f)) } },
                // The Deep Fryer's two wells.
                { DeepfryerConfig.ID, new Lamp[] {
                    (LightStyle.Orange, new[] { "working_loop" },
                        At(-0.3f, 1.05f, 0.27f, 1.05f)) } },
                // The Gas Range's oven window and vent slots. All are dark while it is idle.
                { GourmetCookingStationConfig.ID, new Lamp[] {
                    (LightStyle.Orange, Running, At(-0.45f, 0.7f)),
                    (LightStyle.Yellow, Working, At(1.12f, 0.94f)) } },
                // The screen on the Spice Grinder's mill.
                { SpiceGrinderConfig.ID, new Lamp[] {
                    (LightStyle.Teal, Running, At(-0.17f, 2.14f)) } },
                // The small green and orange lamps on the Dehydrator's base, which share one light,
                // faded or it hides them, and the glow over the food in its window.
                { FoodDehydratorConfig.ID, new Lamp[] {
                    (LightStyle.Yellow, Running, At(-0.05f, 0.45f)).But(Look.Faded),
                    (LightStyle.Yellow, new[] { "working_loop" },
                        At(-0.9f, 1.6f, -0.9f, 2.3f)) } },
                #endregion

                #region Farming
                // The bubbles in the Farm Station's screen.
                { FarmStationConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "working_loop" }, At(0.55f, 1.55f)) } },
                // The Botanical Analyzer's two screens, a light for each tile.
                { GeneticAnalysisStationConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "working_loop" },
                        At(-0.9f, 1.55f, 0f, 1.55f, 0.9f, 1.55f)) } },
                // The arcs that play around the Shearing Station's shears.
                { ShearingStationConfig.ID, new Lamp[] {
                    (LightStyle.BlueWhite, new[] { "working_loop" }, At(0.35f, 1.8f)) } },
                // The beam of the Aquatic Shearing Station's spotlight.
                { UnderwaterShearingStationConfig.ID, new Lamp[] {
                    (LightStyle.White, new[] { "working_loop" }, At(-0.7f, 0.6f)) } },
                #endregion

                #region Refinement
                // The burner, and the bar on top of the tank.
                { EthanolDistilleryConfig.ID, new Lamp[] {
                    (LightStyle.Orange, Running, At(0.85f, 0.55f, 1.6f, 0.55f)),
                    (LightStyle.Green, Running, At(-1.5f, 2.55f)) } },
                // The chamber and embers.
                { KilnConfig.ID, new Lamp[] {
                    (LightStyle.Orange, Working, At(-0.5f, 0.8f, 0.5f, 0.8f)) } },
                // The oven door.
                { GlassForgeConfig.ID, new Lamp[] {
                    (LightStyle.Orange, Working, At(1.2f, 1.6f, 1.8f, 1.6f)) } },
                // The burner.
                { OilRefineryConfig.ID, new Lamp[] {
                    (LightStyle.Orange, Running, At(-1.3f, 1.4f, -0.6f, 1.4f)) } },
                // The porthole.
                { OxyliteRefineryConfig.ID, new Lamp[] {
                    (LightStyle.Cyan, Running, At(-0.75f, 0.9f, -0.25f, 0.9f)) } },
                // The Molecular Forge's rods and core.
                { SupermaterialRefineryConfig.ID, new Lamp[] {
                    (LightStyle.Cyan, Running, At(-0.6f, 0.85f, 0.45f, 0.85f)),
                    (LightStyle.Green, Running, At(-0.5f, 3.4f, 0.5f, 3.4f)) } },
                #endregion

                #region Furniture
                // The violet glows at the base and top of the Vertical Wind Tunnel.
                { VerticalWindTunnelConfig.ID, new Lamp[] {
                    (LightStyle.Magenta, Powered,
                        At(-1f, 0.5f, 0f, 0.5f, 1f, 0.5f, -1f, 5.3f, 0f, 5.3f, 1f, 5.3f)) } },
                #endregion

                #region Operations
                // The screen and overhead light of the Remote Controller.
                { RemoteWorkTerminalConfig.ID, new Lamp[] {
                    (LightStyle.Magenta, Controlling,
                        At(-1.15f, 1.45f, 0f, 2.7f, 0.8f, 2.7f)) } },
                // The Exosuit Forge's battery, which blinks all the while it works, and the cyan
                // bar on its right. The art draws the bar as a gauge that the game never drives.
                { SuitFabricatorConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "working_loop" }, At(-1.47f, 0.2f)),
                    (LightStyle.Cyan, Powered, At(1.44f, 1.45f)) } },
                // The arrows of the Oxygen Mask and Lead Suit Checkpoints, which light as a
                // Duplicant passes.
                { OxygenMaskMarkerConfig.ID, new Lamp[] {
                    (Color.Lerp(LightStyle.Green, LightStyle.Yellow, 0.5f), Working,
                        At(0f, 1.85f)) } },
                { LeadSuitMarkerConfig.ID, new Lamp[] {
                    (LightStyle.Green, Working, At(-0.25f, 3.05f, 0.25f, 3.05f)) } },
                #endregion

                #region Utilities
                // The wood fire under the Ice Liquefier, alight while it boils.
                { IceKettleConfig.ID, new Lamp[] {
                    (LightStyle.Orange,
                        new[] { "boiling_pre", "boiling_loop", "boiling_pst" },
                        At(0.15f, 0.3f)) } },
                #endregion

                #region Radiation
                // The green front of the Radiation Lamp.
                { RadiationLightConfig.ID, new Lamp[] {
                    (LightStyle.Green, new[] { "on" }, At(0.4f, 0.6f)) } },
                // The four pads about the head of the Manual Radbolt Generator.
                { ManualHighEnergyParticleSpawnerConfig.ID, new Lamp[] {
                    (LightStyle.Green, Working, At(0f, 2.6f)) } },
                // The two console screens of the Research Reactor.
                { NuclearReactorConfig.ID, new Lamp[] {
                    (LightStyle.Teal, Intact, At(0.82f, 1.17f, 2.45f, 3.43f)) } },
                // The two windows of the Uranium Centrifuge.
                { UraniumCentrifugeConfig.ID, new Lamp[] {
                    (LightStyle.Green, Working, At(-0.57f, 1.76f, -0.99f, 3.52f)) } },
                // The honeycomb of the Radbolt Generator, while it takes in radiation.
                { HighEnergyParticleSpawnerConfig.ID, new Lamp[] {
                    (LightStyle.Green, Working, At(0f, 0.4f)) } },
                #endregion

                #region Airlock Door mod
                // Peter Han's Airlock Door and its insulated version.
                { "PAirlockDoor", AirlockLamps },
                { "PAirlockDoorInsulated", AirlockLamps },
                #endregion

                #region Giga-watt Wire mod
                // Giga-watt Wire's two transformers, which wear the art of the large one.
                { "PowerTransformer2MW", new Lamp[] {
                    (LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f))
                        .But(Look.Halved) } },
                { "PowerTransformer100kW", new Lamp[] {
                    (LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f))
                        .But(Look.Halved) } },
                #endregion
            };

        public static void Add(GameObject owner, KBatchedAnimController anim, string id)
        {
            Func<Color> While(Color colour, string[] litIn)
            {
                return () => litIn.Any(name => anim.currentAnim == name) ? colour : Color.clear;
            }

            if (PointLamps.TryGetValue(id, out var lamps))
            {
                foreach (Lamp lamp in lamps)
                {
                    StateLight light = StateLight.Add(owner, While(lamp.Colour, lamp.LitIn))
                        .Point(lamp.Places);
                    light.Pin(Middle(lamp.Places));
                    lamp.Treat(light);
                }
            }

            if (!DiffuseLamps.TryGetValue(id, out var glows))
            {
                return;
            }

            foreach (Lamp lamp in glows)
            {
                foreach (Vector2 place in lamp.Places)
                {
                    StateLight light = StateLight.Add(owner, While(lamp.Colour, lamp.LitIn));
                    light.Pin(place);
                    lamp.Treat(light);
                }
            }
        }
    }

    #endregion

    #region Lamps lit by their sprites

    // Lights that the art draws only while they are on, each with its own sprite. The rays of the
    // point lamps follow their sprites.
    public static class SpriteLamps
    {
        // A point lamp has a tile, or two on a border, or four on a corner.
        private static readonly Dictionary<string, Lamp[]>
            PointLamps = new Dictionary<string, Lamp[]>
            {
                #region Refinement
                // The Gleaner's lamp, which calls for it to be emptied.
                { MilkFatSeparatorConfig.ID, new Lamp[] {
                    ("glow", LightStyle.Green, At(-0.5f, 2.9f, -0.5f, 3.1f)) } },
                #endregion

                #region Furniture
                // The Jukebot's five party lights, from left to right, which take turns.
                { PhonoboxConfig.ID, new Lamp[] {
                    ("light_purple", LightStyle.Magenta, At(-2f, 1.5f)),
                    ("light_blue", LightStyle.Blue, At(-1f, 1.5f)),
                    ("light_green", LightStyle.Green, At(0f, 1.5f)),
                    ("light_red", LightStyle.Red, At(1f, 1.5f)),
                    ("light_yellow", LightStyle.Yellow, At(2f, 1.5f)) } },
                // The lamp of the Space Cadet Centrifuge, which glows while it spins.
                { AstronautTrainingCenterConfig.ID, new Lamp[] {
                    ("light_bloom", LightStyle.Yellow, At(2.29f, 0.43f)) } },
                #endregion

                #region Operations
                // The lamp on top of the Virtual Planetarium.
                { DLC1CosmicResearchCenterConfig.ID, new Lamp[] {
                    ("glowglow_fg", LightStyle.Cyan, At(-0.5f, 3.85f, 0.5f, 3.85f)) } },
                // The Data Miner's lamp.
                { DataMinerConfig.ID, new Lamp[] {
                    ("lamp", LightStyle.Yellow, At(-0.77f, 2.1f)) } },
                #endregion

                #region Utilities
                // The lamp while Sweepy sleeps in its dock.
                { SweepBotStationConfig.ID, new Lamp[] {
                    ("green light", LightStyle.Green, At(0.78f, 0.65f)) } },
                #endregion

                #region Shipping
                // The lamp on the Auto-Sweeper's antenna.
                { SolidTransferArmConfig.ID, new Lamp[] {
                    ("light_bloom", LightStyle.Yellow, At(-0.65f, 0.9f)) } },
                // The dome on top of the Conveyor Loader.
                { SolidConduitInboxConfig.ID, new Lamp[] {
                    ("light_bloom", LightStyle.Yellow, At(0f, 1.75f, 0f, 2.25f)) } },
                // The lamp on the Conveyor Filter.
                { SolidFilterConfig.ID, new Lamp[] {
                    ("light_bloom", LightStyle.Yellow,
                        At(0.25f, 0.75f, 0.75f, 0.75f, 0.25f, 1.25f, 0.75f, 1.25f)) } },
                #endregion

                #region Rocketry
                // The Targeting Beacon's bulb, which blinks while it works.
                { LandingBeaconConfig.ID, new Lamp[] {
                    ("light", LightStyle.Green, At(0f, 2.3f)) } },
                #endregion

                #region Rocket modules
                // The beacon on the tip of the Solo Spacefarer Nosecone, which flashes while the
                // rocket is ready to launch.
                { HabitatModuleSmallConfig.ID, new Lamp[] {
                    ("light_glow", LightStyle.Red, At(0.12f, 2.64f)) } },
                #endregion
            };

        // A diffuse glow has a light for each tile that it reaches.
        private static readonly Dictionary<string, Lamp[]>
            DiffuseLamps = new Dictionary<string, Lamp[]>
            {
                #region Furniture
                // The Arcade Cabinet's screen, and the sign above it.
                { ArcadeMachineConfig.ID, new Lamp[] {
                    ("arcade_monitor_bloom", LightStyle.ScreenBlue,
                        At(-1f, 1.5f, 0f, 1.5f, 1f, 1.5f)),
                    ("arcade_fancy_light_bloom", LightStyle.Yellow, At(0f, 2.3f)) } },
                #endregion

                #region Operations
                // The burner under the Research Station's flask.
                { ResearchCenterConfig.ID, new Lamp[] {
                    ("flame_bloom", LightStyle.Orange, At(0.55f, 1.45f)) } },
                // The Super Computer's three screens.
                { AdvancedResearchCenterConfig.ID, new Lamp[] {
                    ("screenjunk", LightStyle.Green,
                        At(-0.8f, 1.7f, -0.2f, 2.5f, 1f, 2.3f)) } },
                // The Materials Study Terminal's screen.
                { NuclearResearchCenterConfig.ID, new Lamp[] {
                    ("screen_fx", LightStyle.Green, At(1.65f, 2.35f)) } },
                // The screen of the Orbital Data Collection Lab, and the sample it lights up.
                { OrbitalResearchCenterConfig.ID, new Lamp[] {
                    ("green_bar", LightStyle.Green, At(-0.25f, 2.75f, 0.25f, 2.75f)),
                    ("glow_shimmer", LightStyle.Green, At(-0.85f, 1.9f)) } },
                // The screen of the Virtual Planetarium. The globe is left dark: the hat of the
                // Duplicant sitting in it is light enough.
                { DLC1CosmicResearchCenterConfig.ID, new Lamp[] {
                    ("grid_fg", LightStyle.Green, At(1.05f, 0.9f)) } },
                // The Geotuner's screen.
                { GeoTunerConfig.ID, new Lamp[] {
                    ("oscillatorthing_bloom", LightStyle.Green, At(1.5f, 1.5f)) } },
                // The Crafting Station's welding beam, which is between two tiles.
                { CraftingTableConfig.ID, new Lamp[] {
                    ("beam_bloom", LightStyle.Orange, At(-0.25f, 1.2f, 0.25f, 1.2f)) } },
                #endregion

                #region Utilities
                // The Space Heater's coil.
                { SpaceHeaterConfig.ID, new Lamp[] {
                    ("halo_bloom", LightStyle.DeepOrange, At(-0.5f, 1.3f, 0.5f, 1.3f)) } },
                // The glow as Sweepy empties into its dock.
                { SweepBotStationConfig.ID, new Lamp[] {
                    ("glow", LightStyle.Green, At(-0.5f, 0.5f, 0.5f, 0.5f)) } },
                #endregion

                #region Automation
                // The rings and lamps of the Automation Broadcaster and Receiver, one tile each.
                // The broadcaster's rings are nearly white.
                { LogicInterasteroidSenderConfig.ID, new Lamp[] {
                    ("on_glow", LightStyle.Green, At(0f, 0.7f))
                        .But(Look.TakesColour) } },
                { LogicInterasteroidReceiverConfig.ID, new Lamp[] {
                    ("on_glow", LightStyle.Green, At(0f, 0.5f)) } },
                // The red panel on the Space Scanner, which flashes while it detects something.
                { CometDetectorConfig.ID, new Lamp[] {
                    ("meteor_flashing", LightStyle.Red, At(0.3f, 0.35f)) } },
                #endregion

                #region Shipping
                // The scanner stripes of the Conveyor Meter, while items pass.
                { SolidLimitValveConfig.ID, new Lamp[] {
                    ("light_bloom_scan", LightStyle.Teal, At(0f, 0.65f)) } },
                // The panel on the base of the Auto-Miner.
                { AutoMinerConfig.ID, new Lamp[] {
                    ("light_bloom", LightStyle.Yellow, At(-0.73f, 0.46f)) } },
                #endregion

                #region Rocket modules
                // The Cartographic Module's screen, which is two tiles tall.
                { ScannerModuleConfig.ID, new Lamp[] {
                    ("screen_light", LightStyle.Green, At(1.05f, 2.6f, 1.05f, 3.5f)) } },
                #endregion
            };

        public static void Add(GameObject owner, KBatchedAnimController anim, string id)
        {
            Func<Color> WhileDrawn(string sprite, Color colour)
            {
                return () => anim.Draws(sprite) ? colour : Color.clear;
            }

            if (PointLamps.TryGetValue(id, out var lamps))
            {
                foreach (Lamp lamp in lamps)
                {
                    Func<Color> drawn = WhileDrawn(lamp.Sprite, lamp.Colour);
                    // The Data Miner's lamp is drawn even while it is off.
                    StateLight light = StateLight.Add(owner,
                            () => anim.currentAnim == "off" ? Color.clear : drawn())
                        .Point(lamp.Places);
                    light.Pin(Middle(lamp.Places));
                    light.Follow(lamp.Sprite);
                    lamp.Treat(light);
                }
            }

            if (!DiffuseLamps.TryGetValue(id, out var glows))
            {
                return;
            }

            foreach (Lamp lamp in glows)
            {
                foreach (Vector2 place in lamp.Places)
                {
                    StateLight light = StateLight.Add(owner, WhileDrawn(lamp.Sprite, lamp.Colour));
                    light.Pin(place);
                    lamp.Treat(light);
                }
            }
        }
    }

    #endregion
}
