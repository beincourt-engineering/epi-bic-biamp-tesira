using System.Collections.Generic;
using System.Linq;

namespace Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Dialer
{
    /// <summary>What one call appearance is doing, as far as adding or transferring a call is concerned.</summary>
    public enum ELineCall { Free, Ringing, Connecting, Up, Held, InConference, AwaitingNumber }

    /// <summary>What pressing Conference does now.</summary>
    public enum EConferenceStep { None, AddCall, Join, Split, Resume }

    /// <summary>What pressing Hold does now, for one call.</summary>
    public enum EHoldStep { None, Hold, Resume }

    /// <summary>What pressing Transfer does now.</summary>
    public enum ETransferStep { None, Start, Complete, Cancel }

    /// <summary>
    /// The Conference and Transfer buttons of one VoIP line. Both need a second call appearance: the first call
    /// is held, a second number is dialed, then the calls are joined or the first is handed over. Each button's
    /// next step follows from what the appearances report, so every panel shows the same thing.
    /// No Crestron dependencies, so it is unit tested.
    /// </summary>
    public sealed class SecondCallRule
    {
        private bool _targetSeen;
        private bool _heldSeen;

        /// <summary>Conference was pressed: the call is on hold for a second number, not just put on hold.</summary>
        public bool AddingCall { get; private set; }

        /// <summary>Appearance number of the call being transferred; 0 when no transfer is under way.</summary>
        public int TransferFrom { get; private set; }

        /// <summary>Reads a Tesira VoIP call state number (VOIP_CALL_STATE_*).</summary>
        public static ELineCall FromState(int state)
        {
            switch (state)
            {
                case 4: case 5: case 19: case 20: case 21: return ELineCall.AwaitingNumber;
                case 6: case 7: case 9: case 22: case 23: case 25: case 29: return ELineCall.Connecting;
                case 8: return ELineCall.Ringing;
                case 13: case 14: case 16: case 24: case 27: return ELineCall.Up;
                case 15: case 26: return ELineCall.Held;
                case 17: case 18: return ELineCall.InConference;
                default: return ELineCall.Free;
            }
        }

        public EConferenceStep Conference(IDictionary<int, ELineCall> calls)
        {
            if (TransferFrom != 0 || calls.Count < 2) return EConferenceStep.None;
            if (calls.Values.Any(c => c == ELineCall.InConference)) return EConferenceStep.Split;

            var talking = calls.Values.Count(IsTalking);
            if (talking >= 2) return EConferenceStep.Join;
            if (talking == 0 || calls.Values.All(c => c != ELineCall.Free)) return EConferenceStep.None;
            return AddingCall && calls.Values.Any(c => c == ELineCall.Held) ? EConferenceStep.Resume : EConferenceStep.AddCall;
        }

        /// <summary>What Hold does for a call, from its Tesira call state number. Not offered during a transfer.</summary>
        public EHoldStep Hold(int state)
        {
            if (TransferFrom != 0) return EHoldStep.None;
            switch (state)
            {
                case 13: case 14: case 17: return EHoldStep.Hold;
                case 15: case 18: return EHoldStep.Resume;
                default: return EHoldStep.None;
            }
        }

        /// <summary>Whether a hook flash can be sent to a call: it is up, and no transfer is under way.</summary>
        public bool CanFlash(int state) => Hold(state) == EHoldStep.Hold;

        /// <param name="calls">Every appearance of the line, by appearance number.</param>
        /// <param name="blind">A blind transfer may be completed while the new number still rings.</param>
        public ETransferStep Transfer(IDictionary<int, ELineCall> calls, bool blind)
        {
            if (calls.Count < 2) return ETransferStep.None;
            if (TransferFrom == 0)
                return calls.Values.Count(IsTalking) == 1 && calls.Values.Count(c => c == ELineCall.Free) == calls.Count - 1
                    ? ETransferStep.Start
                    : ETransferStep.None;

            var target = Target(calls);
            var state = target == 0 ? ELineCall.Free : calls[target];
            if (state == ELineCall.Up || (blind && state == ELineCall.Connecting)) return ETransferStep.Complete;
            return ETransferStep.Cancel;
        }

        /// <summary>The appearance the call is being transferred to: the first other one in use; 0 when none is yet.</summary>
        public int Target(IDictionary<int, ELineCall> calls) =>
            TransferFrom == 0
                ? 0
                : calls.OrderBy(c => c.Key).Where(c => c.Key != TransferFrom && c.Value != ELineCall.Free).Select(c => c.Key).FirstOrDefault();

        /// <summary>
        /// The appearance a new number goes to: one already waiting for a number, else the chosen one if it is free,
        /// else the first free one. 0 when every appearance has a call.
        /// </summary>
        /// <param name="calls">Every appearance of the line, by appearance number.</param>
        /// <param name="chosen">Appearance picked on the panel; 0 for none.</param>
        public static int DialOn(IDictionary<int, ELineCall> calls, int chosen = 0)
        {
            var ordered = calls.OrderBy(c => c.Key).ToList();
            var waiting = ordered.Where(c => c.Value == ELineCall.AwaitingNumber).Select(c => c.Key).FirstOrDefault();
            if (waiting != 0) return waiting;
            if (calls.TryGetValue(chosen, out var state) && state == ELineCall.Free) return chosen;
            return ordered.Where(c => c.Value == ELineCall.Free).Select(c => c.Key).FirstOrDefault();
        }

        /// <summary>
        /// The appearance keypad digits go to during a call: the one being talked on, never one on hold. 0 when no
        /// call is up.
        /// </summary>
        public static int DigitsOn(IDictionary<int, ELineCall> calls)
        {
            var ordered = calls.OrderBy(c => c.Key).ToList();
            foreach (var wanted in new[] { ELineCall.Up, ELineCall.InConference, ELineCall.Connecting })
            {
                var found = ordered.Where(c => c.Value == wanted).Select(c => c.Key).FirstOrDefault();
                if (found != 0) return found;
            }
            return 0;
        }

        /// <summary>The one appearance with a call up or on hold; 0 when there is none.</summary>
        public static int Talking(IDictionary<int, ELineCall> calls) =>
            calls.OrderBy(c => c.Key).Where(c => IsTalking(c.Value)).Select(c => c.Key).FirstOrDefault();

        public void AddingStarted(IDictionary<int, ELineCall> calls)
        {
            AddingCall = true;
            _heldSeen = calls.Values.Any(c => c == ELineCall.Held);
        }

        public void AddingEnded() => AddingCall = false;

        public void TransferStarted(int from)
        {
            TransferFrom = from;
            _targetSeen = false;
        }

        public void TransferEnded() => TransferStarted(0);

        /// <summary>
        /// Ends the transfer when the first call has gone, or the new one came and went. Ends adding a call when
        /// the held call is taken back, joined or gone.
        /// </summary>
        public void Update(IDictionary<int, ELineCall> calls)
        {
            if (AddingCall)
            {
                if (calls.Values.Any(c => c == ELineCall.Held)) _heldSeen = true;
                else if (_heldSeen || calls.Values.All(c => c == ELineCall.Free)) AddingEnded();
            }
            if (TransferFrom == 0) return;
            var target = Target(calls);
            if (!calls.TryGetValue(TransferFrom, out var from) || from == ELineCall.Free || (_targetSeen && target == 0))
            {
                TransferEnded();
                return;
            }
            if (target != 0) _targetSeen = true;
        }

        private static bool IsTalking(ELineCall call) => call == ELineCall.Up || call == ELineCall.Held;
    }
}
