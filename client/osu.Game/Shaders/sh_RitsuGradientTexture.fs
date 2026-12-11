// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

// Ritsu: like sh_Texture.fs, but the texture is tinted by a gradient (Skin Workshop colours): linear (0), radial (1) or conic (2).
// Stops are premultiplied and spread evenly; a conic gradient loops, its last stop blending back into the first.
// A shape of a code-drawn piece draws its part of a gradient spanning the piece: it lies at g_FrameOffset, g_FrameScale in it.
// With g_TintBorder the gradient also tints the border of a masking container (cursor rings).

#ifndef RITSU_GRADIENT_TEXTURE_FS
#define RITSU_GRADIENT_TEXTURE_FS

#undef HIGH_PRECISION_VERTEX
#define HIGH_PRECISION_VERTEX

#include "sh_Utils.h"
#include "sh_Masking.h"
#include "sh_TextureWrapping.h"

layout(location = 2) in highp vec2 v_TexCoord;

layout(std140, set = 0, binding = 0) uniform m_RitsuGradientParameters
{
    lowp vec4 g_Stops[8];
    int g_StopCount;
    int g_Type;
    highp float g_Angle;
    highp float g_Padding;
    highp vec2 g_Size;
    highp vec2 g_FrameOffset;
    highp vec2 g_FrameScale;
    int g_TintBorder;
};

layout(set = 1, binding = 0) uniform lowp texture2D m_Texture;
layout(set = 1, binding = 1) uniform lowp sampler m_Sampler;

layout(location = 0) out vec4 o_Colour;

const highp float RITSU_TAU = 6.28318530718;

lowp vec4 gradientAt(highp float t, bool loops)
{
    int count = max(g_StopCount, 1);
    highp float position = loops ? fract(t) * float(count) : clamp(t, 0.0, 1.0) * float(count - 1);
    int index = min(int(floor(position)), count - 1);
    int next = loops ? (index + 1) % count : min(index + 1, count - 1);
    return mix(g_Stops[index], g_Stops[next], position - floor(position));
}

void main(void)
{
    highp vec2 resolution = v_TexRect.zw - v_TexRect.xy;
    highp vec2 relative = g_FrameOffset + (v_TexCoord - v_TexRect.xy) / resolution * g_FrameScale;
    highp vec2 extent = max(g_Size * 0.5, vec2(1e-4));
    highp vec2 q = (relative - 0.5) * g_Size;

    highp float t;

    if (g_Type == 1)
    {
        t = length(q) / min(extent.x, extent.y);
    }
    else if (g_Type == 2)
    {
        t = (atan(q.y, q.x) - g_Angle) / RITSU_TAU;
    }
    else
    {
        highp vec2 direction = vec2(cos(g_Angle), sin(g_Angle));
        t = 0.5 + 0.5 * dot(q, direction) / max(abs(direction.x) * extent.x + abs(direction.y) * extent.y, 1e-4);
    }

    highp vec2 wrappedCoord = wrap(v_TexCoord, v_TexRect);
    lowp vec4 texel = wrappedSampler(wrappedCoord, v_TexRect, m_Texture, m_Sampler, -0.9);

    lowp vec4 tint = gradientAt(t, g_Type == 2);
    if (g_Padding > 0.5)
        texel.rgb = vec3(dot(texel.rgb, vec3(0.2126, 0.7152, 0.0722)));

    o_Colour = g_TintBorder != 0 ? getRoundedColor(texel, wrappedCoord) * tint : getRoundedColor(texel * tint, wrappedCoord);
}

#endif
