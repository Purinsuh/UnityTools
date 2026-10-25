Shader "Custom/ToonSky"
{
    // Ciel compatible avec le jour/nuit de ToonAdvanced :
    //  - de jour, rendu identique au Skybox/Cubemap d'Unity (cubemap, teinte, exposition, rotation),
    //    ou un degrade de couleurs sans image (haut / horizon / sol) avec un soleil net
    //  - de nuit, cubemap (ou degrade) assombrie + degrade de nuit + etoiles,
    //    ou une image de nuit (photo) pour un ciel realiste
    // Le melange suit la variable globale _ToonNightBlend (composant ToonDayNight) : aucun script
    // n'a besoin de modifier ce material, il peut donc etre partage sans risque.
    Properties
    {
        // Choix de l'outil (onglet Jour / Nuit) : 0 = toon, 1 = realiste. Ne change rien au rendu.
        [HideInInspector] _SkyStyle ("Style", Float) = 0
        [KeywordEnum(Image, Gradient)] _Day ("Jour", Float) = 0
        [NoScaleOffset] _Tex ("Ciel (cubemap)", Cube) = "grey" {}
        _Rotation ("Rotation", Range(0, 360)) = 0

        [Header(Jour)]
        _DayTint ("Teinte", Color) = (0.5, 0.5, 0.5, 0.5)
        _DayExposure ("Exposition", Range(0, 8)) = 1

        [Header(Jour en degrade)]
        _DayZenith ("Couleur du haut", Color) = (0.24, 0.52, 0.95, 1)
        _DayHorizon ("Couleur de l'horizon", Color) = (0.78, 0.9, 1, 1)
        _DayGround ("Couleur du sol", Color) = (0.42, 0.45, 0.5, 1)
        _HorizonSoftness ("Douceur de l'horizon", Range(0.001, 0.5)) = 0.04
        _SunSize ("Taille du soleil (0 = pas de disque)", Range(0, 0.15)) = 0.03
        [HDR] _SunDiscColor ("Couleur du soleil", Color) = (3, 2.8, 2.4, 1)
        [HDR] _MoonColor ("Couleur de la lune", Color) = (1.2, 1.3, 1.6, 1)

        [Header(Nuit)]
        [KeywordEnum(Stylized, Image)] _Night ("Nuit", Float) = 0
        [NoScaleOffset] _NightTex ("Ciel de nuit (cubemap)", Cube) = "black" {}
        _NightImageExposure ("Exposition de l'image de nuit", Range(0, 8)) = 1
        _NightTint ("Teinte de la cubemap", Color) = (0.3, 0.36, 0.6, 0.5)
        _NightExposure ("Exposition de la cubemap", Range(0, 8)) = 0.4
        _NightZenith ("Couleur du zenith", Color) = (0.02, 0.03, 0.1, 1)
        _NightHorizon ("Couleur de l'horizon", Color) = (0.1, 0.14, 0.3, 1)
        _NightGradient ("Degrade de nuit (0 = nuages teintes, 1 = degrade seul)", Range(0, 1)) = 0.6
        _StarAmount ("Quantite d'etoiles", Range(0, 1)) = 0.5
        [HDR] _StarColor ("Couleur des etoiles (HDR = bloom)", Color) = (2, 2, 2.5, 1)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _DAY_IMAGE _DAY_GRADIENT
            #pragma shader_feature_local_fragment _NIGHT_STYLIZED _NIGHT_IMAGE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            // Equivalent de unity_ColorSpaceDouble en espace lineaire (le projet est en Linear) :
            // c'est ce qui fait qu'une teinte grise a 0.5 laisse la cubemap inchangee, comme Skybox/Cubemap.
            #define COLOR_SPACE_DOUBLE 4.59479380

            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);
            TEXTURECUBE(_NightTex);
            SAMPLER(sampler_NightTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tex_HDR;
                half4 _NightTex_HDR;
                float _Rotation;
                half4 _DayTint;
                half _DayExposure;
                half4 _DayZenith;
                half4 _DayHorizon;
                half4 _DayGround;
                half _HorizonSoftness;
                half _SunSize;
                half4 _SunDiscColor;
                half4 _MoonColor;
                half _NightImageExposure;
                half4 _NightTint;
                half _NightExposure;
                half4 _NightZenith;
                half4 _NightHorizon;
                half _NightGradient;
                half _StarAmount;
                half4 _StarColor;
                half _SkyStyle;
            CBUFFER_END

            half _ToonNightBlend; // globale, ecrite par ToonDayNight

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0; // lecture des cubemaps (tourne avec _Rotation)
                float3 worldDir : TEXCOORD1;  // direction reelle dans la scene (degrade, soleil)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 RotateAroundY(float3 v, float degrees)
            {
                float a = degrees * PI / 180.0;
                float s = sin(a);
                float c = cos(a);
                return float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldDir = RotateAroundY(IN.positionOS.xyz, _Rotation);
                OUT.positionCS = TransformObjectToHClip(OUT.worldDir);
                OUT.direction = IN.positionOS.xyz;
                return OUT;
            }

            // Etoiles : grille 3D de cellules sur la sphere du ciel, une petite fraction des cellules
            // (tiree au hasard mais fixe) contient un point lumineux. Seulement au-dessus de l'horizon.
            half Stars(float3 dir)
            {
                float3 p = dir * 140.0;
                float3 cell = floor(p);
                float h = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                float d = length(frac(p) - 0.5);
                half isStar = step(1.0 - _StarAmount * 0.04, h);
                return isStar * smoothstep(0.22, 0.0, d) * saturate(dir.y * 5.0);
            }

            // Disque du soleil (de la lune la nuit) dans la direction de la lumiere principale, bord net et sans
            // escalier. Coupe s'il n'y a pas de lumiere principale.
            half SunDisc(float3 worldDir)
            {
                float d = dot(normalize(worldDir), _MainLightPosition.xyz);
                float edge = cos(_SunSize);
                float aa = max(fwidth(d), 1e-5);
                return _SunSize > 0.0 ? smoothstep(edge - aa, edge + aa, d) * step(0.001, dot(_MainLightColor.rgb, half3(1, 1, 1))) : 0.0;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.direction);
                float3 worldDir = normalize(IN.worldDir);

            #if defined(_DAY_GRADIENT)
                // Degrade sans image : sol / horizon (bord reglable, net facon toon) / haut du ciel
                half3 upper = lerp(_DayHorizon.rgb, _DayZenith.rgb, saturate(worldDir.y * 1.6));
                half3 sky = lerp(_DayGround.rgb, upper, smoothstep(-_HorizonSoftness, _HorizonSoftness, worldDir.y));
                half3 day = sky * _DayExposure;
                half disc = SunDisc(worldDir);
                day = lerp(day, _SunDiscColor.rgb, disc);
            #else
                half3 sky = DecodeHDREnvironment(SAMPLE_TEXTURECUBE(_Tex, sampler_Tex, dir), _Tex_HDR);
                half3 day = sky * _DayTint.rgb * COLOR_SPACE_DOUBLE * _DayExposure;
            #endif

                // Calcul de nuit seulement quand il sert (condition identique pour tout le ciel)
                half3 color = day;
                if (_ToonNightBlend > 0.0)
                {
                #if defined(_NIGHT_IMAGE)
                    // Ciel realiste : la photo de nuit telle quelle, sans teinte (ses etoiles et sa lune sont dans l'image).
                    // Sa propre exposition : celle de la nuit stylisee (0.4) sert a assombrir la photo du jour
                    half3 night = DecodeHDREnvironment(SAMPLE_TEXTURECUBE(_NightTex, sampler_NightTex, dir), _NightTex_HDR) * _NightImageExposure;
                #else
                    half3 nightClouds = sky * _NightTint.rgb * COLOR_SPACE_DOUBLE * _NightExposure;
                    half3 gradient = lerp(_NightHorizon.rgb, _NightZenith.rgb, saturate(dir.y));
                    half3 night = lerp(nightClouds, gradient, _NightGradient);
                    // Etoiles accrochees au ciel : elles tournent avec la rotation, comme la cubemap
                    night += Stars(dir) * _StarColor.rgb;
                    #if defined(_DAY_GRADIENT)
                        night = lerp(night, _MoonColor.rgb, disc);
                    #endif
                #endif
                    color = lerp(day, night, _ToonNightBlend);
                }
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
