using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace LegendaryLovers;

internal enum HitPenalty { Teleport, Lightning }

internal sealed class WalkingMob : EnemyAI
{
    [SerializeField] private Transform[] bones;
    internal HitPenalty Penalty;

    // Standing PlayerControllerB dimensions. The mesh has its own scale.
    internal const float BodyHeight = 2.5f;
    private const float BodyRadius = 0.4f;
    private const float GroundOffset = 0.015f;
    private const float StepUp = 0.40f;
    private const float HeightAboveShip = 300f;
    // Same land routes as a Bracken, excluding crawl spaces, overhead areas and water.
    private const int PatrolMask = 9951;
    internal static readonly int WorldMask = LayerMask.GetMask("Default", "Room", "Colliders", "Terrain");

    private Vector3 previousPosition;
    private float walkedDistance;
    private Vector3 progressPoint;
    private float lastProgress;
    private float nextRouteAttempt;
    private readonly List<Vector3> reachable = new();
    private readonly List<Vector3> circuit = new();
    private int scanIndex;
    private int checkpoint;
    private bool retried;
    private readonly ProximityExposure exposure = new();

    internal void Bind(Transform[] modelBones) => bones = modelBones;

    internal void ConfigurePatrol()
    {
        agent = gameObject.AddComponent<NavMeshAgent>();
        agent.enabled = false; // Only the server drives the NetworkTransform.
        agent.height = BodyHeight;
        agent.radius = BodyRadius;
        agent.areaMask = PatrolMask;
        agent.speed = AurelModel.WalkSpeed;
        agent.angularSpeed = 360f;
        agent.stoppingDistance = 0.35f;
        agent.autoRepath = true;
        agent.autoBraking = false;

        // DoorLock checks for a tagged EnemyAICollisionDetect in its trigger.
        var body = new GameObject("LL body") { tag = "Enemy", layer = LayerMask.NameToLayer("Enemies") };
        body.transform.SetParent(transform, false);
        var capsule = body.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.height = BodyHeight;
        capsule.radius = BodyRadius;
        capsule.center = Vector3.up * (BodyHeight * 0.5f);
        var physics = body.AddComponent<Rigidbody>();
        physics.isKinematic = true;
        physics.useGravity = false;
        body.AddComponent<EnemyAICollisionDetect>().mainScript = this;
    }

    internal static bool TryFindPatrolStart(RoundManager round, out Vector3 point)
    {
        point = default;
        var nodes = round.insideAINodes;
        if (nodes == null || nodes.Length == 0)
            nodes = GameObject.FindGameObjectsWithTag("AINode");
        var door = RoundManager.FindMainEntranceScript();
        if (door == null || door.entrancePoint == null ||
            !NavMesh.SamplePosition(door.entrancePoint.position, out var entrance, 4f, PatrolMask))
            return false;

        var path = new NavMeshPath();
        int start = Random.Range(0, nodes.Length);
        for (int i = 0; i < nodes.Length; i++)
        {
            var node = nodes[(start + i) % nodes.Length];
            if (node == null || !NavMesh.SamplePosition(node.transform.position, out var hit, 2f, PatrolMask) ||
                !FindGround(hit.position, 0.6f, 0.5f, out var floor) || Mathf.Abs(floor.y - hit.position.y) > 0.2f ||
                !HasClearance(floor) || !NavMesh.CalculatePath(hit.position, entrance.position, PatrolMask, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                continue;
            point = floor;
            return true;
        }
        return false;
    }

    // Use the game's enemy identity and door triggers, but manage patrol ourselves.
    public override void Awake() { }
    public override void Start() { }

    // Include the host's choice in the spawn data, including for late joiners.
    protected override void OnSynchronize<T>(ref BufferSerializer<T> serializer)
    {
        base.OnSynchronize(ref serializer);
        serializer.SerializeValue(ref Penalty);
    }

    public override void OnNetworkSpawn()
    {
        thisNetworkObject = NetworkObject;
        removedPowerLevel = true;
        openDoorSpeedMultiplier = enemyType.doorSpeedMultiplier;
        previousPosition = transform.position;
        walkedDistance = 0f;
        if (IsServer)
        {
            path1 = new NavMeshPath();
            allAINodes = GameObject.FindGameObjectsWithTag(isOutside ? "OutsideAINode" : "AINode");
            circuit.Clear();
            reachable.Clear();
            scanIndex = 0;
            nextRouteAttempt = 0f;
        }
        exposure.Reset();
        ProximityStatic.Instance?.Attach(this);
    }

    public override void OnNetworkDespawn()
    {
        ProximityStatic.Instance?.Detach(this);
    }

    public override void HitEnemy(int force = 1, PlayerControllerB playerWhoHit = null,
        bool playHitSFX = false, int hitID = -1)
    {
        if (!IsSpawned || force <= 0 || playerWhoHit == null || !playerWhoHit.isPlayerControlled ||
            playerWhoHit.isPlayerDead)
            return;

        var ship = StartOfRound.Instance;
        if (ship == null)
            return;

        // EnemyAI calls HitEnemy locally for the attacker and relays it to other clients.
        if (Penalty == HitPenalty.Lightning)
        {
            ship.StartCoroutine(StrikeAttacker(playerWhoHit));
            return;
        }

        if (ship.middleOfShipNode == null)
            return;

        Vector3 destination = ship.middleOfShipNode.position + Vector3.up * HeightAboveShip;
        playerWhoHit.isInsideFactory = false;
        playerWhoHit.isInElevator = false;
        playerWhoHit.isInHangarShipRoom = false;
        playerWhoHit.velocityLastFrame = Vector3.zero;
        playerWhoHit.fallValue = playerWhoHit.fallValueUncapped = 0f;
        playerWhoHit.TeleportPlayer(destination);

        // Keep the attacker's inventory and switch it to the outdoor area.
        playerWhoHit.SetAllItemsInElevator(inShipRoom: false, inElevator: false);
        foreach (var item in playerWhoHit.ItemSlots)
            if (item != null)
                item.isInFactory = false;
        if (playerWhoHit.ItemOnlySlot != null)
            playerWhoHit.ItemOnlySlot.isInFactory = false;

        // Use the same outdoor preset as the game's spectator camera.
        var presets = FindFirstObjectByType<AudioReverbPresets>();
        if (presets != null && presets.audioPresets.Length > 3 && presets.audioPresets[3] != null)
            presets.audioPresets[3].ChangeAudioReverbForPlayer(playerWhoHit);
    }

    private static IEnumerator StrikeAttacker(PlayerControllerB player)
    {
        Vector3 impact = player.transform.position + Vector3.up * 0.5f;
        // Clone just the bolt. Normal storm strikes can hit roofs, damage nearby
        // players and interrupt the weather's current target.
        var storm = FindFirstObjectByType<StormyWeather>(FindObjectsInactive.Include);
        var bolt = storm != null && storm.targetedThunder != null ? Instantiate(storm.targetedThunder) : null;
        if (bolt != null)
        {
            bolt.Camera = StartOfRound.Instance.activeCamera;
            bolt.UseWorldSpace = true;
            bolt.ManualMode = true;
            bolt.AutomaticModeSeconds = 0f;
            bolt.EndVariance = Vector3.zero;
            bolt.enabled = true;
            bolt.gameObject.SetActive(true);
            Destroy(bolt.gameObject, 2f);
        }

        // Let the renderer initialize and the hit RPC go out before the death RPC.
        yield return null;
        if (player != null && player.IsOwner && player.isPlayerControlled && !player.isPlayerDead)
            player.KillPlayer(Vector3.zero, spawnBody: true, CauseOfDeath.Electrocution, deathAnimation: 3);

        if (bolt != null)
            bolt.Trigger(impact + Vector3.up * 80f, impact);
        if (storm == null)
            yield break;
        if (storm.explosionEffectParticle != null)
        {
            var flash = Instantiate(storm.explosionEffectParticle, impact, Quaternion.identity);
            flash.gameObject.SetActive(true);
            flash.Play();
            Destroy(flash.gameObject, 3f);
        }
        if (storm.strikeSFX != null && storm.strikeSFX.Length > 0)
            AudioSource.PlayClipAtPoint(storm.strikeSFX[Random.Range(0, storm.strikeSFX.Length)], impact);
    }

    internal bool ContainsPlayer(PlayerControllerB player)
    {
        Vector3 center = transform.position + Vector3.up * (AurelModel.Height * 0.45f);
        return player != null && player.isPlayerControlled && !player.isPlayerDead
            && (player.transform.position - center).sqrMagnitude <= ProximityExposure.Radius * ProximityExposure.Radius;
    }

    private bool UpdateExposures()
    {
        var round = StartOfRound.Instance;
        if (round == null || round.allPlayerScripts == null)
        {
            exposure.Reset();
            return false;
        }

        exposure.BeginFrame();
        foreach (PlayerControllerB player in round.allPlayerScripts)
        {
            if (!ContainsPlayer(player) || !exposure.Expose(player.actualClientId, Time.deltaTime))
                continue;

            Vector3 center = transform.position + Vector3.up * (AurelModel.Height * 0.45f);
            try
            {
                LoverRuntime.SpawnPoof(center);
                Pursuit.Spawn(player);
            }
            finally
            {
                NetworkObject.Despawn();
            }
            return true;
        }
        exposure.EndFrame();
        return false;
    }

    public override void Update()
    {
        if (!IsSpawned || !IsServer)
            return;
        if (UpdateExposures() || Time.time < nextRouteAttempt)
            return;

        if (!agent.enabled || !agent.isOnNavMesh)
        {
            if (!NavMesh.SamplePosition(transform.position, out var start, 1.5f, PatrolMask))
            {
                nextRouteAttempt = Time.time + 1f;
                return;
            }
            agent.enabled = false;
            transform.position = start.position;
            agent.enabled = true;
            agent.areaMask = PatrolMask;
            if (!agent.isOnNavMesh)
            {
                nextRouteAttempt = Time.time + 1f;
                return;
            }
        }

        if (agent.pathPending || agent.isOnOffMeshLink)
            return;

        if (circuit.Count == 0)
        {
            BuildCircuit();
            return;
        }

        bool complete = agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete;
        if ((complete && agent.remainingDistance <= 0.8f) ||
            (!agent.hasPath && Vector3.Distance(transform.position, circuit[checkpoint]) <= 0.8f))
        {
            Advance();
            return;
        }

        if (complete && (transform.position - progressPoint).sqrMagnitude > 0.25f * 0.25f)
        {
            progressPoint = transform.position;
            lastProgress = Time.time;
            retried = false;
        }
        // Give doors time to open, then retry this leg before skipping it for one lap.
        if (Time.time - lastProgress < 6f)
            return;
        if (retried)
            Advance();
        else
        {
            retried = true;
            RouteToCheckpoint();
        }
    }

    private void BuildCircuit()
    {
        // Spread the initial reachability checks over frames on large interiors.
        int end = Mathf.Min(scanIndex + 10, allAINodes.Length);
        for (; scanIndex < end; scanIndex++)
        {
            var node = allAINodes[scanIndex];
            if (node != null && NavMesh.SamplePosition(node.transform.position, out var hit, 2f, PatrolMask) &&
                agent.CalculatePath(hit.position, path1) && path1.status == NavMeshPathStatus.PathComplete)
                reachable.Add(hit.position);
        }
        if (scanIndex < allAINodes.Length)
            return;

        reachable.Add(transform.position);
        SelectPerimeter(12f);
        if (circuit.Count < 2)
        {
            // Sparse custom interiors can have few or no tagged nodes. Trace
            // fixed spokes to the edge of the walkable floor in that case.
            for (int i = 0; i < 8; i++)
            {
                Vector3 endPoint = transform.position + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 20f;
                agent.Raycast(endPoint, out var hit);
                if (Vector3.Distance(hit.position, transform.position) <= 25f)
                    reachable.Add(hit.position);
            }
            SelectPerimeter(2f);
        }
        reachable.Clear();
        if (circuit.Count < 2)
        {
            circuit.Clear();
            scanIndex = 0;
            nextRouteAttempt = Time.time + 6f;
            return;
        }

        checkpoint = 0;
        for (int i = 1; i < circuit.Count; i++)
            if (Vector3.Distance(transform.position, circuit[i]) < Vector3.Distance(transform.position, circuit[checkpoint]))
                checkpoint = i;
        if (Vector3.Distance(transform.position, circuit[checkpoint]) <= 0.8f)
            Advance();
        else
            RouteToCheckpoint();
    }

    private void SelectPerimeter(float spacing)
    {
        // Rotating the direction of projection visits the outermost nodes in
        // clockwise order. Narrow corridors naturally become out-and-back laps.
        circuit.Clear();
        for (int i = 0; i < 6; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, 60f * i, 0f) * Vector3.forward;
            Vector3 best = reachable[0];
            foreach (var point in reachable)
                if (Vector3.Dot(point - best, direction) > 0f)
                    best = point;
            if (!circuit.Exists(point => (point - best).sqrMagnitude < spacing * spacing))
                circuit.Add(best);
        }
    }

    private void Advance()
    {
        checkpoint = (checkpoint + 1) % circuit.Count;
        retried = false;
        RouteToCheckpoint();
    }

    private void RouteToCheckpoint()
    {
        progressPoint = transform.position;
        lastProgress = Time.time;
        if (!agent.CalculatePath(circuit[checkpoint], path1) ||
            path1.status != NavMeshPathStatus.PathComplete || !agent.SetPath(path1))
            agent.ResetPath();
    }

    private void LateUpdate()
    {
        if (!IsSpawned)
            return;

        Vector3 point = transform.position;
        float advance = Vector3.Distance(point, previousPosition);
        previousPosition = point;
        if (advance > 0f)
        {
            walkedDistance += advance;
            AurelModel.ApplyWalkPose(bones, walkedDistance);
        }
    }

    internal static bool FindGround(Vector3 point, float above, float below, out Vector3 location)
    {
        Vector3 origin = point + Vector3.up * above;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, above + below, WorldMask, QueryTriggerInteraction.Ignore)
            && hit.normal.y >= 0.6f)
        {
            location = hit.point + Vector3.up * GroundOffset;
            return true;
        }
        location = default;
        return false;
    }

    internal static bool HasClearance(Vector3 point) =>
        HasClearance(point, BodyRadius, BodyHeight);

    internal static bool HasClearance(Vector3 point, float radius, float height)
    {
        Vector3 bottom = point + (StepUp + radius) * Vector3.up;
        Vector3 top = point + (height - radius) * Vector3.up;
        return !Physics.CheckCapsule(bottom, top, radius, WorldMask, QueryTriggerInteraction.Ignore);
    }
}
