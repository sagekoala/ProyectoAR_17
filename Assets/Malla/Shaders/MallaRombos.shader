// Malla de la sala dibujada como una rejilla de rombos (lineas diagonales) en color, el resto transparente.
// Se calcula en espacio del mundo, asi que no necesita UVs: sirve para la malla GLOBAL_MESH del Effect Mesh.
Shader "ProyectoAR/MallaRombos"
{
    Properties
    {
        _Color ("Color de linea", Color) = (1, 0.1, 0.1, 1)
        _Celda ("Tamano del rombo (m)", Float) = 0.25
        _Grosor ("Grosor de linea (px)", Float) = 1.5
        _Relleno ("Relleno (alfa)", Range(0, 1)) = 0.04
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Rejilla"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Celda;
                float _Grosor;
                float _Relleno;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            // distancia (en pixeles) a la linea mas cercana de una familia de lineas paralelas
            float Linea(float c)
            {
                float f = abs(frac(c) - 0.5);
                return (0.5 - f) / max(fwidth(c), 1e-5);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = abs(normalize(i.normalWS));
                float3 p = i.positionWS / _Celda;
                // proyeccion sobre el plano dominante (suelo/techo: XZ, paredes: XY o ZY)
                float2 uv = n.y > max(n.x, n.z) ? p.xz : (n.x > n.z ? p.zy : p.xy);
                // dos familias diagonales = rombos
                float d = min(Linea(uv.x + uv.y), Linea(uv.x - uv.y));
                float linea = 1.0 - saturate(d - _Grosor * 0.5);
                return half4(_Color.rgb, max(linea * _Color.a, _Relleno));
            }
            ENDHLSL
        }
    }
}
