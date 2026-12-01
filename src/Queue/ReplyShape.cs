using System;
using System.Collections.Generic;
using System.Globalization;

namespace Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Queue
{
    /// <summary>
    /// Checks that a "+OK" reply carries the kind of value its command asked for, before a control applies it.
    /// <para>
    /// Replies are matched to commands by order, so a reply meant for another command (a fault list, a network
    /// status, another block's level) can reach a control. For attributes whose value is a single number or a
    /// single true/false, a reply holding anything else cannot be the answer and is not applied.
    /// </para>
    /// Only attributes whose controls parse the whole value as one number or one boolean are listed, so a reply this
    /// rejects is one those controls could not have used anyway. Acknowledgements ("+OK" alone), errors and every
    /// other attribute pass unchanged. Free of Crestron types so it can be unit tested.
    /// </summary>
    public static class ReplyShape
    {
        private static readonly HashSet<string> NumericAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "level", "minLevel", "maxLevel", "levelOutMin", "levelOutMax"
        };

        private static readonly HashSet<string> BooleanAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "mute", "muteOut", "state", "autoAnswer", "dndEnable"
        };

        /// <summary>False when <paramref name="reply"/> cannot be the answer to a get of <paramref name="attributeCode"/>.</summary>
        public static bool Fits(string attributeCode, string reply)
        {
            if (string.IsNullOrEmpty(attributeCode) || string.IsNullOrEmpty(reply))
                return true;

            var numeric = NumericAttributes.Contains(attributeCode);
            var boolean = BooleanAttributes.Contains(attributeCode);
            if (!numeric && !boolean)
                return true;

            // Errors and other replies keep their existing handling
            if (!reply.StartsWith("+OK", StringComparison.Ordinal))
                return true;

            var value = reply.Substring(3).Trim();

            // "+OK" alone acknowledges a set or subscribe
            if (value.Length == 0)
                return true;

            // A verbose session labels the value: +OK "value":-12.000000
            const string label = "\"value\":";
            if (value.StartsWith(label, StringComparison.Ordinal))
                value = value.Substring(label.Length).Trim();

            if (numeric)
            {
                double ignored;
                return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out ignored);
            }

            return value.Equals("true", StringComparison.OrdinalIgnoreCase)
                || value.Equals("false", StringComparison.OrdinalIgnoreCase);
        }
    }
}
