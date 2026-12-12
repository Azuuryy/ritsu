// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

// Ritsu: the animated cloud backgrounds of the main menu, ported from design/backgrounds/ritsu-backgrounds.html (styles 61, 62 and 63).
// Mode 0 is soft clouds and mode 1 painted clouds, both drawn over a white pixel; mode 2 is textured veils, drawn over the veils texture.
// Positions are in screen heights: x in 0..Aspect, y in 0..1 from the top. The page's random table is replaced by a hash of the lattice cell,
// offset by the seed, so the exact noise and stars differ from the page; the octaves, offsets, constants and time terms are the page's.

#ifndef RITSU_CLOUDS_FS
#define RITSU_CLOUDS_FS

#undef HIGH_PRECISION_VERTEX
#define HIGH_PRECISION_VERTEX

#include "sh_Utils.h"
#include "sh_Masking.h"
#include "sh_TextureWrapping.h"

layout(location = 2) in highp vec2 v_TexCoord;

layout(std140, set = 0, binding = 0) uniform m_RitsuCloudsParameters
{
    highp float g_Time;
    highp float g_Seed;
    highp float g_Aspect;
    highp float g_Mode;
};

layout(set = 1, binding = 0) uniform lowp texture2D m_Texture;
layout(set = 1, binding = 1) uniform lowp sampler m_Sampler;

layout(location = 0) out vec4 o_Colour;

const highp vec3 CLOUD_DEEP = vec3(22.0, 23.0, 58.0) / 255.0;
const highp vec3 CLOUD_NAVY = vec3(39.0, 51.0, 110.0) / 255.0;
const highp vec3 CLOUD_BLUE = vec3(77.0, 116.0, 198.0) / 255.0;
const highp vec3 CLOUD_SKY = vec3(134.0, 180.0, 242.0) / 255.0;
const highp vec3 CLOUD_LILAC = vec3(143.0, 128.0, 210.0) / 255.0;
const highp vec3 VEIL_SKY = vec3(127.0, 166.0, 238.0) / 255.0;
const highp vec3 VEIL_DARK = vec3(21.0, 20.0, 44.0) / 255.0;
const highp vec3 STAR_WHITE = vec3(247.0, 244.0, 255.0) / 255.0;

highp float hash12(highp vec2 p)
{
    highp vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

highp vec2 seedOffset()
{
    // Whole numbers, so two neighbouring cells hash their shared corner to the same value.
    return floor(vec2(g_Seed * 31.7, g_Seed * 17.3));
}

// Value noise over the lattice; the cell corners are hashed, then blended with smoothstep weights as on the page.
highp float valueNoise(highp vec2 p)
{
    highp vec2 cell = floor(p);
    highp vec2 f = p - cell;
    highp vec2 s = f * f * (3.0 - 2.0 * f);
    highp vec2 offset = seedOffset();

    highp float a = hash12(cell + offset);
    highp float b = hash12(cell + vec2(1.0, 0.0) + offset);
    highp float c = hash12(cell + vec2(0.0, 1.0) + offset);
    highp float d = hash12(cell + vec2(1.0, 1.0) + offset);

    return mix(mix(a, b, s.x), mix(c, d, s.x), s.y);
}

// The page's fractal noise: each octave at 2.03 times the frequency and 0.52 times the weight of the last.
highp float fractalNoise(highp vec2 p, int octaves)
{
    highp float sum = 0.0;
    highp float amplitude = 0.5;
    highp float total = 0.0;

    for (int o = 0; o < octaves; o++)
    {
        sum += valueNoise(p) * amplitude;
        total += amplitude;
        p = p * 2.03 + vec2(17.1, 9.7);
        amplitude *= 0.52;
    }

    return sum / total;
}

// Sparse stars: the screen is cut into cells of 0.055 heights, and a cell holds a star with the given chance. A star lies inside its cell,
// so the cell alone decides it.
highp float starsAt(highp vec2 p, highp float chance, highp float maxAlpha, highp float antialias)
{
    const highp float cellSize = 0.055;
    const highp float margin = 0.002;

    highp vec2 cell = floor(p / cellSize);
    highp vec2 offset = seedOffset();

    if (hash12(cell + offset) > chance)
        return 0.0;

    highp vec2 centre = margin + vec2(hash12(cell + offset + vec2(13.1, 7.7)), hash12(cell + offset + vec2(29.3, 3.9))) * (cellSize - 2.0 * margin);
    highp float radius = (0.6 + 1.5 * hash12(cell + offset + vec2(41.7, 19.3))) / 1080.0;
    highp float alpha = mix(0.08, maxAlpha, hash12(cell + offset + vec2(5.5, 37.1)));
    highp float dist = length(p - (cell * cellSize + centre));

    return alpha * (1.0 - smoothstep(radius - antialias, radius + antialias, dist));
}

// The page's cloudSky: a slowly moving cloud field, its masses painted by the mode, then darkened towards the edges.
highp vec3 cloudSky(highp vec2 p, highp vec2 uv, highp float ratio, bool painted)
{
    highp float qx = fractalNoise(vec2(p.x * 1.8 + g_Time * 0.03, p.y * 1.8), 3) - 0.5;
    highp float qy = fractalNoise(vec2(p.x * 1.8 + 5.2, p.y * 1.8 + 1.3 + g_Time * 0.024), 3) - 0.5;
    highp vec2 n = vec2((p.x + g_Time * 0.012) * 2.0 + qx * 1.5, p.y * 2.9 + qy * 1.5);
    highp float cloud = fractalNoise(n, 4);
    highp float lit = smoothstep(0.0, 0.1, cloud - fractalNoise(n - vec2(0.0, 0.2), 4));
    highp float veil = fractalNoise(vec2(p.x * 1.2 + 8.0 + g_Time * 0.008, p.y * 1.5 + 3.0), 4);
    highp float band = 0.65 + 0.35 * exp(-pow((p.y - 0.62 + (uv.x - 0.5) * 0.3) / 0.36, 2.0));

    highp vec3 c = mix(CLOUD_DEEP, CLOUD_NAVY, smoothstep(0.28, 0.68, veil));

    if (painted)
    {
        highp float tone = smoothstep(0.3, 0.72, veil);
        c = mix(c, mix(CLOUD_BLUE, CLOUD_LILAC, tone * 0.5), smoothstep(0.475, 0.495, cloud) * 0.55);
        c = mix(c, mix(CLOUD_BLUE, CLOUD_LILAC, tone), smoothstep(0.545, 0.565, cloud) * 0.6);
        c = mix(c, mix(CLOUD_SKY, CLOUD_LILAC, tone * 0.6), smoothstep(0.615, 0.635, cloud) * 0.7);
    }
    else
    {
        highp float body = smoothstep(0.42, 0.68, cloud) * band;
        c = mix(c, CLOUD_BLUE, body * 0.85);
        c = mix(c, CLOUD_LILAC, smoothstep(0.5, 0.76, veil) * body * 0.75);
        c = mix(c, CLOUD_SKY, body * lit * 0.45);
    }

    highp float dx = uv.x - 0.5;
    highp float dy = p.y - 0.5;
    highp float vignette = smoothstep(0.3, 0.75, length(vec2(dx, dy))) * 0.4
        + (1.0 - smoothstep(0.1, 0.42, length(vec2(dx * ratio, dy)))) * 0.22;

    return mix(c, CLOUD_DEEP, vignette);
}

// The page's style 63 cloud layer, composited over the veils texture.
highp vec3 veilLayer(highp vec2 p, highp vec3 base)
{
    highp float qx = fractalNoise(vec2(p.x * 2.0 + g_Time * 0.03, p.y * 2.0), 4) - 0.5;
    highp float qy = fractalNoise(vec2(p.x * 2.0 + 5.2, p.y * 2.0 + 1.3 + g_Time * 0.024), 4) - 0.5;
    highp float cloud = fractalNoise(vec2((p.x + g_Time * 0.014) * 2.6 + qx * 1.3, p.y * 3.6 + qy * 1.3), 5);

    if (cloud > 0.5)
        return mix(base, VEIL_SKY, smoothstep(0.5, 0.78, cloud) * 0.34);

    return mix(base, VEIL_DARK, smoothstep(0.0, 0.2, 0.5 - cloud) * 0.3);
}

void main(void)
{
    highp vec2 wrappedCoord = wrap(v_TexCoord, v_TexRect);
    lowp vec4 texel = wrappedSampler(wrappedCoord, v_TexRect, m_Texture, m_Sampler, -0.9);

    // The position across the sprite: 0 at the top left, 1 at the bottom right of its texture rectangle.
    highp vec2 uv = (v_TexCoord - v_TexRect.xy) / (v_TexRect.zw - v_TexRect.xy);
    highp float ratio = max(g_Aspect, 0.0001);
    highp vec2 p = vec2(uv.x * ratio, uv.y);
    highp float antialias = max(fwidth(p.y), 0.0001);

    bool veilMode = g_Mode > 1.5;

    highp vec3 colour;

    if (veilMode)
        colour = veilLayer(p, vec3(texel.rgb));
    else
        colour = cloudSky(p, uv, ratio, g_Mode > 0.5);

    // Stars: 110 in the upper 60% for the clouds, 90 over the whole height for the veils, as on the page.
    highp float region = veilMode ? 1.0 : step(p.y, 0.6);
    highp float chance = veilMode ? 0.15 : 0.31;
    highp float maxAlpha = veilMode ? 0.4 : 0.5;
    colour = mix(colour, STAR_WHITE, starsAt(p, chance, maxAlpha, antialias) * region);

    o_Colour = getRoundedColor(vec4(colour, 1.0), wrappedCoord);
}

#endif
