using System.Collections;
using TMPro;
using UnityEngine;

public class NailCannon : Interactable
{
    [Header("Collision Ignore (Player2)")]
    public Collider2D[] cannonColliders;
    public Transform middlegroundPlayer;

    [Header("Links")]
    public Transform barrelPivot;
    public Transform nailVisual;
    public Transform firePoint;
    public GameObject nailPrefab;
    public float promptHeight = 0.6f;

    [Header("Trajectory Dots")]
    public GameObject dotPrefab;
    public GameObject endReticlePrefab;
    public int dotsCount = 12;
    public float startDotSize = 0.28f;
    public float endDotSize = 0.12f;
    public float dotSpreadX = 4.5f;
    public float dotCurvePower = 1.15f;
    public Color dotColor = new Color(1f, 0.92f, 0.65f, 1f);

    [Header("Aim & Shot (Tighter)")]
    public float minPitchX = 0f;
    public float maxPitchX = 10f;
    public float maxYawY = 3.5f;
    public float aimSmooth = 14f;
    public float forwardZSpeed = 5.5f;
    public float zDirection = 1f;
    public float pitchToY = 0.8f;
    public float yawToX = 0.5f;

    [Header("Timing & Perspective")]
    public float loadDuration = 2f;
    public float shotDuration = 1.0f;
    public float endNailScale = 0.25f;
    public float hitRadius = 1.5f;
    public float depthTolerance = 6f;
    public LayerMask enemyLayer;

    [Header("Recoil")]
    public float recoilAmount = 0.25f;
    public float recoilSpeed = 14f;
    public ParticleSystem muzzleSmoke;
    public AudioSource audioSource;
    public AudioClip fireClip;

    public bool IsLoaded { get; private set; }
    public bool IsAiming { get; private set; }

    private Vector3 restPos;
    private Quaternion restRot;
    private Vector3 recoilOffset;
    private float pitchX;
    private float yawY;
    private float aimNormX;
    private bool isFiring;
    private int p1PromptFrame = -1;
    private TextMeshPro promptTMP;
    private GameObject[] dots;
    private GameObject endReticle;
    private Collider2D[] p2Colliders;

    void Awake()
    {
        minPitchX = 0f;
        maxPitchX = Mathf.Max(0f, maxPitchX);

        if (barrelPivot != null)
        {
            restPos = barrelPivot.localPosition;
            restRot = barrelPivot.localRotation;
        }

        if (cannonColliders == null || cannonColliders.Length == 0)
            cannonColliders = GetComponentsInChildren<Collider2D>(true);

        CreateDots();
        IgnorePlayer2Collision();
    }

    void Start()
    {
        IgnorePlayer2Collision();
        StartCoroutine(LoadRoutine());
    }

    void OnEnable()
    {
        IgnorePlayer2Collision();
    }

    void OnDestroy()
    {
        if (dots != null)
            foreach (var d in dots) if (d != null) Destroy(d);
        if (endReticle != null)
            Destroy(endReticle);
        if (promptTMP != null)
            Destroy(promptTMP.gameObject);
    }

    public new void ShowPrompt(bool isPlayer1)
    {
        if (!isPlayer1 || isFiring || (!IsLoaded && !IsAiming)) return;
        p1PromptFrame = Time.frameCount;
    }

    public override void Interact(PlayerController player)
    {
        if (player == null || !player.isPlayer1 || isFiring) return;
        if (IsLoaded && !IsAiming) IsAiming = true;
    }

    void Update()
    {
        if (IsLoaded && !IsAiming && !isFiring &&
            (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)))
        {
            IsAiming = true;
        }

        float targetPitch = 0f;
        float targetYaw = 0f;

        if (IsAiming && !isFiring)
        {
            float ny = Mathf.Clamp01(Input.mousePosition.y / Mathf.Max(1, Screen.height));
            aimNormX = Mathf.Clamp((Input.mousePosition.x / Mathf.Max(1, Screen.width)) * 2f - 1f, -1f, 1f);

            targetPitch = Mathf.Lerp(minPitchX, maxPitchX, ny);
            targetYaw = aimNormX * maxYawY;

            UpdateDots();

            if (Input.GetMouseButtonDown(0))
                StartCoroutine(FireRoutine());
        }
        else
        {
            SetDotsActive(false);
        }

        pitchX = Mathf.Lerp(pitchX, targetPitch, aimSmooth * Time.deltaTime);
        yawY = Mathf.Lerp(yawY, targetYaw, aimSmooth * Time.deltaTime);
        recoilOffset = Vector3.Lerp(recoilOffset, Vector3.zero, recoilSpeed * Time.deltaTime);

        if (barrelPivot != null)
        {
            barrelPivot.localRotation = restRot * Quaternion.Euler(pitchX, yawY, 0f);
            barrelPivot.localPosition = restPos + recoilOffset;
        }

        UpdatePrompt();
    }

    private Vector3 GetShotVelocity()
    {
        float zSign = zDirection >= 0f ? 1f : -1f;
        float lateralFromCursor = aimNormX * dotSpreadX / Mathf.Max(0.1f, shotDuration);
        float vx = yawY * yawToX + lateralFromCursor;
        return new Vector3(vx, pitchX * pitchToY, zSign * forwardZSpeed);
    }

    private void CreateDots()
    {
        if (dotPrefab == null || dotsCount <= 0) return;
        dots = new GameObject[dotsCount];

        for (int i = 0; i < dotsCount; i++)
        {
            dots[i] = Instantiate(dotPrefab);
            dots[i].SetActive(false);

            var sr = dots[i].GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = dotColor;
                sr.sortingOrder = Mathf.Max(sr.sortingOrder, 50);
            }
        }

        if (endReticlePrefab != null)
        {
            endReticle = Instantiate(endReticlePrefab);
            endReticle.SetActive(false);
        }
    }

    private void UpdateDots()
    {
        if (dots == null) return;
        Vector3 origin = firePoint != null ? firePoint.position : transform.position;
        float zSign = zDirection >= 0f ? 1f : -1f;
        Vector3 lastPos = origin;

        for (int i = 0; i < dots.Length; i++)
        {
            if (dots[i] == null) continue;

            float p = dotsCount > 1 ? (float)(i + 1) / dotsCount : 1f;
            float t = p * shotDuration;
            float curve = Mathf.Pow(p, dotCurvePower);

            Vector3 pos = origin;
            pos.x += (aimNormX * dotSpreadX + yawY * yawToX * t) * curve;
            pos.y += pitchX * pitchToY * t;
            pos.z += zSign * forwardZSpeed * t;

            dots[i].transform.position = pos;
            float size = Mathf.Lerp(startDotSize, endDotSize, p);
            dots[i].transform.localScale = Vector3.one * size;
            dots[i].SetActive(true);
            lastPos = pos;
        }

        if (endReticle != null)
        {
            endReticle.transform.position = lastPos;
            endReticle.SetActive(true);
        }
    }

    private void SetDotsActive(bool active)
    {
        if (dots != null)
            for (int i = 0; i < dots.Length; i++)
                if (dots[i] != null && dots[i].activeSelf != active)
                    dots[i].SetActive(active);

        if (endReticle != null && endReticle.activeSelf != active)
            endReticle.SetActive(active);
    }

    private void IgnorePlayer2Collision()
    {
        if (middlegroundPlayer == null || cannonColliders == null) return;
        if (p2Colliders == null || p2Colliders.Length == 0)
            p2Colliders = middlegroundPlayer.GetComponentsInChildren<Collider2D>(true);

        foreach (var c in cannonColliders)
            foreach (var p in p2Colliders)
                if (c != null && p != null)
                    Physics2D.IgnoreCollision(c, p, true);
    }

    private IEnumerator LoadRoutine()
    {
        IsLoaded = false;
        IsAiming = false;
        SetDotsActive(false);

        if (nailVisual != null)
        {
            nailVisual.gameObject.SetActive(true);
            Vector3 start = nailVisual.localPosition - Vector3.up * 0.6f;
            Vector3 end = nailVisual.localPosition;
            nailVisual.localPosition = start;

            float t = 0f;
            while (t < loadDuration)
            {
                t += Time.deltaTime;
                nailVisual.localPosition = Vector3.Lerp(start, end, Mathf.Clamp01(t / loadDuration));
                yield return null;
            }
            nailVisual.localPosition = end;
        }
        else
        {
            yield return new WaitForSeconds(loadDuration);
        }

        IsLoaded = true;
    }

    private IEnumerator FireRoutine()
    {
        isFiring = true;
        IsLoaded = false;
        IsAiming = false;
        SetDotsActive(false);

        float zSign = zDirection >= 0f ? 1f : -1f;
        recoilOffset = new Vector3(0f, 0f, -zSign * recoilAmount);

        if (muzzleSmoke != null) muzzleSmoke.Play();
        if (audioSource != null && fireClip != null) audioSource.PlayOneShot(fireClip);

        Transform origin = firePoint != null ? firePoint : transform;
        Vector3 startPos = origin.position;
        Vector3 vel = GetShotVelocity();

        if (nailVisual != null) nailVisual.gameObject.SetActive(false);

        if (nailPrefab != null)
        {
            Quaternion prefabRot = nailPrefab.transform.rotation;
            GameObject nail = Instantiate(nailPrefab, startPos, prefabRot);
            Vector3 baseScale = nail.transform.localScale;

            float elapsed = 0f;
            while (elapsed < shotDuration && nail != null)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / shotDuration);

                nail.transform.position = startPos + vel * elapsed;
                nail.transform.rotation = prefabRot;

                float scaleFactor = Mathf.Lerp(1f, endNailScale, progress);
                nail.transform.localScale = baseScale * scaleFactor;

                Collider2D[] hits = Physics2D.OverlapCircleAll(nail.transform.position, hitRadius, enemyLayer);
                foreach (var col in hits)
                {
                    if (col == null) continue;
                    if (Mathf.Abs(col.transform.position.z - nail.transform.position.z) > depthTolerance) continue;

                    col.SendMessage("PinWithNail", SendMessageOptions.DontRequireReceiver);
                    Destroy(nail);
                    yield return StartCoroutine(LoadRoutine());
                    isFiring = false;
                    yield break;
                }
                yield return null;
            }

            if (nail != null) Destroy(nail);
        }

        yield return StartCoroutine(LoadRoutine());
        isFiring = false;
    }

    private void UpdatePrompt()
    {
        bool show = (p1PromptFrame == Time.frameCount) && !isFiring && (IsLoaded || IsAiming);
        if (!show)
        {
            if (promptTMP != null) promptTMP.gameObject.SetActive(false);
            return;
        }

        if (promptTMP == null)
        {
            promptTMP = new GameObject("CannonPrompt").AddComponent<TextMeshPro>();
            promptTMP.transform.SetParent(transform, false);
            promptTMP.alignment = TextAlignmentOptions.Center;
            promptTMP.fontSize = 14;
            promptTMP.fontStyle = FontStyles.Bold;
            promptTMP.sortingOrder = 101;
            promptTMP.color = Color.white;
            promptTMP.outlineColor = Color.black;
            promptTMP.outlineWidth = 0.35f;
            promptTMP.fontMaterial.EnableKeyword("OUTLINE_ON");
        }

        promptTMP.text = IsAiming ? "CLICK" : "SHIFT";
        promptTMP.transform.rotation = Quaternion.identity;

        Collider2D col = GetComponent<Collider2D>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, Vector3.zero);
        promptTMP.transform.position = new Vector3(b.center.x, b.max.y + promptHeight, transform.position.z);
        promptTMP.gameObject.SetActive(true);
    }
}