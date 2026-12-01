using System;

namespace Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Queue
{
    /// <summary>
    /// How long a resubscribe waits after the subscription watchdog fails several checks in a row.
    /// <para>
    /// A resubscribe re-sends every control's subscription. When the DSP is answering slowly, sending them all again
    /// at once lengthens the backlog that made the check fail, so the next check fails too. The first failure
    /// resubscribes at once; each further failure in a row waits longer (1, 2, then 5 minutes). A passing check starts
    /// over.
    /// </para>
    /// Not thread safe: the caller serialises access. Free of Crestron types so it can be unit tested.
    /// </summary>
    public class ResubscribeBackoff
    {
        private static readonly TimeSpan[] Steps =
        {
            TimeSpan.Zero,
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(2),
            TimeSpan.FromMinutes(5)
        };

        /// <summary>Failed checks in a row, counting the latest.</summary>
        public int ConsecutiveFailures { get; private set; }

        /// <summary>A check failed: returns how long to wait before resubscribing.</summary>
        public TimeSpan Failed()
        {
            var delay = Steps[Math.Min(ConsecutiveFailures, Steps.Length - 1)];
            ConsecutiveFailures++;
            return delay;
        }

        /// <summary>A check passed: the next failure resubscribes at once.</summary>
        public void Passed()
        {
            ConsecutiveFailures = 0;
        }
    }
}
