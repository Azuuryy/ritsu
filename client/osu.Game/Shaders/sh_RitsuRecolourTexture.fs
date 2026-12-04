// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

// Ritsu: like sh_Texture.fs, but the texture only gives brightness and alpha, so the vertex colour replaces its hue
// instead of being multiplied with it. Used by the cursor trail when the Skin Workshop retouches its colour.

#ifndef RITSU_RECOLOUR_TEXTURE_FS
#define RITSU_RECOLOUR_TEXTURE_FS

#include "sh_Utils.h"
#include "sh_Masking.h"
#include "sh_TextureWrapping.h"

layout(location = 2) in mediump vec2 v_TexCoord;

layout(set = 0, binding = 0) uniform lowp texture2D m_Texture;
layout(set = 0, binding = 1) uniform lowp sampler m_Sampler;

layout(location = 0) out vec4 o_Colour;

void main(void)
{
    vec2 wrappedCoord = wrap(v_TexCoord, v_TexRect);
    vec4 texel = wrappedSampler(wrappedCoord, v_TexRect, m_Texture, m_Sampler, -0.9);

    // Textures are premultiplied: the brightest channel keeps the texture's light and shape without its hue.
    texel.rgb = vec3(max(texel.r, max(texel.g, texel.b)));

    o_Colour = getRoundedColor(texel, wrappedCoord);
}

#endif
