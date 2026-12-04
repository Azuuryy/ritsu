// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneWorkshopSkinCatalogue : OsuTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private Live<SkinInfo> alpha = null!;
        private Live<SkinInfo> beta = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("import two legacy skins", () =>
            {
                // Beta first, so the catalogue has to sort them.
                beta = import("Catalogue Beta", "cursor.png");
                alpha = import("catalogue alpha", "hitcircle@2x.png", "normal-hitnormal.wav");
                skins.RetouchStore.Save(alpha.ID, new SkinRetouches());
                skins.RetouchStore.Save(beta.ID, new SkinRetouches());
            });
        }

        [Test]
        public void CatalogueListsSkinsWithTheirOwnElement()
        {
            AddAssert("classic first for images", () => WorkshopSkinCatalogue.For(LibraryComponentType.HitCircle, skins).First(),
                () => Has.Property(nameof(WorkshopSkinEntry.IsDefault)).True.And.Property(nameof(WorkshopSkinEntry.Skin)).Property(nameof(Live<SkinInfo>.ID)).EqualTo(SkinInfo.CLASSIC_SKIN));
            AddAssert("alpha listed for hit circles, beta not", () => ids(LibraryComponentType.HitCircle), () => Does.Contain(alpha.ID).And.Not.Contain(beta.ID));
            AddAssert("beta listed for cursors", () => ids(LibraryComponentType.Cursor), () => Does.Contain(beta.ID).And.Not.Contain(alpha.ID));
            AddAssert("alpha listed for sounds", () => ids(LibraryComponentType.SoundSet), () => Does.Contain(alpha.ID).And.Not.Contain(beta.ID));
            AddAssert("classic first for sounds", () => WorkshopSkinCatalogue.For(LibraryComponentType.SoundSet, skins).First().IsDefault);
            AddAssert("no built-in Argon or Triangles", () => ids(LibraryComponentType.SoundSet),
                () => Does.Not.Contain(SkinInfo.ARGON_SKIN).And.Not.Contain(SkinInfo.ARGON_PRO_SKIN).And.Not.Contain(SkinInfo.TRIANGLES_SKIN));
        }

        [Test]
        public void SkinsAfterClassicAreSortedByName()
        {
            AddStep("give beta a saved hit circle", () => skins.RetouchStore.Save(beta.ID, new SkinRetouches { Images = { ["hitcircle"] = "images/hitcircle-1.png" } }));
            AddAssert("saved retouch lists beta", () => ids(LibraryComponentType.HitCircle), () => Does.Contain(beta.ID));
            AddAssert("alpha before beta, case ignored", () =>
            {
                var list = ids(LibraryComponentType.HitCircle);
                return list.IndexOf(alpha.ID) < list.IndexOf(beta.ID);
            });
        }

        private System.Collections.Generic.List<Guid> ids(LibraryComponentType type) => WorkshopSkinCatalogue.For(type, skins).Select(e => e.Skin.ID).ToList();

        private Live<SkinInfo> import(string name, params string[] files)
        {
            var stream = new MemoryStream();

            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                using (var ini = new StreamWriter(zip.CreateEntry("skin.ini").Open()))
                    ini.Write($"[General]\nName: {name}\nAuthor: Ritsu tests\n");

                foreach (string file in files)
                {
                    using var entry = zip.CreateEntry(file).Open();
                    entry.Write(new byte[] { 1, 2, 3, 4 });
                }
            }

            stream.Seek(0, SeekOrigin.Begin);
            return skins.Import(new ImportTask(stream, $"{name}-{Guid.NewGuid():N}.osk")).GetResultSafely()!;
        }
    }
}
