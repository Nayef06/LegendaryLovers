using BepInEx.Configuration;
using UnityEngine;

namespace LegendaryLovers;

internal sealed class ProximityStatic : MonoBehaviour
{
    private const int TextureSize = 128;
    private const float NoiseRate = 18f;
    private const float AudioFadeInSeconds = 1.25f;
    private const float AudioFadeOutSeconds = 1.75f;
    private readonly System.Random random = new();
    private readonly Color32[] pixels = new Color32[TextureSize * TextureSize];
    private WalkingMob mob;
    private ConfigEntry<bool> showNeonWords;
    private ProximityWords words;
    private Texture2D noiseTexture;
    private AudioClip noiseClip;
    private AudioSource audioSource;
    private double exposureSeconds;
    private float intensity;
    private float audioEnvelope;
    private float audioLevel;
    private float nextNoiseUpdate;

    internal static ProximityStatic Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.spatialBlend = 0f;
        audioSource.spatialize = false;
        audioSource.volume = 0f;
    }

    internal void Configure(ConfigFile config)
    {
        showNeonWords = config.Bind("Visuals", "ShowNeonWords", false,
            "Leave a floating neon YOU! near LL every 0.5 seconds while in range. Only affects your view.");
    }

    internal void Attach(WalkingMob value)
    {
        mob = value;
        exposureSeconds = 0f;
        words?.Reset();
    }

    internal void Detach(WalkingMob value)
    {
        if (mob != value)
            return;
        mob = null;
        exposureSeconds = 0f;
        words?.Reset();
        audioEnvelope = audioLevel = 0f;
        audioSource.Stop();
    }

    private void Update()
    {
        var round = StartOfRound.Instance;
        var player = round != null ? round.localPlayerController : null;
        bool inside = mob != null && mob.IsSpawned && mob.ContainsPlayer(player);
        exposureSeconds = ProximityExposure.Advance(exposureSeconds, inside, Time.deltaTime);
        float strength = (float)(exposureSeconds / ProximityExposure.LimitSeconds);
        float target = inside ? Mathf.Lerp(0.15f, 1f, strength) : 0f;
        intensity = Mathf.MoveTowards(intensity, target, Time.unscaledDeltaTime * 2.6f);

        UpdateAudio(inside, strength);
        if (showNeonWords.Value)
        {
            if (inside)
                words ??= new ProximityWords(transform);
            words?.Update(inside ? mob : null, player?.gameplayCamera, exposureSeconds, Time.unscaledDeltaTime);
        }
        else if (words != null)
        {
            words.Dispose();
            words = null;
        }

        if (intensity > 0f && Time.unscaledTime >= nextNoiseUpdate)
        {
            nextNoiseUpdate = Time.unscaledTime + 1f / NoiseRate;
            for (int i = 0; i < pixels.Length; i++)
            {
                byte gray = (byte)random.Next(28, 229);
                pixels[i] = new Color32(gray, gray, gray, 255);
            }
            noiseTexture.SetPixels32(pixels);
            noiseTexture.Apply(false);
        }
    }

    private void UpdateAudio(bool inside, float strength)
    {
        float seconds = inside ? AudioFadeInSeconds : AudioFadeOutSeconds;
        audioEnvelope = Mathf.MoveTowards(audioEnvelope, inside ? 1f : 0f, Time.unscaledDeltaTime / seconds);
        if (inside)
            audioLevel = Mathf.MoveTowards(audioLevel, Mathf.Lerp(0.15f, 1f, strength), Time.unscaledDeltaTime);

        float smoothEnvelope = audioEnvelope * audioEnvelope * (3f - 2f * audioEnvelope);
        audioSource.volume = 0.20f * audioLevel * smoothEnvelope;

        if (audioEnvelope <= 0f)
        {
            if (audioSource.isPlaying)
                audioSource.Stop();
            return;
        }

        if (noiseClip == null)
            CreateNoise();
        if (!audioSource.isPlaying)
            audioSource.Play();
    }

    private void CreateNoise()
    {
        const int sampleRate = 24000;
        var samples = new float[3 * sampleRate];
        float low = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float white = (float)random.NextDouble() * 2f - 1f;
            low += (white - low) * 0.15f;
            samples[i] = 0.30f * white + 0.70f * low;
        }

        noiseClip = AudioClip.Create("Legendary Lovers static", samples.Length, 1, sampleRate, false);
        noiseClip.SetData(samples, 0);
        audioSource.clip = noiseClip;
        noiseTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            name = "Legendary Lovers static",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat
        };
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || intensity <= 0f || noiseTexture == null)
            return;

        Color previous = GUI.color;
        // Tile at two screen pixels per texel so the grain stays fine at any resolution.
        float tileSize = TextureSize * 2f;
        GUI.color = new Color(1f, 1f, 1f, 0.22f * intensity);
        GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, Screen.height), noiseTexture,
            new Rect(0, 0, Screen.width / tileSize, Screen.height / tileSize), true);
        GUI.color = previous;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        words?.Dispose();
        if (audioSource != null)
            Destroy(audioSource);
        if (noiseTexture != null)
            Destroy(noiseTexture);
        if (noiseClip != null)
            Destroy(noiseClip);
    }
}
