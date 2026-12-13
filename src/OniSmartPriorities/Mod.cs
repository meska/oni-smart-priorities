using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;
using PeterHan.PLib.UI;
using UnityEngine;

namespace OniSmartPriorities
{
    public sealed class Mod : UserMod2
    {
        internal static KMod.Mod Current { get; private set; }

        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            Current = mod;
            PUtil.InitLibrary();
            new POptions().RegisterOptions(this, typeof(SmartPrioritiesConfig));
            SmartPrioritiesController.Configure(SmartPrioritiesConfig.Load(path));
            Debug.Log("[Smart Priorities] Mod loaded.");
        }
    }

    [HarmonyPatch(typeof(MainMenu), "OnPrefabInit")]
    internal static class MainMenuOnPrefabInitSelfUpdatePatch
    {
        private static void Postfix()
        {
            // El menu xe el primo punto dove Steamworks ga finìo de inizializzarse.
            WorkshopSelfUpdater.Start(Mod.Current);
        }
    }

    [HarmonyPatch(typeof(MinionConfig), nameof(MinionConfig.CreatePrefab))]
    internal static class MinionConfigCreatePrefabPatch
    {
        private static void Postfix(GameObject __result)
        {
            __result.AddOrGet<SmartPrioritiesState>();
        }
    }

    [HarmonyPatch(typeof(BionicMinionConfig), nameof(BionicMinionConfig.CreatePrefab))]
    internal static class BionicMinionConfigCreatePrefabPatch
    {
        private static void Postfix(GameObject __result)
        {
            __result.AddOrGet<SmartPrioritiesState>();
        }
    }

    [HarmonyPatch(typeof(DetailsScreen), "OnPrefabInit")]
    internal static class DetailsScreenOnPrefabInitPatch
    {
        private static void Postfix()
        {
            PUIUtils.AddSideScreenContent<SmartPrioritiesSideScreen>();
        }
    }

    [HarmonyPatch(typeof(JobsTableScreen), "OnActivate")]
    internal static class JobsTableScreenOnActivatePatch
    {
        private static void Postfix(JobsTableScreen __instance)
        {
            SmartPrioritiesJobsColumn.Register(__instance);
        }
    }

    [HarmonyPatch(typeof(ScheduleManager), "OnSpawn")]
    internal static class ScheduleManagerOnSpawnPatch
    {
        private static void Postfix(ScheduleManager __instance)
        {
            SmartPrioritiesController.Reset();
            SleepSpeedupController.Reset();
            EntombedDigController.Reset();
            __instance.gameObject.AddOrGet<SmartPrioritiesTicker>();
            SmartPrioritiesController.TryRebalance();
        }
    }

    internal sealed class SmartPrioritiesTicker : KMonoBehaviour, ISim1000ms
    {
        public void Sim1000ms(float dt)
        {
            // Un solo ticker per colonia: no un callback per ogni duplicante.
            SmartPrioritiesController.TryRebalance();
            SleepSpeedupController.Tick(SmartPrioritiesController.CurrentConfig);
            EntombedDigController.Tick(SmartPrioritiesController.CurrentConfig);
        }
    }

    [HarmonyPatch(typeof(CharacterContainer), "SetInfoText")]
    internal static class CharacterContainerSetInfoTextPatch
    {
        private static void Postfix()
        {
            RecruitmentAdvisorController.Refresh();
        }
    }
}
