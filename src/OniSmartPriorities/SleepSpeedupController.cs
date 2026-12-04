using System;
using System.Linq;
using UnityEngine;

namespace OniSmartPriorities
{
    /// <summary>
    /// Raises the game to maximum speed while every duplicant is in a sleep-only schedule block.
    /// </summary>
    internal static class SleepSpeedupController
    {
        private static readonly SleepSpeedupPolicy policy = new SleepSpeedupPolicy();
        private static string lastReason = string.Empty;

        public static void Reset()
        {
            policy.Reset();
            lastReason = string.Empty;
        }

        public static void Tick(SmartPrioritiesConfig config)
        {
            var speedControl = SpeedControlScreen.Instance;
            if (speedControl == null || Db.Get() == null)
            {
                return;
            }

            try
            {
                var enabled = config != null && config.SpeedUpWhenAllSleep;
                var reason = string.Empty;
                var sleeping = (enabled || policy.IsBoosted) && AreAllSleeping(out reason);
                if (enabled && reason != lastReason)
                {
                    // Solo ai cambi: spiega perché no scatta, senza riempire el log ogni secondo.
                    lastReason = reason;
                    Debug.Log("[Smart Priorities] Sleep speed-up state: "
                        + (reason.Length == 0 ? "everyone is in a sleep block" : reason));
                }

                var action = policy.Evaluate(
                    enabled,
                    sleeping,
                    speedControl.IsPaused,
                    speedControl.GetSpeed());

                if (action.Kind != SleepSpeedupActionKind.None)
                {
                    speedControl.SetSpeed(action.Speed);
                    Debug.Log(
                        "[Smart Priorities] Sleep speed-up: "
                        + (action.Kind == SleepSpeedupActionKind.Boost ? "on" : "off"));
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Smart Priorities] Sleep speed-up failed: {exception}");
            }
        }

        private static bool AreAllSleeping(out string reason)
        {
            reason = string.Empty;
            var sleep = Db.Get().ScheduleBlockTypes.Sleep;
            var count = 0;
            foreach (var identity in Components.LiveMinionIdentities.Items.ToList())
            {
                if (identity == null || identity.HasTag(GameTags.Dead))
                {
                    continue;
                }

                var world = identity.gameObject.GetMyWorld();
                if (world == null || world.AlertManager.IsRedAlert())
                {
                    reason = "red alert or no world for " + identity.GetProperName();
                    return false;
                }

                var block = identity.GetComponent<Schedulable>()?.GetSchedule()?.GetCurrentScheduleBlock();
                if (block == null || block.allowed_types == null || block.allowed_types.Count == 0)
                {
                    reason = "no schedule block for " + identity.GetProperName();
                    return false;
                }

                // Basta un solo tipo diverso da Sleep (lavoro de note incluso) per no scattare.
                if (block.allowed_types.Any(type => type != sleep))
                {
                    reason = identity.GetProperName() + " is not in a sleep block ("
                        + string.Join("+", block.allowed_types.Select(type => type.Id).ToArray()) + ")";
                    return false;
                }

                count++;
            }

            if (count == 0)
            {
                reason = "no live duplicants";
            }

            return count > 0;
        }
    }
}
