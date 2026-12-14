// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

namespace osu.Game.Skinning
{
    /// <summary>
    /// Ritsu: a skin which can give the file behind one of its textures.
    /// </summary>
    public interface IImageDataSkin : ISkin
    {
        byte[]? ReadImage(string componentName);
    }
}
