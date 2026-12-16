#ifndef AKI_WATER_INPUT_INCLUDED
#define AKI_WATER_INPUT_INCLUDED

CBUFFER_START(UnityPerMaterial)

    half4  _ShallowColor;
    half4  _DeepColor;
    half4  _Absorption;
    float  _DepthDistance;
    float  _Turbidity;
    float  _ScatterBrightness;
    half4  _SSSColor;
    float  _SSSIntensity;

    float  _WindAngle;
    float  _WaveAmplitude;
    float  _WaveLength;
    float  _WaveSteepness;
    float  _WaveSpread;
    float  _WaveSpeed;
    float  _WaveVariation;
    float  _WaveRandomness;
    float  _WaveSeed;
    float  _WaveWarp;
    float  _WarpScale;
    float  _CellRipples;
    float  _CellScale;
    float  _CellWaveHeight;
    float  _CellWaveScale;
    float  _CellWaveSpeed;
    float  _DetailStrength;
    float  _DetailFade;
    float  _FlattenDistance;

    float  _ReflectionStrength;
    float  _Roughness;
    float  _SpecularIntensity;
    float  _SpecularPower;
    float  _RefractionStrength;
    float  _EdgeSoftness;
    float  _SimpleOpacity;

    float  _ToonAmount;
    float  _ToonBands;
    float  _ToonSoftness;
    half4  _ToonHighlight;

    float  _ColorCellScale;
    float  _ColorVariation;
    float  _GlintCellScale;
    float  _GlintCellStrength;

    half4  _FoamColor;
    float  _ShoreFoamWidth;
    float  _CrestFoamThreshold;
    float  _FoamScale;
    float  _FoamIntensity;

    float  _CausticsIntensity;
    float  _CausticsScale;
    float  _CausticsSpeed;
    float  _CausticsMaxDepth;

    half4  _RayColor;
    float  _RayIntensity;
    float  _RayScale;
    float  _RaySteps;
    float  _RayLength;
    float  _RayPhase;
    float  _RayFade;
    float  _RayContrast;
    float  _RayDepthFade;

    float  _UnderFogScale;
    float  _UnderWobble;
    float  _UnderMaxDistance;
    float  _UnderFogEnd;
    half4  _UnderFogColor;
    half4  _UnderDeepColor;
    float  _UnderDepthFalloff;
    float  _UnderLightAbsorb;
    float  _CausticsDispersion;
CBUFFER_END

float4x4 _BoatWorldToLocal;
float4 _BoatHullRange;
float _BoatHullHalf[32];

bool WaterInsideBoat(float3 positionWS)
{
    if (_BoatHullRange.z < 2.0) return false;
    float3 p = mul(_BoatWorldToLocal, float4(positionWS, 1.0)).xyz;
    float t = (p.z - _BoatHullRange.x) / (_BoatHullRange.y - _BoatHullRange.x);
    if (t <= 0.0 || t >= 1.0) return false;
    float fi = t * (_BoatHullRange.z - 1.0);
    int i0 = min((int)fi, (int)_BoatHullRange.z - 2);
    float hw = lerp(_BoatHullHalf[i0], _BoatHullHalf[i0 + 1], saturate(fi - i0));
    return abs(p.x) < hw;
}

#endif
