using System.Collections.Generic;
using UnityEngine;

namespace FC27.GraphicsEngine
{
    /// <summary>
    /// EA Sports FC 27 ফটোরিয়ালিস্টিক গ্রাফিক্স ও ডাইনামিক ওয়েদার কন্ট্রোলার (Unity HDRP / URP)
    /// ফিচার: দিন/রাতের স্টেডিয়াম লাইটিং, ফ্লাডলাইট ভলিউমেট্রিক গ্লো, বৃষ্টি (Rain) এবং ভেজা ঘাসের ফিজিক্স।
    /// File Name: FC27_HDRPGraphicsAndWeather.cs
    /// </summary>
    public class FC27_HDRPGraphicsAndWeather : MonoBehaviour
    {
        public enum MatchWeather { ClearDay, ClearNightFloodlights, OvercastAfternoon, HeavyRainNight }

        [Header("=== Current Stadium Weather ===")]
        public MatchWeather activeWeather = MatchWeather.ClearNightFloodlights;

        [Header("=== Lighting & Floodlights ===")]
        public Light stadiumSunOrMoonLight;
        public List<Light> stadiumFloodlights = new List<Light>();
        public Material stadiumSkyMaterial;

        [Header("=== Rain & Wet Pitch Effects ===")]
        public ParticleSystem rainParticleSystem;
        public Material pitchGrassMaterial;
        public Rigidbody ballRigidbody;

        [Header("=== Player Jersey Wetness (PBR Smoothness) ===")]
        public List<Material> playerJerseyMaterials = new List<Material>();

        private void Start()
        {
            ApplyWeatherPreset(activeWeather);
        }

        /// <summary>
        /// মেনু থেকে ওয়েদার পরিবর্তন করলে লাইটিং, বৃষ্টি ও ঘাসের ফিজিক্স বদলে যাবে
        /// </summary>
        public void ApplyWeatherPreset(MatchWeather weather)
        {
            activeWeather = weather;

            switch (weather)
            {
                case MatchWeather.ClearDay:
                    ConfigureLighting(sunIntensity: 2.8f, sunColor: new Color(1f, 0.96f, 0.88f), floodlightsOn: false);
                    SetRainAndWetness(isRaining: false, grassWetness: 0.15f);
                    break;

                case MatchWeather.OvercastAfternoon:
                    ConfigureLighting(sunIntensity: 1.4f, sunColor: new Color(0.78f, 0.84f, 0.92f), floodlightsOn: true);
                    SetRainAndWetness(isRaining: false, grassWetness: 0.25f);
                    break;

                case MatchWeather.ClearNightFloodlights:
                    ConfigureLighting(sunIntensity: 0.45f, sunColor: new Color(0.45f, 0.58f, 0.85f), floodlightsOn: true);
                    SetRainAndWetness(isRaining: false, grassWetness: 0.30f);
                    break;

                case MatchWeather.HeavyRainNight:
                    ConfigureLighting(sunIntensity: 0.35f, sunColor: new Color(0.38f, 0.48f, 0.68f), floodlightsOn: true);
                    SetRainAndWetness(isRaining: true, grassWetness: 0.88f);
                    break;
            }

            Debug.Log($"[FC 27 GRAPHICS] Stadium Weather switched to: {weather}");
        }

        private void ConfigureLighting(float sunIntensity, Color sunColor, bool floodlightsOn)
        {
            if (stadiumSunOrMoonLight != null)
            {
                stadiumSunOrMoonLight.intensity = sunIntensity;
                stadiumSunOrMoonLight.color = sunColor;
            }

            foreach (var flood in stadiumFloodlights)
            {
                if (flood != null)
                {
                    flood.enabled = floodlightsOn;
                    flood.intensity = floodlightsOn ? 4.5f : 0f;
                }
            }
        }

        private void SetRainAndWetness(bool isRaining, float grassWetness)
        {
            // বৃষ্টির পার্টিকেল ইফেক্ট চালু বা বন্ধ করা
            if (rainParticleSystem != null)
            {
                if (isRaining && !rainParticleSystem.isPlaying) rainParticleSystem.Play();
                else if (!isRaining && rainParticleSystem.isPlaying) rainParticleSystem.Stop();
            }

            // PBR শেডারে ঘাসের ভেজা চকচকে ভাব (Smoothness) বাড়ানো
            if (pitchGrassMaterial != null && pitchGrassMaterial.HasProperty("_Smoothness"))
            {
                pitchGrassMaterial.SetFloat("_Smoothness", grassWetness);
            }

            // বৃষ্টির সময় প্লেয়ারদের জার্সি ভেজা দেখানো
            foreach (var jerseyMat in playerJerseyMaterials)
            {
                if (jerseyMat != null && jerseyMat.HasProperty("_Smoothness"))
                {
                    jerseyMat.SetFloat("_Smoothness", isRaining ? 0.65f : 0.2f);
                }
            }

            // বৃষ্টির সময় ভেজা ঘাসে বল আরও দ্রুত গড়াবে (Low Drag)
            if (ballRigidbody != null)
            {
                ballRigidbody.drag = isRaining ? 0.12f : 0.25f;
            }
        }
    }
}
