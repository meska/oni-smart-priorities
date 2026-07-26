using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OniSmartPriorities
{
    public static class SmartPrioritiesController
    {
        private static SmartPrioritiesConfig config = new SmartPrioritiesConfig();
        private static float nextRebalanceTime = -1f;

        public static void Configure(SmartPrioritiesConfig loadedConfig)
        {
            config = loadedConfig ?? new SmartPrioritiesConfig();
        }

        public static void Reset()
        {
            // Un nuovo save riparte da zero, no dal tempo della colonia precedente.
            nextRebalanceTime = -1f;
        }

        public static void RequestRebalance()
        {
            nextRebalanceTime = -1f;
        }

        public static void TryRebalance()
        {
            if (GameClock.Instance == null || Db.Get() == null)
            {
                return;
            }

            var now = GameClock.Instance.GetTime();
            if (nextRebalanceTime >= 0f && now < nextRebalanceTime)
            {
                return;
            }

            nextRebalanceTime = now + config.RebalanceIntervalSeconds;

            try
            {
                Rebalance();
            }
            catch (Exception exception)
            {
                // La mod no ga mai da fermar el sim se Klei cambia una API.
                Debug.LogError(
                    $"[Smart Priorities] Rebalance failed: {exception}");
            }
        }

        private static void Rebalance()
        {
            var liveIdentities = Components.LiveMinionIdentities.Items
                .Where(identity => identity != null && !identity.HasTag(GameTags.Dead))
                .ToList();
            AutoSkillController.TryLearnForColony(liveIdentities, config);

            var workers = liveIdentities
                .Select(identity => new Worker(identity))
                .Where(worker => worker.IsValid && worker.State.Enabled)
                .ToList();

            if (workers.Count == 0)
            {
                return;
            }

            var changedPriorities = 0;
            var uncoveredGroups = new List<string>();

            foreach (var group in Db.Get().ChoreGroups.resources)
            {
                if (!group.userPrioritizable)
                {
                    continue;
                }

                var eligibleWorkers = workers
                    .Where(worker => !worker.Consumer.IsChoreGroupDisabled(group))
                    .ToList();

                if (eligibleWorkers.Count == 0)
                {
                    uncoveredGroups.Add(group.Name);
                    continue;
                }

                var levels = eligibleWorkers.ToDictionary(
                    worker => worker.Id,
                    worker => worker.Consumer.GetAssociatedSkillLevel(group));
                var fixedPriority = GetFixedPriority(group);
                var priorities = PriorityPolicy.Assign(
                    levels,
                    config,
                    fixedPriority);

                foreach (var worker in eligibleWorkers)
                {
                    var targetPriority = priorities[worker.Id];
                    if (worker.Consumer.GetPersonalPriority(group) == targetPriority
                        && worker.Consumer.IsPermittedByUser(group))
                    {
                        continue;
                    }

                    worker.Consumer.SetPersonalPriority(group, targetPriority);
                    changedPriorities++;
                }
            }

            if (uncoveredGroups.Count > 0)
            {
                Debug.LogWarning(
                    "[Smart Priorities] No eligible duplicant for: "
                    + string.Join(", ", uncoveredGroups));
            }

            if (changedPriorities > 0)
            {
                Debug.Log(
                    $"[Smart Priorities] Updated {changedPriorities} priorities "
                    + $"across {workers.Count} duplicants.");
            }
        }

        private static int? GetFixedPriority(ChoreGroup group)
        {
            // Ste do categorie no ga skill utile: ghe demo priorità fissa.
            if (group == Db.Get().ChoreGroups.LifeSupport)
            {
                return config.LifeSupportPriority;
            }

            if (group == Db.Get().ChoreGroups.Toggle)
            {
                return config.TogglePriority;
            }

            return null;
        }

        private sealed class Worker
        {
            public Worker(MinionIdentity identity)
            {
                Consumer = identity.GetComponent<ChoreConsumer>();
                var prefabId = identity.GetComponent<KPrefabID>();
                if (Consumer == null || prefabId == null)
                {
                    return;
                }

                Id = prefabId.InstanceID.ToString();
                State = identity.gameObject.AddOrGet<SmartPrioritiesState>();
            }

            public string Id { get; }

            public ChoreConsumer Consumer { get; }

            public SmartPrioritiesState State { get; }

            public bool IsValid =>
                !string.IsNullOrEmpty(Id)
                && Consumer != null
                && State != null;
        }
    }
}
