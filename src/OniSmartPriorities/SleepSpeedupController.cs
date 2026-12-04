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

        public static void Reset()
        {
            policy.Reset();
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
                var sleeping = (enabled || policy.IsBoosted) && AreAllSleeping();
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

        private static bool AreAllSleeping()
        {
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
                    return false;
                }

                var block = identity.GetComponent<Schedulable>()?.GetSchedule()?.GetCurrentScheduleBlock();
                if (block == null || block.allowed_types == null || block.allowed_types.Count == 0)
                {
                    return false;
                }

                // Basta un solo tipo diverso da Sleep (lavoro de note incluso) per no scattare.
                if (block.allowed_types.Any(type => type != sleep))
                {
                    return false;
                }

                count++;
            }

            return count > 0;
        }
    }
}
