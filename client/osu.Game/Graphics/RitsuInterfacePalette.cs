// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Game.Configuration;
using osuTK.Graphics;

namespace osu.Game.Graphics
{
    /// <summary>
    /// Ritsu: the colours of one <see cref="RitsuInterfaceStyle"/>, copied from design/backgrounds/popups.html.
    /// Where the mockup uses a gradient, the first colour is used.
    /// </summary>
    public sealed class RitsuInterfacePalette
    {
        public Color4 PrimaryButton { get; private init; }
        public Color4 PrimaryButtonText { get; private init; }
        public Color4 SecondaryButton { get; private init; }
        public Color4 SecondaryButtonText { get; private init; }
        public Color4 ListRow { get; private init; }
        public Color4 SelectedRow { get; private init; }
        public Color4 RowText { get; private init; }
        public Color4 SelectedRowText { get; private init; }
        public Color4 FieldFill { get; private init; }
        public Color4 FieldBorder { get; private init; }
        public Color4 IconRing { get; private init; }

        private static readonly RitsuInterfacePalette background = new RitsuInterfacePalette
        {
            PrimaryButton = Color4Extensions.FromHex(@"cdb0fb"),
            PrimaryButtonText = Color4Extensions.FromHex(@"1c192d"),
            SecondaryButton = Color4Extensions.FromHex(@"8fc0fb"),
            SecondaryButtonText = Color4Extensions.FromHex(@"1c192d"),
            ListRow = Color4Extensions.FromHex(@"2b2f66").Opacity(0.72f),
            SelectedRow = Color4Extensions.FromHex(@"6f8ee0"),
            RowText = Color4Extensions.FromHex(@"d9d4ee"),
            SelectedRowText = Color4Extensions.FromHex(@"d9d4ee"),
            FieldFill = Color4Extensions.FromHex(@"12122a").Opacity(0.8f),
            FieldBorder = Color4Extensions.FromHex(@"cdb0fb"),
            IconRing = Color4Extensions.FromHex(@"cdb0fb"),
        };

        private static readonly RitsuInterfacePalette calm = new RitsuInterfacePalette
        {
            PrimaryButton = Color4Extensions.FromHex(@"ff66ab"),
            PrimaryButtonText = Color4Extensions.FromHex(@"f7f4ff"),
            SecondaryButton = Color4Extensions.FromHex(@"3a3750"),
            SecondaryButtonText = Color4Extensions.FromHex(@"f7f4ff"),
            ListRow = Color4Extensions.FromHex(@"23212f"),
            SelectedRow = Color4Extensions.FromHex(@"3a3750"),
            RowText = Color4Extensions.FromHex(@"d9d4ee"),
            SelectedRowText = Color4Extensions.FromHex(@"d9d4ee"),
            FieldFill = Color4Extensions.FromHex(@"23212f"),
            FieldBorder = Color4Extensions.FromHex(@"3a3750"),
            IconRing = Color4Extensions.FromHex(@"f7f4ff"),
        };

        private static readonly RitsuInterfacePalette glass = new RitsuInterfacePalette
        {
            PrimaryButton = Color4Extensions.FromHex(@"8fc0fb"),
            PrimaryButtonText = Color4Extensions.FromHex(@"1c192d"),
            SecondaryButton = Color4Extensions.FromHex(@"ffffff").Opacity(0.11f),
            SecondaryButtonText = Color4Extensions.FromHex(@"f7f4ff"),
            ListRow = Color4Extensions.FromHex(@"ffffff").Opacity(0.06f),
            SelectedRow = Color4Extensions.FromHex(@"8fc0fb").Opacity(0.8f),
            RowText = Color4Extensions.FromHex(@"d9d4ee"),
            SelectedRowText = Color4Extensions.FromHex(@"1c192d"),
            FieldFill = Color4Extensions.FromHex(@"ffffff").Opacity(0.07f),
            FieldBorder = Color4Extensions.FromHex(@"ffffff").Opacity(0.19f),
            IconRing = Color4Extensions.FromHex(@"8fc0fb"),
        };

        /// <summary>The palette of a style.</summary>
        public static RitsuInterfacePalette For(RitsuInterfaceStyle style) => style switch
        {
            RitsuInterfaceStyle.Calm => calm,
            RitsuInterfaceStyle.Glass => glass,
            _ => background,
        };

        /// <summary>
        /// Follows the interface style setting. <paramref name="onChange"/> runs straight away and again whenever the setting changes.
        /// The returned bindable must be unbound (<see cref="Bindable{T}.UnbindAll"/>) when the consumer is disposed.
        /// </summary>
        public static Bindable<RitsuInterfaceStyle> Track(OsuConfigManager config, Action<RitsuInterfacePalette> onChange)
        {
            var style = new Bindable<RitsuInterfaceStyle>();
            style.BindTo(config.GetBindable<RitsuInterfaceStyle>(OsuSetting.RitsuInterfaceStyle));
            style.BindValueChanged(e => onChange(For(e.NewValue)), true);
            return style;
        }
    }
}
