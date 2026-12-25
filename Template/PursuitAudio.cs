using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LegendaryLovers;

internal sealed class PursuitAudio : MonoBehaviour
{
    internal static PursuitAudio Instance { get; private set; }
    private static readonly AccessTools.FieldRef<ButlerEnemyAI, bool> StartedMurderMusic =
        AccessTools.FieldRefAccess<ButlerEnemyAI, bool>("startedMurderMusic");

    private readonly List<EnemyAI> pursuers = new();
    private readonly HashSet<AudioSource> muted = new();
    private AudioSource windSource;
    private AudioClip wind;

    private void Awake()
    {
        Instance = this;
        windSource = gameObject.AddComponent<AudioSource>();
        windSource.playOnAwake = false;
        windSource.spatialBlend = 0f;
    }

    internal void Track(EnemyAI enemy)
    {
        // The enemy can outlive the Pursuit component if the target dies first.
        if (pursuers.Contains(enemy))
            return;
        pursuers.Add(enemy);
        // The game owns this clip. Resolve it on demand after the moon loads.
        if (wind == null)
        {
            foreach (var clip in Resources.FindObjectsOfTypeAll<AudioClip>())
            {
                if (clip.name != "v50ShipWind")
                    continue;
                wind = clip;
                break;
            }
        }
        if (wind != null)
            windSource.PlayOneShot(wind);
        if (pursuers.Count == 1)
            MuteSceneAmbience();
        MuteEnemyMusic();
    }

    private void LateUpdate()
    {
        if (pursuers.Count == 0)
            return;

        pursuers.RemoveAll(enemy => enemy == null || !enemy.IsSpawned || enemy.isEnemyDead);
        if (pursuers.Count == 0 || StartOfRound.Instance == null || StartOfRound.Instance.inShipPhase)
            RestoreAudio();
        else
            MuteEnemyMusic();
    }

    private void MuteSceneAmbience()
    {
        var sound = SoundManager.Instance;
        if (sound != null)
        {
            Mute(sound.musicSource);
            Mute(sound.ambienceAudio);
            Mute(sound.ambienceAudioNonDiagetic);
            Mute(sound.lowAction);
            Mute(sound.highAction1);
            Mute(sound.highAction2);
        }
        if (TimeOfDay.Instance != null)
            Mute(TimeOfDay.Instance.TimeOfDayMusic);

        // The level also has dedicated loops outside SoundManager. Include
        // inactive weather and room sources so moving between zones stays quiet.
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!source.loop)
                continue;
            switch (source.name)
            {
                case "Music1":
                case "Music2":
                case "DiageticBackground":
                case "EclipseMusic":
                case "HighAudio":
                case "LowAudio":
                case "NightAudio":
                case "RainAmbience":
                case "RainSFX":
                case "BlizzardAmbience":
                case "Building1And2Front":
                case "Building3Front":
                case "ForestAmbience":
                case "WaterAudio":
                case "WaterSFX":
                case "WaterSFXWaves":
                case "WaterSFXWavesBig":
                case "WaterfallAudio":
                case "WaterfallAudio (1)":
                case "CricketAudio":
                case "MachineAmbience":
                case "BigMachine":
                    Mute(source);
                    break;
            }
        }
        foreach (var box in FindObjectsByType<BoomboxItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Mute(box.boomboxAudio);
        foreach (var truck in FindObjectsByType<VehicleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Mute(truck.radioAudio);
    }

    private void MuteEnemyMusic()
    {
        // Enemies can spawn mid-chase. Keep positional effects, voices,
        // Jester cranking and other attack cues on their normal sources.
        Mute(ButlerEnemyAI.murderMusicAudio);
        var round = RoundManager.Instance;
        if (round == null)
            return;
        if (round.currentMineshaftElevator != null)
            Mute(round.currentMineshaftElevator.elevatorJingleMusic);
        foreach (var enemy in round.SpawnedEnemies)
        {
            if (enemy == null)
                continue;
            if (enemy is DressGirlAI girl)
                Mute(girl.heartbeatMusic);
            else if (enemy is CadaverGrowthAI growth)
                Mute(growth.bloomMusic);
        }
    }

    internal static void StopButlerTheme(ButlerEnemyAI butler)
    {
        // All Butlers play through the first Butler's detached music source.
        // Vanilla death only stops the dying Butler's own ambience2.
        var theme = ButlerEnemyAI.murderMusicAudio;
        var round = RoundManager.Instance;
        if (theme == null || round == null || !StartedMurderMusic(butler))
            return;

        foreach (var enemy in round.SpawnedEnemies)
        {
            if (enemy is ButlerEnemyAI other && other != null && other != butler &&
                other.IsSpawned && !other.isEnemyDead && other.currentBehaviourStateIndex == 2 &&
                StartedMurderMusic(other))
                return;
        }

        theme.Stop();
        theme.volume = ButlerEnemyAI.murderMusicVolume = 0f;
        ButlerEnemyAI.increaseMurderMusicVolume = false;
    }

    private void Mute(AudioSource source)
    {
        // Only restore sources this mod actually changed.
        if (source == null || source.mute)
            return;
        muted.Add(source);
        source.mute = true;
    }

    private void RestoreAudio()
    {
        pursuers.Clear();
        foreach (var source in muted)
            if (source != null)
                source.mute = false;
        muted.Clear();
    }

    private void OnDisable() => RestoreAudio();

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (windSource != null)
            Destroy(windSource);
    }
}
