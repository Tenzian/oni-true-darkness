using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static OniTrueDarkness.Art;

namespace OniTrueDarkness
{
    #region Lamps, and how they differ

    // How a lamp of the table differs from the usual.
    public enum Look
    {
        Usual,
        // Half the brightness, for lights close enough together to add up.
        Halved,
        // The other colours are taken away, as adding more cannot tint nearly white art.
        TakesColour,
        // A point lamp bright enough to make its tiles Well Lit, for impressive Gravitas technology.
        WellLit,
    }

    // One lamp or glow of the table, as made by its Point and Diffuse. But marks one that differs
    // from the usual.
    public struct Lamp
    {
        // Whether it is a point lamp, rather than a diffuse glow.
        public bool IsPoint;
        public Color Colour;
        // The animations in which it is lit, or null for a lamp that goes by a sprite.
        public string[] LitIn;
        // The sprite whose drawing lights it, or null for a lamp that goes by the animation. With
        // LitIn too, it is only the sprite that the rays of a point lamp follow.
        public string Sprite;
        // The tiles of a point lamp, or a place for each light of a diffuse glow.
        public Vector2[] Places;
        public Look Look;
        // For a lamp whose colour follows the building's state, in place of Colour and LitIn: the
        // animations in which it shows each. It is unlit in the others.
        public (string[] LitIn, Color Colour)[] States;

        public Lamp But(Look look)
        {
            Lamp lamp = this;
            lamp.Look = look;
            return lamp;
        }

        public void Treat(StateLight light)
        {
            if (Look == Look.Halved)
            {
                light.Halve();
            }
            else if (Look == Look.TakesColour)
            {
                light.TakeAway();
            }
            else if (Look == Look.WellLit)
            {
                light.Brighten(1000);
            }
        }
    }

    #endregion

    #region The lamp table

    // The lamps and glowing parts of buildings that have no gauge or state of their own to go by,
    // only their animation, or sprites that the art draws only while they are on. Bulbs and
    // indicator lamps are point lamps, whose rays follow their sprite if they have one. Fires,
    // windows, screens and other soft glows are diffuse. The lights are steady where the art
    // pulses.
    public static partial class LampTable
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
        // other door's stays red. Both are red while the door is out of use, as while it charges, and
        // dark only once it has neither mains power nor charge.
        private static readonly Lamp[] AirlockLamps =
        {
            Diffuse(LightStyle.Green, new[] { "idle" }, At(-0.99f, 1.5f)),
            Diffuse(LightStyle.Green, new[] { "idle" }, At(0.99f, 1.5f)),
            // The left door's lamp, then the right's.
            Diffuse(LightStyle.Red, new[] { "off", "locked_pre", "locked", "locked_pst", "vacuum",
                "open_right", "exit_right", "static_right", "close_right" }, At(-0.99f, 1.5f)),
            Diffuse(LightStyle.Red, new[] { "off", "locked_pre", "locked", "locked_pst", "vacuum",
                "open_left", "exit_left", "static_left", "close_left" }, At(0.99f, 1.5f)),
        };

        // The lamps of each building, in build menu order and then by name. A point lamp has a
        // tile, or two on a border, or four on a corner, and a diffuse glow a light for each tile
        // that it reaches. Places are in tiles from the origin of the art, which others need not
        // share. The lamps of Ronivan's Legacy are in a file of their own.
        private static readonly Dictionary<string, Lamp[]>
            Lamps = new Dictionary<string, Lamp[]>
            {
                #region Base
                // The lamps of airlock doors are diffuse, as a closed door is solid: from there a
                // point lamp's light would miss the tiles touching it, but not those beyond them.
                // The Mechanized Airlock's lamp. It slides out of sight as the door opens.
                { PressureDoorConfig.ID, new[] {
                    Diffuse(LightStyle.Green, new[] { "closed" }, At(0f, 1.49f)),
                    Diffuse(LightStyle.Red, new[] { "locked_pre", "locked", "locked_pst" },
                        At(0f, 1.49f)) } },
                // The lamp on the console of the Transit Tube Access.
                { TravelTubeEntranceConfig.ID, new[] {
                    Point(LightStyle.Yellow,
                        new[] { "on", "working_pre", "working_loop", "working_pst", "wax" },
                        At(1.28f, 1.6f)) } },
                #endregion

                #region Oxygen
                // The Sublimation Station's pair of lamps.
                { SublimationStationConfig.ID, new[] {
                    Point(LightStyle.Yellow, Powered, At(0.86f, 0.13f)) } },
                #endregion

                #region Power
                // The sphere of the Large Discharger's plasma chamber, which arcs while it
                // discharges.
                { LargeElectrobankDischargerConfig.ID, new[] {
                    Diffuse(LightStyle.BlueWhite, Working, At(-0.73f, 1.8f)) } },
                // The Power Shutoff's dome.
                { LogicPowerRelayConfig.ID, new[] {
                    Point(LightStyle.Green, new[] { "on_pre", "on" }, At(0f, 0.66f)) } },
                // The Peat Burner's fire door.
                { PeatGeneratorConfig.ID, new[] {
                    Diffuse(LightStyle.Orange, Running, At(-0.85f, 0.45f)) } },
                // The two round lightning signs of the transformers, lit while they hold power.
                { PowerTransformerConfig.ID, new[] {
                    Diffuse(LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f)) } },
                { PowerTransformerSmallConfig.ID, new[] {
                    Diffuse(LightStyle.Yellow, Working, At(-0.53f, 1.46f, 0.68f, 0.45f)) } },
                // The orange and pink lamps on the end of the Tidal Turbine, across two tiles,
                // lit while the tide is flowing out and giving it power.
                { ReefGeneratorConfig.ID, new[] {
                    Point(Color.Lerp(LightStyle.Orange, LightStyle.Magenta, 0.5f),
                        new[] { "exhale_pre", "exhale_loop", "exhale_pst" },
                        At(1f, 2.4f, 1.6f, 2.4f)) } },
                // The cylinder of the Compact Discharger's plasma chamber, which arcs while it
                // discharges. It shares a tile with the lights of its gauge and lamp.
                { SmallElectrobankDischargerConfig.ID, new[] {
                    Diffuse(LightStyle.BlueWhite, new[] { "working_loop" }, At(-0.39f, 0.78f))
                        .But(Look.Halved) } },
                { WoodGasGeneratorConfig.ID, new[] {
                    // The Wood Burner's lamp.
                    Point(LightStyle.Yellow, new[] { "working_loop" }, At(0.4f, 1.53f)),
                    // The Wood Burner's fire door.
                    Diffuse(LightStyle.Orange, Running, At(-0.53f, 1.08f)) } },
                #endregion

                #region Food
                // The strip of heat along the Electric Grill.
                { CookingStationConfig.ID, new[] {
                    Diffuse(LightStyle.Orange, new[] { "working_loop" },
                        At(-0.9f, 1.05f, 0.1f, 1.05f, 1.1f, 1.05f)) } },
                // The Deep Fryer's two wells.
                { DeepfryerConfig.ID, new[] {
                    Diffuse(LightStyle.Orange, new[] { "working_loop" },
                        At(-0.3f, 1.05f, 0.27f, 1.05f)) } },
                { FoodDehydratorConfig.ID, new[] {
                    // The Dehydrator's lamp.
                    Point(LightStyle.Yellow, Running, At(1f, 1.66f)),
                    // The small green and orange lamps on the Dehydrator's base, which share one
                    // light, and the food in its window, which the art gives a glow of its own.
                    // Neither light has a colour, as any colour turns that art pale.
                    Diffuse(LightStyle.NoGlow, Running, At(-0.05f, 0.45f)),
                    Diffuse(LightStyle.NoGlow, new[] { "working_loop" },
                        At(-0.9f, 1.6f, -0.9f, 2.3f)) } },
                { GourmetCookingStationConfig.ID, new[] {
                    // The Gas Range's lamp.
                    Point(LightStyle.Green, Working, At(0.69f, 1.8f)),
                    // The Gas Range's oven window and vent slots. All are dark while it is idle.
                    Diffuse(LightStyle.Orange, Running, At(-0.45f, 0.7f)),
                    Diffuse(LightStyle.Yellow, Working, At(1.12f, 0.94f)) } },
                // The Microbe Musher's bulb.
                { MicrobeMusherConfig.ID, new[] {
                    Point(LightStyle.Yellow, new[] { "working_loop" }, At(0.9f, 2.68f)) } },
                // The screen on the Spice Grinder's mill.
                { SpiceGrinderConfig.ID, new[] {
                    Diffuse(LightStyle.Teal, Running, At(-0.17f, 2.14f)) } },
                #endregion

                #region Farming
                { FarmStationConfig.ID, new[] {
                    // The Farm Station's two lamps.
                    Point(LightStyle.Red, new[] { "off", "on" }, At(0.28f, 0.5f)),
                    Point(LightStyle.Green, Running, At(0.28f, 0.8f)),
                    // The bubbles in the Farm Station's screen.
                    Diffuse(LightStyle.Green, new[] { "working_loop" }, At(0.55f, 1.55f)) } },
                { GeneticAnalysisStationConfig.ID, new[] {
                    // The Botanical Analyzer's small lamp.
                    Point(LightStyle.Green, new[] { "working_loop" }, At(2.88f, 0.84f))
                        .But(Look.TakesColour),
                    // The Botanical Analyzer's two screens, a light for each tile.
                    Diffuse(LightStyle.Green, new[] { "working_loop" },
                        At(-0.9f, 1.55f, 0f, 1.55f, 0.9f, 1.55f)) } },
                // The Critter Fountain's lamps: one on its base, and one that shows it has milk.
                { MilkFeederConfig.ID, new[] {
                    Point(LightStyle.Green, new[] { "on", "empty", "fill", "full", "emptying" },
                        At(-1.09f, 0.31f)),
                    Point(LightStyle.Green, new[] { "on", "full", "emptying" },
                        At(1.35f, 2.25f)) } },
                { ShearingStationConfig.ID, new[] {
                    // The Shearing Station's lamp.
                    Point(LightStyle.Red, new[] { "working_loop" }, At(1.03f, 0.7f)),
                    // The arcs that play around the Shearing Station's shears.
                    Diffuse(LightStyle.BlueWhite, new[] { "working_loop" }, At(0.35f, 1.8f)) } },
                { UnderwaterShearingStationConfig.ID, new[] {
                    // The spotlight of the Aquatic Shearing Station.
                    Point(LightStyle.White, new[] { "working_loop" }, At(-0.7f, 2.2f)),
                    // The beam of the Aquatic Shearing Station's spotlight.
                    Diffuse(LightStyle.White, new[] { "working_loop" }, At(-0.7f, 0.6f)) } },
                #endregion

                #region Refinement
                // The Emulsifier's lamp.
                { ChemicalRefineryConfig.ID, new[] {
                    Point(LightStyle.Yellow, new[] { "on", "working_pre", "working_loop" },
                        At(-1.74f, 2.62f)) } },
                // The Bleach Stone Hopper's lamp.
                { ChlorinatorConfig.ID, new[] {
                    Point(LightStyle.Red, new[] { "working_loop" }, At(1.25f, 1.43f)) } },
                // The Diamond Press's lamp.
                { DiamondPressConfig.ID, new[] {
                    Point(LightStyle.Green, Powered, At(0f, 2.5f)) } },
                // The burner, and the bar on top of the tank.
                { EthanolDistilleryConfig.ID, new[] {
                    Diffuse(LightStyle.Orange, Running, At(0.85f, 0.55f, 1.6f, 0.55f)),
                    Diffuse(LightStyle.Green, Running, At(-1.5f, 2.55f)) } },
                // The oven door.
                { GlassForgeConfig.ID, new[] {
                    Diffuse(LightStyle.Orange, Working, At(1.2f, 1.6f, 1.8f, 1.6f)) } },
                // The chamber and embers.
                { KilnConfig.ID, new[] {
                    Diffuse(LightStyle.Orange, Working, At(-0.5f, 0.8f, 0.5f, 0.8f)) } },
                // The Gleaner's lamp, which calls for it to be emptied.
                { MilkFatSeparatorConfig.ID, new[] {
                    Point("glow", LightStyle.Green, At(-0.5f, 2.9f, -0.5f, 3.1f)) } },
                // The burner.
                { OilRefineryConfig.ID, new[] {
                    Diffuse(LightStyle.Orange, Running, At(-1.3f, 1.4f, -0.6f, 1.4f)) } },
                // The porthole.
                { OxyliteRefineryConfig.ID, new[] {
                    Diffuse(LightStyle.Cyan, Running, At(-0.75f, 0.9f, -0.25f, 0.9f)) } },
                // The Vulcanizer's dome.
                { RubberMakerConfig.ID, new[] {
                    Point(LightStyle.Yellow, Powered, At(0.98f, 2.8f)) } },
                { SupermaterialRefineryConfig.ID, new[] {
                    // The Molecular Forge's panel lamp.
                    Point(LightStyle.Green, Powered, At(-1.75f, 2.15f))
                        .But(Look.TakesColour),
                    // The Molecular Forge's rods and core.
                    Diffuse(LightStyle.Cyan, Running, At(-0.6f, 0.85f, 0.45f, 0.85f)),
                    Diffuse(LightStyle.Green, Running, At(-0.5f, 3.4f, 0.5f, 3.4f)) } },
                // The Water Sieve's bulb.
                { WaterPurifierConfig.ID, new[] {
                    Point(LightStyle.Yellow, Running, At(1.75f, 1.55f)) } },
                #endregion

                #region Furniture
                // The Arcade Cabinet's screen, and the sign above it.
                { ArcadeMachineConfig.ID, new[] {
                    Diffuse("arcade_monitor_bloom", LightStyle.ScreenBlue,
                        At(-1f, 1.5f, 0f, 1.5f, 1f, 1.5f)),
                    Diffuse("arcade_fancy_light_bloom", LightStyle.Yellow, At(0f, 2.3f)) } },
                // The lamp of the Space Cadet Centrifuge, which glows while it spins.
                { AstronautTrainingCenterConfig.ID, new[] {
                    Point("light_bloom", LightStyle.Yellow, At(2.29f, 0.43f)) } },
                // The Jukebot's five party lights, from left to right, which take turns.
                { PhonoboxConfig.ID, new[] {
                    Point("light_purple", LightStyle.Magenta, At(-2f, 1.5f)),
                    Point("light_blue", LightStyle.Blue, At(-1f, 1.5f)),
                    Point("light_green", LightStyle.Green, At(0f, 1.5f)),
                    Point("light_red", LightStyle.Red, At(1f, 1.5f)),
                    Point("light_yellow", LightStyle.Yellow, At(2f, 1.5f)) } },
                // The lamp in the roof of the Sauna's pod.
                { SaunaConfig.ID, new[] {
                    Point(LightStyle.Yellow, Powered, At(-0.3f, 2.5f)) } },
                // The violet glows at the base and top of the Vertical Wind Tunnel.
                { VerticalWindTunnelConfig.ID, new[] {
                    Diffuse(LightStyle.Magenta, Powered,
                        At(-1f, 0.5f, 0f, 0.5f, 1f, 0.5f, -1f, 5.3f, 0f, 5.3f, 1f, 5.3f)) } },
                #endregion

                #region Operations
                // The Super Computer's three screens.
                { AdvancedResearchCenterConfig.ID, new[] {
                    Diffuse("screenjunk", LightStyle.Green,
                        At(-0.8f, 1.7f, -0.2f, 2.5f, 1f, 2.3f)) } },
                // The Artifact Analysis Station's lamp.
                { ArtifactAnalysisStationConfig.ID, new[] {
                    Point(LightStyle.Green, new[] { "working_loop" }, At(1.75f, 0.75f)) } },
                // The Crafting Station's welding beam, which is between two tiles.
                { CraftingTableConfig.ID, new[] {
                    Diffuse("beam_bloom", LightStyle.Orange, At(-0.25f, 1.2f, 0.25f, 1.2f)) } },
                // The Data Miner's lamp.
                { DataMinerConfig.ID, new[] {
                    Point("lamp", LightStyle.Yellow, At(-0.77f, 2.1f)) } },
                { DLC1CosmicResearchCenterConfig.ID, new[] {
                    // The lamp on top of the Virtual Planetarium.
                    Point("glowglow_fg", LightStyle.Cyan, At(-0.5f, 3.85f, 0.5f, 3.85f)),
                    // The screen of the Virtual Planetarium. The globe is left dark: the hat of the
                    // Duplicant sitting in it is light enough.
                    Diffuse("grid_fg", LightStyle.Green, At(1.05f, 0.9f)) } },
                // The Geotuner's screen.
                { GeoTunerConfig.ID, new[] {
                    Diffuse("oscillatorthing_bloom", LightStyle.Green, At(1.5f, 1.5f)) } },
                // The Lead Suit Checkpoint's arrows, which light as a Duplicant passes.
                { LeadSuitMarkerConfig.ID, new[] {
                    Diffuse(LightStyle.Green, Working, At(-0.25f, 3.05f, 0.25f, 3.05f)) } },
                // The blue button of the Blastshot Maker, and the light bulb on its side.
                { MissileFabricatorConfig.ID, new[] {
                    Point(LightStyle.Blue, Powered, At(2.05f, 0.85f)),
                    Point(LightStyle.Yellow, Powered, At(2.75f, 2.32f)) } },
                { NuclearResearchCenterConfig.ID, new[] {
                    // The lens of the Materials Study Terminal.
                    Point(LightStyle.Green, Powered, At(-2f, 1.5f)),
                    // The Materials Study Terminal's screen.
                    Diffuse("screen_fx", LightStyle.Green, At(1.65f, 2.35f)) } },
                // The screen of the Orbital Data Collection Lab, and the sample it lights up.
                { OrbitalResearchCenterConfig.ID, new[] {
                    Diffuse("green_bar", LightStyle.Green, At(-0.25f, 2.75f, 0.25f, 2.75f)),
                    Diffuse("glow_shimmer", LightStyle.Green, At(-0.85f, 1.9f)) } },
                // The Oxygen Mask Checkpoint's arrows, which light as a Duplicant passes.
                { OxygenMaskMarkerConfig.ID, new[] {
                    Diffuse(Color.Lerp(LightStyle.Green, LightStyle.Yellow, 0.5f), Working,
                        At(0f, 1.85f)) } },
                // The Power Control Station's lamp, green while it can be used and red while not.
                // It is between two tiles.
                { PowerControlStationConfig.ID, new[] {
                    Point(LightStyle.Green, Powered, At(-0.25f, 0.78f, 0.25f, 0.78f)),
                    Point(LightStyle.Red, new[] { "off" }, At(-0.25f, 0.78f, 0.25f, 0.78f)) } },
                // The screen and overhead light of the Remote Controller.
                { RemoteWorkTerminalConfig.ID, new[] {
                    Diffuse(LightStyle.Magenta, Controlling,
                        At(-1.15f, 1.45f, 0f, 2.7f, 0.8f, 2.7f)) } },
                // The burner under the Research Station's flask.
                { ResearchCenterConfig.ID, new[] {
                    Diffuse("flame_bloom", LightStyle.Orange, At(0.55f, 1.45f)) } },
                // The Exosuit Forge's battery, which blinks all the while it works, and the cyan
                // bar on its right. The art draws the bar as a gauge that the game never drives.
                { SuitFabricatorConfig.ID, new[] {
                    Diffuse(LightStyle.Green, new[] { "working_loop" }, At(-1.47f, 0.2f)),
                    Diffuse(LightStyle.Cyan, Powered, At(1.44f, 1.45f)) } },
                #endregion

                #region Utilities
                // The wood fire under the Ice Liquefier, alight while it boils.
                { IceKettleConfig.ID, new[] {
                    Diffuse(LightStyle.Orange,
                        new[] { "boiling_pre", "boiling_loop", "boiling_pst" },
                        At(0.15f, 0.3f)) } },
                // The Space Heater's coil.
                { SpaceHeaterConfig.ID, new[] {
                    Diffuse("halo_bloom", LightStyle.DeepOrange, At(-0.5f, 1.3f, 0.5f, 1.3f)) } },
                { SweepBotStationConfig.ID, new[] {
                    // The lamp while Sweepy sleeps in its dock.
                    Point("green light", LightStyle.Green, At(0.78f, 0.65f)),
                    // The glow as Sweepy empties into its dock.
                    Diffuse("glow", LightStyle.Green, At(-0.5f, 0.5f, 0.5f, 0.5f)) } },
                #endregion

                #region Automation
                // The red panel on the Space Scanner, which flashes while it detects something.
                { CometDetectorConfig.ID, new[] {
                    Diffuse("meteor_flashing", LightStyle.Red, At(0.3f, 0.35f)) } },
                // The rings and lamps of the Automation Receiver, one tile.
                { LogicInterasteroidReceiverConfig.ID, new[] {
                    Diffuse("on_glow", LightStyle.Green, At(0f, 0.5f)) } },
                // The rings and lamps of the Automation Broadcaster, one tile. Its rings are nearly
                // white.
                { LogicInterasteroidSenderConfig.ID, new[] {
                    Diffuse("on_glow", LightStyle.Green, At(0f, 0.7f))
                        .But(Look.TakesColour) } },
                #endregion

                #region Shipping
                // The panel on the base of the Auto-Miner.
                { AutoMinerConfig.ID, new[] {
                    Diffuse("light_bloom", LightStyle.Yellow, At(-0.73f, 0.46f)) } },
                // The dome on top of the Conveyor Loader.
                { SolidConduitInboxConfig.ID, new[] {
                    Point("light_bloom", LightStyle.Yellow, At(0f, 1.75f, 0f, 2.25f)) } },
                // The lamp on the Conveyor Filter.
                { SolidFilterConfig.ID, new[] {
                    Point("light_bloom", LightStyle.Yellow,
                        At(0.25f, 0.75f, 0.75f, 0.75f, 0.25f, 1.25f, 0.75f, 1.25f)) } },
                // The scanner stripes of the Conveyor Meter, while items pass.
                { SolidLimitValveConfig.ID, new[] {
                    Diffuse("light_bloom_scan", LightStyle.Teal, At(0f, 0.65f)) } },
                // The lamp on the Auto-Sweeper's antenna.
                { SolidTransferArmConfig.ID, new[] {
                    Point("light_bloom", LightStyle.Yellow, At(-0.65f, 0.9f)) } },
                #endregion

                #region Rocketry
                // The Targeting Beacon's bulb, which blinks while it works.
                { LandingBeaconConfig.ID, new[] {
                    Point("light", LightStyle.Green, At(0f, 2.3f)) } },
                #endregion

                #region Radiation
                // The honeycomb of the Radbolt Generator, while it takes in radiation.
                { HighEnergyParticleSpawnerConfig.ID, new[] {
                    Diffuse(LightStyle.Green, Working, At(0f, 0.4f)) } },
                // The four pads about the head of the Manual Radbolt Generator.
                { ManualHighEnergyParticleSpawnerConfig.ID, new[] {
                    Diffuse(LightStyle.Green, Working, At(0f, 2.6f)) } },
                // The two console screens of the Research Reactor.
                { NuclearReactorConfig.ID, new[] {
                    Diffuse(LightStyle.Teal, Intact, At(0.82f, 1.17f, 2.45f, 3.43f)) } },
                // The green front of the Radiation Lamp.
                { RadiationLightConfig.ID, new[] {
                    Diffuse(LightStyle.Green, new[] { "on" }, At(0.4f, 0.6f)) } },
                { UraniumCentrifugeConfig.ID, new[] {
                    // The status lamps on the side of the Uranium Centrifuge.
                    Point(LightStyle.Green, Powered,
                        At(1.2f, 1.75f, 1.7f, 1.75f, 1.2f, 2.25f, 1.7f, 2.25f)),
                    // The two windows of the Uranium Centrifuge.
                    Diffuse(LightStyle.Green, Working, At(-0.57f, 1.76f, -0.99f, 3.52f)) } },
                #endregion

                #region Rocket modules
                // The beacon on the tip of the Solo Spacefarer Nosecone, which flashes while the
                // rocket is ready to launch.
                { HabitatModuleSmallConfig.ID, new[] {
                    Point("light_glow", LightStyle.Red, At(0.12f, 2.64f)) } },
                // The Cartographic Module's screen, which is two tiles tall.
                { ScannerModuleConfig.ID, new[] {
                    Diffuse("screen_light", LightStyle.Green, At(1.05f, 2.6f, 1.05f, 3.5f)) } },
                #endregion

                #region Not in a build menu
                // The two crystals of the Anti Entropy Thermo-Nullifier, which the game pulses a
                // glow around while it runs. They bob, and each is drawn across two tiles.
                { MassiveHeatSinkConfig.ID, new[] {
                    Point("crystal1", LightStyle.Magenta, Working, At(-1.54f, 1.5f, -1.54f, 2.4f))
                        .But(Look.WellLit),
                    Point("crystal2", LightStyle.Magenta, Working, At(1.48f, 1.5f, 1.48f, 2.4f))
                        .But(Look.WellLit) } },
                // The crystal of the Temporal Tear Opener, which glows once it can take radbolts.
                { TemporalTearOpenerConfig.ID, new[] {
                    Diffuse(LightStyle.Magenta,
                        new[] { "inert", "working_pre", "working_loop", "working_pst" },
                        At(-0.7f, 1.7f, 0f, 1.7f, 0.7f, 1.7f)) } },
                #endregion

                #region Airlock Door mod
                // Peter Han's Airlock Door and its insulated version.
                { "PAirlockDoor", AirlockLamps },
                { "PAirlockDoorInsulated", AirlockLamps },
                #endregion

                #region Giga-watt Wire mod
                // Giga-watt Wire's two transformers, which wear the art of the large one.
                { "PowerTransformer100kW", new[] {
                    Diffuse(LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f)) } },
                { "PowerTransformer2MW", new[] {
                    Diffuse(LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f)) } },
                #endregion

                #region Resource Count Sensor mod
                // The mod's sensor wears the Germ Sensor's art, and is lit as that is: green while
                // it sends a green signal and red while not. It is no Switch, so has its place here.
                { "ResourceCountSensor", new[] {
                    Diffuse(LightStyle.Green, new[] { "on_pre", "on_loop" }, At(0f, 0.5f)),
                    Diffuse(LightStyle.Red, new[] { "on_pst", "off" }, At(0f, 0.5f)) } },
                #endregion
            };

        private static readonly Dictionary<string, Lamp[]> RonivanLamps = RonivanLegacyLamps();

        public static void Add(GameObject owner, KBatchedAnimController anim, string id)
        {
            if (!Lamps.TryGetValue(id, out var lamps) && !RonivanLamps.TryGetValue(id, out lamps))
            {
                return;
            }

            foreach (Lamp lamp in lamps)
            {
                Color Colour()
                {
                    if (lamp.States != null)
                    {
                        // Where no state matches, the default colour is Color.clear.
                        return lamp.States.FirstOrDefault(
                            state => state.LitIn.Any(name => anim.currentAnim == name)).Colour;
                    }

                    bool lit = lamp.LitIn != null
                        ? lamp.LitIn.Any(name => anim.currentAnim == name)
                        // The Data Miner's lamp is drawn even while it is off.
                        : anim.Draws(lamp.Sprite) && !(lamp.IsPoint && anim.currentAnim == "off");
                    return lit ? lamp.Colour : Color.clear;
                }

                if (lamp.IsPoint)
                {
                    StateLight light = StateLight.Add(owner, Colour).Point(lamp.Places);
                    light.Pin(Middle(lamp.Places));
                    if (lamp.Sprite != null)
                    {
                        light.Follow(lamp.Sprite);
                    }

                    lamp.Treat(light);
                    continue;
                }

                foreach (Vector2 place in lamp.Places)
                {
                    StateLight light = StateLight.Add(owner, Colour);
                    light.Pin(place);
                    lamp.Treat(light);
                }
            }
        }

        private static Lamp Diffuse(Color colour, string[] litIn, Vector2[] places)
        {
            return new Lamp { Colour = colour, LitIn = litIn, Places = places };
        }

        private static Lamp Diffuse(string sprite, Color colour, Vector2[] places)
        {
            return new Lamp { Colour = colour, Sprite = sprite, Places = places };
        }

        private static Lamp Diffuse(
            Vector2[] places, params (string[] LitIn, Color Colour)[] states)
        {
            return new Lamp { Places = places, States = states };
        }

        private static Lamp Point(Color colour, string[] litIn, Vector2[] tiles)
        {
            Lamp lamp = Diffuse(colour, litIn, tiles);
            lamp.IsPoint = true;
            return lamp;
        }

        private static Lamp Point(string sprite, Color colour, Vector2[] tiles)
        {
            Lamp lamp = Diffuse(sprite, colour, tiles);
            lamp.IsPoint = true;
            return lamp;
        }

        private static Lamp Point(string sprite, Color colour, string[] litIn, Vector2[] tiles)
        {
            Lamp lamp = Point(colour, litIn, tiles);
            lamp.Sprite = sprite;
            return lamp;
        }

        private static Lamp Point(Vector2[] tiles, params (string[] LitIn, Color Colour)[] states)
        {
            Lamp lamp = Diffuse(tiles, states);
            lamp.IsPoint = true;
            return lamp;
        }
    }

    #endregion
}
