using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace LegendaryLovers;

// Local world-space signs. Only the initial placement depends on LL's position.
internal sealed class ProximityWords : System.IDisposable
{
    private const float IntervalSeconds = 0.5f;
    private const float FadeInSeconds = 0.35f;
    private const float FadeOutSeconds = 0.8f;

    private struct Word
    {
        public RawImage Image;
        public Vector3 Position;
        public float Visibility;
    }

    private readonly System.Random random = new();
    private readonly Word[] words = new Word[(int)(ProximityExposure.LimitSeconds / IntervalSeconds)];
    private readonly Texture2D sign;
    private readonly Canvas canvas;

    internal ProximityWords(Transform runtime)
    {
        using var stream = typeof(ProximityWords).Assembly.GetManifestResourceStream("LegendaryLovers.You.png");
        using var reader = new BinaryReader(stream);
        sign = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "LL neon YOU!" };
        sign.LoadImage(reader.ReadBytes((int)stream.Length), markNonReadable: true);
        sign.wrapMode = TextureWrapMode.Clamp;

        // The runtime stays at the world origin across scene changes.
        var root = new GameObject("LL floating words", typeof(RectTransform));
        root.transform.SetParent(runtime, false);
        canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
    }

    internal void Reset()
    {
        for (int i = 0; i < words.Length; i++)
        {
            words[i].Visibility = 0f;
            if (words[i].Image != null)
                words[i].Image.gameObject.SetActive(false);
        }
    }

    internal void Update(WalkingMob nearby, Camera camera, double exposureSeconds, float deltaTime)
    {
        if (camera == null || !camera.isActiveAndEnabled)
        {
            Reset();
            return;
        }

        Vector3 viewer = camera.transform.position;
        for (int i = 0; i < words.Length; i++)
        {
            ref Word word = ref words[i];
            bool lit = nearby != null && exposureSeconds >= i * IntervalSeconds;
            if (word.Visibility <= 0f)
            {
                if (!lit)
                    break;
                word.Position = PlaceWord(i, nearby.transform.position, viewer);
                word.Image ??= CreateImage();
                float width = Range(0.85f, 1.13f);
                word.Image.rectTransform.sizeDelta = new Vector2(width, width * 0.5f);
                word.Image.gameObject.SetActive(true);
            }

            float duration = lit ? FadeInSeconds : FadeOutSeconds;
            word.Visibility = Mathf.MoveTowards(word.Visibility, lit ? 1f : 0f, deltaTime / duration);
            if (word.Visibility <= 0f)
            {
                word.Image.gameObject.SetActive(false);
                continue;
            }

            // Face the viewer without carrying the word along with them.
            Vector3 point = word.Position + Vector3.up * (0.032f * Mathf.Sin(Time.time * 2f + i * 1.7f));
            Vector3 direction = point - viewer;
            float distance = direction.magnitude;
            float alpha = Mathf.SmoothStep(0f, 1f, word.Visibility) * Mathf.InverseLerp(0.4f, 1.2f, distance);
            word.Image.color = new Color(1f, 1f, 1f, alpha);
            if (distance > 0.4f)
                word.Image.rectTransform.SetPositionAndRotation(point, Quaternion.LookRotation(direction));
        }
    }

    private RawImage CreateImage()
    {
        var obj = new GameObject("YOU!", typeof(RectTransform));
        obj.transform.SetParent(canvas.transform, false);
        var image = obj.AddComponent<RawImage>();
        image.texture = sign;
        image.raycastTarget = false;
        return image;
    }

    private Vector3 PlaceWord(int index, Vector3 feet, Vector3 viewer)
    {
        // Prefer a clear spot in the same room. Try closer to LL in tight corridors.
        Vector3 origin = feet + Vector3.up * 1.5f;
        Vector3 best = origin;
        float bestGap = -1f;
        for (int attempt = 0; attempt < 32; attempt++)
        {
            float angle = Range(0f, 2f * Mathf.PI);
            float radius = attempt < 24 ? Range(1.2f, 3.2f) : Range(0.5f, 1.2f);
            Vector3 point = feet + new Vector3(Mathf.Cos(angle) * radius, Range(0.55f, 3.5f), Mathf.Sin(angle) * radius);
            if (Physics.Linecast(origin, point, WalkingMob.WorldMask, QueryTriggerInteraction.Ignore))
                continue;

            float gap = (point - viewer).sqrMagnitude * 0.25f;
            for (int j = 0; j < index; j++)
                gap = Mathf.Min(gap, (point - words[j].Position).sqrMagnitude);
            if (gap > bestGap)
            {
                best = point;
                bestGap = gap;
            }
            if (gap >= 1f)
                break;
        }
        return best;
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    public void Dispose()
    {
        if (canvas != null)
            Object.Destroy(canvas.gameObject);
        Object.Destroy(sign);
    }
}
