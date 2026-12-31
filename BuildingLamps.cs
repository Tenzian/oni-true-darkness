using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TUNING;
using UnityEngine;
using static OniTrueDarkness.Art;

namespace OniTrueDarkness
{
    #region Pumps, valves and temperature control

    // Pumps have lamps: the two large ones while they work, and the Mini Gas Pump a blue one, or a
    // red one while off.
    [HarmonyPatch(typeof(Pump), "OnSpawn")]
    public static class Pump_OnSpawn_Patch
    {
        public static void Postfix(Pump __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            // The Mini Liquid Pump draws both colours with one sprite, which moves between them.
            if (__instance.PrefabID() == LiquidMiniPumpConfig.ID)
            {
                StateLight.Add(__instance.gameObject, () => anim.currentAnim != "off", 0f,
                    LightStyle.Blue, LightStyle.Red)
                    .Point()
                    .Follow("blue_bloom");
                return;
            }

            // The Mini Gas Pump's body is nearly white.
            if (__instance.PrefabID() == GasMiniPumpConfig.ID)
            {
                foreach (var (sprite, colour) in new[] {
                    ("blue_bloom", LightStyle.Blue), ("red_bloom", LightStyle.Red) })
                {
                    StateLight.Add(__instance.gameObject,
                            () => anim.Draws(sprite) ? colour : Color.clear)
                        .TakeAway(0.7f)
                        .Point()
                        .Follow(sprite);
                }

                return;
            }

            // The Liquid Pump's lamp is on the border between its two rows of tiles.
            if (__instance.PrefabID() == LiquidPumpConfig.ID)
            {
                StateLight.Add(__instance.gameObject,
                        () => anim.Draws("lamp_bloom") ? LightStyle.Yellow : Color.clear)
                    .Point(new Vector2(-0.4f, 0.75f), new Vector2(-0.4f, 1.25f))
                    .Follow("lamp_bloom");
                return;
            }

            var lights = __instance.gameObject.AddOrGet<GaugeLights>();
            lights.Add(anim, "lamp_bloom", level => LightStyle.Yellow, point: true);
            lights.Add(anim, "blue_bloom", level => LightStyle.Blue, point: true);
            lights.Add(anim, "red_bloom", level => LightStyle.Red, point: true);
        }
    }

    // Gas and Liquid Valves, and the shutoffs, which are a kind of valve, light up while open.
    [HarmonyPatch(typeof(ValveBase), "OnSpawn")]
    public static class ValveBase_OnSpawn_Patch
    {
        public static void Postfix(ValveBase __instance)
        {
            __instance.gameObject.AddOrGet<GaugeLights>().Add(
                __instance.GetComponent<KBatchedAnimController>(), "light_bloom",
                level => LightStyle.Green, point: true);
        }
    }

    // The Conveyor Shutoff's art has an animation with a red stop sign that the game never plays:
    // one held shut by automation looks as dark as one with no power. This plays it for the former.
    // As the game treats a shutoff with no automation wire as held shut, that shows the sign too.
    public sealed class ShutoffSign : KMonoBehaviour, IRenderEveryTick
    {
        private KBatchedAnimController anim;
        private BuildingEnabledButton button;
        private Operational operational;
        private EnergyConsumer power;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            anim = GetComponent<KBatchedAnimController>();
            button = GetComponent<BuildingEnabledButton>();
            operational = GetComponent<Operational>();
            power = GetComponent<EnergyConsumer>();
        }

        // Watched rather than set on an event, as the game plays the one animation for off for
        // every reason, and nothing says when only the reason changes.
        public void RenderEveryTick(float dt)
        {
            if (anim.currentAnim != "off" && anim.currentAnim != "off_flow")
            {
                return;
            }

            bool held = power.IsPowered && (button == null || button.IsEnabled)
                && !operational.GetFlag(LogicOperationalController.LogicOperationalFlag);
            string wanted = held ? "off_flow" : "off";
            if (anim.currentAnim != wanted)
            {
                // Played once, it shudders and then stays on its last frame.
                anim.Play(wanted);
            }
        }
    }

    // The Conveyor Shutoff shows a green arrow while it is on, and a red stop sign while it is held
    // shut. Its two domes light up with the arrow, and are left to the art: lights on them as well
    // are too bright.
    [HarmonyPatch(typeof(SolidLogicValve), "OnSpawn")]
    public static class SolidLogicValve_OnSpawn_Patch
    {
        public static void Postfix(SolidLogicValve __instance)
        {
            __instance.gameObject.AddOrGet<ShutoffSign>();
            var anim = __instance.GetComponent<KBatchedAnimController>();
            bool IsSignShown(bool stop)
            {
                // The animation for off holds the sign with no picture, which the game still
                // reports as drawn.
                return anim.Draws("stop_symbol") && anim.currentAnim != "off"
                    && (anim.currentAnim == "off_flow") == stop;
            }

            // The sign is midway between the two tiles, so both are lit.
            var tiles = new[] { new Vector2(-0.25f, 0.5f), new Vector2(-0.25f, 1.5f) };
            StateLight.Add(__instance.gameObject, () => IsSignShown(false), 0f,
                LightStyle.Green, Color.clear)
                .Point(tiles)
                .Follow("stop_symbol");
            StateLight.Add(__instance.gameObject, () => IsSignShown(true), 0f,
                LightStyle.Red, Color.clear)
                .Point(tiles)
                .Follow("stop_symbol");
        }
    }

    // The lamp of the Thermo Aquatuner, and of the Thermo Regulator, which glows while they work.
    [HarmonyPatch(typeof(AirConditioner), "OnSpawn")]
    public static class AirConditioner_OnSpawn_Patch
    {
        public static void Postfix(AirConditioner __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            if (__instance.PrefabID() != LiquidConditionerConfig.ID)
            {
                __instance.gameObject.AddOrGet<GaugeLights>().Add(
                    anim, "light_bloom", level => LightStyle.Yellow, point: true);
                return;
            }

            Color LampColour()
            {
                return anim.Draws("light_bloom") ? LightStyle.Yellow : Color.clear;
            }

            // The Aquatuner's lamp is midway between its two bottom tiles, so both are lit.
            StateLight.Add(__instance.gameObject, LampColour)
                .Point(new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f))
                .Follow("light_bloom");
        }
    }

    #endregion

    #region Metal Refinery and Power Bank Charger

    // The Metal Refinery shows a green lamp while it can operate, and a red one below it otherwise.
    [HarmonyPatch(typeof(LiquidCooledRefinery), "OnSpawn")]
    public static class LiquidCooledRefinery_OnSpawn_Patch
    {
        public static void Postfix(LiquidCooledRefinery __instance)
        {
            // The lamps are placed by eye from this building's art, which others need not share.
            if (__instance.PrefabID() != MetalRefineryConfig.ID)
            {
                return;
            }

            var operational = __instance.GetComponent<Operational>();
            StateLight
                .Add(__instance.gameObject, () => operational.IsOperational, 0f,
                    LightStyle.Green, LightStyle.Red)
                .Point()
                .SetPlaces(new Vector2(-0.82f, 1.35f), new Vector2(-0.82f, 0.63f));
        }
    }

    // The Power Bank Charger's lamp is red until it charges, and then green. While it charges, a
    // wheel also turns below the lamp, and arrows light up beside it. Its charge gauge is lit with
    // the other gauges.
    [HarmonyPatch(typeof(ElectrobankCharger.Instance), MethodType.Constructor,
        typeof(IStateMachineTarget), typeof(ElectrobankCharger.Def))]
    public static class ElectrobankCharger_Instance_Patch
    {
        public static void Postfix(ElectrobankCharger.Instance __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            bool IsCharging()
            {
                return anim.Draws("green_light_bloom");
            }

            // Measured from the art. The lamp's light serves the arrows beside it too.
            StateLight.Add(anim.gameObject, IsCharging, 0f, LightStyle.Green, LightStyle.Red)
                .Point()
                .SetPlaces(new Vector2(-0.2f, 1.08f), new Vector2(-0.2f, 1.08f));
            StateLight.Add(anim.gameObject, IsCharging, 0.53f, LightStyle.Green, Color.clear)
                .SetPlaces(new Vector2(0.07f, 0.53f), new Vector2(0.07f, 0.53f));
        }
    }

    #endregion

    #region Buildings with a method each

    // Buildings that need more to go by than the lamp tables hold. Buildings.cs says which building
    // gets which.
    public static class BuildingLamps
    {
        private static readonly string[] DockDark = { "off", "off_full", "off_empty" };

        #region Oxygen and Power

        // Lamps that the art draws green while the building is at work, or can be used, and red
        // while not. The Breathing Station takes no power, so its lamp is red for want of oxygen;
        // the dischargers are green while they discharge. The place is in tiles from the origin of
        // the art.
        public static Action<GameObject, KBatchedAnimController> GreenRedLamp(Vector2 place)
        {
            return (owner, anim) =>
            {
                Color LampColour()
                {
                    if (anim.Draws("green_light_bloom"))
                    {
                        return LightStyle.Green;
                    }

                    return anim.Draws("red_light_bloom") ? LightStyle.Red : Color.clear;
                }

                StateLight.Add(owner, LampColour).Point().Pin(place);
            };
        }

        #endregion

        #region Power

        // The Hydrogen Generator's bulb rides a piston, and glows only on the way down.
        public static void LightHydrogenGenerator(GameObject owner, KBatchedAnimController anim)
        {
            Color BulbColour()
            {
                return anim.Draws("light_bloom") ? LightStyle.Yellow : Color.clear;
            }

            // Its light stays in the four tiles that the bulb rides among: it is on the border
            // between two columns, and goes from one row to the next.
            StateLight.Add(owner, BulbColour)
                .Point(At(0.72f, 1.5f, 1.22f, 1.5f, 0.72f, 2.5f, 1.22f, 2.5f))
                .Follow("light_bloom");
        }

        #endregion

        #region Ventilation

        // The cyan rocker of the Canister Filler pops up to show that a canister is ready.
        public static void LightCanisterFiller(GameObject owner, KBatchedAnimController anim)
        {
            Color ReadyColour()
            {
                KAnim.Anim current = anim.GetCurrentAnim();
                if (current == null)
                {
                    return Color.clear;
                }

                // It pops up early in the bottling animation, and drops late in the emptying one.
                int step = anim.GetCurrentFrameIndex() - current.firstFrameIdx;
                bool up = anim.currentAnim == "ready"
                    || (anim.currentAnim == "working" && step >= 10)
                    || (anim.currentAnim == "pick_up" && step <= 90);
                return up ? LightStyle.Cyan : Color.clear;
            }

            StateLight.Add(owner, ReadyColour).Point().Follow("button");
        }

        #endregion

        #region Medicine

        // The Disease Clinic's lamp. The chamber below it is left unlit: with a patient's hat in
        // there too, it was far too bright.
        public static void LightDiseaseClinic(GameObject owner, KBatchedAnimController anim)
        {
            Color LampColour()
            {
                return anim.Draws("light_bloom") ? LightStyle.Yellow : Color.clear;
            }

            StateLight.Add(owner, LampColour).Point().Follow("light_bloom");
        }

        // The headrest, screen and ready lamp of the Lubrication Station.
        public static void LightLubricationStation(GameObject owner, KBatchedAnimController anim)
        {
            Color InUse(Color colour)
            {
                return anim.currentAnim == "working_loop" ? colour : Color.clear;
            }

            // The lamp is a gauge of its own to the game, lit for as long as the station is ready.
            Color ReadyColour()
            {
                var changer = owner.GetSMI<OilChanger.Instance>();
                return changer != null && changer.IsInsideState(changer.sm.operational.ready)
                    ? LightStyle.Green
                    : Color.clear;
            }

            StateLight.Add(owner, () => InUse(LightStyle.Yellow)).Pin(new Vector2(-1.05f, 2.65f));
            StateLight.Add(owner, () => InUse(LightStyle.Green)).Pin(new Vector2(0.6f, 1.5f));
            // The ready lamp is on the white tank.
            StateLight.Add(owner, ReadyColour)
                .TakeAway()
                .Point(new Vector2(0.2f, 2.3f), new Vector2(0.7f, 2.3f))
                .Pin(new Vector2(0.45f, 2.3f));
        }

        #endregion

        #region Operations

        // The Skill Scrubber's lamp is green while it can be used and red while not.
        public static void LightSkillScrubber(GameObject owner, KBatchedAnimController anim)
        {
            // The lamp rides the chamber, which moves while it works.
            StatusLamp(owner, anim, LightStyle.Green).Follow("chamber_lock_indicator_fg");
        }

        // The Soldering Station's lamp is green while it can be used and red while not. It has a
        // yellow lamp and an orange control panel besides.
        public static void LightSolderingStation(GameObject owner, KBatchedAnimController anim)
        {
            StatusLamp(owner, anim, LightStyle.Green).Pin(new Vector2(0.1f, 2.57f));
            StateLight.Add(owner, () => LightStyle.Yellow)
                .Point(new Vector2(0.2f, 1.9f), new Vector2(0.7f, 1.9f))
                .Pin(new Vector2(0.45f, 1.9f));
            StateLight.Add(owner, () => LightStyle.Orange).Pin(new Vector2(1f, 1.25f));

            Color SparkColour()
            {
                return anim.Draws("spark_individual") ? LightStyle.Yellow : Color.clear;
            }

            // The flash of the soldering, inside the chamber.
            StateLight.Add(owner, SparkColour).Pin(new Vector2(-0.6f, 1.2f));
        }

        // The back panel and rings of the Remote Worker Dock. Its animations are many, and only
        // those named as off are dark.
        public static void LightRemoteDock(GameObject owner, KBatchedAnimController anim)
        {
            Color WhileOn(Color colour)
            {
                return DockDark.Any(name => anim.currentAnim == name) ? Color.clear : colour;
            }

            StateLight.Add(owner, () => WhileOn(LightStyle.Blue))
                .Pin(new Vector2(0f, 1.5f));
            StateLight.Add(owner, () => WhileOn(LightStyle.Magenta))
                .Pin(new Vector2(0f, 0.6f));
        }

        #endregion

        #region Utilities

        // The Liquid Tepidizer's two bulbs, one green and one red while it heats, both red at its
        // hardest, and its coil: a glow that spills a tile up and down, or in turbo mode a lamp.
        public static void LightTepidizer(GameObject owner, KBatchedAnimController anim)
        {
            Color BulbColour(Color working)
            {
                if (anim.currentAnim == "working_loop")
                {
                    return working;
                }

                return anim.currentAnim == "working_loop_turbo" ? LightStyle.Red : Color.clear;
            }

            bool Turbo()
            {
                return anim.currentAnim == "working_loop_turbo";
            }

            Color CoilColour()
            {
                return anim.Draws("glow_bloom") && !Turbo() ? LightStyle.Orange : Color.clear;
            }

            Color TurboColour()
            {
                return Turbo() ? LightStyle.Orange : Color.clear;
            }

            // The bulbs stand on the two ends, in the tiles above the building.
            StateLight.Add(owner, () => BulbColour(LightStyle.Green))
                .Point()
                .Pin(new Vector2(-1.55f, 1.25f));
            StateLight.Add(owner, () => BulbColour(LightStyle.Red))
                .Point()
                .Pin(new Vector2(1.52f, 1.25f));

            foreach (float across in new[] { -1.5f, -0.5f, 0.5f, 1.5f })
            {
                StateLight.Add(owner, CoilColour).Pin(new Vector2(across, 0.5f));
                StateLight.Add(owner, CoilColour).Halve().Pin(new Vector2(across, 1.5f));
                StateLight.Add(owner, CoilColour).Halve().Pin(new Vector2(across, -0.5f));
            }

            // Two lamps of 750 lux add to 1500 over the coil, which has no middle tile for one.
            foreach (float across in new[] { -0.5f, 0.5f })
            {
                StateLight.Add(owner, TurboColour)
                    .Restyle(light =>
                    {
                        light.Lux = 750;
                        light.Range = LIGHT2D.FLOORLAMP_RANGE;
                        light.IntensityAnimation = 2f;
                        light.drawOverlay = true;
                        light.overlayColour = LightStyle.Orange;
                    })
                    .Pin(new Vector2(across, 0.5f));
            }
        }

        // The Ice Maker's lamp is blue while it can be used and red while not.
        public static void LightIceMaker(GameObject owner, KBatchedAnimController anim)
        {
            StatusLamp(owner, anim, LightStyle.Blue).Pin(new Vector2(-0.3f, 1.85f));
        }

        // The Marine Drill's two lamps: orange while it drills, and blue for as long as it is able
        // to. Its animation is the same when it is off as when it is waiting.
        public static void LightMarineDrill(GameObject owner, KBatchedAnimController anim)
        {
            var operational = owner.GetComponent<Operational>();

            Color DrillingColour()
            {
                return anim.currentAnim == "working_pre" || anim.currentAnim == "working_loop"
                    || anim.currentAnim == "working_pst" ? LightStyle.Orange : Color.clear;
            }

            StateLight.Add(owner, DrillingColour)
                .Point()
                .Pin(new Vector2(0.58f, 3.62f));
            StateLight.Add(owner,
                () => operational.IsOperational ? LightStyle.Blue : Color.clear)
                .Point()
                .Pin(new Vector2(1.54f, 3.15f));
        }

        #endregion

        #region Rocketry

        // The arrow and rocket on the screen of a rocket port, whether for liquid, gas or solids.
        // The art lights them while a rocket is docked, and blinks them during a transfer.
        public static void LightRocketPort(GameObject owner, KBatchedAnimController anim)
        {
            Color IconColour()
            {
                return anim.Draws("arrow_fx") || anim.Draws("rocket_fx")
                    ? LightStyle.Cyan
                    : Color.clear;
            }

            // The screen is two tiles tall.
            foreach (float up in new[] { 0.5f, 1.5f })
            {
                StateLight.Add(owner, IconColour).Pin(new Vector2(-0.15f, up));
            }
        }

        #endregion

        #region Shared

        // A lamp that the art draws in one colour while its building can be used, and red while
        // not.
        private static StateLight StatusLamp(
            GameObject owner, KBatchedAnimController anim, Color ready)
        {
            return StateLight.Add(owner, () => anim.currentAnim == "off" ? LightStyle.Red : ready)
                .Point();
        }

        #endregion
    }

    #endregion

    #region Auto-Miner and tune-up gadget

    // The glow at the tip of the Auto-Miner's gun while it digs. The gun is an object of its own,
    // which turns about its base to aim.
    [HarmonyPatch(typeof(AutoMiner), "OnSpawn")]
    public static class AutoMiner_OnSpawn_Patch
    {
        private static readonly AccessTools.FieldRef<AutoMiner, GameObject> Gun =
            AccessTools.FieldRefAccess<AutoMiner, GameObject>("arm_go");

        // From the base of the gun to its tip, as it is drawn pointing straight up.
        private static readonly Vector3 Tip = new Vector3(0f, 1.23f, 0f);

        public static void Postfix(AutoMiner __instance)
        {
            Transform gun = Gun(__instance).transform;
            var anim = gun.GetComponent<KBatchedAnimController>();

            Color TipColour()
            {
                return anim.currentAnim == "gun_digging" ? LightStyle.Yellow : Color.clear;
            }

            StateLight.Add(__instance.gameObject, TipColour)
                .Restyle(RobotLights.SpreadForMoving)
                .Track(() => gun.position + gun.rotation * Tip);
        }
    }

    // A tuned up generator carries a gadget with a blue lamp, which is hidden otherwise. The lamp
    // rides the generator's moving parts: its rays go with it, while its light stays put, where the
    // lamp is at rest. Tended farm plants have no gadget, and nor does the art of the Tidal
    // Turbine.
    [HarmonyPatch(typeof(Tinkerable), "OnSpawn")]
    public static class Tinkerable_OnSpawn_Patch
    {
        // The tiles of the bulbs that are on a border between two.
        private static readonly Dictionary<string, Vector2[]> Astride =
            new Dictionary<string, Vector2[]>
            {
                #region Power
                { WoodGasGeneratorConfig.ID,
                    At(-0.25f, 2.73f, 0.25f, 2.73f) },
                { PeatGeneratorConfig.ID,
                    At(1.04f, 1.75f, 1.04f, 2.25f) },
                #endregion
            };

        public static void Postfix(Tinkerable __instance)
        {
            if (__instance.boostSymbolNames == null)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            KAnim.Anim rest = anim.GetAnim("on");
            if (rest == null || !TryGetBulb(anim, rest.firstFrameIdx, out Vector2 resting))
            {
                return;
            }

            var effects = __instance.GetComponent<Klei.AI.Effects>();
            Color Colour()
            {
                return effects.HasEffect(__instance.addedEffect) ? LightStyle.Cyan : Color.clear;
            }

            if (!Astride.TryGetValue(__instance.PrefabID().Name, out Vector2[] lit))
            {
                lit = new[] { resting };
            }

            StateLight.Add(__instance.gameObject, Colour)
                .Point(lit)
                .Track(() => anim.InWorld(
                    TryGetBulb(anim, anim.GetCurrentFrameIndex(), out Vector2 bulb)
                        ? bulb
                        : resting));
        }

        /// <summary>
        /// Where the gadget's bulb is, in tiles from the origin of the art. The lamp's bloom is one
        /// sprite, of the bulb on top of the gadget and a strip along its foot, so the sprite's
        /// middle is on neither. Some generators carry the gadget on its side or upside down.
        /// </summary>
        private static bool TryGetBulb(
            KBatchedAnimController anim, int frameIndex, out Vector2 bulb)
        {
            bulb = Vector2.zero;
            KBatchGroupData data = anim.GetBatch()?.group.data;
            if (data == null || !data.TryGetFrame(frameIndex, out KAnim.Anim.Frame frame))
            {
                return false;
            }

            var symbol = new KAnimHashedString("blue_light_bloom");
            for (int i = frame.firstElementIdx; i < frame.firstElementIdx + frame.numElements; i++)
            {
                KAnim.Anim.FrameElement element = data.GetFrameElement(i);
                if (element.symbol != symbol)
                {
                    continue;
                }

                var sprite = data.GetSymbol(symbol).GetFrame(element.frame, data);
                Vector2 point = (sprite.bboxMin + sprite.bboxMax) / 2f;
                // The art has down as positive.
                point.y -= (sprite.bboxMax.y - sprite.bboxMin.y) * 0.28f;
                Vector3 art = ((Matrix4x4)element.transform).MultiplyPoint(point);
                bulb = new Vector2(art.x, -art.y) / 200f;
                return true;
            }

            return false;
        }
    }

    #endregion
}
