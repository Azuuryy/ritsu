// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Game.Database;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneWorkshopInterfaceCatalogue : ScreenTestScene
    {
        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Test]
        public void TabsSortComponents()
        {
            Assert.That(WorkshopInterfaceCatalogue.TabOf(typeof(ArgonHealthDisplay)), Is.EqualTo(WorkshopInterfaceTab.Health));
            Assert.That(WorkshopInterfaceCatalogue.TabOf(typeof(LegacyScoreCounter)), Is.EqualTo(WorkshopInterfaceTab.Score));
            Assert.That(WorkshopInterfaceCatalogue.TabOf(typeof(BPMCounter)), Is.EqualTo(WorkshopInterfaceTab.Other));
        }

        [Test]
        public void HealthListsGenericThenCodeThenLegacy()
        {
            Live<SkinInfo> imported = null!;
            Task<IReadOnlyList<WorkshopInterfaceEntry>> query = null!;

            AddStep("import a legacy skin with its own health bar", () => imported = import($"Interface Health {Guid.NewGuid():N}"));
            AddStep("read the health catalogue", () => query = Task.Run(() => WorkshopInterfaceCatalogue.EntriesFor(
                WorkshopInterfaceTab.Health, new[] { typeof(DefaultHealthDisplay), typeof(BPMCounter), typeof(ArgonHealthDisplay) }, skins)));
            AddUntilStep("catalogue loaded", () => query.IsCompleted);
            AddStep("check entries in catalogue order", () =>
            {
                var entries = query.GetResultSafely();
                var generic = entries.TakeWhile(entry => entry is GenericEntry).ToArray();
                var code = entries.Skip(generic.Length).TakeWhile(entry => entry is CodeEntry).Cast<CodeEntry>().ToArray();
                var legacy = entries.Skip(generic.Length + code.Length).ToArray();

                Assert.That(generic.Select(entry => entry.Name), Is.EqualTo(new[] { "ArgonHealthDisplay (active skin)", "DefaultHealthDisplay (active skin)" }));
                Assert.That(code.Any(entry => entry.Skin.ID == SkinInfo.ARGON_SKIN && entry.Info.Type == typeof(ArgonHealthDisplay)), Is.True);
                Assert.That(legacy, Has.All.InstanceOf<LegacyEntry>());
                Assert.That(legacy.Cast<LegacyEntry>().Select(entry => entry.Skin.Skin.ID).Take(2),
                    Is.EqualTo(new[] { SkinInfo.CLASSIC_SKIN, imported.ID }));
            });
        }

        [Test]
        public void ProgressHasNoLegacyEntries()
        {
            Task<IReadOnlyList<WorkshopInterfaceEntry>> query = null!;

            AddStep("read the progress catalogue", () => query = Task.Run(() => WorkshopInterfaceCatalogue.EntriesFor(
                WorkshopInterfaceTab.Progress, new[] { typeof(ArgonSongProgress) }, skins)));
            AddUntilStep("catalogue loaded", () => query.IsCompleted);
            AddStep("check for legacy entries", () => Assert.That(query.GetResultSafely().OfType<LegacyEntry>(), Is.Empty));
        }

        private Live<SkinInfo> import(string name)
        {
            using var stream = new MemoryStream();

            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                using (var ini = new StreamWriter(zip.CreateEntry("skin.ini").Open()))
                    ini.Write($"[General]\nName: {name}\nAuthor: Ritsu tests\n");

                using var entry = zip.CreateEntry("scorebar-bg.png").Open();
                using var picture = new Image<Rgba32>(16, 16, new Rgba32(200, 80, 120, 255));
                picture.SaveAsPng(entry);
            }

            stream.Seek(0, SeekOrigin.Begin);
            return skins.Import(new ImportTask(stream, $"{name}-{Guid.NewGuid():N}.osk")).GetResultSafely()!;
        }
    }
}
