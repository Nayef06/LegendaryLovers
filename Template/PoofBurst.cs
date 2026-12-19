using Unity.Netcode;
using UnityEngine;

namespace LegendaryLovers;

internal sealed class PoofBurst : NetworkBehaviour
{
    private float expiresAt;

    public override void OnNetworkSpawn()
    {
        ProximityStatic.Instance?.StopStatic();
        PlayGiftPoof();
        expiresAt = Time.unscaledTime + 2f;
    }

    private void Update()
    {
        if (IsSpawned && IsServer && Time.unscaledTime >= expiresAt)
            NetworkObject.Despawn();
    }

    private void PlayGiftPoof()
    {
        ParticleSystem source = FindGiftPoof();
        if (source == null)
        {
            Debug.LogWarning("LEGENDARY LOVERS could not find the Gift Box poof effect.");
            return;
        }

        var effect = Instantiate(source, transform.position, Quaternion.identity);
        effect.gameObject.layer = 0;
        effect.transform.localScale = Vector3.one;
        effect.gameObject.SetActive(true);
        effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // Keep the native cloud material and animation. Emit directly so the
        // gift's small, short burst reads at the size of the walking mob.
        var settings = effect.main;
        settings.loop = false;
        settings.stopAction = ParticleSystemStopAction.None;
        settings.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        settings.simulationSpace = ParticleSystemSimulationSpace.Local;
        settings.startSize3D = false;
        settings.maxParticles = 96;
        var emission = effect.emission;
        emission.enabled = false;
        effect.Play(false);

        const int cloudCount = 52;
        var random = new System.Random(85);
        for (int i = 0; i < cloudCount; i++)
        {
            float height = (float)random.NextDouble();
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            var cloud = new ParticleSystem.EmitParams
            {
                position = outward * (0.12f + 0.5f * (float)random.NextDouble())
                    + Vector3.up * Mathf.Lerp(-1.25f, 1.25f, height),
                velocity = outward * Mathf.Lerp(0.6f, 1.5f, (float)random.NextDouble())
                    + Vector3.up * Mathf.Lerp(0.2f, 0.85f, height),
                startSize = Mathf.Lerp(0.85f, 1.65f, (float)random.NextDouble()),
                startLifetime = Mathf.Lerp(0.85f, 1.55f, (float)random.NextDouble()),
                startColor = Color.white
            };
            effect.Emit(cloud, 1);
        }
        Debug.Log($"LEGENDARY LOVERS emitted {effect.particleCount} Gift Box smoke particles at {transform.position}.");
        Destroy(effect.gameObject, 3f);
    }

    private static ParticleSystem FindGiftPoof()
    {
        var round = StartOfRound.Instance;
        if (round != null && round.allItemsList != null)
        {
            foreach (Item item in round.allItemsList.itemsList)
            {
                if (item != null && item.spawnPrefab != null &&
                    item.spawnPrefab.TryGetComponent<GiftBoxItem>(out var gift) && CanClone(gift.PoofParticle))
                    return gift.PoofParticle;
            }
        }

        foreach (GiftBoxItem gift in Resources.FindObjectsOfTypeAll<GiftBoxItem>())
            if (CanClone(gift.PoofParticle))
                return gift.PoofParticle;
        return null;
    }

    // Keep the clone limited to a visual effect, without cloning an item or other behaviour.
    private static bool CanClone(ParticleSystem effect) =>
        effect != null && effect.GetComponentsInChildren<MonoBehaviour>(true).Length == 0;
}
