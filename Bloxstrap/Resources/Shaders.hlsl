// The effects that VuneStrap shows over Roblox and in the preview on the Shaders page.
// ShaderRenderer compiles this file when it starts and fills in the values.

cbuffer Values : register(b0)
{
    float2 Pixel;     // the size of one pixel
    float Sharpness;  // these go from 0 to 1, and Warmth starts at -1
    float Vibrance;
    float Contrast;
    float Warmth;
    float Bloom;
    float Vignette;
};

Texture2D Picture : register(t0);
Texture2D Light : register(t1);  // the bright parts, in half the size and many smaller ones
SamplerState Smooth : register(s0);

struct Corner
{
    float4 Position : SV_Position;
    float2 Place : TEXCOORD;
};

// one triangle that is large enough to cover the picture
Corner Cover(uint id : SV_VertexID)
{
    Corner corner;
    corner.Place = float2((id << 1) & 2, id & 2);
    corner.Position = float4(corner.Place * float2(2, -2) + float2(-1, 1), 0, 1);
    return corner;
}

float3 Read(float2 place)
{
    return Picture.SampleLevel(Smooth, place, 0).rgb;
}

// keeps what is bright enough to glow
float4 Glow(Corner corner) : SV_Target
{
    float3 colour = Read(corner.Place);
    return float4(colour * smoothstep(0.6, 1, max(colour.r, max(colour.g, colour.b))), 1);
}

float4 Effects(Corner corner) : SV_Target
{
    float2 place = corner.Place;
    float4 original = Picture.Load(int3(corner.Position.xy, 0));
    float3 colour = original.rgb;

    [branch] if (Sharpness > 0)
    {
        float3 up = Read(place - float2(0, Pixel.y)), down = Read(place + float2(0, Pixel.y));
        float3 left = Read(place - float2(Pixel.x, 0)), right = Read(place + float2(Pixel.x, 0));
        float3 low = min(colour, min(min(up, down), min(left, right)));
        float3 high = max(colour, max(max(up, down), max(left, right)));

        // away from the neighbours, but hardly past the darkest and brightest of them, or edges get a rim
        float3 room = (high - low) * 0.12;
        colour = clamp(colour + (colour - (up + down + left + right) / 4) * Sharpness * 1.8, low - room, high + room);
    }

    [branch] if (Bloom > 0)
    {
        float3 light = 0;

        [unroll] for (int level = 1; level <= 5; level++)
        {
            // four reads around the pixel hide how coarse the smaller pictures are
            float2 near = Pixel * exp2(level);
            light += Light.SampleLevel(Smooth, place + near, level).rgb + Light.SampleLevel(Smooth, place - near, level).rgb;
            light += Light.SampleLevel(Smooth, place + near * float2(1, -1), level).rgb + Light.SampleLevel(Smooth, place + near * float2(-1, 1), level).rgb;
        }

        // like two projectors on one screen, so it never gets brighter than white
        colour = 1 - (1 - saturate(colour)) * (1 - saturate(light / 20 * Bloom * 1.6));
    }

    colour = saturate(colour * (1 + Warmth * float3(0.13, 0.02, -0.18)));
    colour = lerp(colour, colour * colour * (3 - 2 * colour), Contrast * 0.75);

    // pale colours get more than strong ones
    float strength = max(colour.r, max(colour.g, colour.b)) - min(colour.r, min(colour.g, colour.b));
    colour = lerp(dot(colour, float3(0.2126, 0.7152, 0.0722)).xxx, colour, 1 + Vibrance * (1 - strength));

    [branch] if (Vignette > 0)
    {
        colour *= 1 - Vignette * 0.75 * smoothstep(0.35, 1.45, length(place * 2 - 1));
        colour += (frac(52.9829189 * frac(dot(corner.Position.xy, float2(0.06711056, 0.00583715)))) - 0.5) / 255; // a little noise hides the steps in dark areas
    }

    // only the pixels outside the round corners of a window are completely empty, and they have to stay invisible
    return float4(saturate(colour), any(original));
}
