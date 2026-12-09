// Alambre (wireframe) de triangulos: dibuja solo las aristas de cada triangulo en color, el resto
// transparente. Cada triangulo lleva coordenadas baricentricas en el color de vertice
// (1,0,0) (0,1,0) (0,0,1); la linea sale donde una de las tres tiende a 0.
Shader "ProyectoAR/MallaAlambre"
{
    Properties
    {
        _Color ("Color de linea", Color) = (1, 0.1, 0.1, 1)
        _Grosor ("Grosor de linea (px)", Float) = 1.2
        _Relleno ("Relleno (alfa)", Range(0, 1)) = 0.03
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Alambre"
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
                float _Grosor;
                float _Relleno;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 bary : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.bary = v.color.rgb;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = fwidth(i.bary);
                float3 a = smoothstep(float3(0, 0, 0), d * _Grosor, i.bary);
                float linea = 1.0 - min(a.x, min(a.y, a.z));
                return half4(_Color.rgb, max(linea * _Color.a, _Relleno));
            }
            ENDHLSL
        }
    }
}
