// 창문 구멍 (12/04): 그림 테두리 사각형 자리에 아무것도 그리지 않고(색·깊이 안 씀) 스텐실 값만 남긴다.
// 입체 창문(HP_WindowStencil)은 같은 값이 남은 자리에서만 그려진다. 창문보다 먼저 그려지도록 Geometry-1
Shader "HearingPainting/StencilMask"
{
    Properties
    {
        _StencilRef ("Stencil Ref", Int) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-1" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Mask"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ColorMask 0
            Stencil
            {
                Ref [_StencilRef]
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
