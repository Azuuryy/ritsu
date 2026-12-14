// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Logging;
using osu.Game.Configuration;
using osu.Game.IO;
using osu.Game.Skinning.Library;

namespace osu.Game.Skinning.Interfaces
{
    /// <summary>
    /// Ritsu: an interface element copied from a skin (Skin Workshop interface library). It draws its legacy component with the piece's own images,
    /// whatever skin is active; what the piece does not have comes from the active skin. A missing piece draws the component with the active skin.
    /// </summary>
    public partial class RitsuSkinPiece : CompositeDrawable, ISerialisableDrawable
    {
        [SettingSource("Piece", HideInSettings = true)]
        public Bindable<string> PieceID { get; } = new Bindable<string>(string.Empty);

        [SettingSource("Component", HideInSettings = true)]
        public Bindable<string> ComponentType { get; } = new Bindable<string>(string.Empty);

        public bool UsesFixedAnchor { get; set; }

        public bool IsEditable => true;

        [Resolved]
        private RitsuInterfacePieceStore? store { get; set; }

        [Resolved]
        private SkinManager? skins { get; set; }

        private RitsuPieceSkin? pieceSkin;
        private RitsuInterfacePiece? piece;

        public RitsuSkinPiece()
        {
            AutoSizeAxes = Axes.Both;
        }

        public static RitsuSkinPiece For(RitsuInterfacePiece piece)
        {
            var element = new RitsuSkinPiece();
            element.PieceID.Value = piece.ID;
            element.ComponentType.Value = piece.ComponentType;
            return element;
        }

        /// <summary>"Health bar (WhiteCat)", or the component's type name when the piece is missing.</summary>
        public string DisplayName
        {
            get
            {
                var known = piece ?? (string.IsNullOrEmpty(PieceID.Value) ? null : store?.Get(PieceID.Value));

                if (known != null)
                    return $"{LibraryComponentLayers.TitleOf(known.ImageSet)} ({known.SourceName})";

                return componentType()?.Name ?? nameof(RitsuSkinPiece);
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            PieceID.BindValueChanged(_ => rebuild());
            ComponentType.BindValueChanged(_ => rebuild());
            rebuild();
        }

        private void rebuild()
        {
            ClearInternal();
            pieceSkin?.Dispose();
            pieceSkin = null;
            piece = null;

            var type = componentType();

            if (type == null)
                return;

            Drawable component;

            try
            {
                component = (Drawable)Activator.CreateInstance(type)!;
            }
            catch (Exception e)
            {
                Logger.Log($"Ritsu: the interface piece component {ComponentType.Value} could not be created ({e.Message}).");
                return;
            }

            var files = string.IsNullOrEmpty(PieceID.Value) ? null : store?.FilesOf(PieceID.Value);
            piece = files == null ? null : store?.Get(PieceID.Value);

            if (files == null || piece == null)
            {
                if (!string.IsNullOrEmpty(PieceID.Value))
                    store?.Get(PieceID.Value); // logs the missing piece once

                AddInternal(component);
                return;
            }

            pieceSkin = new RitsuPieceSkin(piece.SourceName, files, skins);
            // A skin provider fills its parent by default; this one takes its component's size.
            AddInternal(new SkinProvidingContainer(pieceSkin)
            {
                RelativeSizeAxes = Axes.None,
                AutoSizeAxes = Axes.Both,
                Child = component,
            });
        }

        private Type? componentType()
        {
            if (string.IsNullOrEmpty(ComponentType.Value))
                return null;

            var type = Type.GetType(ComponentType.Value, false);
            return type != null && typeof(Drawable).IsAssignableFrom(type) && !type.IsAbstract ? type : null;
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            pieceSkin?.Dispose();
        }
    }
}
