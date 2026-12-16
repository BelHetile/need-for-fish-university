Shader "NFF/Sky Blend"
{
    Properties
    {
        [NoScaleOffset] _TexA ("Panorama A (HDR)", 2D) = "grey" {}
        [NoScaleOffset] _TexB ("Panorama B (HDR)", 2D) = "grey" {}
        [Gamma] _ExposureA ("Exposure A", Float) = 1
        [Gamma] _ExposureB ("Exposure B", Float) = 1
        _RotationA ("Rotation A", Range(0, 360)) = 0
        _RotationB ("Rotation B", Range(0, 360)) = 0
        _Blend ("A -> B", Range(0, 1)) = 0
        _Tint ("Tint", Color) = (0.5, 0.5, 0.5, 0.5)
        _CloudTex ("Cloud noise", 2D) = "black" {}
        _CloudPeriod ("Noise units per texture tile", Float) = 8
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.48
        _CloudScale ("Cloud scale", Float) = 0.75
        _CloudStretch ("Cloud stretch", Float) = 1
        _CloudBright ("Cloud brightness", Float) = 1.25
        _CloudWind ("Wind (plane units per second)", Vector) = (0.012, 0.005, 0, 0)
        _SunDir ("Toward the sun (world)", Vector) = (0, 0.7, -0.7, 0)
        [HDR] _SunColor ("Sun disc colour", Color) = (8, 7.7, 7.2, 1)
        _SunSize ("Sun disc radius, deg", Float) = 0.35
        _CloudClamp ("Brightest sky under a cloud", Float) = 1.5
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _TexA, _TexB, _CloudTex; half4 _TexA_HDR, _TexB_HDR;
            half _ExposureA, _ExposureB, _Blend; float _RotationA, _RotationB; half4 _Tint;
            float _CloudPeriod, _CloudCover, _CloudScale, _CloudStretch, _CloudBright, _CloudClamp; float4 _CloudWind;
            float4 _SunDir; half4 _SunColor; float _SunSize;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz;
                return o;
            }

            half3 Panorama(sampler2D tex, half4 hdr, float3 d, float deg, half exposure)
            {
                float s, c; sincos(deg * UNITY_PI / 180.0, s, c);
                float3 n = normalize(float3(c * d.x - s * d.z, d.y, s * d.x + c * d.z));
                float2 uv = float2(0.5, 1.0) - float2(atan2(n.z, n.x) * 0.5 / UNITY_PI, acos(n.y) / UNITY_PI);
                half3 col = DecodeHDR(tex2Dlod(tex, float4(uv, 0, 0)), hdr);
                return col * _Tint.rgb * unity_ColorSpaceDouble.rgb * exposure;
            }

            half4 frag(v2f i) : SV_Target
            {
                half3 sky = Panorama(_TexA, _TexA_HDR, i.dir, _RotationA, _ExposureA);
                if (_Blend > 0.001) sky = lerp(sky, Panorama(_TexB, _TexB_HDR, i.dir, _RotationB, _ExposureB), _Blend);
                float3 d = normalize(i.dir);

                float cosA = dot(d, normalize(_SunDir.xyz)), r = radians(_SunSize);
                float disc = smoothstep(cos(r * 1.25), cos(r * 0.8), cosA) * smoothstep(-0.0015, 0.0025, d.y);
                float limb = 0.75 + 0.25 * saturate((cosA - cos(r)) / (1.0 - cos(r)));
                sky += _SunColor.rgb * disc * limb;
                if (d.y > 0.0)
                {
                    float2 p = d.xz / max(d.y, 0.04) * float2(_CloudScale, _CloudScale / _CloudStretch) + _CloudWind.xy * _Time.y;
                    float n = tex2D(_CloudTex, p / _CloudPeriod).r;
                    float dens = smoothstep(1.0 - _CloudCover - 0.08, 1.0 - _CloudCover + 0.12, n) * smoothstep(0.015, 0.16, d.y);
                    half3 base = min(sky, _CloudClamp);
                    half3 grey = dot(base, half3(0.2126, 0.7152, 0.0722)).xxx;
                    half gain = lerp(0.55, 1.9, saturate((n - 0.4) / 0.45)) * _CloudBright;
                    sky = lerp(sky, lerp(grey, base, 0.35) * gain, dens);
                }
                return half4(sky, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
