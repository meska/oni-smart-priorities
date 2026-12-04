using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OniSmartPriorities
{
    public static class SmartPrioritiesController
    {
        private const int PriorityChangesPerSecond = 2;
        private const int StableObservationsRequired = 2;

        private static SmartPrioritiesConfig config = new SmartPrioritiesConfig();
        private static readonly IncrementalBatch<PriorityUpdate> pendingUpdates =
            new IncrementalBatch<PriorityUpdate>();
        private static readonly StableChangeTracker<string, int> stableTargets =
            new StableChangeTracker<string, int>();
        private static float nextRebalanceTime = -1f;
        private static float nextUpdateTime = -1f;
        private static bool applyNextPlanImmediately = true;

        internal static SmartPrioritiesConfig CurrentConfig => config;

        public static void Configure(SmartPrioritiesConfig loadedConfig)
        {
            config = loadedConfig ?? new SmartPrioritiesConfig();
        }

        public static void Reset()
        {
            // Un nuovo save riparte da zero, no dal tempo della colonia precedente.
            pendingUpdates.Clear();
            stableTargets.Clear();
            nextRebalanceTime = -1f;
            nextUpdateTime = -1f;
            applyNextPlanImmediately = true;
        }

        public static void RequestRebalance()
        {
            // Un cambio esplicito rende vecio qualsiasi piano ancora in coda.
            pendingUpdates.Clear();
            stableTargets.Clear();
            nextRebalanceTime = -1f;
            nextUpdateTime = -1f;
            applyNextPlanImmediately = true;
        }

        public static void TryRebalance()
        {
            if (GameClock.Instance == null || Db.Get() == null)
            {
                return;
            }

            var now = GameClock.Instance.GetTime();
            if (pendingUpdates.Count > 0)
            {
                if (nextUpdateTime < 0f || now >= nextUpdateTime)
                {
                    ApplyPendingUpdates();
                    nextUpdateTime = now + 1f;
                }

                return;
            }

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

            var updates = new List<PriorityUpdate>();
            var uncoveredGroups = new List<string>();
            var observedTargets = new HashSet<string>();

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
                    var targetKey = worker.Id + "\u001f" + group.Id;
                    if (worker.Consumer.GetPersonalPriority(group) == targetPriority)
                    {
                        stableTargets.Forget(targetKey);
                        continue;
                    }

                    observedTargets.Add(targetKey);
                    if (applyNextPlanImmediately
                        || stableTargets.Observe(
                            targetKey,
                            targetPriority,
                            StableObservationsRequired))
                    {
                        updates.Add(new PriorityUpdate(worker, group, targetPriority));
                        stableTargets.Forget(targetKey);
                    }
                }
            }

            stableTargets.ForgetExcept(observedTargets);
            applyNextPlanImmediately = false;

            if (uncoveredGroups.Count > 0)
            {
                Debug.LogWarning(
                    "[Smart Priorities] No eligible duplicant for: "
                    + string.Join(", ", uncoveredGroups));
            }

            if (updates.Count > 0)
            {
                Debug.Log(
                    $"[Smart Priorities] Queued {updates.Count} priority updates "
                    + $"across {workers.Count} duplicants.");
                pendingUpdates.Replace(updates);
                nextUpdateTime = -1f;
            }
        }

        private static void ApplyPendingUpdates()
        {
            var applied = 0;
            foreach (var update in pendingUpdates.Take(PriorityChangesPerSecond))
            {
                try
                {
                    if (!update.Worker.IsValid
                        || !update.Worker.State.Enabled
                        || update.Worker.Consumer.IsChoreGroupDisabled(update.Group)
                        || update.Worker.Consumer.GetPersonalPriority(update.Group)
                            == update.TargetPriority)
                    {
                        continue;
                    }

                    // Spalma le rivalutazioni chore: el frame no se ciapa tuto el lavoro.
                    update.Worker.Consumer.SetPersonalPriority(
                        update.Group,
                        update.TargetPriority);
                    applied++;
                }
                catch (Exception exception)
                {
                    Debug.LogError(
                        $"[Smart Priorities] Priority update failed: {exception}");
                }
            }

            if (pendingUpdates.Count == 0 && applied > 0)
            {
                Debug.Log("[Smart Priorities] Incremental priority update completed.");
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

        private sealed class PriorityUpdate
        {
            public PriorityUpdate(Worker worker, ChoreGroup group, int targetPriority)
            {
                Worker = worker;
                Group = group;
                TargetPriority = targetPriority;
            }

            public Worker Worker { get; }

            public ChoreGroup Group { get; }

            public int TargetPriority { get; }
        }
    }
}
