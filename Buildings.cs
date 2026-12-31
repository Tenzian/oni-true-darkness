using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Buildings as they spawn

    // The one patch on the game's buildings as they spawn, which lights each from the lamp table,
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
                { LargeElectrobankDischargerConfig.ID,
                    BuildingLamps.GreenRedLamp(new Vector2(0.1f, 0.75f)) },
                { SmallElectrobankDischargerConfig.ID,
                    BuildingLamps.GreenRedLamp(new Vector2(-0.25f, 0.1f)) },
                #endregion

                #region Ventilation
                { GasBottlerConfig.ID, BuildingLamps.LightCanisterFiller },
                #endregion

                #region Medicine
                { AdvancedDoctorStationConfig.ID, BuildingLamps.LightDiseaseClinic },
                { OilChangerConfig.ID, BuildingLamps.LightLubricationStation },
                #endregion

                #region Operations
                { AdvancedCraftingTableConfig.ID, BuildingLamps.LightSolderingStation },
                { RemoteWorkerDockConfig.ID, BuildingLamps.LightRemoteDock },
                { ResetSkillsStationConfig.ID, BuildingLamps.LightSkillScrubber },
                #endregion

                #region Utilities
                { IceMachineConfig.ID, BuildingLamps.LightIceMaker },
                { LiquidHeaterConfig.ID, BuildingLamps.LightTepidizer },
                { UnderwaterVentDrillConfig.ID, BuildingLamps.LightMarineDrill },
                #endregion

                #region Automation
                { CometDetectorConfig.ID, ScannerLights.Add },
                #endregion

                #region Rocketry
                { ClusterTelescopeConfig.ID, RocketryLights.LightTelescope },
                { ClusterTelescopeEnclosedConfig.ID, RocketryLights.LightEnclosedTelescope },
                { LaunchPadConfig.ID, RocketryLights.LightRocketPlatform },
                { MissileLauncherConfig.ID, RocketryLights.LightMeteorBlaster },
                { MissionControlConfig.ID, RocketryLights.LightMissionControl },
                { MissionControlClusterConfig.ID, RocketryLights.LightMissionControl },
                { RailGunConfig.ID, RocketryLights.LightInterplanetaryLauncher },
                { RoboPilotCommandModuleConfig.ID, RocketryLights.LightRoboPilot },
                { RocketControlStationConfig.ID, RocketryLights.LightControlStation },
                #endregion

                #region Rocket modules
                { OrbitalCargoModuleConfig.ID, RocketryLights.LightOrbitalCargoModule },
                { ResearchClusterModuleConfig.ID, RocketryLights.LightResearchModule },
                { RoboPilotModuleConfig.ID, RocketryLights.LightRoboPilot },
                { ScoutModuleConfig.ID, RocketryLights.LightRoversModule },
                #endregion

                #region Radiation
                { HEPBridgeTileConfig.ID, RadiationLights.Redirector(new Vector2(0.48f, 0.51f)) },
                { HighEnergyParticleRedirectorConfig.ID,
                    RadiationLights.Redirector(new Vector2(0f, 0.57f)) },
                { HighEnergyParticleSpawnerConfig.ID, RadiationLights.LightGenerator },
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

            LampTable.Add(owner, anim, id);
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
