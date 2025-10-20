Shader "Custom/URP/LitWithBrush"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1,1,1,1)
        _BrushColor("Brush Color", Color) = (1,1,1,1)
        _BrushIntensity("Brush Intensity", Range(0,2)) = 0.6
        _BrushFalloff("Brush Falloff", Range(0,1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalRenderPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _BrushColor;
            float  _BrushIntensity;
            float  _BrushFalloff;
        CBUFFER_END

        float4 _BrushPosRadius; // xyz=center, w=radius

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionHCS : SV_POSITION;
            float3 positionWS  : TEXCOORD0;
            float3 normalWS    : TEXCOORD1;
            float2 uv          : TEXCOORD2;
        };

        Varyings vert(Attributes IN)
        {
            Varyings OUT;
            float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
            OUT.positionHCS = TransformWorldToHClip(posWS);
            OUT.positionWS  = posWS;
            OUT.normalWS    = TransformObjectToWorldNormal(IN.normalOS);
            OUT.uv          = TRANSFORM_TEX(IN.uv, _BaseMap);
            return OUT;
        }

        half4 frag(Varyings IN) : SV_Target
        {
            // Base textured lighting
            half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
            float3 N = normalize(IN.normalWS);
            float3 L = normalize(_MainLightPosition.xyz);
            float NdotL = saturate(dot(N, L));
            float3 litCol = baseTex.rgb * (0.2 + 0.8 * NdotL);

            // --- If brush is inactive (negative radius), do NOT highlight ---
            if (_BrushPosRadius.w <= 0.0)
                return half4(litCol, 1);

            // Distance to brush
            float3 d = IN.positionWS - _BrushPosRadius.xyz;
            float dist = length(d);
            float r = _BrushPosRadius.w;
            float inner = r * (1.0 - _BrushFalloff);
            float t = saturate(1.0 - smoothstep(inner, r, dist));

            // Slightly brighten area (white tint)
            float3 highlight = litCol + _BrushColor.rgb * _BrushIntensity * t;
            return half4(highlight, 1);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags {"LightMode"="UniversalForward"}
            Cull Back
            ZWrite On
            ZTest LEqual
            Blend Off
            HLSLPROGRAM
                #pragma vertex vert
                #pragma fragment frag
                #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            ENDHLSL
        }
    }
}
