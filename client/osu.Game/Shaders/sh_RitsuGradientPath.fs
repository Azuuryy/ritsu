// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

// Ritsu: like sh_Path.fs (the final pass of a path), but the path's frame buffer holds gradient coordinates: r the distance from the edge
// (0 edge, 1 centre), gb the position in the path's bounds, a the progress along the object. The style's profile, drawn in white, is
// tinted by the track gradient inside the border and by the border gradient on the border band; the shadow is left as it is.
// Types: linear (0) on screen, radial (1) across the band, along the object (3).

#ifndef RITSU_GRADIENT_PATH_FS
#define RITSU_GRADIENT_PATH_FS

#include "sh_Utils.h"
#include "sh_Masking.h"
#include "sh_TextureWrapping.h"

layout(location = 2) in mediump vec2 v_TexCoord;

// FrameBuffer texture
layout(set = 0, binding = 0) uniform lowp texture2D m_Texture;
layout(set = 0, binding = 1) uniform lowp sampler m_Sampler;

// Path texture
layout(set = 1, binding = 0) uniform lowp texture2D m_Texture1;
layout(set = 1, binding = 1) uniform lowp sampler m_Sampler1;

layout(std140, set = 2, binding = 0) uniform m_PathTextureParameters
{
    highp vec4 TexRect1;
};

layout(std140, set = 3, binding = 0) uniform m_RitsuTrackGradient
{
    lowp vec4 t_Stops[8];
    int t_StopCount;
    int t_Type;
    highp float t_Angle;
    highp float t_Padding;
    highp vec2 t_Size;
    highp vec2 t_FrameOffset;
    highp vec2 t_FrameScale;
    int t_TintBorder;
};

layout(std140, set = 4, binding = 0) uniform m_RitsuBorderGradient
{
    lowp vec4 b_Stops[8];
    int b_StopCount;
    int b_Type;
    highp float b_Angle;
    highp float b_Padding;
    highp vec2 b_Size;
    highp vec2 b_FrameOffset;
    highp vec2 b_FrameScale;
    int b_TintBorder;
};

layout(std140, set = 5, binding = 0) uniform m_RitsuPathBands
{
    highp float g_ShadowEnd;
    highp float g_BorderEnd;
    int g_HasTrack;
    int g_HasBorder;
};

layout(location = 0) out vec4 o_Colour;

// Where a pixel lies along a linear gradient at this angle, in the path's bounds of this size (as the sprite gradient shader does).
highp float linearAt(highp vec2 relative, highp vec2 size, highp float angle)
{
    highp vec2 extent = max(size * 0.5, vec2(1e-4));
    highp vec2 q = (relative - 0.5) * size;
    highp vec2 direction = vec2(cos(angle), sin(angle));
    return 0.5 + 0.5 * dot(q, direction) / max(abs(direction.x) * extent.x + abs(direction.y) * extent.y, 1e-4);
}

highp float coordinateAt(int type, highp vec4 coordinates, highp vec2 size, highp float angle, highp float bandInner, highp float bandOuter)
{
    if (type == 1)
        return 1.0 - clamp((coordinates.r - bandOuter) / max(bandInner - bandOuter, 1e-4), 0.0, 1.0);

    if (type == 3)
        return coordinates.a;

    return linearAt(coordinates.gb, size, angle);
}

lowp vec4 trackAt(highp float t)
{
    int count = max(t_StopCount, 1);
    highp float position = clamp(t, 0.0, 1.0) * float(count - 1);
    int index = min(int(floor(position)), count - 1);
    return mix(t_Stops[index], t_Stops[min(index + 1, count - 1)], position - floor(position));
}

lowp vec4 borderAt(highp float t)
{
    int count = max(b_StopCount, 1);
    highp float position = clamp(t, 0.0, 1.0) * float(count - 1);
    int index = min(int(floor(position)), count - 1);
    return mix(b_Stops[index], b_Stops[min(index + 1, count - 1)], position - floor(position));
}

void main(void)
{
    highp vec4 coordinates = texture(sampler2D(m_Texture, m_Sampler), v_TexCoord);
    mediump float dstFromEdge = coordinates.r;
    lowp vec4 pathCol = texture(sampler2D(m_Texture1, m_Sampler1), TexRect1.xy + vec2(dstFromEdge, 0.0) * TexRect1.zw, -0.9);

    lowp vec4 tint = vec4(1.0);

    // Radial runs from the band's inner side (0) to its outer side (1): the track's centre to its border, the border's inside to its edge.
    if (dstFromEdge > g_BorderEnd)
    {
        if (g_HasTrack != 0)
            tint = trackAt(coordinateAt(t_Type, coordinates, t_Size, t_Angle, 1.0, g_BorderEnd));
    }
    else if (dstFromEdge > g_ShadowEnd)
    {
        if (g_HasBorder != 0)
            tint = borderAt(coordinateAt(b_Type, coordinates, b_Size, b_Angle, g_BorderEnd, g_ShadowEnd));
    }

    o_Colour = getRoundedColor(vec4(pathCol.rgb, pathCol.a * float(dstFromEdge > 0.0)) * tint, v_TexCoord);
}

#endif
