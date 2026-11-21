#ifndef ZONE_SWAP_INCLUDED
#define ZONE_SWAP_INCLUDED

#define MAX_ZONES 256
#define MAX_PALETTES 16

TEXTURE2D_ARRAY(_ZoneTex);          // slice = zone*3 + channel (0=R, 1=G, 2=B)
SAMPLER(sampler_ZoneTex);

TEXTURE2D_ARRAY(_ZoneMaskTex);
SAMPLER(sampler_ZoneMaskTex);

float4 _MaskWorld;
float  _ZoneCount;
float _PaletteCount;
float4 _PaletteInfo[MAX_PALETTES];  // x = texture world size

void ZoneSwap_float(float2 World, float4 R, float4 G, float4 B, float2 DirectionR, float2 DirectionG, float2 DirectionB, float OffsetSpeed,
                    out float4 OutR, out float4 OutG, out float4 OutB)
{
    OutR = R; OutG = G; OutB = B;
#ifndef SHADERGRAPH_PREVIEW
    if (_ZoneCount <= 0) return;
    
    float t = _TimeParameters.x * OffsetSpeed;
    float2 maskUV = (World - _MaskWorld.xy) / _MaskWorld.zw;   
    
    [loop] for (int i = 0; i < MAX_PALETTES; i++) 
    {
        if (i >= (int)_PaletteCount) break;

        float pm = SAMPLE_TEXTURE2D_ARRAY_LOD(_ZoneMaskTex, sampler_ZoneMaskTex, maskUV, i, 0).r;
        if (pm <= 0.0) continue;
        
        float2 uv = World * max(_PaletteInfo[i].x, 0.01);
        float4 zr = SAMPLE_TEXTURE2D_ARRAY_LOD(_ZoneTex, sampler_ZoneTex, uv + DirectionR * t, i * 3 + 0, 0);
        float4 zg = SAMPLE_TEXTURE2D_ARRAY_LOD(_ZoneTex, sampler_ZoneTex, uv + DirectionG * t, i * 3 + 1, 0);
        float4 zb = SAMPLE_TEXTURE2D_ARRAY_LOD(_ZoneTex, sampler_ZoneTex, uv + DirectionB * t, i * 3 + 2, 0);

        OutR = lerp(OutR, zr, pm);
        OutG = lerp(OutG, zg, pm);
        OutB = lerp(OutB, zb, pm);
    }

    // float pm = SAMPLE_TEXTURE2D_ARRAY_LOD(_ZoneMaskTex, sampler_ZoneMaskTex, maskUV, 0, 0).r;

#endif
}
#endif