// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
namespace osu.Game.Skinning.Library
{
    /// <summary>
    /// What a Skin Workshop library component is: an element as the player sees it, drawn from one or more skin files.
    /// Stored by name in component.json, so members may be added but never renamed.
    /// </summary>
    public enum LibraryComponentType
    {
        HitCircle,
        ApproachCircle,
        HitCircleNumbers,
        SliderBall,
        Spinner,
        Cursor,
        HitJudgements,
        FollowPoint,
        HealthBar,
        ScoreFont,
        ComboFont,
        SoundSet,
    }
}
