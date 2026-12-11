// Material con luz de URP que se esconde detras de los objetos reales.
// Usa la profundidad del entorno de Meta (EnvironmentDepthManager, que crea Oclusion.cs): si la
// profundidad real en un pixel esta mas cerca que el objeto, el pixel se vuelve transparente y se
// ve el passthrough. Sin profundidad (por Link, o con la oclusion apagada) se pinta normal.
// Lo usan SeedMat (semillas, gotas, bonsai, enredadera) y los modelos de plantas (Oclusion.Convertir).
// Las macros META_DEPTH_* y las palabras clave HARD_OCCLUSION / SOFT_OCCLUSION son del SDK de Meta.
Shader "ProyectoAR/Oclusion"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("Textura", 2D) = "white" {}
        _Smoothness ("Suavidad", Range(0, 1)) = 0.3
        _Metallic ("Metalico", Range(0, 1)) = 0
        _Cutoff ("Recorte alfa", Range(0, 1)) = 0
        _SesgoProfundidad ("Sesgo de profundidad", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            // Premultiplicado: un pixel tapado sale con alfa 0 y se ve el mundo real detras.
            Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite On
            // Sin descartar caras traseras: hojas de una sola cara de los modelos descargados.
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ HARD_OCCLUSION SOFT_OCCLUSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.meta.xr.sdk.core/Shaders/EnvironmentDepth/URP/EnvironmentOcclusionURP.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                // Posicion en el mundo para la oclusion (campo 'posWorld', nombre fijo de las macros).
                META_DEPTH_VERTEX_OUTPUT(3)
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _BaseMap_ST;
                float _Smoothness;
                float _Metallic;
                float _Cutoff;
                float _SesgoProfundidad;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posicion = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posicion.positionCS;
                output.positionWS = posicion.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                META_DEPTH_INITIALIZE_VERTEX_OUTPUT(output, input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE cara : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(color.a - _Cutoff);

                float3 normal = normalize(input.normalWS) * IS_FRONT_VFACE(cara, 1.0, -1.0);

                InputData luz = (InputData)0;
                luz.positionWS = input.positionWS;
                luz.positionCS = input.positionCS;
                luz.normalWS = normal;
                luz.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                luz.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                luz.bakedGI = SampleSH(normal);

                SurfaceData superficie = (SurfaceData)0;
                superficie.albedo = color.rgb;
                superficie.alpha = 1.0;
                superficie.metallic = _Metallic;
                superficie.smoothness = _Smoothness;
                superficie.occlusion = 1.0;

                half4 salida = UniversalFragmentPBR(luz, superficie);
                salida.a = 1.0;
                META_DEPTH_OCCLUDE_OUTPUT_PREMULTIPLY(input, salida, _SesgoProfundidad);
                return salida;
            }
            ENDHLSL
        }
    }
}
