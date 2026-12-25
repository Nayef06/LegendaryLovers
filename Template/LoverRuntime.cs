using System;
using BepInEx.Logging;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace LegendaryLovers;

internal sealed class LoverRuntime : MonoBehaviour
{
    internal const string MobName = "LEGENDARY LOVERS";
    internal const float MobScale = 2.25f;
    private const uint PrefabHash = 0x7EA1F4C2;
    private const uint PoofPrefabHash = 0xE6B730FC;
    private static NetworkObject poofPrefab;
    private ConfigEntry<Key> spawnKey;
    private ConfigEntry<HitPenalty> hitPenalty;
    private NetworkManager registeredManager;
    private GameObject staging;
    private EnemyType mobType;
    private NetworkObject placedMob;
    private readonly DailySpawn dailySpawn = new();
    private string status;
    private float statusUntil;

    private ManualLogSource log;

    // Subscribe only to the managed event during plugin construction. Unity
    // creates our independent runtime on the main thread after scene loading.
    internal static void ScheduleStartup(ConfigFile config, ManualLogSource logger)
    {
        SceneManager.sceneLoaded += Initialize;
        void Initialize(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= Initialize;
            var root = new GameObject("Legendary Lovers runtime");
            DontDestroyOnLoad(root);
            root.AddComponent<LoverRuntime>().Configure(config, logger);
        }
    }

    private void Configure(ConfigFile config, ManualLogSource logger)
    {
        log = logger;
        gameObject.AddComponent<ProximityStatic>().Configure(config);
        gameObject.AddComponent<PursuitAudio>();
        Pursuit.Configure(config);
        hitPenalty = config.Bind("Retaliation", "OnHit", HitPenalty.Lightning,
            "Host only. Teleport sends the attacker 300 meters above the ship. Lightning strikes only the attacker and kills them on the spot. Applies when LL spawns.");
        var harmony = new Harmony(Plugin.Id);
        harmony.PatchAll(typeof(PursuitStates));
        harmony.PatchAll(typeof(PursuitNavigation));
        spawnKey = config.Bind("Preview", "Toggle key", Key.None,
            $"Host key to place or remove {MobName}. Set to None to disable manual placement.");
        log.LogInfo(spawnKey.Value == Key.None
            ? $"{MobName} loaded. Manual placement is disabled."
            : $"{MobName} loaded. Host a lobby and press {spawnKey.Value} to place or remove the mob.");
    }

    private void Update()
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager != null && manager != registeredManager && !manager.IsListening)
        {
            try
            {
                Register(manager);
            }
            catch (Exception exception)
            {
                log.LogError(exception);
                enabled = false;
                return;
            }
        }

        if (manager != null && manager == registeredManager && manager.IsHost)
            UpdateDailySpawn();
        else
            dailySpawn.Reset();

        var keyboard = Keyboard.current;
        if (keyboard == null || spawnKey.Value == Key.None || !keyboard[spawnKey.Value].wasPressedThisFrame)
            return;

        var player = StartOfRound.Instance?.localPlayerController;
        if (manager == null || !manager.IsHost || player == null || !player.isPlayerControlled)
        {
            Notify($"Host a game to place {MobName}.");
            return;
        }

        if (placedMob != null && placedMob.IsSpawned)
        {
            placedMob.Despawn();
            placedMob = null;
            Notify($"{MobName} removed.");
            return;
        }

        PlaceMob(manager, player);
    }

    private void UpdateDailySpawn()
    {
        var ship = StartOfRound.Instance;
        var round = RoundManager.Instance;
        if (ship == null || ship.inShipPhase || round == null)
        {
            dailySpawn.Reset();
            return;
        }
        if (!ship.shipHasLanded || ship.shipIsLeaving || !round.isSpawningEnemies ||
            !round.dungeonFinishedGeneratingForAllPlayers || !dailySpawn.IsDue(round))
            return;

        if (placedMob != null && placedMob.IsSpawned)
            return;
        if (WalkingMob.TryFindPatrolStart(round, out Vector3 point))
            SpawnMob(point, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), false);
        else
            log.LogWarning($"No clear indoor patrol point found for {MobName}.");
    }

    private void PlaceMob(NetworkManager manager, PlayerControllerB player)
    {
        if (manager != registeredManager || !TryPlace(player, out Vector3 point, out Quaternion facing))
        {
            Notify("Aim at open ground with space above it.");
            return;
        }

        SpawnMob(point, facing, !player.isInsideFactory);
        Notify($"{MobName} placed. Press {spawnKey.Value} to remove.");
    }

    private void SpawnMob(Vector3 point, Quaternion facing, bool outside)
    {
        dailySpawn.Consume();
        var instance = Instantiate(mobType.enemyPrefab, point, facing);
        var walker = instance.GetComponent<WalkingMob>();
        walker.isOutside = outside;
        walker.Penalty = hitPenalty.Value;
        placedMob = instance.GetComponent<NetworkObject>();
        placedMob.Spawn(destroyWithScene: true);
        log.LogInfo($"Spawned {MobName} #{placedMob.NetworkObjectId} at {point}.");
    }

    private void Register(NetworkManager manager)
    {
        if (mobType == null)
        {
            staging = new GameObject("Legendary Lovers prefab storage");
            DontDestroyOnLoad(staging);
            staging.SetActive(false);
            GameObject prefab = AurelModel.Build(staging.transform);
            var networkObject = prefab.AddComponent<NetworkObject>();
            var movement = prefab.AddComponent<NetworkTransform>();
            movement.SyncScaleX = movement.SyncScaleY = movement.SyncScaleZ = false;
            SetPrefabHash(networkObject, PrefabHash);

            var burst = new GameObject("Legendary Lovers poof");
            burst.transform.SetParent(staging.transform, false);
            poofPrefab = burst.AddComponent<NetworkObject>();
            burst.AddComponent<PoofBurst>();
            SetPrefabHash(poofPrefab, PoofPrefabHash);

            mobType = ScriptableObject.CreateInstance<EnemyType>();
            mobType.name = MobName;
            mobType.enemyName = MobName;
            mobType.enemyPrefab = prefab;
            mobType.PowerLevel = 0;
            mobType.MaxCount = 1;
            mobType.canDie = mobType.canBeStunned = false;

            var walker = prefab.GetComponent<WalkingMob>();
            walker.enemyType = mobType;
            walker.ConfigurePatrol();

            var scan = new GameObject("Scan node");
            scan.transform.SetParent(prefab.transform, false);
            scan.transform.localPosition = Vector3.up * (WalkingMob.BodyHeight * 0.5f);
            int scanLayer = LayerMask.NameToLayer("ScanNode");
            if (scanLayer >= 0) scan.layer = scanLayer;
            var hitbox = scan.AddComponent<SphereCollider>();
            hitbox.isTrigger = true;
            hitbox.radius = 0.45f;
            var node = scan.AddComponent<ScanNodeProperties>();
            node.headerText = MobName;
            node.subText = "";
            node.minRange = 0;
            node.maxRange = 15;
            node.creatureScanID = -1;
            node.nodeType = 1;
        }
        manager.AddNetworkPrefab(mobType.enemyPrefab);
        manager.AddNetworkPrefab(poofPrefab.gameObject);
        manager.OnClientStarted += () => Pursuit.RegisterClient(manager);
        registeredManager = manager;
        log.LogInfo($"Registered the {MobName} mob prefab.");
    }

    private static void SetPrefabHash(NetworkObject prefab, uint id)
    {
        var field = AccessTools.Field(typeof(NetworkObject), "GlobalObjectIdHash")
            ?? throw new MissingFieldException(typeof(NetworkObject).FullName, "GlobalObjectIdHash");
        field.SetValue(prefab, id);
    }

    internal static void SpawnPoof(Vector3 position)
    {
        NetworkObject burst = Instantiate(poofPrefab, position, Quaternion.identity);
        burst.Spawn(destroyWithScene: true);
    }

    private static bool TryPlace(PlayerControllerB player, out Vector3 point, out Quaternion rotation)
    {
        Transform view = player.gameplayCamera.transform;
        Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f)
            forward = player.transform.forward;
        rotation = Quaternion.LookRotation(forward);
        var mask = LayerMask.GetMask("Default", "Room", "Colliders", "Terrain");
        const float distance = 3.5f;
        if (Physics.SphereCast(view.position, 0.2f, forward, out _, distance, mask, QueryTriggerInteraction.Ignore))
        {
            point = default;
            return false;
        }

        return WalkingMob.FindGround(view.position + forward * distance, 0.25f, 6f, out point)
            && WalkingMob.HasClearance(point);
    }

    private void Notify(string message)
    {
        status = message;
        statusUntil = Time.unscaledTime + 4f;
    }

    private void OnGUI()
    {
        if (Time.unscaledTime < statusUntil)
            GUI.Box(new Rect((Screen.width - 440) * 0.5f, Screen.height * 0.82f, 440, 26), status);
    }
}
