// Background for when the camera is underwater: a soft vertical gradient (brighter water above, darker below).
// Colors are set every frame by UnderwaterEffectRealistic.
Shader "Spearfish/Underwater Gradient Sky"
{
    Properties
    {
        _TopColor("Top (looking up)", Color) = (0.30, 0.75, 0.80, 1)
        _HorizonColor("Horizon", Color) = (0.05, 0.35, 0.42, 1)
        _BottomColor("Bottom (looking down)", Color) = (0.02, 0.15, 0.20, 1)
        _Softness("Gradient softness", Range(0.1, 1)) = 0.7
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "UnderwaterSky"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                float _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float y = normalize(i.dir).y;
                float up = smoothstep(0.0, 1.0, saturate(y / _Softness));
                float down = smoothstep(0.0, 1.0, saturate(-y / _Softness));
                half3 c = lerp(_HorizonColor.rgb, _TopColor.rgb, up);
                c = lerp(c, _BottomColor.rgb, down);
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
