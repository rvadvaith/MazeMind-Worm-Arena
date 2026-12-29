using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Smooth arcade worm controller. The head moves in the XZ plane while body
/// segments are sampled from a distance-based trail, avoiding the rubber-band
/// movement produced by independently lerping each segment.
/// </summary>
public class WormAgent : MonoBehaviour
{
    public string wormName = "Worm";
    public bool isPlayer;
    public bool isDead;
    public int score;
    public float speed = 9f;
    public float turnSpeed = 135f;
    public float boost = 1f;
    public List<Transform> segments = new List<Transform>();
    public float BoostPercent => boostEnergy * 100f;

    Material bodyMaterial;
    Material eyeWhiteMaterial;
    Material pupilMaterial;
    Material mouthMaterial;
    readonly List<Vector3> trail = new List<Vector3>();
    float segmentSpacing = 0.58f;
    float headRadius = 0.66f;
    float aiThink;
    Vector3 heading = Vector3.forward;
    Vector3 targetPoint;
    float boostEnergy = 1f;
    float worldRadius = 48f;
    float invuln = 1.8f;
    float wobble;
    float bodyPulse;
    Mesh continuousBodyMesh;
    MeshFilter continuousBodyFilter;
    MeshRenderer continuousBodyRenderer;
    const int TubeSides = 10;

    public void Initialize(string name, Material mat, bool player, int startLength, float arenaRadius)
    {
        wormName = name;
        bodyMaterial = mat;
        isPlayer = player;
        worldRadius = arenaRadius;
        speed = player ? 9.3f : Random.Range(7.6f, 8.9f);
        turnSpeed = player ? 210f : Random.Range(115f, 155f);
        heading = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
        heading.y = 0f;
        heading.Normalize();
        targetPoint = transform.position + heading * 10f;
        transform.position = new Vector3(transform.position.x, 0.7f, transform.position.z);

        eyeWhiteMaterial = CreateSimpleMaterial("Worm eye white", new Color(1f, 0.98f, 0.88f), false);
        pupilMaterial = CreateSimpleMaterial("Worm pupil", new Color(0.015f, 0.025f, 0.06f), false);
        mouthMaterial = CreateSimpleMaterial("Worm mouth", new Color(0.12f, 0.015f, 0.05f), false);

        // Seed a dense trail behind the head before constructing the body.
        trail.Clear();
        for (int i = 0; i < Mathf.Max(60, startLength * 12); i++)
            trail.Add(transform.position - heading * (i * 0.12f));

        CreateContinuousBody();
        for (int i = 0; i < startLength; i++) AddSegment(i == 0, i);
        UpdateBody(true);
    }

    Material CreateSimpleMaterial(string matName, Color color, bool emission)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = matName, color = color };
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.88f);
        if (emission && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.8f);
        }
        return material;
    }

    void AddSegment(bool head, int index)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        part.name = head ? wormName + " Head" : wormName + " Body " + index.ToString("00");
        part.transform.SetParent(transform, true);
        float taper = head ? 1f : Mathf.Lerp(0.94f, 0.68f, Mathf.Clamp01(index / 28f));
        if (head)
            part.transform.localScale = new Vector3(headRadius * 2.0f, headRadius * 1.52f, headRadius * 2.12f);
        else
            part.transform.localScale = new Vector3(0.94f * taper, 0.83f * taper, 0.98f * taper);
        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = bodyMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        renderer.receiveShadows = true;
        // The continuous tube renders the body. Keep invisible segment colliders for gameplay.
        if (!head) renderer.enabled = false;

        SphereCollider collider = part.GetComponent<SphereCollider>();
        collider.isTrigger = true;
        Rigidbody rb = part.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        if (head) CreateFace(part.transform);
        WormSegment marker = part.AddComponent<WormSegment>();
        marker.owner = this;
        segments.Add(part.transform);
    }

    void CreateContinuousBody()
    {
        GameObject body = new GameObject(wormName + " Smooth Body");
        body.transform.SetParent(transform, false);
        continuousBodyFilter = body.AddComponent<MeshFilter>();
        continuousBodyRenderer = body.AddComponent<MeshRenderer>();
        continuousBodyRenderer.sharedMaterial = bodyMaterial;
        continuousBodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        continuousBodyRenderer.receiveShadows = true;
        continuousBodyMesh = new Mesh { name = wormName + " Continuous Tube" };
        continuousBodyMesh.MarkDynamic();
        continuousBodyFilter.sharedMesh = continuousBodyMesh;
    }

    void CreateFace(Transform head)
    {
        // Eyes sit forward and slightly apart so the worm visibly faces its travel direction.
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "Eye";
            eye.transform.SetParent(head, false);
            eye.transform.localPosition = new Vector3(side * 0.265f, 0.205f, 0.39f);
            eye.transform.localScale = new Vector3(0.30f, 0.31f, 0.20f);
            eye.GetComponent<Renderer>().sharedMaterial = eyeWhiteMaterial;
            Collider eyeCollider = eye.GetComponent<Collider>();
            if (eyeCollider != null) Destroy(eyeCollider);

            GameObject pupil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pupil.name = "Pupil";
            pupil.transform.SetParent(eye.transform, false);
            pupil.transform.localPosition = new Vector3(0f, -0.015f, 0.48f);
            pupil.transform.localScale = new Vector3(0.48f, 0.58f, 0.35f);
            pupil.GetComponent<Renderer>().sharedMaterial = pupilMaterial;
            Collider pupilCollider = pupil.GetComponent<Collider>();
            if (pupilCollider != null) Destroy(pupilCollider);

            GameObject shine = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shine.name = "Eye shine";
            shine.transform.SetParent(pupil.transform, false);
            shine.transform.localPosition = new Vector3(-0.16f, 0.22f, 0.42f);
            shine.transform.localScale = Vector3.one * 0.28f;
            shine.GetComponent<Renderer>().sharedMaterial = eyeWhiteMaterial;
            Collider shineCollider = shine.GetComponent<Collider>();
            if (shineCollider != null) Destroy(shineCollider);
        }

        GameObject mouth = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        mouth.name = "Smile";
        mouth.transform.SetParent(head, false);
        mouth.transform.localPosition = new Vector3(0f, -0.18f, 0.53f);
        mouth.transform.localScale = new Vector3(0.32f, 0.075f, 0.045f);
        mouth.GetComponent<Renderer>().sharedMaterial = mouthMaterial;
        Collider mouthCollider = mouth.GetComponent<Collider>();
        if (mouthCollider != null) Destroy(mouthCollider);
    }

    void Update()
    {
        if (WormArenaBootstrap.Instance != null && !WormArenaBootstrap.Instance.started) return;
        if (segments.Count == 0) return;

        float dt = Time.deltaTime;
        invuln -= dt;
        wobble += dt * 4.4f;
        bodyPulse += dt * 2.2f;

        if (isPlayer) PlayerSteer(); else AISteer();

        bool boosting = isPlayer && Input.GetKey(KeyCode.Space) && boostEnergy > 0.04f && segments.Count > 5;
        float currentSpeed = speed * (boosting ? 1.48f : 1f);
        if (boosting)
        {
            boostEnergy = Mathf.Max(0f, boostEnergy - dt * 0.27f);
            if (Time.frameCount % 10 == 0 && segments.Count > 7) DropMass();
        }
        else boostEnergy = Mathf.Min(1f, boostEnergy + dt * 0.17f);

        heading.y = 0f;
        if (heading.sqrMagnitude < 0.001f) heading = Vector3.forward;
        heading.Normalize();
        transform.position += heading * currentSpeed * dt;
        transform.position = new Vector3(transform.position.x, 0.7f + Mathf.Sin(wobble) * 0.025f, transform.position.z);
        transform.rotation = Quaternion.LookRotation(heading, Vector3.up);

        // Save the head's path and trim only points that the tail can no longer reach.
        if (trail.Count == 0 || Vector3.Distance(trail[0], transform.position) > 0.08f)
            trail.Insert(0, transform.position);
        float requiredTrail = (segments.Count + 3) * segmentSpacing + 8f;
        while (trail.Count > 2 && Vector3.Distance(trail[0], trail[trail.Count - 1]) > requiredTrail)
            trail.RemoveAt(trail.Count - 1);
        UpdateBody(false);

        float radial = new Vector2(transform.position.x, transform.position.z).magnitude;
        if (radial > worldRadius - 2.0f)
        {
            Vector3 inward = new Vector3(-transform.position.x, 0f, -transform.position.z).normalized;
            heading = Vector3.RotateTowards(heading, inward, 2.0f * dt, 0f).normalized;
            if (radial > worldRadius + 1.5f && WormArenaBootstrap.Instance != null)
                WormArenaBootstrap.Instance.RemoveWorm(this);
        }
    }

    void PlayerSteer()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(Vector3.up, new Vector3(0f, 0.7f, 0f));
        if (!plane.Raycast(ray, out float distance)) return;

        Vector3 destination = ray.GetPoint(distance);
        Vector3 desired = destination - transform.position;
        desired.y = 0f;
        // Ignore tiny mouse movements near the head to prevent jitter and abrupt circles.
        if (desired.sqrMagnitude < 2.2f) return;
        desired.Normalize();
        float angle = Mathf.Abs(Vector3.SignedAngle(heading, desired, Vector3.up));
        // Responsive for normal steering, with a little resistance for near-180 degree turns.
        float turnFactor = angle > 145f ? 0.78f : (angle > 95f ? 0.9f : 1f);
        heading = Vector3.RotateTowards(heading, desired, turnSpeed * turnFactor * Mathf.Deg2Rad * Time.deltaTime, 0f).normalized;
    }

    void AISteer()
    {
        if (WormArenaBootstrap.Instance == null) return;
        aiThink -= Time.deltaTime;
        if (aiThink <= 0f)
        {
            var difficulty = WormArenaBootstrap.Instance.aiDifficulty;
            aiThink = difficulty == WormArenaBootstrap.AIDifficulty.Hard ? Random.Range(0.08f, 0.14f) :
                      difficulty == WormArenaBootstrap.AIDifficulty.Medium ? Random.Range(0.22f, 0.38f) : Random.Range(0.55f, 0.8f);
            FoodOrb best = null;
            float bestCost = float.MaxValue;
            Vector3 here = transform.position;
            foreach (FoodOrb food in WormArenaBootstrap.Instance.foods)
            {
                if (food == null) continue;
                float direct = Vector3.Distance(here, food.transform.position);
                // Bias towards nearby food, but occasionally select a farther, more valuable opportunity.
                float cost = direct + Random.Range(0f, 2.5f);
                if (cost < bestCost && direct < 34f) { bestCost = cost; best = food; }
            }
            if (best != null)
            {
                if (difficulty == WormArenaBootstrap.AIDifficulty.Easy)
                    targetPoint = best.transform.position;
                else if (difficulty == WormArenaBootstrap.AIDifficulty.Medium)
                    targetPoint = GridAStar.NextWaypoint(here, best.transform.position, worldRadius, WormArenaBootstrap.Instance.worms, this, 2.5f);
                else
                    targetPoint = GridAStar.NextWaypoint(here, best.transform.position, worldRadius, WormArenaBootstrap.Instance.worms, this, 4.0f);
            }
            else
            {
                Vector2 p = new Vector2(transform.position.x, transform.position.z);
                targetPoint = p.magnitude > worldRadius - 10f
                    ? new Vector3(-p.x, 0f, -p.y).normalized * (worldRadius * 0.55f)
                    : transform.position + heading * 12f + new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
            }

            // Steer away from nearby enemy heads and bodies to reduce avoidable crashes.
            foreach (WormAgent other in WormArenaBootstrap.Instance.worms)
            {
                if (other == null || other == this || other.segments.Count == 0) continue;
                Vector3 away = transform.position - other.transform.position;
                away.y = 0f;
                float dist = away.magnitude;
                if (dist < 5.5f && dist > 0.01f) targetPoint += away.normalized * (10f / (dist + 0.7f));
            }
        }

        Vector3 direction = targetPoint - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.25f)
            heading = Vector3.RotateTowards(heading, direction.normalized, turnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f).normalized;
    }

    void UpdateBody(bool instant)
    {
        if (segments.Count == 0) return;
        segments[0].position = transform.position;
        segments[0].rotation = transform.rotation;
        for (int i = 1; i < segments.Count; i++)
        {
            Vector3 sample = SampleTrail(i * segmentSpacing);
            Transform segment = segments[i];
            // Colliders follow the sampled trail directly; rendering is handled by the smooth tube.
            segment.position = sample;
            Vector3 look = (i == 1 ? segments[0].position : segments[i - 1].position) - segment.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f) segment.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }
        RebuildContinuousBody();
    }

    void RebuildContinuousBody()
    {
        if (continuousBodyMesh == null || segments.Count < 2) return;
        int rings = Mathf.Max(12, (segments.Count - 1) * 3);
        float maxDistance = (segments.Count - 1) * segmentSpacing;
        Vector3[] vertices = new Vector3[rings * TubeSides];
        Vector2[] uv = new Vector2[vertices.Length];
        int[] triangles = new int[(rings - 1) * TubeSides * 6];
        for (int r = 0; r < rings; r++)
        {
            float t = r / (float)(rings - 1);
            float distance = Mathf.Lerp(0.42f, maxDistance, t);
            Vector3 center = SampleTrail(distance);
            Vector3 tangent = SampleTrail(Mathf.Max(0f, distance - 0.12f)) - SampleTrail(distance + 0.12f);
            tangent.y = 0f;
            if (tangent.sqrMagnitude < 0.0001f) tangent = -heading;
            tangent.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
            if (side.sqrMagnitude < 0.001f) side = Vector3.right;
            Vector3 up = Vector3.Cross(tangent, side).normalized;
            float taper = Mathf.Lerp(1f, 0.34f, Mathf.Pow(t, 1.4f));
            float wave = 1f + Mathf.Sin(wobble - t * 8f) * 0.018f;
            float radius = 0.47f * taper * wave;
            for (int j = 0; j < TubeSides; j++)
            {
                float a = j * Mathf.PI * 2f / TubeSides;
                Vector3 point = center + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius;
                int idx = r * TubeSides + j;
                vertices[idx] = transform.InverseTransformPoint(point);
                uv[idx] = new Vector2(j / (float)TubeSides, t * 4f);
            }
        }
        int tri = 0;
        for (int r = 0; r < rings - 1; r++)
        {
            for (int j = 0; j < TubeSides; j++)
            {
                int a = r * TubeSides + j;
                int b = r * TubeSides + (j + 1) % TubeSides;
                int c = (r + 1) * TubeSides + j;
                int d = (r + 1) * TubeSides + (j + 1) % TubeSides;
                triangles[tri++] = a; triangles[tri++] = c; triangles[tri++] = b;
                triangles[tri++] = b; triangles[tri++] = c; triangles[tri++] = d;
            }
        }
        continuousBodyMesh.Clear();
        continuousBodyMesh.vertices = vertices;
        continuousBodyMesh.uv = uv;
        continuousBodyMesh.triangles = triangles;
        continuousBodyMesh.RecalculateNormals();
        continuousBodyMesh.RecalculateBounds();
    }

    Vector3 SampleTrail(float distanceFromHead)
    {
        if (trail.Count == 0) return transform.position - heading * distanceFromHead;
        float travelled = 0f;
        for (int i = 0; i < trail.Count - 1; i++)
        {
            float leg = Vector3.Distance(trail[i], trail[i + 1]);
            if (travelled + leg >= distanceFromHead && leg > 0.0001f)
            {
                float t = (distanceFromHead - travelled) / leg;
                return Vector3.Lerp(trail[i], trail[i + 1], t);
            }
            travelled += leg;
        }
        return trail[trail.Count - 1];
    }

    void DropMass()
    {
        if (segments.Count < 7) return;
        Transform tail = segments[segments.Count - 1];
        segments.RemoveAt(segments.Count - 1);
        if (tail != null) Destroy(tail.gameObject);
        score = Mathf.Max(0, score - 2);
    }

    public void Eat(FoodOrb food)
    {
        if (food == null || WormArenaBootstrap.Instance == null) return;
        score += food.value;
        WormArenaBootstrap.Instance.foods.Remove(food);
        Destroy(food.gameObject);
        AddSegment(false, segments.Count);
    }

    public void HitBy(WormAgent other)
    {
        if (isDead || invuln > 0f || other == this || segments.Count == 0 || WormArenaBootstrap.Instance == null) return;
        if (isPlayer) WormArenaBootstrap.Instance.RemoveWorm(this);
        else
        {
            if (other != null) other.score += 25;
            WormArenaBootstrap.Instance.kills++;
            WormArenaBootstrap.Instance.RemoveWorm(this);
        }
    }

    void OnDestroy()
    {
        if (eyeWhiteMaterial != null) Destroy(eyeWhiteMaterial);
        if (pupilMaterial != null) Destroy(pupilMaterial);
        if (mouthMaterial != null) Destroy(mouthMaterial);
        if (continuousBodyMesh != null) Destroy(continuousBodyMesh);
    }
}

public class WormSegment : MonoBehaviour
{
    public WormAgent owner;
    void OnTriggerEnter(Collider other)
    {
        if (owner == null || owner.isDead || owner.segments == null || owner.segments.Count == 0) return;
        FoodOrb food = other.GetComponent<FoodOrb>();
        if (food != null) { owner.Eat(food); return; }
        WormSegment segment = other.GetComponent<WormSegment>();
        if (segment != null && segment.owner != null && segment.owner != owner && segment.owner.segments.Count > 0)
        {
            bool thisHead = owner.segments[0] == transform;
            bool otherHead = segment.owner.segments[0] == segment.transform;
            if (thisHead || otherHead) owner.HitBy(segment.owner);
        }
    }
}
