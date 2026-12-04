namespace OniSmartPriorities
{
    internal enum SleepSpeedupActionKind
    {
        None,
        Boost,
        Restore,
    }

    internal readonly struct SleepSpeedupAction
    {
        internal SleepSpeedupAction(SleepSpeedupActionKind kind, int speed)
        {
            Kind = kind;
            Speed = speed;
        }

        internal SleepSpeedupActionKind Kind { get; }

        internal int Speed { get; }
    }

    /// <summary>
    /// Decides when to raise the game speed while the whole colony sleeps, and when to give it back.
    /// Pure logic: the controller feeds it the live game state once per second.
    /// </summary>
    internal sealed class SleepSpeedupPolicy
    {
        internal const int MaximumSpeed = 2;
        private const int DefaultSpeed = 1;

        private bool boosted;
        private int speedBeforeBoost = DefaultSpeed;
        private bool manualOverride;
        private bool seenAfterReset;

        internal bool IsBoosted => boosted;

        internal void Reset()
        {
            boosted = false;
            speedBeforeBoost = DefaultSpeed;
            manualOverride = false;
            seenAfterReset = false;
        }

        internal SleepSpeedupAction Evaluate(
            bool enabled,
            bool everyoneSleeping,
            bool paused,
            int currentSpeed)
        {
            var first = !seenAfterReset;
            seenAfterReset = true;

            if (!everyoneSleeping)
            {
                // Qualcuno xe sveio: finìo el turno, el controllo manuale riparte pulito.
                manualOverride = false;
            }

            if (boosted)
            {
                if (currentSpeed != MaximumSpeed)
                {
                    // El giocatore ga cambià velocità a man: la mod no la tocca più.
                    boosted = false;
                    manualOverride = true;
                    return None();
                }

                if (!enabled || !everyoneSleeping)
                {
                    boosted = false;
                    return new SleepSpeedupAction(SleepSpeedupActionKind.Restore, speedBeforeBoost);
                }

                return None();
            }

            if (first && enabled && everyoneSleeping && currentSpeed == MaximumSpeed)
            {
                // Save caricà de notte a velocità massima: probabilmente la gavemo alzà noialtri.
                boosted = true;
                speedBeforeBoost = DefaultSpeed;
                return None();
            }

            if (!enabled || !everyoneSleeping || paused || manualOverride)
            {
                return None();
            }

            if (currentSpeed == MaximumSpeed)
            {
                // Xe già al massimo per scelta del giocatore: no la ripristinemo dopo.
                return None();
            }

            boosted = true;
            speedBeforeBoost = currentSpeed;
            return new SleepSpeedupAction(SleepSpeedupActionKind.Boost, MaximumSpeed);
        }

        private static SleepSpeedupAction None()
        {
            return new SleepSpeedupAction(SleepSpeedupActionKind.None, 0);
        }
    }
}
