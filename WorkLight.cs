using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Klei.AI;
using TUNING;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Lit and dark workspaces

    // Raises what Lit Workspace asks for, from any light at all to 1000 lux ("Well Lit"), and slows
    // work done in less than 500 (very dim or darker). A lone hat gives 500, which does neither.
    // The Dark Workspace penalty option turns both off at 0.
    [HarmonyPatch(typeof(Workable), nameof(Workable.GetEfficiencyMultiplier))]
    public static class Workable_GetEfficiencyMultiplier_Patch
    {
        private static StatusItem darkWorkspace;

        /// <summary>Dark Workspace, shown on a Duplicant as Lit Workspace is.</summary>
        public static StatusItem DarkWorkspace => darkWorkspace ?? (darkWorkspace = Create());

        /// <summary>The game lights a workspace above this lux.</summary>
        public static int LitAbove(int usual)
        {
            return LightStyle.Chosen.DarkPenalty > 0
                ? DUPLICANTSTATS.STANDARD.Light.MEDIUM_LIGHT - 1
                : usual;
        }

        public static void Postfix(
            Workable __instance, WorkerBase worker, ref float __result,
            bool ___lightEfficiencyBonus, float ___minimumAttributeMultiplier,
            ref Guid ___lightEfficiencyBonusStatusItemHandle)
        {
            // The game withdraws Lit Workspace part way through a task without forgetting that it
            // gave it, and then never gives it back.
            if (!__instance.currentlyLit)
            {
                ___lightEfficiencyBonusStatusItemHandle = Guid.Empty;
            }

            int penalty = LightStyle.Chosen.DarkPenalty;
            int cell = Grid.PosToCell(worker);
            bool dark = penalty > 0 && ___lightEfficiencyBonus
                && Grid.IsValidCell(cell)
                && Grid.LightIntensity[cell] < DUPLICANTSTATS.STANDARD.Light.LOW_LIGHT;
            if (dark)
            {
                __result = Mathf.Max(__result - penalty / 100f, ___minimumAttributeMultiplier);
            }

            worker.GetComponent<KSelectable>().ToggleStatusItem(DarkWorkspace, dark);

            // The game takes Lit Workspace off only through the task that gave it, so it stays on
            // if what was being worked on is destroyed first. That went unseen while any light at
            // all earned it.
            if (Grid.IsValidCell(cell)
                && Grid.LightIntensity[cell] <= LitAbove(DUPLICANTSTATS.STANDARD.Light.NO_LIGHT))
            {
                worker.GetComponent<KSelectable>().RemoveStatusItem(
                    Db.Get().DuplicantStatusItems.LightWorkEfficiencyBonus);
            }
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            bool found = false;
            foreach (CodeInstruction instruction in code)
            {
                yield return instruction;
                if (instruction.operand is FieldInfo field
                    && field.Name == nameof(DUPLICANTSTATS.LIGHT.NO_LIGHT))
                {
                    found = true;
                    yield return CodeInstruction.Call(
                        typeof(Workable_GetEfficiencyMultiplier_Patch), nameof(LitAbove));
                }
            }

            if (!found)
            {
                Debug.LogWarning("[oni-true-darkness] Lit Workspace could not be changed.");
            }
        }

        private static StatusItem Create()
        {
            var item = new StatusItem(
                "TrueDarknessDarkWorkspace",
                "Dark Workspace",
                "Poor visibility from a lack of " + STRINGS.UI.PRE_KEYWORD + "Light"
                    + STRINGS.UI.PST_KEYWORD + " is making this Duplicant work slower:\n    {0} Speed",
                "",
                StatusItem.IconType.Info,
                NotificationType.BadMinor,
                allow_multiples: false,
                OverlayModes.None.ID);
            item.resolveTooltipCallback = (text, data) => string.Format(
                text, GameUtil.GetFormattedPercent(-LightStyle.Chosen.DarkPenalty));
            item.resolveTooltipCallback_shouldStillCallIfDataIsNull = true;
            return item;
        }
    }

    // The calorie rate shown during a meal is for display only, as the calories come with the food.
    // The game has a figure for a lit meal but none for a slowed one.
    [HarmonyPatch(typeof(Edible), "OnWorkTick")]
    public static class Edible_OnWorkTick_Patch
    {
        // As the game has it for a meal that is neither lit nor slowed.
        private const float CaloriesPerSecond = 50000f;

        public static void Prefix(
            Edible __instance, WorkerBase worker, AttributeModifier ___caloriesModifier)
        {
            if (!__instance.currentlyLit)
            {
                ___caloriesModifier.SetValue(
                    CaloriesPerSecond * __instance.GetEfficiencyMultiplier(worker));
            }
        }
    }

    [HarmonyPatch(typeof(Workable), nameof(Workable.StopWork))]
    public static class Workable_StopWork_Patch
    {
        public static void Postfix(WorkerBase workerToStop)
        {
            if (workerToStop != null && workerToStop.TryGetComponent(out KSelectable selectable))
            {
                selectable.RemoveStatusItem(Workable_GetEfficiencyMultiplier_Patch.DarkWorkspace);
            }
        }
    }

    #endregion
}
