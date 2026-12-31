using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Buildings as they spawn

    // The one patch on the game's buildings as they spawn, which lights each from the lamp tables,
    // and by the method for it if it has one.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_Patch
    {
        private static readonly Dictionary<string, Action<GameObject, KBatchedAnimController>>
            OneOffs = new Dictionary<string, Action<GameObject, KBatchedAnimController>>
            {
                #region Oxygen
                { UnderwaterBreathingStationConfig.ID,
                    BuildingLamps.GreenRedLamp(new Vector2(0.6f, 0.61f)) },
                #endregion

                #region Power
                { HydrogenGeneratorConfig.ID, BuildingLamps.LightHydrogenGenerator },
                { SmallElectrobankDischargerConfig.ID,
                    BuildingLamps.GreenRedLamp(new Vector2(-0.25f, 0.1f)) },
                { LargeElectrobankDischargerConfig.ID,
                    BuildingLamps.GreenRedLamp(new Vector2(0.1f, 0.75f)) },
                #endregion

                #region Ventilation
                { GasBottlerConfig.ID, BuildingLamps.LightCanisterFiller },
                #endregion

                #region Medicine
                { OilChangerConfig.ID, BuildingLamps.LightLubricationStation },
                { AdvancedDoctorStationConfig.ID, BuildingLamps.LightDiseaseClinic },
                #endregion

                #region Operations
                { ResetSkillsStationConfig.ID, BuildingLamps.LightSkillScrubber },
                { RemoteWorkerDockConfig.ID, BuildingLamps.LightRemoteDock },
                { AdvancedCraftingTableConfig.ID, BuildingLamps.LightSolderingStation },
                #endregion

                #region Utilities
                { UnderwaterVentDrillConfig.ID, BuildingLamps.LightMarineDrill },
                { LiquidHeaterConfig.ID, BuildingLamps.LightTepidizer },
                { IceMachineConfig.ID, BuildingLamps.LightIceMaker },
                #endregion

                #region Automation
                { CometDetectorConfig.ID, ScannerLights.Add },
                #endregion

                #region Rocketry
                { ClusterTelescopeConfig.ID, RocketryLights.LightTelescope },
                { ClusterTelescopeEnclosedConfig.ID, RocketryLights.LightEnclosedTelescope },
                { MissionControlConfig.ID, RocketryLights.LightMissionControl },
                { MissionControlClusterConfig.ID, RocketryLights.LightMissionControl },
                { LaunchPadConfig.ID, RocketryLights.LightRocketPlatform },
                { RoboPilotCommandModuleConfig.ID, RocketryLights.LightRoboPilot },
                { RocketControlStationConfig.ID, RocketryLights.LightControlStation },
                { RailGunConfig.ID, RocketryLights.LightInterplanetaryLauncher },
                { MissileLauncherConfig.ID, RocketryLights.LightMeteorBlaster },
                #endregion

                #region Rocket modules
                { RoboPilotModuleConfig.ID, RocketryLights.LightRoboPilot },
                { OrbitalCargoModuleConfig.ID, RocketryLights.LightOrbitalCargoModule },
                { ScoutModuleConfig.ID, RocketryLights.LightRoversModule },
                { ResearchClusterModuleConfig.ID, RocketryLights.LightResearchModule },
                #endregion

                #region Radiation
                { HighEnergyParticleSpawnerConfig.ID, RadiationLights.LightGenerator },
                { HighEnergyParticleRedirectorConfig.ID,
                    RadiationLights.Redirector(new Vector2(0f, 0.57f)) },
                { HEPBridgeTileConfig.ID, RadiationLights.Redirector(new Vector2(0.48f, 0.51f)) },
                #endregion

                #region Insulated Radbolt Joint Plate mod
                // Sanchozz's Insulated Radbolt Joint Plate, in either of its two styles of art.
                { "HighEnergyParticleWallBridgeRedirector",
                    RadiationLights.Redirector(new Vector2(-1f, 0.5f)) },
                #endregion
            };

        public static void Postfix(BuildingComplete __instance)
        {
            GameObject owner = __instance.gameObject;
            var anim = __instance.GetComponent<KBatchedAnimController>();
            string id = __instance.PrefabID().Name;

            AnimationLamps.Add(owner, anim, id);
            SpriteLamps.Add(owner, anim, id);
            if (OneOffs.TryGetValue(id, out var light))
            {
                light(owner, anim);
            }

            // Rocket ports, whether for liquid, gas or solids, are told by what they do.
            if (owner.GetDef<ModularConduitPortController.Def>() != null)
            {
                BuildingLamps.LightRocketPort(owner, anim);
            }
        }
    }

    #endregion
}
