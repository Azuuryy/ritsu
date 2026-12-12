// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

// Ritsu: the slow motion of the main menu backgrounds, drawn by RitsuMotionEffect over the background's own texture.
// Mode 0 none, 1 flow (slow undulation), 2 sway (the lower part moves like water), 3 ripple (rings leave the centre), 4 swirl (the tilted disc turns).
// The displacement is worked out in the texture's uv and clamped inside its rectangle, so atlas neighbours are never sampled.
// Twinkle 1 adds sparse stars that pulse over the image; they are placed in screen heights, as in sh_RitsuClouds.fs.

#ifndef RITSU_MOTION_FS
#define RITSU_MOTION_FS

#undef HIGH_PRECISION_VERTEX
#define HIGH_PRECISION_VERTEX

#include "sh_Utils.h"
#include "sh_Masking.h"
#include "sh_TextureWrapping.h"

layout(location = 2) in highp vec2 v_TexCoord;

layout(std140, set = 0, binding = 0) uniform m_RitsuMotionParameters
{
    highp float g_Time;
    highp float g_Seed;
    highp float g_Aspect;
    highp float g_Mode;
    highp float g_Twinkle;
    highp float g_Padding0;
    highp float g_Padding1;
    highp float g_Padding2;
};

layout(set = 1, binding = 0) uniform lowp texture2D m_Texture;
layout(set = 1, binding = 1) uniform lowp sampler m_Sampler;

layout(location = 0) out vec4 o_Colour;

const highp vec3 STAR_WHITE = vec3(247.0, 244.0, 255.0) / 255.0;

highp float hash12(highp vec2 p)
{
    highp vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

highp vec2 seedOffset()
{
    // Whole numbers, so the same cell hashes to the same value for every pixel.
    return floor(vec2(g_Seed * 31.7, g_Seed * 17.3));
}

// Mode 1: the image undulates slowly, a few degrees of sway in each direction.
highp vec2 flowOffset(highp vec2 uv)
{
    highp float t = g_Time;

    return vec2(
        0.012 * sin(uv.y * 6.0 + t * 0.21) + 0.006 * sin(uv.y * 13.0 - t * 0.17 + uv.x * 4.0),
        0.012 * sin(uv.x * 5.0 + t * 0.18) + 0.006 * sin(uv.x * 11.0 + t * 0.13 + uv.y * 3.0));
}

// Mode 2: only the lower part moves, like the surface of water.
highp vec2 swayOffset(highp vec2 uv)
{
    highp float w = smoothstep(0.45, 0.85, uv.y);

    return w * vec2(0.018 * sin(g_Time * 0.45 + uv.y * 14.0), 0.008 * sin(g_Time * 0.6 + uv.x * 9.0));
}

// Mode 3: rings travel outwards from the centre, measured in screen heights so they stay round.
highp vec2 rippleOffset(highp vec2 uv)
{
    highp vec2 scale = vec2(max(g_Aspect, 0.0001), 1.0);
    highp vec2 p = (uv - 0.5) * scale;
    highp float r = length(p);
    highp vec2 d = r > 0.00001 ? p / r : vec2(0.0);
    highp float shift = 0.010 * sin(r * 38.0 - g_Time * 1.4) * smoothstep(0.1, 0.3, r);

    return d * shift / scale;
}

highp vec2 turn(highp vec2 p, highp float angle)
{
    highp float c = cos(angle);
    highp float s = sin(angle);

    return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}

// Mode 4: the galaxy disc is tilted and squashed; it turns back and forth most near its centre.
highp vec2 swirlOffset(highp vec2 uv)
{
    highp vec2 scale = vec2(max(g_Aspect, 0.0001), 1.0);

    highp vec2 p = turn((uv - 0.5) * scale, -0.42);
    p.y /= 0.55;

    highp float r = length(p);
    highp float angle = 0.10 * sin(g_Time * 0.12) * exp(-r * r / 0.35);

    highp vec2 q = turn(p, angle);
    q.y *= 0.55;
    q = turn(q, 0.42);

    return q / scale + 0.5 - uv;
}

// Stars that pulse: the screen is cut into cells of 0.06 heights and about two cells in five hold a star. Each star lies inside its cell,
// so the cell alone decides it, as in sh_RitsuClouds.fs. Its pulse has its own rate and phase.
highp float twinkleAt(highp vec2 p, highp float antialias)
{
    const highp float cellSize = 0.06;
    const highp float margin = 0.01;

    highp vec2 cell = floor(p / cellSize);
    highp vec2 offset = seedOffset();

    highp vec2 centre = margin + vec2(hash12(cell + offset + vec2(13.1, 7.7)), hash12(cell + offset + vec2(29.3, 3.9))) * (cellSize - 2.0 * margin);
    highp float radius = mix(1.6, 3.2, hash12(cell + offset + vec2(41.7, 19.3))) / 1080.0;
    highp float rate = 0.6 + 1.4 * hash12(cell + offset + vec2(23.9, 11.3));
    highp float phase = hash12(cell + offset + vec2(5.5, 37.1));
    highp float pulse = pow(0.5 + 0.5 * sin(g_Time * rate + 6.2831 * phase), 2.0);
    highp float dist = length(p - (cell * cellSize + centre));

    // A bright core and a soft halo that ends at three radii, well inside the cell.
    highp float core = 1.0 - smoothstep(radius - antialias, radius + antialias, dist);
    highp float halo = 0.35 * (1.0 - smoothstep(0.0, radius * 3.0, dist));

    // Nothing is ever drawn along a cell's border: the grid must not show.
    highp vec2 local = p / cellSize - cell;
    highp float inside = step(0.05, local.x) * step(local.x, 0.95) * step(0.05, local.y) * step(local.y, 0.95);
    highp float holdsStar = step(hash12(cell + offset), 0.4);

    return pulse * min(1.0, core + halo) * inside * holdsStar;
}

void main(void)
{
    highp vec2 rectSize = v_TexRect.zw - v_TexRect.xy;

    // The position across the sprite's texture rectangle: 0 at the top left, 1 at the bottom right.
    highp vec2 uv = (v_TexCoord - v_TexRect.xy) / rectSize;
    highp vec2 sampleCoord = v_TexCoord;

    if (g_Mode > 0.5)
    {
        highp vec2 offset;

        if (g_Mode < 1.5)
            offset = flowOffset(uv);
        else if (g_Mode < 2.5)
            offset = swayOffset(uv);
        else if (g_Mode < 3.5)
            offset = rippleOffset(uv);
        else
            offset = swirlOffset(uv);

        sampleCoord = v_TexRect.xy + clamp(uv + offset, vec2(0.002), vec2(0.998)) * rectSize;
    }

    highp vec2 wrappedCoord = wrap(sampleCoord, v_TexRect);
    lowp vec4 texel = wrappedSampler(wrappedCoord, v_TexRect, m_Texture, m_Sampler, -0.9);

    highp vec3 colour = texel.rgb;

    if (g_Twinkle > 0.5)
    {
        highp vec2 p = vec2(uv.x * max(g_Aspect, 0.0001), uv.y);
        highp float antialias = max(fwidth(p.y), 0.0001);

        // Stars belong to the dark sky: none over the moon, a planet or a bright cloud.
        highp float sky = 1.0 - smoothstep(0.22, 0.38, dot(colour, vec3(0.299, 0.587, 0.114)));

        colour = mix(colour, STAR_WHITE, twinkleAt(p, antialias) * sky);
    }

    o_Colour = getRoundedColor(vec4(colour, texel.a), wrap(v_TexCoord, v_TexRect));
}

#endif
