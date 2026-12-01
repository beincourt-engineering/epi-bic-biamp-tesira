using System;

namespace Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Queue
{
    /// <summary>
    /// Keeps a reply that arrives after its command timed out from being taken as the reply to the next command.
    /// <para>
    /// The DSP's text protocol does not label replies, so <see cref="TesiraQueue"/> matches them by order, with one
    /// command outstanding at a time. When a command times out its reply may still be on the way. Instead of sending
    /// the next command at once, the queue holds for <see cref="Hold"/>: a reply that arrives during the hold can only
    /// be the late one, so it is discarded, and the next command goes out straight after it (or when the hold ends).
    /// </para>
    /// Not thread safe: <see cref="TesiraQueue"/> uses it under its lock. Free of Crestron types so it can be unit tested.
    /// </summary>
    public class LateReplyGuard
    {
        private DateTime? _holdUntil;

        /// <param name="hold">How long to wait for a late reply after a command times out.</param>
        public LateReplyGuard(TimeSpan hold)
        {
            Hold = hold;
        }

        /// <summary>How long to wait for a late reply after a command times out.</summary>
        public TimeSpan Hold { get; private set; }

        /// <summary>Late replies discarded since this guard was created.</summary>
        public int Discarded { get; private set; }

        /// <summary>True while waiting for a timed-out command's late reply.</summary>
        public bool IsHolding(DateTime nowUtc)
        {
            return _holdUntil.HasValue && nowUtc < _holdUntil.Value;
        }

        /// <summary>A command got no reply in time: hold for its late reply.</summary>
        public void CommandTimedOut(DateTime nowUtc)
        {
            _holdUntil = nowUtc + Hold;
        }

        /// <summary>
        /// A reply arrived. True when it is the late reply of a timed-out command and must be discarded. Either way
        /// the hold is over: only one command is outstanding at a time, so at most one late reply is owed.
        /// </summary>
        public bool TakeLateReply(DateTime nowUtc)
        {
            var late = IsHolding(nowUtc);
            _holdUntil = null;
            if (late) Discarded++;
            return late;
        }

        /// <summary>The hold ran out with no late reply, or the queue was cleared.</summary>
        public void EndHold()
        {
            _holdUntil = null;
        }
    }
}
