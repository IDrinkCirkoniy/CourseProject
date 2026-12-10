using UnityEngine;

public class ConveyorBeltVisualController : MonoBehaviour
{
    [Header("Геометрия дорожки (опционально, берётся из TrashSpawner)")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Transform hitPoint;
    [SerializeField] private float uvTilesPerMeter = 1.0f;
    [SerializeField] private float rollerRadius = 0.25f;
    [SerializeField] private Vector2 scrollAxis = new Vector2(0f, -1f);
    [SerializeField] private Vector2 uvTiling = new Vector2(1f, 7f);

    [Header("Визуальные элементы конвейера")]
    [SerializeField] private Renderer[] beltRenderers;
    [SerializeField] private Transform[] rollerTransforms;
    [SerializeField] private Renderer[] sideRailRenderers;
    [SerializeField] private Color activeRailColor = new Color(0.910f, 0.604f, 0.235f, 1f);
    [SerializeField] private Color inactiveRailColor = new Color(0.15f, 0.18f, 0.16f, 1f);

    private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
    private static readonly int MainTexStId = Shader.PropertyToID("_MainTex_ST");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock beltPropBlock;
    private MaterialPropertyBlock railPropBlock;
    private Vector2 currentUvOffset;
    private float worldDistance = 12f;
    private float beatsToTarget = 4f;
    private bool isRunning = true;

    private void Awake()
    {
        beltPropBlock = new MaterialPropertyBlock();
        railPropBlock = new MaterialPropertyBlock();
        ConfigureGeometry(spawnPoint, hitPoint, uvTilesPerMeter, rollerRadius);
    }

    public void ConfigureGeometry(Transform spawn, Transform hit, float tilesPerMeter, float radius)
    {
        spawnPoint = spawn;
        hitPoint = hit;
        uvTilesPerMeter = Mathf.Max(0.05f, tilesPerMeter);
        rollerRadius = Mathf.Max(0.05f, radius);

        if (spawnPoint != null && hitPoint != null)
        {
            worldDistance = Mathf.Max(1f, Vector3.Distance(spawnPoint.position, hitPoint.position));
        }
    }

    public void SetBeatsToTarget(float beats)
    {
        beatsToTarget = Mathf.Max(0.5f, beats);
    }

    public void SetRunning(bool running)
    {
        isRunning = running;
    }

    public void HighlightActiveLane(bool isActive)
    {
        if (sideRailRenderers == null || railPropBlock == null)
        {
            return;
        }

        Color targetColor = isActive ? activeRailColor : inactiveRailColor;
        float intensity = isActive ? 1.5f : 0.05f;

        for (int i = 0; i < sideRailRenderers.Length; i++)
        {
            Renderer r = sideRailRenderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(railPropBlock);
            railPropBlock.SetColor(EmissionColorId, targetColor * intensity);
            r.SetPropertyBlock(railPropBlock);
        }
    }

    public void PulseBeatMarkers(float beatFraction)
    {
        // Опциональная мягкая пульсация в такт
        float pulse = Mathf.Pow(1f - beatFraction, 2f);
        if (sideRailRenderers == null || railPropBlock == null) return;

        for (int i = 0; i < sideRailRenderers.Length; i++)
        {
            Renderer r = sideRailRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(railPropBlock);
            Color baseCol = railPropBlock.GetColor(EmissionColorId);
            if (baseCol.maxColorComponent > 0.2f)
            {
                railPropBlock.SetColor(EmissionColorId, activeRailColor * (1.2f + pulse * 0.6f));
                r.SetPropertyBlock(railPropBlock);
            }
        }
    }

    private void Update()
    {
        if (!isRunning || Conductor.Instance == null || !Conductor.Instance.isPlaying || Conductor.Instance.isPaused)
        {
            return;
        }

        float travelSeconds = beatsToTarget * Mathf.Max(0.1f, Conductor.Instance.secPerBeat);
        float linearSpeed = worldDistance / travelSeconds;

        Vector2 deltaUv = scrollAxis * (linearSpeed * uvTilesPerMeter * Time.deltaTime);
        currentUvOffset.x = Mathf.Repeat(currentUvOffset.x + deltaUv.x, 1f);
        currentUvOffset.y = Mathf.Repeat(currentUvOffset.y + deltaUv.y, 1f);

        if (beltRenderers != null && beltPropBlock != null)
        {
            Vector4 st = new Vector4(uvTiling.x, uvTiling.y, currentUvOffset.x, currentUvOffset.y);
            for (int i = 0; i < beltRenderers.Length; i++)
            {
                Renderer r = beltRenderers[i];
                if (r == null) continue;

                r.GetPropertyBlock(beltPropBlock);
                beltPropBlock.SetVector(BaseMapStId, st);
                beltPropBlock.SetVector(MainTexStId, st);
                r.SetPropertyBlock(beltPropBlock);
            }
        }

        if (rollerTransforms != null && rollerTransforms.Length > 0)
        {
            float angularDegPerSec = (linearSpeed / rollerRadius) * Mathf.Rad2Deg;
            float stepAngle = angularDegPerSec * Time.deltaTime;
            for (int i = 0; i < rollerTransforms.Length; i++)
            {
                if (rollerTransforms[i] != null)
                {
                    rollerTransforms[i].Rotate(Vector3.up, stepAngle, Space.Self);
                }
            }
        }
    }
}
