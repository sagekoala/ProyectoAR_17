// Malla de la sala que no se ve pero tapa: solo escribe profundidad (ColorMask 0) y se pinta antes
// que lo demas, asi que lo virtual que quede detras de una mesa o pared no se dibuja y se ve el
// passthrough. La usa Sala cuando la oclusion esta activa pero no llega profundidad (p. ej. Link).
// La malla se empuja unos centimetros hacia atras para no comerse la base de las plantas que estan
// apoyadas en ella (la malla global de Meta no es exacta).
Shader "ProyectoAR/OcluyeSala"
{
    Properties
    {
        _Retroceso ("Retroceso (m)", Float) = 0.03
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Ocluye"
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Retroceso;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posicion = TransformObjectToWorld(input.positionOS.xyz);
                posicion += normalize(posicion - GetCameraPositionWS()) * _Retroceso;
                output.positionCS = TransformWorldToHClip(posicion);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
