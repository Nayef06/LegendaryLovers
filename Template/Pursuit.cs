using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace LegendaryLovers;

// Attached only to the vanilla enemy created by an exposure timeout.
internal sealed class Pursuit : MonoBehaviour
{
    private const string Message = "legendarylovers.aurel.pursuit";
    private const float FloorClearance = 0.08f;
    internal static readonly System.Type[] EnemyKinds =
    {
        typeof(NutcrackerEnemyAI), typeof(FlowermanAI), typeof(SpringManAI), typeof(CrawlerAI), typeof(JesterAI)
    };
    private PlayerControllerB target;
    private ulong clientId;
    private Transform insideDoor;
    private Transform outsideDoor;
    private Vector3 landing;
    private float stalledSeconds;
    private bool checkingDeparture;

    internal static void Spawn(PlayerControllerB player)
    {
        var round = RoundManager.Instance;
        if (round == null || !round.IsServer)
            return;

        EnemyType type = ChooseEnemy();
        var inside = RoundManager.FindMainEntranceScript();
        var outside = RoundManager.FindMainEntranceScript(getOutsideEntrance: true);
        if (type == null || inside == null || outside == null ||
            inside.entranceId != 0 || outside.entranceId != 0 ||
            inside.isEntranceToBuilding || !outside.isEntranceToBuilding ||
            inside.entrancePoint == null || outside.entrancePoint == null ||
            !TrySpawnPoint(round, type, player, inside.entrancePoint.position, out Vector3 point, out float offset))
        {
            Debug.LogWarning("LEGENDARY LOVERS could not find an enemy or a navigable facility with a main entrance.");
            return;
        }

        NetworkObject spawned = round.SpawnEnemyGameObject(point, Random.Range(0f, 360f), -1, type);
        var enemy = spawned.GetComponent<EnemyAI>();
        var agent = enemy.GetComponentInChildren<NavMeshAgent>();
        agent.baseOffset = offset;
        if (!agent.Warp(point))
            Debug.LogWarning($"LEGENDARY LOVERS could not snap {type.enemyName} to {point}.");
        var pursuit = Attach(enemy, player);
        pursuit.insideDoor = inside.entrancePoint;
        pursuit.outsideDoor = outside.entrancePoint;
        pursuit.WatchDeparture(enemy);
        pursuit.Sync(enemy);
        Debug.Log($"LEGENDARY LOVERS spawned {type.enemyName} at {point} to pursue player {player.playerClientId}.");
    }

    private static EnemyType ChooseEnemy()
    {
        // Look beyond this moon's spawn table. Give each AI one entry regardless of rarity.
        var choices = new List<EnemyType>(EnemyKinds.Length);
        var remaining = new HashSet<System.Type>(EnemyKinds);
        foreach (EnemyType type in Resources.FindObjectsOfTypeAll<EnemyType>())
        {
            if (type.enemyPrefab != null && type.enemyPrefab.TryGetComponent(out EnemyAI ai)
                && remaining.Remove(ai.GetType()))
                choices.Add(type);
            if (remaining.Count == 0)
                break;
        }
        return choices.Count == 0 ? null : choices[Random.Range(0, choices.Count)];
    }

    // A NavMesh polygon can sit slightly below the collision floor. Reject large
    // disagreements and keep the small correction when the agent starts moving.
    private static bool TryLanding(Vector3 origin, NavMeshAgent agent, int mask, out Vector3 point, out float offset)
    {
        point = default;
        offset = 0f;
        if (!NavMesh.SamplePosition(origin, out var hit, 3f, mask) ||
            !WalkingMob.FindGround(hit.position, 0.8f, 0.5f, out var floor) ||
            Mathf.Abs(floor.y - hit.position.y) > 0.2f ||
            !WalkingMob.HasClearance(floor, Mathf.Clamp(agent.radius, 0.3f, 0.55f), Mathf.Min(agent.height, 2f)))
            return false;

        offset = FloorClearance + Mathf.Max(0f, floor.y - hit.position.y);
        point = hit.position + Vector3.up * offset;
        return true;
    }

    private static bool TryNearbyLanding(Vector3 origin, NavMeshAgent agent, int mask, out Vector3 point, out float offset)
    {
        if (TryLanding(origin, agent, mask, out point, out offset))
            return true;
        // The door marker itself can overlap the frame or a step.
        for (int i = 0; i < 8; i++)
        {
            Vector3 nearby = origin + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            if (TryLanding(nearby, agent, mask, out point, out offset))
                return true;
        }
        return false;
    }

    private static bool TrySpawnPoint(RoundManager round, EnemyType type, PlayerControllerB player,
        Vector3 door, out Vector3 point, out float offset)
    {
        point = default;
        offset = 0f;
        var agent = type.enemyPrefab.GetComponentInChildren<NavMeshAgent>();
        int mask = round.GetLayermaskForEnemySizeLimit(type, true, agent.areaMask);
        if (!NavMesh.SamplePosition(door, out var entrance, 4f, mask))
            return false;

        // Outside, every chase goes through the same door. Maximize the indoor leg.
        Vector3 origin = player.isInsideFactory ? player.transform.position : door;
        var candidates = new List<Vector3>();
        foreach (var node in round.insideAINodes ?? GameObject.FindGameObjectsWithTag("AINode"))
            if (node != null)
                candidates.Add(node.transform.position);
        candidates.Sort((a, b) => (b - origin).sqrMagnitude.CompareTo((a - origin).sqrMagnitude));

        var path = new NavMeshPath();
        foreach (Vector3 candidate in candidates)
        {
            if (TryLanding(candidate, agent, mask, out point, out offset)
                && NavMesh.CalculatePath(point - Vector3.up * offset, entrance.position, mask, path)
                && path.status == NavMeshPathStatus.PathComplete)
                return true;
        }
        return TryNearbyLanding(door, agent, mask, out point, out offset);
    }

    private static Pursuit Attach(EnemyAI enemy, PlayerControllerB player)
    {
        // This extra spawn never consumed any of the moon's enemy power budget.
        enemy.removedPowerLevel = true;
        // These enemies appear on open ground, without a vent to climb out of.
        enemy.timeSinceSpawn = enemy.exitVentAnimationTime + 0.005f * RoundManager.Instance.numberOfEnemiesInScene + 1f;
        var pursuit = enemy.gameObject.AddComponent<Pursuit>();
        pursuit.target = player;
        pursuit.clientId = player.actualClientId;
        // Attach runs once per pursuer, on the host and each client. Later warps reuse it.
        if (player == StartOfRound.Instance.localPlayerController)
        {
            PursuitAudio.Instance?.Track(enemy);
            pursuit.StartCoroutine(LoverAnnouncement.ShowAfterDelay(player, enemy));
        }
        return pursuit;
    }

    internal static bool TryGet(EnemyAI enemy, out Pursuit pursuit)
    {
        if (!enemy.TryGetComponent(out pursuit))
            return false;
        var player = pursuit.target;
        if (!enemy.isEnemyDead && player != null && player.isPlayerControlled &&
            !player.isPlayerDead && player.actualClientId == pursuit.clientId)
            return true;

        Destroy(pursuit);
        return false;
    }

    internal PlayerControllerB Target => target;

    internal void Navigate(EnemyAI enemy)
    {
        var agent = enemy.agent;
        if (!enemy.IsServer || !enemy.ventAnimationFinished || !agent.enabled)
            return;

        if (!agent.isOnNavMesh && !TryPlace(enemy, enemy.transform.position, enemy.isOutside))
            return;
        CheckDeparture(enemy);

        bool targetOutside = !target.isInsideFactory;
        if (enemy.isOutside != targetOutside)
        {
            var door = enemy.isOutside ? outsideDoor : insideDoor;
            var exit = enemy.isOutside ? insideDoor : outsideDoor;
            if (door == null || exit == null ||
                !NavMesh.SamplePosition(door.position, out var approach, 4f, agent.areaMask))
                return;

            if (Vector3.Distance(enemy.transform.position, approach.position) > 1.25f)
            {
                SetDestination(enemy, approach.position);
                return;
            }
            if (enemy.stunNormalizedTimer > 0f || !TryPlace(enemy, exit.position, targetOutside))
                return;
        }

        if (NavMesh.SamplePosition(target.transform.position, out var goal, 8f, agent.areaMask))
            SetDestination(enemy, goal.position);
    }

    private bool TryPlace(EnemyAI enemy, Vector3 origin, bool outside, bool localStep = false)
    {
        var agent = enemy.agent;
        if (!TryNearbyLanding(origin, agent, agent.areaMask, out var point, out float offset))
            return false;
        if (localStep && (Vector3.Distance(enemy.transform.position, point) > 1.25f || agent.Raycast(point, out _)))
            return false;
        float previousOffset = agent.baseOffset;
        agent.baseOffset = offset;
        if (!agent.Warp(point))
        {
            agent.baseOffset = previousOffset;
            return false;
        }
        agent.ResetPath();
        if (enemy.isOutside != outside)
            enemy.SetEnemyOutside(outside);
        enemy.serverPosition = enemy.transform.position;
        WatchDeparture(enemy);
        Sync(enemy);
        return true;
    }

    private void WatchDeparture(EnemyAI enemy)
    {
        landing = enemy.transform.position;
        stalledSeconds = 0f;
        checkingDeparture = true;
    }

    // A bound agent can still be wedged against geometry. Allow one short,
    // unobstructed correction before it leaves the spawn or doorway.
    private void CheckDeparture(EnemyAI enemy)
    {
        if (!checkingDeparture)
            return;
        if (Vector3.Distance(landing, enemy.transform.position) > 0.5f)
        {
            checkingDeparture = false;
            return;
        }

        var agent = enemy.agent;
        if (agent.speed < 1f || agent.isStopped || agent.isOnOffMeshLink || enemy.stunNormalizedTimer >= 0f ||
            agent.pathPending || !agent.hasPath || agent.remainingDistance < 1.5f)
        {
            stalledSeconds = 0f;
            return;
        }
        stalledSeconds += enemy.AIIntervalTime;
        if (stalledSeconds < 3f)
            return;

        Vector3 step = Vector3.ClampMagnitude(agent.steeringTarget - landing, 1f);
        if (step.sqrMagnitude > 0.04f)
            TryPlace(enemy, landing + step, enemy.isOutside, localStep: true);
        checkingDeparture = false;
    }

    private static void SetDestination(EnemyAI enemy, Vector3 point)
    {
        enemy.agent.stoppingDistance = Mathf.Min(enemy.agent.stoppingDistance, 0.5f);
        enemy.destination = point;
        enemy.agent.SetDestination(point);
    }

    // Vanilla movement sync interpolates positions and doesn't transmit isOutside.
    // Send the marker after the network spawn, then snap clients on each crossing.
    private void Sync(EnemyAI enemy)
    {
        var manager = NetworkManager.Singleton;
        using var writer = new FastBufferWriter(32, Allocator.Temp);
        writer.WriteValueSafe(enemy.NetworkObjectId);
        writer.WriteValueSafe((int)target.playerClientId);
        writer.WriteValueSafe(enemy.isOutside);
        writer.WriteValueSafe(enemy.transform.position);
        manager.CustomMessagingManager.SendNamedMessageToAll(Message, writer, NetworkDelivery.ReliableFragmentedSequenced);
    }

    internal static void RegisterClient(NetworkManager manager)
    {
        if (!manager.IsServer)
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Message, Receive);
    }

    private static void Receive(ulong sender, FastBufferReader reader)
    {
        if (sender != NetworkManager.ServerClientId)
            return;
        reader.ReadValueSafe(out ulong id);
        reader.ReadValueSafe(out int slot);
        reader.ReadValueSafe(out bool outside);
        reader.ReadValueSafe(out Vector3 position);
        if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out var obj)
            || !obj.TryGetComponent(out EnemyAI enemy))
            return;

        if (!enemy.TryGetComponent<Pursuit>(out _))
            Attach(enemy, StartOfRound.Instance.allPlayerScripts[slot]);
        if (enemy.isOutside != outside)
            enemy.SetEnemyOutside(outside);
        enemy.transform.position = enemy.serverPosition = position;
    }
}
