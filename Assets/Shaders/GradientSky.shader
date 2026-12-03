// Two-colour sky: hazy warm horizon fading to pale blue overhead. Cheap enough for WebGL.
Shader "BaseballPrison/GradientSky"
{
    Properties
    {
        _Top ("Top", Color) = (0.56, 0.66, 0.78, 1)
        _Horizon ("Horizon", Color) = (0.82, 0.77, 0.67, 1)
        _Exponent ("Exponent", Range(0.1, 4)) = 0.6
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _Top;
            half4 _Horizon;
            half _Exponent;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half t = pow(saturate(normalize(i.dir).y), _Exponent);
                return half4(lerp(_Horizon.rgb, _Top.rgb, t), 1);
            }
            ENDHLSL
        }
    }
}
