// Menu radial: color por vertice (relleno translucido) con bordes suavizados y un borde claro
// opcional. Sin luces ni texturas.
//   TEXCOORD0: posicion dentro de la pieza (0..1 en cada eje); los bordes son 0 y 1.
//   TEXCOORD1.x: intensidad del borde claro (0 = sin borde, 1 = borde blanco).
Shader "ProyectoAR/MenuRadial"
{
    Properties
    {
        _BordePx ("Grosor del borde (px)", Float) = 1.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Menu"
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
                float _BordePx;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float borde : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                o.borde = v.uv2.x;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 w = max(fwidth(i.uv), 1e-5);
                float2 d = min(i.uv, 1.0 - i.uv) / w;   // pixeles hasta el borde en cada eje
                float px = min(d.x, d.y);
                float cobertura = saturate(px);          // antialias del contorno
                float borde = saturate(_BordePx + 1.0 - px) * i.borde;
                half4 c = i.color;
                c.rgb = lerp(c.rgb, half3(1, 1, 1), borde);
                c.a = max(c.a, borde) * cobertura;
                return c;
            }
            ENDHLSL
        }
    }
}
