// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Text.RegularExpressions;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Notifications;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Online.Chat
{
    public partial class ExternalLinkOpener : Component
    {
        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        [Resolved]
        private INotificationOverlay? notificationOverlay { get; set; }

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        private Bindable<bool> externalLinkWarning = null!;

        [BackgroundDependencyLoader(true)]
        private void load(OsuConfigManager config)
        {
            externalLinkWarning = config.GetBindable<bool>(OsuSetting.ExternalLinkWarning);
        }

        public void OpenUrlExternally(string url, LinkWarnMode warnMode = LinkWarnMode.Default)
        {
            if (Offline.RitsuOffline.Enabled && IsServerLink(url, api.Endpoints.WebsiteUrl, api.Endpoints.APIUrl) && !IsToriiBeatmapPage(url))
            {
                notificationOverlay?.Post(new SimpleNotification { Text = "This build is offline. Links to osu! and Torii are disabled, except Torii beatmap pages." });
                return;
            }

            openUrl(url, warnMode);
        }

        private static readonly string[] server_domains = { "ppy.sh", "toriinova.com" };

        /// <summary>
        /// Ritsu: whether a link leads to osu!, Torii or the configured server. Those stay closed; other links open.
        /// A relative link is a page of the server.
        /// </summary>
        internal static bool IsServerLink(string url, params string[] serverUrls)
        {
            if (url.StartsWith('/'))
                return true;

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? address))
                return false;

            string host = address.IdnHost.TrimEnd('.');

            foreach (string domain in server_domains)
            {
                if (string.Equals(host, domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            foreach (string server in serverUrls)
            {
                if (Uri.TryCreate(server, UriKind.Absolute, out Uri? configured) && string.Equals(host, configured.IdnHost, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Ritsu: the page of one beatmap or beatmap set on the Torii website, the only server page that opens.
        /// </summary>
        internal static bool IsToriiBeatmapPage(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out Uri? address)
            && address.Scheme == Uri.UriSchemeHttps
            && address.IsDefaultPort
            && address.UserInfo.Length == 0
            && string.Equals(address.IdnHost, "toriinova.com", StringComparison.OrdinalIgnoreCase)
            && torii_beatmap_path.IsMatch(address.AbsolutePath);

        private static readonly Regex torii_beatmap_path = new Regex(@"\A/(?:beatmapsets|beatmaps|b|s)/[0-9]+/?\z", RegexOptions.Compiled);

        internal void OpenBeatmapRecommendations(int beatmapId)
        {
            if (beatmapId > 0)
                openUrl(FormattableString.Invariant($"https://bobert-web.pages.dev/recommendations?beatmap={beatmapId}"), LinkWarnMode.Default);
        }

        // Ritsu: the Twitch sign-in page, opened from the player's click. Only an https address on twitch.tv is accepted.
        internal void OpenTwitchSignIn(Uri address)
        {
            if (Library.Twitch.RitsuTwitchEndpoints.IsAllowedVerification(address))
                openUrl(address.AbsoluteUri, LinkWarnMode.NeverWarn);
        }

        // Ritsu: the Ranked server's sign-in page, opened from the player's click. The server sends the browser on to osu!.
        internal void OpenRankedSignIn(Uri address)
        {
            if (Offline.Ranked.RitsuRankedEndpoint.Origin is { } origin && IsRankedSignInPage(address, origin))
                openUrl(address.AbsoluteUri, LinkWarnMode.NeverWarn);
        }

        /// <summary>
        /// Ritsu: whether an address is the sign-in page of one osu! authorisation on the configured Ranked server, and nothing else.
        /// </summary>
        internal static bool IsRankedSignInPage(Uri address, Uri origin) =>
            address.IsAbsoluteUri
            && string.Equals(address.GetLeftPart(UriPartial.Authority), origin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)
            && address.UserInfo.Length == 0
            && address.Query.Length == 0
            && address.AbsolutePath.StartsWith(ranked_sign_in_path, StringComparison.Ordinal)
            && Guid.TryParseExact(address.AbsolutePath[ranked_sign_in_path.Length..], "D", out _);

        private const string ranked_sign_in_path = "/api/v1/auth/osu/browser/";

        private void openUrl(string url, LinkWarnMode warnMode)
        {

            bool isTrustedDomain;

            if (url.StartsWith('/'))
            {
                url = $"{api.Endpoints.WebsiteUrl}{url}";
                isTrustedDomain = true;
            }
            else
            {
                isTrustedDomain = url.StartsWith(api.Endpoints.WebsiteUrl, StringComparison.Ordinal);
            }

            if (!url.CheckIsValidUrl())
            {
                notificationOverlay?.Post(new SimpleErrorNotification
                {
                    Text = NotificationsStrings.UnsupportedOrDangerousUrlProtocol(url),
                });

                return;
            }

            bool shouldWarn;

            switch (warnMode)
            {
                case LinkWarnMode.Default:
                    shouldWarn = externalLinkWarning.Value && !isTrustedDomain;
                    break;

                case LinkWarnMode.AlwaysWarn:
                    shouldWarn = true;
                    break;

                case LinkWarnMode.NeverWarn:
                    shouldWarn = false;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(warnMode), warnMode, null);
            }

            if (dialogOverlay != null && shouldWarn)
                dialogOverlay.Push(new ExternalLinkDialog(url, () => host.OpenAllowedUrlExternally(url), () => game?.CopyToClipboard(url)));
            else
                host.OpenAllowedUrlExternally(url);
        }

        public partial class ExternalLinkDialog : PopupDialog
        {
            public ExternalLinkDialog(string url, Action openExternalLinkAction, Action copyExternalLinkAction)
            {
                HeaderText = DialogStrings.CautionHeaderText;
                BodyText = DialogStrings.ExternalLinkBodyText(url);

                Icon = FontAwesome.Solid.ExclamationTriangle;

                Buttons = new PopupDialogButton[]
                {
                    new PopupDialogOkButton
                    {
                        Text = DialogStrings.ExternalLinkOkButton,
                        Action = openExternalLinkAction
                    },
                    new PopupDialogCancelButton
                    {
                        Text = CommonStrings.CopyLink,
                        Action = copyExternalLinkAction
                    },
                    new PopupDialogCancelButton
                    {
                        Text = WebCommonStrings.ButtonsCancel,
                    },
                };
            }
        }
    }
}
