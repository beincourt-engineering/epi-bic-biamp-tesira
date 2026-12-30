using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using PepperDash.Core.Logging;
using PepperDash.Essentials.AppServer;
using PepperDash.Essentials.AppServer.Messengers;
using PepperDash.Essentials.Core;
using Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Dialer;

namespace Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Messengers
{
    /// <summary>
    /// Messenger that exposes local conference state and control for a single Tesira dialer line.
    /// Conferencing is supported on VoIP lines only; on POTS lines the actions are no-ops and the
    /// reported state simply remains inactive.
    /// </summary>
    public class DialerConferenceMessenger : MessengerBase
    {
        private readonly TesiraDspDialer _line;

        /// <summary>
        /// Constructor for the dialer conference messenger.
        /// </summary>
        /// <param name="key">Messenger key.</param>
        /// <param name="messagePath">Message path.</param>
        /// <param name="line">Dialer line instance.</param>
        public DialerConferenceMessenger(string key, string messagePath, TesiraDspDialer line)
            : base(key, messagePath, line)
        {
            _line = line ?? throw new ArgumentNullException(nameof(line));
        }

        /// <inheritdoc />
        protected override void RegisterActions()
        {
            base.RegisterActions();

            AddAction("/fullStatus", (id, content) => SendStatus(id));
            AddAction("/conferenceStatus", (id, content) => SendStatus(id));

            AddAction("/conferenceAll", (id, content) => _line.ConferenceAllActive());
            AddAction("/pressConference", (id, content) => { _line.PressConference(); SendStatus(); });
            AddAction("/pressTransfer", (id, content) => { _line.PressTransfer(); SendStatus(); });
            AddAction("/pressHold", (id, content) =>
            {
                var appearance = GetAppearance(content);
                if (appearance != null) _line.PressHold(appearance.AppearanceNumber);
            });
            AddAction("/pressFlash", (id, content) =>
            {
                var appearance = GetAppearance(content);
                if (appearance != null) _line.PressFlash(appearance.AppearanceNumber);
            });
            AddAction("/dialCall", (id, content) =>
            {
                var number = content?.Value<string>("number");
                if (!string.IsNullOrEmpty(number)) _line.DialChosen(number, content.Value<int?>("appearance") ?? 0);
            });
            AddAction("/leaveConference", (id, content) => _line.LeaveConference());

            AddAction("/conference", (id, content) =>
            {
                var appearance = GetAppearance(content);
                if (appearance != null)
                    appearance.Conference();
            });

            AddAction("/leaveAppearance", (id, content) =>
            {
                var appearance = GetAppearance(content);
                if (appearance != null)
                    appearance.LeaveConference();
            });

            _line.CallStatusChange += (s, a) => SendStatus();
        }

        private TesiraCallAppearance GetAppearance(Newtonsoft.Json.Linq.JToken content)
        {
            try
            {
                var value = content.ToObject<MobileControlSimpleContent<int>>();
                return _line.Appearances.FirstOrDefault(x => x.AppearanceNumber == value.Value);
            }
            catch (Exception ex)
            {
                this.LogError(ex, "Error parsing conference appearance content");
                return null;
            }
        }

        private static string StepName(string step) => char.ToLowerInvariant(step[0]) + step.Substring(1);

        private void SendStatus(string id = null)
        {
            try
            {
                var message = new DialerConferenceStateMessage
                {
                    CanDialCall = true,
                    ConferenceActive = _line.ConferenceActive,
                    ConferenceCount = _line.ConferenceCount,
                    ConferenceStep = StepName(_line.ConferenceStep.ToString()),
                    TransferStep = StepName(_line.TransferStep.ToString()),
                    Appearances = _line.Appearances.Select(a => new ConferenceAppearanceState
                    {
                        Appearance = a.AppearanceNumber,
                        Label = a.Label,
                        InConference = a.InConferenceState,
                        OnHold = a.HoldCallFeedback.BoolValue,
                        HoldStep = StepName(_line.HoldStepOf(a).ToString()),
                        CanFlash = _line.CanFlash(a),
                        CallStatus = a.CallStatusEnum.ToString()
                    }).ToList()
                };

                if (id == null)
                    PostStatusMessage(message);
                else
                    Task.Run(() => PostStatusMessage(message, id));
            }
            catch (Exception ex)
            {
                this.LogError(ex, "Error sending dialer conference status");
            }
        }
    }

    /// <summary>
    /// Message representing the local conference state of a Tesira dialer line.
    /// </summary>
    public class DialerConferenceStateMessage : DeviceStateMessageBase
    {
        /// <summary>Tells the panel it can choose the call to dial on (dialCall); older versions do not send it.</summary>
        [JsonProperty("canDialCall")]
        public bool CanDialCall { get; set; }

        /// <summary>True when at least one appearance is part of a local conference.</summary>
        [JsonProperty("conferenceActive", NullValueHandling = NullValueHandling.Ignore)]
        public bool? ConferenceActive { get; set; }

        /// <summary>Number of appearances currently part of a local conference.</summary>
        [JsonProperty("conferenceCount", NullValueHandling = NullValueHandling.Ignore)]
        public int? ConferenceCount { get; set; }

        /// <summary>What pressing Conference does now: none, addCall, join, split or resume.</summary>
        [JsonProperty("conferenceStep", NullValueHandling = NullValueHandling.Ignore)]
        public string ConferenceStep { get; set; }

        /// <summary>What pressing Transfer does now: none, start, complete or cancel.</summary>
        [JsonProperty("transferStep", NullValueHandling = NullValueHandling.Ignore)]
        public string TransferStep { get; set; }

        /// <summary>Per-appearance conference state.</summary>
        [JsonProperty("appearances", NullValueHandling = NullValueHandling.Ignore)]
        public List<ConferenceAppearanceState> Appearances { get; set; }
    }

    /// <summary>
    /// Per-appearance conference state.
    /// </summary>
    public class ConferenceAppearanceState
    {
        /// <summary>Call appearance number (1-based).</summary>
        [JsonProperty("appearance")]
        public int Appearance { get; set; }

        /// <summary>Friendly label for the appearance.</summary>
        [JsonProperty("label", NullValueHandling = NullValueHandling.Ignore)]
        public string Label { get; set; }

        /// <summary>True when this appearance is part of a local conference.</summary>
        [JsonProperty("inConference")]
        public bool InConference { get; set; }

        /// <summary>True when this appearance is on hold.</summary>
        [JsonProperty("onHold")]
        public bool OnHold { get; set; }

        /// <summary>What pressing Hold does now: none, hold or resume.</summary>
        [JsonProperty("holdStep")]
        public string HoldStep { get; set; }

        /// <summary>True when a hook flash can be sent to this call.</summary>
        [JsonProperty("canFlash")]
        public bool CanFlash { get; set; }

        /// <summary>Current call status name for the appearance.</summary>
        [JsonProperty("callStatus", NullValueHandling = NullValueHandling.Ignore)]
        public string CallStatus { get; set; }
    }
}
