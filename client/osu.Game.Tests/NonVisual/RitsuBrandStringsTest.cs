// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Localisation;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuBrandStringsTest
    {
        /// <summary>
        /// English strings in <c>osu.Game.Localisation</c> that still say "Torii" on purpose.
        /// Keyed as "ClassName.PropertyName". Every entry needs the reason it is kept.
        /// </summary>
        private static readonly Dictionary<string, string> allowed_torii_strings = new Dictionary<string, string>
        {
            // Torii service: supporter tag and gating (KEEP-SERVICE).
            { "BeatmapOverlayStrings.SupporterFilterQuoteLinkText", "Torii supporter tag: server-side supporter gating." },
            { "BeatmapOverlayStrings.ScoreboardSupporterOnly", "Torii supporter tag: server-side supporter gating." },
            { "LeaderboardStrings.PleaseInvestInAnOsuSupporterTagToViewThisLeaderboard", "Torii supporter tag: server-side supporter gating." },
            { "OnlinePlayStrings.SupporterOnlyDurationNotice", "Torii supporter tag: server-side supporter gating." },
            { "ToriiWelcomeStrings.IntroPointsDescription", "Torii points and store: Torii service." },
            { "ToriiWelcomeStrings.IntroDescription", "UNSURE: describes Torii as the private server that Ritsu connects to; wording needs a decision." },

            // Wording about the Torii ecosystem, fork disclosure or the real Torii results style (UNSURE, not yet decided).
            { "BeatmapOverlayStrings.FeaturedArtistsTooltip", "UNSURE: describes Torii releases and ecosystem wording." },
            { "NamedOverlayComponentStrings.ChangelogDescription", "UNSURE: names the Torii ecosystem." },
            { "NotificationsStrings.ToriiUnofficialFork", "UNSURE: fork disclosure that names the original project." },
            { "UserInterfaceStrings.LegacyResultsStyle", "UNSURE: names the results style \"Torii (Stable)\" that is kept upstream." },
        };

        [Test]
        public void LocalisationStringsDoNotNameToriiAsTheApp()
        {
            var failures = new List<string>();

            var localisationTypes = typeof(OsuGameBase).Assembly.GetTypes()
                                                      .Where(t => t.Namespace == "osu.Game.Localisation" && t.IsPublic && t.IsClass && t.IsAbstract && t.IsSealed);

            // LocalisableString keeps its text in an internal field; reading it is the only way to get the English fallback without localisation parameters.
            var dataField = typeof(LocalisableString).GetField("Data", BindingFlags.Instance | BindingFlags.NonPublic);
            ClassicAssert.IsNotNull(dataField);

            foreach (var type in localisationTypes)
            {
                foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Static))
                {
                    if (property.PropertyType != typeof(LocalisableString) || property.GetIndexParameters().Length > 0)
                        continue;

                    var value = (LocalisableString)property.GetValue(null)!;
                    if (dataField!.GetValue(value) is not TranslatableString translatable)
                        continue;

                    string key = $"{type.Name}.{property.Name}";

                    if (allowed_torii_strings.ContainsKey(key))
                        continue;

                    if (translatable.Format.Contains("Torii"))
                        failures.Add($"{key}: \"{translatable.Format}\"");
                }
            }

            ClassicAssert.IsEmpty(failures, "Localisation strings still naming Torii as the app:\n" + string.Join("\n", failures));
        }
    }
}
