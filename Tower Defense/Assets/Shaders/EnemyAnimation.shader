Shader "TowerDefense/EnemyAnimation"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _Positions("Baked Positions", 2D) = "black" {}
        _Normals("Baked Normals", 2D) = "white" {}
        _RowsPerFrame("Rows per frame", Float) = 1
        _AnimationFrames("Animation Frames", Vector) = (0,0,0,0)
        _AttackWeight("Attack Weight", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Positions);
            TEXTURE2D(_Normals);
            CBUFFER_START(UnityPerMaterial)
                float4 _AnimationFrames;
                float _RowsPerFrame;
                float _AttackWeight;
            CBUFFER_END
            #ifdef UNITY_DOTS_INSTANCING_ENABLED
            UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                UNITY_DOTS_INSTANCED_PROP(float4, _AnimationFrames)
                UNITY_DOTS_INSTANCED_PROP(float, _AttackWeight)
            UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)
            #endif
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 vertexIndex : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };
            float3 SampleFrame(TEXTURE2D_PARAM(tex, unusedSampler), float2 index, float frame)
            {
                int2 pixel = int2(index.x, index.y + floor(frame) * _RowsPerFrame);
                float3 a = LOAD_TEXTURE2D(tex, pixel).xyz;
                float3 b = LOAD_TEXTURE2D(tex, pixel + int2(0, _RowsPerFrame)).xyz;
                return lerp(a, b, frac(frame));
            }
            SAMPLER(sampler_Positions);
            SAMPLER(sampler_Normals);
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 frames = _AnimationFrames;
                float attackWeight = _AttackWeight;
                #ifdef UNITY_DOTS_INSTANCING_ENABLED
                frames = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _AnimationFrames);
                attackWeight = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float, _AttackWeight);
                #endif
                float3 a = SampleFrame(TEXTURE2D_ARGS(_Positions, sampler_Positions), input.vertexIndex, frames.x);
                float3 b = SampleFrame(TEXTURE2D_ARGS(_Positions, sampler_Positions), input.vertexIndex, frames.y);
                float3 na = SampleFrame(TEXTURE2D_ARGS(_Normals, sampler_Normals), input.vertexIndex, frames.x);
                float3 nb = SampleFrame(TEXTURE2D_ARGS(_Normals, sampler_Normals), input.vertexIndex, frames.y);
                float3 c = SampleFrame(TEXTURE2D_ARGS(_Positions, sampler_Positions), input.vertexIndex, frames.w);
                float3 nc = SampleFrame(TEXTURE2D_ARGS(_Normals, sampler_Normals), input.vertexIndex, frames.w);
                Varyings output;
                output.positionCS = TransformObjectToHClip(lerp(lerp(a,b,frames.z),c,attackWeight));
                output.normalWS = TransformObjectToWorldNormal(normalize(lerp(lerp(na,nb,frames.z),nc,attackWeight)));
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                Light light = GetMainLight();
                half diffuse = saturate(dot(normalize(input.normalWS), light.direction));
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * half4(0.35 + 0.65 * diffuse * light.color, 1);
            }
            ENDHLSL
        }
    }
}
