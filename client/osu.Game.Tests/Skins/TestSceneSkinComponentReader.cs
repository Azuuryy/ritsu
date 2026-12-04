// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Skinning;
using osu.Game.Skinning.Library;
using osu.Game.Skinning.Retouches;
using osu.Game.Tests.Visual;

namespace osu.Game.Tests.Skins
{
    [HeadlessTest]
    public partial class TestSceneSkinComponentReader : OsuTestScene
    {
        private static readonly byte[] hit_circle = { 1, 1, 1 };
        private static readonly byte[] imported_circle = { 9, 9, 9, 9 };

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private TemporaryNativeStorage storage = null!;
        private Live<SkinInfo> imported = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create temporary game storage", () => storage = new TemporaryNativeStorage($"skin-component-reader-{Guid.NewGuid():N}"));
            AddStep("import the test skin", () =>
            {
                var files = new Dictionary<string, byte[]>
                {
                    ["skin.ini"] = System.Text.Encoding.UTF8.GetBytes("[General]\nName: Reader test\nScorePrefix: fonts\\score\nScoreOverlap: -2\n"),
                    ["hitcircle.png"] = hit_circle,
                    ["scorebar-colour-0.png"] = new byte[] { 2 },
                    ["scorebar-colour-1.png"] = new byte[] { 3 },
                };

                for (int i = 0; i < 10; i++)
                    files[$"fonts/score-{i}.png"] = new byte[] { 10, (byte)i };

                imported = skins.Import(new ImportTask(createOsk(files), $"reader-test-{Guid.NewGuid():N}.osk")).GetResultSafely()!;
            });
        }

        [TearDownSteps]
        public void TearDownSteps() => AddStep("clean up", () => storage.Dispose());

        [Test]
        public void MissingLayerIsLeftOut()
        {
            // Placed on another skin, a layer the source lacks keeps the target's own: the classic one is never filled in.
            AddAssert("only the skin's own hit circle", () => read(LibraryComponentType.HitCircle).Files.Keys, () => Is.EquivalentTo(new[] { "hitcircle.png" }));
            AddAssert("it is the skin's", () => read(LibraryComponentType.HitCircle).Files["hitcircle.png"], () => Is.EqualTo(hit_circle));
            AddAssert("no cursor at all", () => read(LibraryComponentType.Cursor).Files, () => Is.Empty);
        }

        [Test]
        public void ClassicSkinReadsTheDefaults()
        {
            AddAssert("classic's hit circle overlay is the default one", () =>
            {
                var classic = skins.GetAllUsableSkins().Single(s => s.ID == SkinInfo.CLASSIC_SKIN).PerformRead(s => s.Detach());
                var files = new SkinComponentReader(classic, new SkinRetouches(), skins, storage).Read(LibraryComponentType.HitCircle).Files;
                return files.TryGetValue("hitcircleoverlay@2x.png", out byte[]? overlay)
                       && overlay.SequenceEqual(((IStorageResourceProvider)skins).Resources.Get("Skins/Legacy/hitcircleoverlay@2x.png"));
            });
        }

        [Test]
        public void AnimatedLayerKeepsItsFrames()
        {
            AddAssert("both fill frames are copied", () => read(LibraryComponentType.HealthBar).Files,
                () => Does.ContainKey("scorebar-colour-0.png").And.ContainKey("scorebar-colour-1.png").And.Not.ContainKey("scorebar-colour-2.png"));
            AddAssert("the single fill image is not mixed in", () => read(LibraryComponentType.HealthBar).Files.Keys, () => Has.None.EqualTo("scorebar-colour.png"));
        }

        [Test]
        public void FontIsReadThroughThePrefix()
        {
            AddAssert("glyph 0 is the skin's", () => read(LibraryComponentType.ScoreFont).Files["0.png"], () => Is.EqualTo(new byte[] { 10, 0 }));
            AddAssert("overlap is carried", () => read(LibraryComponentType.ScoreFont).Config, () => Does.ContainKey("ScoreOverlap").WithValue("-2"));
        }

        [Test]
        public void RetouchImportWins()
        {
            AddAssert("the imported hit circle is copied", () =>
            {
                string path = new SkinRetouchStore(storage).ImportFile(imported.ID, writeTemporary(imported_circle), "images", "hitcircle");
                var files = read(LibraryComponentType.HitCircle, new SkinRetouches { Images = { ["hitcircle"] = path } }).Files;
                return files["hitcircle.png"];
            }, () => Is.EqualTo(imported_circle));
        }

        [Test]
        public void ReadingLeavesTheSkinUnchanged()
        {
            (string, string)[] before = null!;

            AddStep("record the skin's files", () => before = snapshot());
            AddStep("read every component type", () =>
            {
                foreach (var type in Enum.GetValues<LibraryComponentType>())
                    read(type);
            });
            AddAssert("realm files are unchanged", snapshot, () => Is.EqualTo(before));
        }

        private (IReadOnlyDictionary<string, byte[]> Files, IReadOnlyDictionary<string, string> Config) read(LibraryComponentType type, SkinRetouches? retouches = null) =>
            new SkinComponentReader(imported.PerformRead(s => s.Detach()), retouches ?? new SkinRetouches(), skins, storage).Read(type);

        private (string, string)[] snapshot() =>
            imported.PerformRead(s => s.Files.Select(f => (f.Filename, f.File.Hash)).OrderBy(f => f.Filename, StringComparer.Ordinal).ToArray());

        private string writeTemporary(byte[] content)
        {
            string path = storage.GetFullPath($"source-{Guid.NewGuid():N}.png", true);
            File.WriteAllBytes(path, content);
            return path;
        }

        private static MemoryStream createOsk(Dictionary<string, byte[]> files)
        {
            var stream = new MemoryStream();

            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                foreach (var (name, content) in files)
                {
                    using var entry = zip.CreateEntry(name).Open();
                    entry.Write(content);
                }
            }

            stream.Position = 0;
            return stream;
        }
    }
}
