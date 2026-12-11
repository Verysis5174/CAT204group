using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class StationEffects : MonoBehaviour
{
    private struct Spark
    {
        public RectTransform rect;
        public Image image;
        public Vector2 velocity;
        public float remaining;
    }

    private static readonly Color[] Colors =
    {
        new Color32(255, 190, 72, 255), new Color32(255, 101, 99, 255),
        new Color32(104, 224, 205, 255), new Color32(255, 245, 213, 255)
    };
    private static Material particleMaterial;
    private readonly List<Spark> sparks = new List<Spark>();
    private RectTransform layer;

    public static void StartCelebration(Transform resultRoot)
    {
        var root = new GameObject("Fireworks", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(resultRoot, false);
        var effect = root.AddComponent<StationEffects>();
        effect.layer = root.GetComponent<RectTransform>();
        effect.layer.anchorMin = Vector2.zero;
        effect.layer.anchorMax = Vector2.one;
        effect.layer.offsetMin = effect.layer.offsetMax = Vector2.zero;
        var canvas = root.GetComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 110;
        effect.Firework(new Vector2(Screen.width * 0.27f, Screen.height * 0.67f));
        effect.Firework(new Vector2(Screen.width * 0.73f, Screen.height * 0.72f));
    }

    public static void Hit(Vector3 position, Vector3 direction)
    {
        Burst(position, direction, new Color32(160, 24, 35, 255), 18, 0.065f, 0.30f, 0.7f);
    }

    public static void ThiefDispersal(Vector3 position)
    {
        Burst(position + Vector3.up * 0.7f, Vector3.up, new Color32(130, 103, 175, 255),
            64, 0.115f, 0.72f, -0.12f);
    }

    private static void Burst(Vector3 position, Vector3 direction, Color color,
        int count, float size, float lifetime, float gravity)
    {
        var root = new GameObject("Station Particle Burst");
        root.transform.position = position;
        root.transform.rotation = Quaternion.LookRotation(direction.sqrMagnitude > 0.001f ? direction : Vector3.up);
        var particles = root.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.55f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 3.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.45f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = count > 30 ? 0.40f : 0.07f;
        shape.angle = count > 30 ? 70f : 35f;
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        if (particleMaterial == null)
        {
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) particleMaterial = new Material(shader);
        }
        if (particleMaterial != null)
            root.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
        particles.Play();
        particles.Emit(count);
    }

    private void Firework(Vector2 screenPosition)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screenPosition, null, out Vector2 point);
        for (int i = 0; i < 32; i++)
        {
            var image = new GameObject("Spark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(layer, false);
            image.raycastTarget = false;
            image.color = Colors[i % Colors.Length];
            var rect = image.rectTransform;
            rect.anchoredPosition = point;
            rect.sizeDelta = new Vector2(5f, 5f);
            float angle = i * Mathf.PI * 2f / 32f;
            sparks.Add(new Spark
            {
                image = image, rect = rect, remaining = 0.85f,
                velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(85f, 210f)
            });
        }
    }

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
            Firework(Input.mousePosition);

        float dt = Time.unscaledDeltaTime;
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            Spark spark = sparks[i];
            spark.remaining -= dt;
            if (spark.remaining <= 0f)
            {
                Destroy(spark.rect.gameObject);
                sparks.RemoveAt(i);
                continue;
            }
            spark.velocity += Vector2.down * (125f * dt);
            spark.rect.anchoredPosition += spark.velocity * dt;
            Color color = spark.image.color;
            color.a = Mathf.Clamp01(spark.remaining * 2f);
            spark.image.color = color;
            sparks[i] = spark;
        }
    }
}
