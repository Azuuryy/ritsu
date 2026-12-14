// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace osu.Game.Library.Twitch
{
    internal readonly record struct RitsuTwitchLink(int? BeatmapId, int? SetId);

    internal static class RitsuTwitchLinks
    {
        // A link must start a token (after whitespace, an opening bracket or a quote) and end at a token boundary.
        // Only the exact host osu.ppy.sh is accepted, followed by a slash, so lookalike hosts do not match.
        private static readonly Regex link_regex = new Regex(
            @"(?<![^\s(<\[""'])(?:https?://)?osu\.ppy\.sh/(?:(?:b|beatmaps)/(?<beatmap>[0-9]+)|s/(?<set>[0-9]+)|beatmapsets/(?<set>[0-9]+)(?:#[a-z]{1,10}(?:/(?<beatmap>[0-9]+))?)?)/?(?=$|[\s.,;:!?&)\]>""'])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(200));

        /// <summary>
        /// Returns the distinct beatmap and beatmap set links found in a chat message, in order of appearance.
        /// The message is data only: nothing in it is executed or fetched here.
        /// </summary>
        public static IReadOnlyList<RitsuTwitchLink> Parse(string message)
        {
            var links = new List<RitsuTwitchLink>();

            try
            {
                foreach (Match match in link_regex.Matches(message))
                {
                    int? beatmapId = ParseId(match.Groups["beatmap"]);
                    int? setId = ParseId(match.Groups["set"]);

                    if (beatmapId == null && setId == null)
                        continue;

                    var link = new RitsuTwitchLink(beatmapId, setId);

                    if (!links.Contains(link))
                        links.Add(link);
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // A message that is too expensive to scan yields no links.
                return Array.Empty<RitsuTwitchLink>();
            }

            return links;
        }

        private static int? ParseId(Group group)
        {
            if (!group.Success)
                return null;

            if (!int.TryParse(group.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id <= 0)
                return null;

            return id;
        }
    }
}
