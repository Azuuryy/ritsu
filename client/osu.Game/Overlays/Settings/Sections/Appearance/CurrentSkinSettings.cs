// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Database;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Skinning;
using Realms;

namespace osu.Game.Overlays.Settings.Sections.Appearance
{
    /// <summary>
    /// The skin in use and what can be done with it.
    /// </summary>
    public partial class CurrentSkinSettings : SettingsSubPart
    {
        protected override LocalisableString Header => SkinSettingsStrings.CurrentSkin;

        private readonly List<Live<SkinInfo>> dropdownItems = new List<Live<SkinInfo>>();

        private SkinDropdown skinDropdown = null!;
        private IDisposable? realmSubscription;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                new SettingsItemV2(skinDropdown = new SkinDropdown
                {
                    AlwaysShowSearchBar = true,
                    AllowNonContiguousMatching = true,
                    Caption = SkinSettingsStrings.CurrentSkin,
                    Current = skins.CurrentSkinInfo,
                }),
                new SettingsButtonRow(new SkinSection.RenameSkinButton(), new SkinSection.ExportSkinButton(), new SkinSection.SkinFavouriteButton()),
                // Deleting keeps a line of its own, as wide as the row above.
                new SkinSection.DeleteSkinButton(),
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            realmSubscription = realm.RegisterForNotifications(_ => realm.Realm.All<SkinInfo>()
                                                                         .Where(s => !s.DeletePending)
                                                                         .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase), skinsChanged);

            // torii: el estado pinneado vive en un sidecar JSON (no en el realm), asi que togglearlo NO
            // dispara la subscripcion de realm de arriba. escuchamos el evento propio del store para que
            // el dropdown reordene + refresque el prefijo corazon despues de un pin/unpin.
            skins.PinnedSkins.Changed += refreshSkinList;

            skinDropdown.Current.BindValueChanged(skin =>
            {
                if (skin.NewValue.ID == SkinInfo.RANDOM_SKIN)
                {
                    // before selecting random, set the skin back to the previous selection.
                    // this is done because at this point it will be random_skin_info, and would
                    // cause SelectRandomSkin to be unable to skip the previous selection.
                    skins.CurrentSkinInfo.Value = skin.OldValue;
                    skins.SelectRandomSkin();
                }
            });
        }

        private void skinsChanged(IRealmCollection<SkinInfo> sender, ChangeSet? changes)
        {
            // This can only mean that realm is recycling, else we would see the protected skins.
            // Because we are using `Live<>` in this class, we don't need to worry about this scenario too much.
            if (!sender.Any())
                return;

            // For simplicity repopulate the full list.
            dropdownItems.Clear();
            dropdownItems.AddRange(skins.GetAllUsableSkins());

            Schedule(() => skinDropdown.Items = dropdownItems);
        }

        // torii: rebuild del dropdown desde la lista ordenada (pinneadas primero). lo marshaleamos al
        // update thread porque PinnedSkinsStore.Changed puede venir de cualquier hilo.
        private void refreshSkinList() => Schedule(() =>
        {
            dropdownItems.Clear();
            dropdownItems.AddRange(skins.GetAllUsableSkins());
            skinDropdown.Items = dropdownItems;
        });

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            realmSubscription?.Dispose();

            // torii: desenganchamos el evento del store asi no nos llega un callback sobre una seccion
            // ya disposeada si algo muta el sidecar despues de cerrar settings.
            if (skins != null)
                skins.PinnedSkins.Changed -= refreshSkinList;
        }

        private partial class SkinDropdown : FormDropdown<Live<SkinInfo>>
        {
            [Resolved]
            private SkinManager skinManager { get; set; } = null!;

            protected override LocalisableString GenerateItemText(Live<SkinInfo> item)
            {
                // torii: prefijo de corazon en las skins pinneadas.
                bool pinned = skinManager.PinnedSkins.IsPinned(item.ID);
                return item.PerformRead(s => pinned ? $"\u2665 {s}" : s.ToString());
            }
        }
    }
}
