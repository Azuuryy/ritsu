// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Ritsu: the filled triangle test from sh_TriangleBorder.fs, tinted in the piece's gradient frame.

#ifndef RITSU_GRADIENT_TRIANGLE_FS
#define RITSU_GRADIENT_TRIANGLE_FS

#define HIGH_PRECISION_VERTEX

#include "sh_Utils.h"
#include "sh_Masking.h"

layout(location = 2) in highp vec2 v_TexCoord;
layout(location = 5) in highp vec2 v_FramePosition;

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
    highp vec2 pixelPos = v_TexCoord / (v_TexRect.zw - v_TexRect.xy);
    pixelPos.x = 0.5 - abs(pixelPos.x - 0.5); // Mirror coordinate space horizontally (0 -> 1 to 0 -> 0.5 -> 0)

    // return if outside the triangle
    if (pixelPos.y < 1.0 - 2.0 * pixelPos.x)
    {
        o_Colour = vec4(0.0);
        return;
    }

    highp vec2 relative = g_FrameOffset + v_FramePosition * g_FrameScale;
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

    o_Colour = getRoundedColor(gradientAt(t, g_Type == 2), v_TexCoord);
}

#endif
