// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.IO.Stores;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.LocalPriority;

namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// The Skin Workshop's personal component library, in <c>ritsu/library/&lt;component ID&gt;/</c>: one folder per component
    /// holding its files and <c>component.json</c>. Shared by every skin and profile; never written into a skin or the realm.
    /// </summary>
    public class ComponentLibraryStore
    {
        public const string MANIFEST = "component.json";

        // Ritsu: also reject Windows filename punctuation when running on Unix, so a component stays portable.
        private static readonly SearchValues<char> invalid_name_characters = SearchValues.Create(new string(Path.GetInvalidFileNameChars()) + "/\\:\"<>|?*");

        private readonly Storage storage;

        /// <summary>Fired after a component is added, renamed or deleted.</summary>
        public event Action? Changed;

        public ComponentLibraryStore(Storage gameStorage) => storage = gameStorage.GetStorageForDirectory("ritsu/library");

        /// <summary>
        /// Every readable component, by name. A folder without a manifest, with a damaged one or with one from a newer version is skipped.
        /// </summary>
        public IReadOnlyList<LibraryComponent> All()
        {
            var components = new List<LibraryComponent>();

            if (!storage.ExistsDirectory(string.Empty))
                return components;

            foreach (string directory in storage.GetDirectories(string.Empty))
            {
                if (!Guid.TryParse(Path.GetFileName(directory), out Guid id))
                    continue;

                var component = load(id);
                if (component != null)
                    components.Add(component);
            }

            return components.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(c => c.ID).ToList();
        }

        /// <param name="name">The name shown in the library.</param>
        /// <param name="type">What the component is.</param>
        /// <param name="sourceSkin">The skin it was copied from, for display only.</param>
        /// <param name="files">File name → content. A file name is <c>&lt;layer&gt;[@2x].&lt;extension&gt;</c>.</param>
        /// <param name="config">skin.ini values carried by the component.</param>
        public LibraryComponent Add(string name, LibraryComponentType type, string? sourceSkin, IReadOnlyDictionary<string, byte[]> files,
                                    IReadOnlyDictionary<string, string> config)
        {
            var component = new LibraryComponent
            {
                ID = Guid.NewGuid(),
                Name = name,
                Type = type,
                SourceSkin = sourceSkin,
                Config = new Dictionary<string, string>(config),
            };

            // Check every name before writing anything, so a rejected component leaves no folder behind.
            foreach (string fileName in files.Keys)
                component.Files.Add(layerOf(fileName), fileName);

            var folder = storage.GetStorageForDirectory(component.ID.ToString());

            try
            {
                foreach (var (fileName, content) in files)
                {
                    using var stream = folder.CreateFileSafely(fileName);
                    stream.Write(content);
                }

                // The manifest goes last: a folder left without one by a crash is skipped, never half read.
                save(component);
            }
            catch
            {
                tryDelete(component.ID);
                throw;
            }

            Changed?.Invoke();
            return component;
        }

        public void Rename(Guid id, string name)
        {
            var component = load(id) ?? throw new ArgumentException($"No library component {id}.", nameof(id));
            component.Name = name;
            save(component);
            Changed?.Invoke();
        }

        /// <summary>Deletes this component's folder only. Skins it was placed on keep their own copies.</summary>
        public void Delete(Guid id)
        {
            storage.DeleteDirectory(id.ToString());
            Changed?.Invoke();
        }

        /// <summary>Opens a layer's file, or returns null if the component has no such layer.</summary>
        public Stream? OpenFile(LibraryComponent component, string layer)
        {
            string? path = relativePath(component, layer);
            return path == null ? null : storage.GetStream(path);
        }

        /// <summary>The full path of a layer's file, or null if the component has no such layer or the file is gone.</summary>
        public string? GetFilePath(LibraryComponent component, string layer)
        {
            string? path = relativePath(component, layer);
            return path == null ? null : storage.GetFullPath(path);
        }

        /// <summary>A read-only store of the library's files, by <see cref="GetRelativePath"/>, for drawing thumbnails.</summary>
        public IResourceStore<byte[]> CreateResourceStore() => new StorageBackedResourceStore(storage);

        /// <summary>A layer's file relative to the library folder, or null if the component has no such layer or the file is gone.</summary>
        public string? GetRelativePath(LibraryComponent component, string layer) => relativePath(component, layer);

        private string? relativePath(LibraryComponent component, string layer)
        {
            if (!component.Files.TryGetValue(layer, out string? fileName) || !isPlainFileName(fileName))
                return null;

            string path = $"{component.ID}/{fileName}";
            return storage.Exists(path) ? path : null;
        }

        private LibraryComponent? load(Guid id)
        {
            try
            {
                var component = LocalDurableFile.Read(storage, $"{id}/{MANIFEST}", text =>
                {
                    var parsed = JsonConvert.DeserializeObject<LibraryComponent>(text);
                    if (parsed != null && parsed.Version > LibraryComponent.CURRENT_VERSION)
                        throw new NotSupportedException($"Unsupported library component version {parsed.Version}.");

                    return parsed;
                });

                if (component == null)
                    return null;

                component.ID = id;
                component.Files ??= new Dictionary<string, string>();
                component.Config ??= new Dictionary<string, string>();
                return component;
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Ritsu: could not load library component {id}; it is not listed.");
                return null;
            }
        }

        private void save(LibraryComponent component) =>
            LocalDurableFile.WriteText(storage, $"{component.ID}/{MANIFEST}", JsonConvert.SerializeObject(component, Formatting.Indented));

        private void tryDelete(Guid id)
        {
            try
            {
                storage.DeleteDirectory(id.ToString());
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Ritsu: could not remove the incomplete library component {id}.");
            }
        }

        private static string layerOf(string fileName)
        {
            string layer = Path.GetFileNameWithoutExtension(fileName);

            if (!isPlainFileName(fileName) || string.IsNullOrEmpty(Path.GetExtension(fileName)) || string.IsNullOrWhiteSpace(layer)
                || fileName.StartsWith(MANIFEST, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"\"{fileName}\" is not a component file name (<layer>[@2x].<extension>).", nameof(fileName));

            return layer;
        }

        private static bool isPlainFileName(string fileName) =>
            !string.IsNullOrWhiteSpace(fileName) && !fileName.Contains("..", StringComparison.Ordinal)
                                                 && !fileName.AsSpan().ContainsAny(invalid_name_characters)
                                                 && !fileName.EndsWith('.') && !fileName.EndsWith(' ');
    }
}
