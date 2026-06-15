Shader "Spellships/Water"
{
    // Stylised low-poly water. The flat plane is lit entirely in the fragment shader, leaning into
    // a faceted cel look: the depth-faded colour is quantised into a few flat bands, the moving
    // wave normal is cel-shaded into stepped facets (sharp, not a blurry sheen), and the wave
    // crests get a crisp white foam cap. The wave set in WaterHeight/WaterNormal is MIRRORED in
    // WaterWaves.cs so a ship's BobOnWater rides the same swell the surface shows.
    //
    // Opacity is depth-driven: the shallow shore edge is translucent (so water blends into the
    // sand gradually) while the channel is opaque (so the hull's shadow doesn't show twice — once
    // on the surface and once on the seabed beneath a see-through sheet). Depth/foam read the
    // camera depth texture; where it's off (mobile) they gate out to a flat cel surface.
    //
    // Single transparent pass, ZWrite Off, no ShadowCaster/DepthOnly: a surface that reads scene
    // depth for what's beneath it must not write depth itself.
    Properties
    {
        [Header(Colour)]
        _ShallowColor ("Shallow Colour", Color) = (0.16, 0.52, 0.62, 1)
        _DeepColor ("Deep Colour", Color) = (0.03, 0.15, 0.30, 1)
        _DepthFadeDistance ("Depth Fade Distance", Float) = 0.9
        _ColorBands ("Colour Bands", Range(2, 6)) = 3

        [Header(Wave crest foam)]
        _FoamColor ("Foam Colour", Color) = (1, 1, 1, 1)
        _CrestFoamStart ("Crest Foam Start (height)", Float) = 0.12
        _CrestFoamEnd ("Crest Foam End (height)", Float) = 0.17
        _CrestFoamStrength ("Crest Foam Strength", Range(0, 1)) = 0.7

        [Header(Shore foam)]
        _ShoreFoamDepth ("Shore Foam Depth", Float) = 0.6
        _ShoreFoamSharpness ("Shore Foam Sharpness", Range(0.5, 8)) = 2.5

        [Header(Surface and lighting)]
        _WaveNormalStrength ("Wave Normal Strength", Range(0, 8)) = 4
        _LightBands ("Light Bands", Range(2, 5)) = 3
        _GlintColor ("Specular Colour", Color) = (1, 1, 1, 1)
        _SpecSharpness ("Specular Sharpness", Range(8, 400)) = 160
        _FresnelColor ("Fresnel Colour", Color) = (0.45, 0.62, 0.78, 1)
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 5

        [Header(Effects)]
        _DepthEffectsEnabled ("Depth Effects (1 PC / 0 mobile)", Float) = 1
        _BaseAlpha ("Shore Alpha", Range(0, 1)) = 0.35
        _DeepAlpha ("Channel Alpha", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            #define TAU 6.2831853

            struct Attributes { float4 positionOS : POSITION; };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float4 screenPos   : TEXCOORD1;
                float  fogCoord    : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float _DepthFadeDistance;
                float _ColorBands;
                float4 _FoamColor;
                float _CrestFoamStart;
                float _CrestFoamEnd;
                float _CrestFoamStrength;
                float _ShoreFoamDepth;
                float _ShoreFoamSharpness;
                float _WaveNormalStrength;
                float _LightBands;
                float4 _GlintColor;
                float _SpecSharpness;
                float4 _FresnelColor;
                float _FresnelPower;
                float _DepthEffectsEnabled;
                float _BaseAlpha;
                float _DeepAlpha;
            CBUFFER_END

            // --- Procedural waves (MIRROR WaterWaves.cs) ---
            float WaveH(float2 p, float t, float dx, float dz, float wavelength, float amp, float speed)
            {
                float2 d = normalize(float2(dx, dz));
                float k = TAU / wavelength;
                return amp * sin(dot(d, p) * k + t * speed);
            }

            float WaterHeight(float2 p, float t)
            {
                float h = 0.0;
                h += WaveH(p, t,  1.00,  0.35, 19.0, 0.130, 0.55);
                h += WaveH(p, t, -0.60,  1.00, 12.0, 0.080, 0.75);
                h += WaveH(p, t,  0.85, -0.55,  7.5, 0.045, 0.95);
                h += WaveH(p, t,  0.20,  1.00,  4.5, 0.025, 1.25);
                return h;
            }

            void WaveSlope(float2 p, float t, float dx, float dz, float wavelength, float amp, float speed, inout float dHdx, inout float dHdz)
            {
                float2 d = normalize(float2(dx, dz));
                float k = TAU / wavelength;
                float c = amp * k * cos(dot(d, p) * k + t * speed);
                dHdx += c * d.x;
                dHdz += c * d.y;
            }

            float3 WaterNormal(float2 p, float t, float strength)
            {
                float dHdx = 0.0, dHdz = 0.0;
                WaveSlope(p, t,  1.00,  0.35, 19.0, 0.130, 0.55, dHdx, dHdz);
                WaveSlope(p, t, -0.60,  1.00, 12.0, 0.080, 0.75, dHdx, dHdz);
                WaveSlope(p, t,  0.85, -0.55,  7.5, 0.045, 0.95, dHdx, dHdz);
                WaveSlope(p, t,  0.20,  1.00,  4.5, 0.025, 1.25, dHdx, dHdz);
                WaveSlope(p, t,  1.00,  0.70,  2.6, 0.012, 1.70, dHdx, dHdz);
                WaveSlope(p, t, -0.50,  1.00,  1.9, 0.008, 2.10, dHdx, dHdz);
                return normalize(float3(-dHdx * strength, 1.0, -dHdz * strength));
            }

            // Snap a 0..1 value to a few flat bands spanning the full range.
            float Quantize(float x, float bands)
            {
                return saturate(floor(x * bands) / max(bands - 1.0, 1.0));
            }

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = positionInputs.positionCS;
                OUT.positionWS = positionInputs.positionWS;
                OUT.screenPos = ComputeScreenPos(positionInputs.positionCS);
                OUT.fogCoord = ComputeFogFactor(positionInputs.positionCS.z);
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float2 worldXZ = IN.positionWS.xz;
                float t = _Time.y;

                float3 normalWS = WaterNormal(worldXZ, t, _WaveNormalStrength);
                float waveHeight = WaterHeight(worldXZ, t);

                // rawFade drives the (gradual) alpha; the colour uses a quantised copy for flat bands.
                float rawFade = 0.6;
                float shoreFoam = 0.0;
                if (_DepthEffectsEnabled > 0.5)
                {
                    float sceneEyeDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    float waterDepth = sceneEyeDepth - IN.screenPos.w;
                    rawFade = saturate(waterDepth / max(_DepthFadeDistance, 0.001));
                    shoreFoam = pow(saturate(1.0 - waterDepth / max(_ShoreFoamDepth, 0.001)), _ShoreFoamSharpness);
                }

                float3 waterColor = lerp(_ShallowColor.rgb, _DeepColor.rgb, Quantize(rawFade, _ColorBands));

                // Crisp white caps on the wave crests + the shoreline band.
                float crestFoam = smoothstep(_CrestFoamStart, _CrestFoamEnd, waveHeight) * _CrestFoamStrength;
                float foam = saturate(max(shoreFoam, crestFoam));

                // Cel-shaded main light: the wave normal stepped into flat facets.
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndotl = saturate(dot(normalWS, mainLight.direction) * 0.5 + 0.5);
                float cel = Quantize(ndotl, _LightBands) * mainLight.shadowAttenuation;

                float3 viewDir = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float glint = step(0.5, pow(saturate(dot(normalWS, halfDir)), _SpecSharpness));
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), _FresnelPower);

                float3 ambient = SampleSH(normalWS);
                float3 col = waterColor * (ambient + mainLight.color * cel);
                col += _GlintColor.rgb * glint * mainLight.color * mainLight.shadowAttenuation;
                col += _FresnelColor.rgb * fresnel;
                col = lerp(col, _FoamColor.rgb, foam);

                col = MixFog(col, IN.fogCoord);

                float alpha = max(lerp(_BaseAlpha, _DeepAlpha, rawFade), foam);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
